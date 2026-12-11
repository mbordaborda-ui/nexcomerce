const runtimeBase = (window as Window & { __NEXCOMERCE_API_URL__?: string }).__NEXCOMERCE_API_URL__
const BASE = runtimeBase || (import.meta.env.VITE_API_URL as string | undefined) || ''

const ACCESS_TOKEN_KEY = 'nexcomerce.accessToken'
const CSRF_COOKIE = 'nex_csrf'

export class ApiError extends Error {
  status: number
  code?: string
  constructor(message: string, status: number, code?: string) {
    super(message)
    this.status = status
    this.code = code
  }
}

// The access token lives in memory only. Persisting it in localStorage would make it
// readable by any injected script; the HttpOnly refresh cookie restores the session.
let accessToken: string | null = null

export function setAccessToken(token: string | null) {
  accessToken = token
}

export function getAccessToken(): string | null {
  return accessToken
}

function readCookie(name: string): string | null {
  const escaped = name.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')
  const match = document.cookie.match(new RegExp(`(?:^|; )${escaped}=([^;]*)`))
  return match ? decodeURIComponent(match[1]) : null
}

function authHeaders(): Record<string, string> {
  const headers: Record<string, string> = {}
  if (accessToken) headers.Authorization = `Bearer ${accessToken}`
  const csrf = readCookie(CSRF_COOKIE)
  if (csrf) headers['X-CSRF-Token'] = csrf
  return headers
}

type Query = Record<string, string | number | boolean | null | undefined>

function buildUrl(path: string, query?: Query) {
  const normalized = path.startsWith('/') ? path : `/${path}`
  const base = BASE.replace(/\/+$/, '')
  const url = new URL(`${base}/api${normalized}`, window.location.origin)
  if (query) {
    Object.entries(query).forEach(([key, value]) => {
      if (value !== undefined && value !== null && value !== '') url.searchParams.set(key, String(value))
    })
  }
  return url.toString()
}

export interface RefreshPayload {
  token: string
  expiresAt: string
  user: unknown
  tenant: unknown
  branch: unknown
  permissions: string[]
  emailVerified?: boolean
}

let refreshInFlight: Promise<RefreshPayload | null> | null = null

/**
 * Serializes refreshes across tabs with the Web Locks API. Without it, two tabs can
 * race the same rotating cookie: the loser reuses a rotated token and the server
 * (correctly) revokes the whole session family. Older browsers fall back to the
 * per-tab in-flight guard.
 */
function withRefreshLock<T>(task: () => Promise<T>): Promise<T> {
  const locks = navigator.locks
  if (locks?.request) return locks.request('nexcomerce.refresh', task) as Promise<T>
  return task()
}

/** Rotates the refresh cookie and stores the new short-lived access token in memory. */
export function refreshAccessToken(): Promise<RefreshPayload | null> {
  if (refreshInFlight) return refreshInFlight

  refreshInFlight = withRefreshLock(async () => {
    try {
      const response = await fetch(buildUrl('/auth/refresh'), {
        method: 'POST',
        credentials: 'include',
        headers: { Accept: 'application/json', ...authHeaders() },
      })
      if (!response.ok) return null
      const payload = (await response.json()) as RefreshPayload
      accessToken = payload.token
      return payload
    } catch {
      return null
    } finally {
      refreshInFlight = null
    }
  })

  return refreshInFlight
}

async function request<T>(
  method: string,
  path: string,
  options: { body?: unknown; query?: Query; retry?: boolean } = {},
): Promise<T> {
  const headers: Record<string, string> = { Accept: 'application/json', ...authHeaders() }
  if (options.body !== undefined) headers['Content-Type'] = 'application/json'

  let response: Response
  try {
    response = await fetch(buildUrl(path, options.query), {
      method,
      headers,
      credentials: 'include',
      body: options.body !== undefined ? JSON.stringify(options.body) : undefined,
    })
  } catch (error) {
    if (error instanceof DOMException && error.name === 'AbortError') throw error
    throw new ApiError(
      'No pudimos conectar con el servidor. Revisa tu conexión e inténtalo de nuevo.',
      0,
      'network_error',
    )
  }

  const isPublicAuthPath =
    path.startsWith('/auth/login') ||
    path.startsWith('/auth/register') ||
    path.startsWith('/auth/refresh') ||
    path.startsWith('/auth/logout') ||
    path.startsWith('/auth/forgot-password') ||
    path.startsWith('/auth/reset-password') ||
    path.startsWith('/auth/verify-email') ||
    path.startsWith('/auth/resend-verification') ||
    path.startsWith('/auth/invitations/preview') ||
    path.startsWith('/auth/invitations/accept')

  if (response.status === 401 && options.retry !== false && !isPublicAuthPath) {
    const refreshed = await refreshAccessToken()
    if (refreshed) return request<T>(method, path, { ...options, retry: false })
    window.dispatchEvent(new Event('nexcomerce:unauthorized'))
  }

  if (response.status === 204) return undefined as T
  const contentType = response.headers.get('content-type') ?? ''
  const payload = contentType.includes('application/json') ? await response.json() : await response.text()

  if (!response.ok) {
    let message = 'No se pudo completar la solicitud.'
    let code: string | undefined
    if (typeof payload === 'object' && payload !== null) {
      if ('message' in payload) message = String((payload as { message: unknown }).message)
      if ('code' in payload && (payload as { code?: unknown }).code) code = String((payload as { code: unknown }).code)
    } else if (typeof payload === 'string') {
      const text = payload.trim()
      if (text.length > 0 && !text.startsWith('<')) {
        message = text
      } else if (response.status === 404) {
        message = 'No se encontró el servidor de la API. Verifica que el backend esté desplegado y que la URL del API esté configurada.'
      } else if (response.status === 502 || response.status === 503 || response.status === 504) {
        message = 'El servidor de la API no está disponible en este momento. Intenta de nuevo en unos minutos.'
      } else if (response.status >= 500) {
        message = 'El servidor de la API respondió con un error. Intenta de nuevo en unos minutos.'
      }
    }
    if (response.status === 401 && !path.startsWith('/auth/login')) {
      window.dispatchEvent(new Event('nexcomerce:unauthorized'))
    }
    throw new ApiError(message, response.status, code)
  }
  return payload as T
}

export function clearAccessToken() {
  accessToken = null
  try {
    localStorage.removeItem(ACCESS_TOKEN_KEY)
  } catch {
    /* ignore */
  }
}

export const api = {
  get: <T>(path: string, query?: Query) => request<T>('GET', path, { query }),
  post: <T>(path: string, body?: unknown) => request<T>('POST', path, { body }),
  put: <T>(path: string, body?: unknown) => request<T>('PUT', path, { body }),
  delete: <T>(path: string) => request<T>('DELETE', path),
}
