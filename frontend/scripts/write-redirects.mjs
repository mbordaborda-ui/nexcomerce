import { mkdirSync, writeFileSync } from 'node:fs'
import { resolve } from 'node:path'

/**
 * Netlify runs this after `vite build`. It proxies /api/* to the backend so the
 * browser keeps a first-party cookie jar (Safari/Firefox block cross-site cookies).
 *
 * Set NEXCOMERCE_API_URL in Netlify to the public backend origin, for example:
 *   NEXCOMERCE_API_URL=https://nexcomerce-api.up.railway.app
 *
 * Leave VITE_API_URL empty: the SPA calls /api on its own origin and Netlify
 * forwards the request. Without NEXCOMERCE_API_URL the file still contains the
 * SPA fallback, so a frontend-only deploy keeps working.
 */
const apiUrl = (process.env.NEXCOMERCE_API_URL ?? '').trim().replace(/\/+$/, '')
const dist = resolve(process.cwd(), 'dist')
const rules = []

if (apiUrl) {
  rules.push(`/api/*  ${apiUrl}/api/:splat  200`)
}
rules.push('/*  /index.html  200')

mkdirSync(dist, { recursive: true })
writeFileSync(resolve(dist, '_redirects'), `${rules.join('\n')}\n`)

if (!apiUrl && process.env.NETLIFY === 'true') {
  console.warn(
    '[redirects] NEXCOMERCE_API_URL is not set. Requests to /api/* will not reach the backend.',
  )
} else {
  console.log(`[redirects] API proxy -> ${apiUrl || '(same origin only)'}`)
}
