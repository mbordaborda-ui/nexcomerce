import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react'
import { api, clearAccessToken, getAccessToken, refreshAccessToken, setAccessToken } from './api'
import type { AuthResponse, MeResponse, Session } from './types'

interface RegisterPayload {
  businessName: string
  fullName: string
  email: string
  password: string
  phone?: string
  businessType?: string
  country?: string
  currency?: string
  currencySymbol?: string
}

interface AuthContextValue {
  session: Session | null
  loading: boolean
  login: (email: string, password: string, rememberMe?: boolean) => Promise<Session>
  enterDemo: () => Promise<Session>
  register: (payload: RegisterPayload) => Promise<Session>
  logout: () => Promise<void>
  refresh: () => Promise<Session | null>
  hasPermission: (permission: string) => boolean
  setSession: (session: Session) => void
}

const AuthContext = createContext<AuthContextValue | null>(null)

function toSession(response: AuthResponse): Session {
  return {
    token: response.token,
    user: response.user,
    tenant: response.tenant,
    branch: response.branch,
    permissions: response.permissions,
    emailVerified: response.emailVerified,
    demo: Boolean(response.demo),
  }
}

function fromMe(me: MeResponse, token: string): Session {
  return {
    token,
    user: me.user,
    tenant: me.tenant,
    branch: me.branch,
    permissions: me.permissions,
    emailVerified: me.user.emailVerified,
    demo: Boolean(me.demo),
  }
}

export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSessionState] = useState<Session | null>(null)
  const [loading, setLoading] = useState(true)

  const setSession = useCallback((next: Session) => {
    if (next.token) setAccessToken(next.token)
    setSessionState(next)
  }, [])

  const clearSession = useCallback(() => {
    clearAccessToken()
    setSessionState(null)
  }, [])

  const refresh = useCallback(async (): Promise<Session | null> => {
    // On a fresh page load there is no access token in memory: the HttpOnly refresh
    // cookie is the only way to restore the session, so rotate it first.
    if (!getAccessToken()) {
      const rotated = await refreshAccessToken()
      if (!rotated) {
        clearSession()
        return null
      }
    }

    try {
      const me = await api.get<MeResponse>('/auth/me')
      const next = fromMe(me, getAccessToken() ?? '')
      setSessionState(next)
      return next
    } catch {
      clearSession()
      return null
    }
  }, [clearSession])

  const logout = useCallback(async () => {
    try {
      await api.post('/auth/logout')
    } catch {
      /* even if the call fails, clear the local session */
    }
    clearSession()
  }, [clearSession])

  useEffect(() => {
    void refresh().finally(() => setLoading(false))

    const onUnauthorized = () => clearSession()
    window.addEventListener('nexcomerce:unauthorized', onUnauthorized)
    return () => window.removeEventListener('nexcomerce:unauthorized', onUnauthorized)
  }, [refresh, clearSession])

  // Keeps permissions fresh and rotates the session before the access token expires.
  useEffect(() => {
    if (!session) return
    const onFocus = () => { void refresh() }
    const interval = window.setInterval(() => { void refresh() }, 10 * 60 * 1000)
    window.addEventListener('focus', onFocus)
    return () => {
      window.removeEventListener('focus', onFocus)
      window.clearInterval(interval)
    }
  }, [session, refresh])

  const login = useCallback(async (email: string, password: string, rememberMe = false) => {
    const response = await api.post<AuthResponse>('/auth/login', { email, password, rememberMe })
    const next = toSession(response)
    setSession(next)
    return next
  }, [setSession])

  const enterDemo = useCallback(async () => {
    const response = await api.post<AuthResponse>('/auth/demo')
    const next = toSession(response)
    setSession(next)
    return next
  }, [setSession])

  const register = useCallback(async (payload: RegisterPayload) => {
    const response = await api.post<AuthResponse>('/auth/register', payload)
    const next = toSession(response)
    setSession(next)
    return next
  }, [setSession])

  const hasPermission = useCallback(
    (permission: string) =>
      session?.user.role === 'Owner' ||
      session?.user.role === 'Admin' ||
      Boolean(session?.permissions.includes(permission)),
    [session],
  )

  const value = useMemo<AuthContextValue>(
    () => ({ session, loading, login, enterDemo, register, logout, refresh, hasPermission, setSession }),
    [session, loading, login, enterDemo, register, logout, refresh, hasPermission, setSession],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

export function useAuth() {
  const context = useContext(AuthContext)
  if (!context) throw new Error('useAuth debe usarse dentro de AuthProvider')
  return context
}

export function usePermissions() {
  const { hasPermission, session } = useAuth()
  const isBranchScoped =
    session?.user.role !== 'Owner' &&
    session?.user.role !== 'Admin' &&
    Boolean(session?.branch?.id)
  return {
    canManageProducts: hasPermission('products.manage'),
    canManageInventory: hasPermission('inventory.manage'),
    canManageSales: hasPermission('sales.manage'),
    canManageCustomers: hasPermission('customers.manage'),
    canManageSuppliers: hasPermission('suppliers.manage'),
    canManageExpenses: hasPermission('expenses.manage'),
    canManageEmployees: hasPermission('employees.manage'),
    canViewReports: hasPermission('reports.view'),
    canManageSettings: hasPermission('settings.manage'),
    canManageWhatsApp: hasPermission('whatsapp.manage'),
    currencySymbol: session?.tenant.currencySymbol ?? '$',
    isBranchScoped,
    scopedBranchId: isBranchScoped ? session?.branch?.id ?? null : null,
  }
}
