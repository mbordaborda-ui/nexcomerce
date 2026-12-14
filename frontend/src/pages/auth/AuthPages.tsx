import { useEffect, useRef, useState, type FormEvent, type ReactNode } from 'react'
import { Link, Navigate, useNavigate, useSearchParams } from 'react-router-dom'
import {
  ArrowLeft,
  ArrowRight,
  Check,
  CheckCircle2,
  Eye,
  EyeOff,
  Lock,
  Mail,
  MailCheck,
  ShieldCheck,
  Store,
  User,
} from 'lucide-react'
import { useAuth } from '../../lib/auth'
import { api } from '../../lib/api'
import type { AuthResponse, InvitationPreview } from '../../lib/types'
import { firstAllowedPath } from '../../lib/access'
import { Button, Field, Input, Select } from '../../components/ui'
import { Logo } from '../../components/layout'

function BrandPanel() {
  return (
    <div className="relative hidden overflow-hidden bg-[#3b055f] lg:flex lg:w-[46%] lg:flex-col lg:justify-between lg:p-12">
      {/* Concentric rings echo the brand's ripple without copying a logo. */}
      <svg
        className="pointer-events-none absolute -bottom-44 -right-44 size-[620px] text-white/[0.06]"
        viewBox="0 0 100 100"
        fill="none"
        aria-hidden="true"
      >
        <circle cx="50" cy="50" r="48" stroke="currentColor" strokeWidth="1.6" />
        <circle cx="50" cy="50" r="38" stroke="currentColor" strokeWidth="1.6" />
        <circle cx="50" cy="50" r="28" stroke="currentColor" strokeWidth="1.6" />
        <circle cx="50" cy="50" r="18" stroke="currentColor" strokeWidth="1.6" />
      </svg>
      <div className="pointer-events-none absolute -left-28 top-20 size-80 rounded-full bg-brand-500/25 blur-3xl" />
      <div className="pointer-events-none absolute right-10 top-1/3 size-40 rounded-full bg-brand-400/10 blur-2xl" />

      <div className="relative z-10">
        <Logo light />
      </div>

      <div className="relative z-10 max-w-[460px]">
        <p className="text-[10.5px] font-extrabold uppercase tracking-[0.24em] text-brand-200">
          NexComerce Business
        </p>
        <h1 className="mt-5 font-display text-[44px] font-extrabold leading-[1.02] tracking-[-0.045em] text-white">
          Tu negocio completo.<br />En una sola app.
        </h1>
        <p className="mt-5 max-w-sm text-[14px] leading-relaxed text-white/60">
          Ventas, inventario, clientes, equipo y WhatsApp en un espacio privado para tu negocio.
        </p>

        <div className="mt-9 space-y-3.5">
          {[
            'Cobra y factura en segundos desde tu celular',
            'Inventario, stock y alertas en tiempo real',
            'Cada negocio con su propia información aislada',
          ].map((item) => (
            <div key={item} className="flex items-center gap-3 text-[13px] font-medium text-white/85">
              <span className="flex size-6 shrink-0 items-center justify-center rounded-full border border-white/15 bg-white/10 text-brand-100">
                <Check className="size-3.5" strokeWidth={3} />
              </span>
              {item}
            </div>
          ))}
        </div>
      </div>

      <div className="relative z-10 flex items-center gap-3 text-[10.5px] font-medium text-white/40">
        <span>© 2026 NexComerce</span>
        <span className="size-1 rounded-full bg-white/25" />
        <span className="flex items-center gap-1.5"><ShieldCheck className="size-3.5" /> Datos protegidos por negocio</span>
      </div>
    </div>
  )
}

function AuthShell({ children }: { children: ReactNode }) {
  return (
    <div className="flex min-h-dvh bg-white">
      <BrandPanel />
      <div className="flex min-w-0 flex-1 flex-col">
        <div className="flex items-center justify-between px-5 pt-5 lg:hidden">
          <Logo />
          <span className="rounded-full bg-brand-50 px-2.5 py-1 text-[10px] font-bold text-brand-700">v1.0</span>
        </div>
        <div className="flex flex-1 items-center justify-center px-5 py-10 sm:px-8 lg:px-12">
          <div className="w-full min-w-0 max-w-[420px]">{children}</div>
        </div>
        <div className="hidden items-center justify-center gap-4 px-8 pb-7 text-[10.5px] font-medium text-muted lg:flex">
          <span className="flex items-center gap-1.5"><ShieldCheck className="size-3.5" /> Datos protegidos</span>
          <span className="size-1 rounded-full bg-line" />
          <span>Términos</span>
          <span className="size-1 rounded-full bg-line" />
          <span>Privacidad</span>
        </div>
      </div>
    </div>
  )
}

export function LoginPage() {
  const { session, login, enterDemo } = useAuth()
  const navigate = useNavigate()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [showPassword, setShowPassword] = useState(false)
  const [rememberMe, setRememberMe] = useState(true)
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(false)

  if (session) {
    const can = (permission: string) =>
      session.user.role === 'Owner' || session.user.role === 'Admin' || session.permissions.includes(permission)
    return <Navigate to={firstAllowedPath(can)} replace />
  }

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault()
    setError('')
    setLoading(true)
    try {
      const next = await login(email.trim(), password, rememberMe)
      const can = (permission: string) =>
        next.user.role === 'Owner' || next.user.role === 'Admin' || next.permissions.includes(permission)
      navigate(firstAllowedPath(can), { replace: true })
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'No se pudo iniciar sesión.')
    } finally {
      setLoading(false)
    }
  }

  const demoLogin = async () => {
    setError('')
    setLoading(true)
    try {
      const next = await enterDemo()
      const can = (permission: string) =>
        next.user.role === 'Owner' || next.user.role === 'Admin' || next.permissions.includes(permission)
      navigate(firstAllowedPath(can), { replace: true })
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'No se pudo entrar a la demo.')
    } finally {
      setLoading(false)
    }
  }

  return (
    <AuthShell>
      <div className="mb-8">
        <p className="text-[10.5px] font-extrabold uppercase tracking-[0.2em] text-brand-600">Acceso seguro</p>
        <h1 className="mt-2.5 font-display text-[31px] font-extrabold leading-[1.08] tracking-[-0.04em] text-ink">Entra a tu negocio</h1>
        <p className="mt-2 text-[13px] leading-relaxed text-muted">Administra ventas, inventario y equipo desde un solo lugar.</p>
      </div>

      <form onSubmit={handleSubmit} className="space-y-4">
        <Field label="Correo electrónico" required>
          <div className="relative">
            <Mail className="pointer-events-none absolute left-3.5 top-1/2 size-4 -translate-y-1/2 text-muted" />
            <Input
              type="email"
              className="pl-10"
              placeholder="tu@negocio.com"
              value={email}
              onChange={(event) => setEmail(event.target.value)}
              autoComplete="email"
              required
            />
          </div>
        </Field>

        <Field label="Contraseña" required>
          <div className="relative">
            <Lock className="pointer-events-none absolute left-3.5 top-1/2 size-4 -translate-y-1/2 text-muted" />
            <Input
              type={showPassword ? 'text' : 'password'}
              className="pl-10 pr-11"
              placeholder="Tu contraseña"
              value={password}
              onChange={(event) => setPassword(event.target.value)}
              autoComplete="current-password"
              required
            />
            <button
              type="button"
              onClick={() => setShowPassword((value) => !value)}
              className="absolute right-2.5 top-1/2 -translate-y-1/2 rounded-lg p-1.5 text-muted hover:bg-brand-50"
              aria-label={showPassword ? 'Ocultar contraseña' : 'Mostrar contraseña'}
            >
              {showPassword ? <EyeOff className="size-4" /> : <Eye className="size-4" />}
            </button>
          </div>
        </Field>

        <div className="flex flex-wrap items-center justify-between gap-x-3 gap-y-2">
          <label className="flex items-center gap-2 text-[11.5px] font-medium text-muted">
            <input
              type="checkbox"
              checked={rememberMe}
              onChange={(event) => setRememberMe(event.target.checked)}
              className="size-3.5 rounded border-line accent-brand-600"
            /> Recordarme
          </label>
          <Link to="/forgot-password" className="text-[11px] font-semibold text-brand-700 hover:underline">
            ¿Olvidaste tu contraseña?
          </Link>
        </div>

        {error && <p className="rounded-xl border border-rose-100 bg-rose-50 px-3 py-2.5 text-[12px] font-medium text-rose-700">{error}</p>}

        <Button type="submit" className="w-full" loading={loading} icon={<ArrowRight className="size-4" />}>
          Entrar
        </Button>
      </form>

      <div className="my-6 flex items-center gap-3">
        <span className="h-px flex-1 bg-line" />
        <span className="text-[10px] font-bold uppercase tracking-[0.14em] text-muted/70">o</span>
        <span className="h-px flex-1 bg-line" />
      </div>

      <button
        type="button"
        onClick={demoLogin}
        disabled={loading}
        className="flex w-full items-center justify-between rounded-2xl border border-line bg-white px-4 py-3 text-left transition-colors hover:border-brand-300 hover:bg-brand-50/50"
      >
        <span className="flex items-center gap-3">
          <span className="flex size-10 items-center justify-center rounded-full bg-brand-50 text-brand-600"><Store className="size-[18px]" /></span>
          <span>
            <span className="block text-[12.5px] font-extrabold text-ink">Probar con negocio demo</span>
            <span className="block text-[10.5px] font-medium text-muted">Empire Store · recorrido de solo lectura</span>
          </span>
        </span>
        <ArrowRight className="size-4 text-brand-600" />
      </button>

      <p className="mt-5 text-center text-[11px] leading-relaxed text-muted">
        ¿Eres parte del equipo? Entra con el correo de tu invitación.<br />
        Solo verás las funciones que te habiliten.
      </p>

      <p className="mt-5 text-center text-[12.5px] font-medium text-muted">
        ¿Aún no tienes cuenta?{' '}
        <Link to="/register" className="font-bold text-brand-700 hover:underline">Crea tu negocio gratis</Link>
      </p>
    </AuthShell>
  )
}

const currencies = [
  { code: 'COP', symbol: '$', label: 'Peso colombiano (COP)' },
  { code: 'USD', symbol: '$', label: 'Dólar estadounidense (USD)' },
  { code: 'MXN', symbol: '$', label: 'Peso mexicano (MXN)' },
  { code: 'EUR', symbol: '€', label: 'Euro (EUR)' },
  { code: 'PEN', symbol: 'S/', label: 'Sol peruano (PEN)' },
  { code: 'CLP', symbol: '$', label: 'Peso chileno (CLP)' },
  { code: 'ARS', symbol: '$', label: 'Peso argentino (ARS)' },
  { code: 'BRL', symbol: 'R$', label: 'Real brasileño (BRL)' },
]

const businessTypes = [
  { value: 'Retail', label: 'Comercio general' },
  { value: 'Clothing', label: 'Tienda de ropa' },
  { value: 'Restaurant', label: 'Restaurante' },
  { value: 'Minimarket', label: 'Minimercado' },
  { value: 'Technology', label: 'Tecnología' },
  { value: 'Beauty', label: 'Belleza' },
  { value: 'Hardware', label: 'Ferretería' },
  { value: 'Distributor', label: 'Distribuidor' },
  { value: 'Services', label: 'Servicios' },
  { value: 'Other', label: 'Otro' },
]

export function RegisterPage() {
  const { session, register } = useAuth()
  const navigate = useNavigate()
  const [form, setForm] = useState({
    fullName: '',
    businessName: '',
    email: '',
    phone: '',
    password: '',
    businessType: 'Retail',
    currency: 'COP',
    accept: false,
  })
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(false)
  const [showPassword, setShowPassword] = useState(false)

  if (session) return <Navigate to="/" replace />

  const update = (key: keyof typeof form, value: string | boolean) => setForm((current) => ({ ...current, [key]: value }))

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault()
    setError('')
    if (!form.accept) {
      setError('Debes aceptar los términos y la política de privacidad.')
      return
    }
    if (form.password.length < 8) {
      setError('La contraseña debe tener al menos 8 caracteres.')
      return
    }
    setLoading(true)
    try {
      const currency = currencies.find((item) => item.code === form.currency) ?? currencies[0]
      await register({
        fullName: form.fullName.trim(),
        businessName: form.businessName.trim(),
        email: form.email.trim(),
        phone: form.phone.trim(),
        password: form.password,
        businessType: form.businessType,
        currency: currency.code,
        currencySymbol: currency.symbol,
        country: 'Colombia',
      })
      navigate('/', { replace: true })
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'No se pudo crear la cuenta.')
    } finally {
      setLoading(false)
    }
  }

  return (
    <AuthShell>
      <div className="mb-7">
        <p className="text-[10.5px] font-extrabold uppercase tracking-[0.2em] text-brand-600">14 días gratis · sin tarjeta</p>
        <h1 className="mt-2.5 font-display text-[31px] font-extrabold leading-[1.08] tracking-[-0.04em] text-ink">Crea el espacio de tu negocio</h1>
        <p className="mt-2 text-[13px] leading-relaxed text-muted">Tu información es privada. Cada negocio tiene su propio espacio seguro.</p>
      </div>

      <form onSubmit={handleSubmit} className="space-y-3.5">
        <div className="grid gap-3.5 sm:grid-cols-2">
          <Field label="Tu nombre" required>
            <div className="relative">
              <User className="pointer-events-none absolute left-3.5 top-1/2 size-4 -translate-y-1/2 text-muted" />
              <Input className="pl-10" placeholder="Valentina Ríos" value={form.fullName} onChange={(event) => update('fullName', event.target.value)} required />
            </div>
          </Field>
          <Field label="Negocio" required>
            <div className="relative">
              <Store className="pointer-events-none absolute left-3.5 top-1/2 size-4 -translate-y-1/2 text-muted" />
              <Input className="pl-10" placeholder="Mi tienda" value={form.businessName} onChange={(event) => update('businessName', event.target.value)} required />
            </div>
          </Field>
        </div>

        <Field label="Correo electrónico" required>
          <div className="relative">
            <Mail className="pointer-events-none absolute left-3.5 top-1/2 size-4 -translate-y-1/2 text-muted" />
            <Input type="email" className="pl-10" placeholder="tu@negocio.com" value={form.email} onChange={(event) => update('email', event.target.value)} required />
          </div>
        </Field>

        <div className="grid gap-3.5 sm:grid-cols-2">
          <Field label="WhatsApp / teléfono">
            <Input placeholder="+57 300 000 0000" value={form.phone} onChange={(event) => update('phone', event.target.value)} />
          </Field>
          <Field label="Tipo de negocio">
            <Select value={form.businessType} onChange={(event) => update('businessType', event.target.value)}>
              {businessTypes.map((type) => <option key={type.value} value={type.value}>{type.label}</option>)}
            </Select>
          </Field>
        </div>

        <div className="grid gap-3.5 sm:grid-cols-2">
          <Field label="Contraseña" hint="Mínimo 8 caracteres" required>
            <div className="relative">
              <Lock className="pointer-events-none absolute left-3.5 top-1/2 size-4 -translate-y-1/2 text-muted" />
              <Input
                type={showPassword ? 'text' : 'password'}
                className="pl-10 pr-10"
                placeholder="••••••••"
                value={form.password}
                onChange={(event) => update('password', event.target.value)}
                autoComplete="new-password"
                required
              />
              <button type="button" onClick={() => setShowPassword((value) => !value)} className="absolute right-2 top-1/2 -translate-y-1/2 rounded-lg p-1.5 text-muted">
                {showPassword ? <EyeOff className="size-4" /> : <Eye className="size-4" />}
              </button>
            </div>
          </Field>
          <Field label="Moneda">
            <Select value={form.currency} onChange={(event) => update('currency', event.target.value)}>
              {currencies.map((currency) => <option key={currency.code} value={currency.code}>{currency.label}</option>)}
            </Select>
          </Field>
        </div>

        <label className="flex items-start gap-2 pt-1 text-[11.5px] leading-relaxed text-muted">
          <input
            type="checkbox"
            checked={form.accept}
            onChange={(event) => update('accept', event.target.checked)}
            className="mt-0.5 size-3.5 shrink-0 rounded border-line accent-brand-600"
          />
          Acepto los términos de servicio y la política de privacidad de NexComerce.
        </label>

        {error && <p className="rounded-xl border border-rose-100 bg-rose-50 px-3 py-2.5 text-[12px] font-medium text-rose-700">{error}</p>}

        <Button type="submit" className="w-full" loading={loading} icon={<ArrowRight className="size-4" />}>
          Crear mi negocio
        </Button>
      </form>

      <p className="mt-5 text-center text-[12.5px] text-muted">
        ¿Ya tienes cuenta?{' '}
        <Link to="/login" className="font-bold text-brand-700 hover:underline">Inicia sesión</Link>
      </p>
    </AuthShell>
  )
}

export function SplashScreen({ message = 'Preparando tu espacio…' }: { message?: string }) {
  return (
    <div className="flex min-h-dvh flex-col items-center justify-center gap-4 bg-canvas">
      <div className="relative">
        <span className="absolute inset-0 animate-ping rounded-2xl bg-brand-300/40" />
        <span className="relative flex size-14 items-center justify-center rounded-2xl bg-gradient-to-br from-brand-500 to-brand-800 shadow-[var(--shadow-glow)]">
          <svg viewBox="0 0 64 64" className="size-10"><path d="M19 44V20h7l12 15V20h7v24h-7L26 29v15z" fill="white" /></svg>
        </span>
      </div>
      <p className="font-display text-sm font-bold text-ink">NexComerce</p>
      <p className="text-[11.5px] text-muted">{message}</p>
    </div>
  )
}

function BackToLogin() {
  return (
    <Link to="/login" className="mt-6 inline-flex items-center justify-center gap-1.5 text-[12px] font-semibold text-brand-700 hover:underline">
      <ArrowLeft className="size-3.5" /> Volver a iniciar sesión
    </Link>
  )
}

export function ForgotPasswordPage() {
  const [email, setEmail] = useState('')
  const [sent, setSent] = useState(false)
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(false)

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault()
    setError('')
    setLoading(true)
    try {
      await api.post('/auth/forgot-password', { email: email.trim() })
      setSent(true)
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'No se pudo enviar el correo.')
    } finally {
      setLoading(false)
    }
  }

  return (
    <AuthShell>
      <div className="mb-7">
        <p className="text-[10.5px] font-extrabold uppercase tracking-[0.2em] text-brand-600">Recuperar acceso</p>
        <h1 className="mt-2.5 font-display text-[30px] font-extrabold leading-[1.08] tracking-[-0.04em] text-ink">Restablece tu contraseña</h1>
        <p className="mt-2 text-[13px] leading-relaxed text-muted">
          Escribe el correo de tu cuenta y te enviaremos un enlace seguro. Vence en 30 minutos.
        </p>
      </div>

      {sent ? (
        <div className="rounded-2xl border border-emerald-100 bg-emerald-50 p-4 text-[12.5px] leading-relaxed text-emerald-800">
          <p className="flex items-center gap-2 font-bold"><MailCheck className="size-4" /> Revisa tu correo</p>
          <p className="mt-1.5 text-emerald-700">
            Si <strong>{email.trim()}</strong> está registrado, recibirás un enlace para crear una nueva contraseña.
            Revisa también la carpeta de spam.
          </p>
        </div>
      ) : (
        <form onSubmit={handleSubmit} className="space-y-4">
          <Field label="Correo electrónico" required>
            <div className="relative">
              <Mail className="pointer-events-none absolute left-3.5 top-1/2 size-4 -translate-y-1/2 text-muted" />
              <Input
                type="email"
                className="pl-10"
                placeholder="tu@negocio.com"
                value={email}
                onChange={(event) => setEmail(event.target.value)}
                autoComplete="email"
                required
              />
            </div>
          </Field>

          {error && <p className="rounded-xl border border-rose-100 bg-rose-50 px-3 py-2.5 text-[12px] font-medium text-rose-700">{error}</p>}

          <Button type="submit" className="w-full" loading={loading} icon={<ArrowRight className="size-4" />}>
            Enviar enlace
          </Button>
        </form>
      )}

      <div className="text-center"><BackToLogin /></div>
    </AuthShell>
  )
}

export function ResetPasswordPage() {
  const [params] = useSearchParams()
  const token = params.get('token') ?? ''
  const navigate = useNavigate()
  const [password, setPassword] = useState('')
  const [confirm, setConfirm] = useState('')
  const [showPassword, setShowPassword] = useState(false)
  const [error, setError] = useState('')
  const [done, setDone] = useState(false)
  const [loading, setLoading] = useState(false)

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault()
    setError('')
    if (password.length < 8) {
      setError('La contraseña debe tener al menos 8 caracteres.')
      return
    }
    if (password !== confirm) {
      setError('Las contraseñas no coinciden.')
      return
    }
    setLoading(true)
    try {
      await api.post('/auth/reset-password', { token, newPassword: password })
      setDone(true)
      window.setTimeout(() => navigate('/login', { replace: true }), 2500)
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'No se pudo cambiar la contraseña.')
    } finally {
      setLoading(false)
    }
  }

  return (
    <AuthShell>
      <div className="mb-7">
        <p className="text-[10.5px] font-extrabold uppercase tracking-[0.2em] text-brand-600">Nueva contraseña</p>
        <h1 className="mt-2.5 font-display text-[30px] font-extrabold leading-[1.08] tracking-[-0.04em] text-ink">Crea una contraseña segura</h1>
        <p className="mt-2 text-[13px] leading-relaxed text-muted">Al guardarla cerraremos todas las sesiones abiertas por seguridad.</p>
      </div>

      {!token ? (
        <div className="rounded-2xl border border-rose-100 bg-rose-50 p-4 text-[12.5px] text-rose-700">
          El enlace no es válido. Solicita uno nuevo desde “¿Olvidaste tu contraseña?”.
        </div>
      ) : done ? (
        <div className="rounded-2xl border border-emerald-100 bg-emerald-50 p-4 text-[12.5px] leading-relaxed text-emerald-800">
          <p className="flex items-center gap-2 font-bold"><CheckCircle2 className="size-4" /> Contraseña actualizada</p>
          <p className="mt-1.5 text-emerald-700">Te llevaremos al inicio de sesión en unos segundos…</p>
        </div>
      ) : (
        <form onSubmit={handleSubmit} className="space-y-4">
          <Field label="Contraseña" hint="Mínimo 8 caracteres" required>
            <div className="relative">
              <Lock className="pointer-events-none absolute left-3.5 top-1/2 size-4 -translate-y-1/2 text-muted" />
              <Input
                type={showPassword ? 'text' : 'password'}
                className="pl-10 pr-11"
                value={password}
                onChange={(event) => setPassword(event.target.value)}
                autoComplete="new-password"
                required
              />
              <button type="button" onClick={() => setShowPassword((value) => !value)} className="absolute right-2.5 top-1/2 -translate-y-1/2 rounded-lg p-1.5 text-muted hover:bg-brand-50" aria-label="Mostrar contraseña">
                {showPassword ? <EyeOff className="size-4" /> : <Eye className="size-4" />}
              </button>
            </div>
          </Field>
          <Field label="Confirma la contraseña" required>
            <Input type={showPassword ? 'text' : 'password'} value={confirm} onChange={(event) => setConfirm(event.target.value)} autoComplete="new-password" required />
          </Field>

          {error && <p className="rounded-xl border border-rose-100 bg-rose-50 px-3 py-2.5 text-[12px] font-medium text-rose-700">{error}</p>}

          <Button type="submit" className="w-full" loading={loading} icon={<ArrowRight className="size-4" />}>
            Guardar nueva contraseña
          </Button>
        </form>
      )}

      <div className="text-center"><BackToLogin /></div>
    </AuthShell>
  )
}

export function VerifyEmailPage() {
  const [params] = useSearchParams()
  const token = params.get('token') ?? ''
  const { session, refresh } = useAuth()
  const [state, setState] = useState<'loading' | 'success' | 'error'>('loading')
  const [message, setMessage] = useState('')
  const refreshRef = useRef(refresh)
  const authenticatedRef = useRef(Boolean(session))
  const startedFor = useRef<string | null>(null)
  refreshRef.current = refresh
  authenticatedRef.current = Boolean(session)

  useEffect(() => {
    if (!token || startedFor.current === token) return
    startedFor.current = token
    let active = true
    api.post<{ message: string }>('/auth/verify-email', { token })
      .then(async (result) => {
        if (!active) return
        setMessage(result.message)
        setState('success')
        if (authenticatedRef.current) await refreshRef.current()
      })
      .catch((caught) => {
        if (!active) return
        setMessage(caught instanceof Error ? caught.message : 'No se pudo verificar el correo.')
        setState('error')
      })
    return () => { active = false }
  }, [token])

  return (
    <AuthShell>
      <div className="mb-7">
        <p className="text-[10.5px] font-extrabold uppercase tracking-[0.2em] text-brand-600">Verificación de correo</p>
        <h1 className="mt-2.5 font-display text-[30px] font-extrabold leading-[1.08] tracking-[-0.04em] text-ink">Confirmando tu correo</h1>
      </div>

      {!token ? (
        <div className="rounded-2xl border border-amber-100 bg-amber-50 p-4 text-[12.5px] text-amber-800">
          Abre el enlace que enviamos a tu correo. Si no lo encuentras, inicia sesión y pide uno nuevo desde tu cuenta.
        </div>
      ) : state === 'loading' ? (
        <div className="rounded-2xl border border-line bg-canvas p-5 text-[12.5px] text-muted">Verificando tu correo…</div>
      ) : state === 'success' ? (
        <div className="rounded-2xl border border-emerald-100 bg-emerald-50 p-4 text-[12.5px] leading-relaxed text-emerald-800">
          <p className="flex items-center gap-2 font-bold"><CheckCircle2 className="size-4" /> ¡Correo verificado!</p>
          <p className="mt-1.5 text-emerald-700">{message}</p>
        </div>
      ) : (
        <div className="rounded-2xl border border-rose-100 bg-rose-50 p-4 text-[12.5px] text-rose-700">{message}</div>
      )}

      <div className="text-center"><BackToLogin /></div>
    </AuthShell>
  )
}

export function AcceptInvitationPage() {
  const [params] = useSearchParams()
  const token = params.get('token') ?? ''
  const navigate = useNavigate()
  const { setSession } = useAuth()
  const [preview, setPreview] = useState<InvitationPreview | null>(null)
  const [loadError, setLoadError] = useState('')
  const [fullName, setFullName] = useState('')
  const [password, setPassword] = useState('')
  const [confirm, setConfirm] = useState('')
  const [showPassword, setShowPassword] = useState(false)
  const [error, setError] = useState('')
  const [loading, setLoading] = useState(false)
  const [loadingPreview, setLoadingPreview] = useState(true)

  useEffect(() => {
    if (!token) {
      setLoadError('La invitación no es válida.')
      setLoadingPreview(false)
      return
    }
    let active = true
    api.get<InvitationPreview>('/auth/invitations/preview', { token })
      .then((data) => {
        if (!active) return
        setPreview(data)
        setFullName(data.fullName)
      })
      .catch((caught) => {
        if (active) setLoadError(caught instanceof Error ? caught.message : 'No se pudo cargar la invitación.')
      })
      .finally(() => { if (active) setLoadingPreview(false) })
    return () => { active = false }
  }, [token])

  const handleSubmit = async (event: FormEvent) => {
    event.preventDefault()
    setError('')
    if (password.length < 8) {
      setError('La contraseña debe tener al menos 8 caracteres.')
      return
    }
    if (password !== confirm) {
      setError('Las contraseñas no coinciden.')
      return
    }
    setLoading(true)
    try {
      const response = await api.post<AuthResponse>('/auth/invitations/accept', { token, fullName: fullName.trim(), password })
      const next = {
        token: response.token,
        user: response.user,
        tenant: response.tenant,
        branch: response.branch,
        permissions: response.permissions,
        emailVerified: response.emailVerified,
        demo: Boolean(response.demo),
      }
      setSession(next)
      const can = (permission: string) =>
        next.user.role === 'Owner' || next.user.role === 'Admin' || next.permissions.includes(permission)
      navigate(firstAllowedPath(can), { replace: true })
    } catch (caught) {
      setError(caught instanceof Error ? caught.message : 'No se pudo aceptar la invitación.')
    } finally {
      setLoading(false)
    }
  }

  return (
    <AuthShell>
      <div className="mb-7">
        <p className="text-[10.5px] font-extrabold uppercase tracking-[0.2em] text-brand-600">Invitación de equipo</p>
        <h1 className="mt-2.5 font-display text-[30px] font-extrabold leading-[1.08] tracking-[-0.04em] text-ink">
          {preview ? `Únete a ${preview.businessName}` : 'Acepta tu invitación'}
        </h1>
        {preview && (
          <p className="mt-2 text-[13px] leading-relaxed text-muted">
            Te invitaron como <strong className="font-bold text-ink">{preview.role}</strong>
            {preview.branchName ? ` en ${preview.branchName}` : ''}. Define tu propia contraseña para entrar.
          </p>
        )}
      </div>

      {loadingPreview ? (
        <div className="rounded-2xl border border-line bg-canvas p-5 text-[12.5px] text-muted">Cargando invitación…</div>
      ) : loadError ? (
        <div className="rounded-2xl border border-rose-100 bg-rose-50 p-4 text-[12.5px] text-rose-700">{loadError}</div>
      ) : preview ? (
        <form onSubmit={handleSubmit} className="space-y-4">
          <Field label="Correo" required>
            <Input value={preview.email} readOnly className="bg-canvas" />
          </Field>
          <Field label="Tu nombre" required>
            <Input value={fullName} onChange={(event) => setFullName(event.target.value)} required />
          </Field>
          <Field label="Contraseña" hint="Mínimo 8 caracteres" required>
            <div className="relative">
              <Lock className="pointer-events-none absolute left-3.5 top-1/2 size-4 -translate-y-1/2 text-muted" />
              <Input
                type={showPassword ? 'text' : 'password'}
                className="pl-10 pr-11"
                value={password}
                onChange={(event) => setPassword(event.target.value)}
                autoComplete="new-password"
                required
              />
              <button type="button" onClick={() => setShowPassword((value) => !value)} className="absolute right-2.5 top-1/2 -translate-y-1/2 rounded-lg p-1.5 text-muted hover:bg-brand-50" aria-label="Mostrar contraseña">
                {showPassword ? <EyeOff className="size-4" /> : <Eye className="size-4" />}
              </button>
            </div>
          </Field>
          <Field label="Confirma la contraseña" required>
            <Input type={showPassword ? 'text' : 'password'} value={confirm} onChange={(event) => setConfirm(event.target.value)} autoComplete="new-password" required />
          </Field>

          {error && <p className="rounded-xl border border-rose-100 bg-rose-50 px-3 py-2.5 text-[12px] font-medium text-rose-700">{error}</p>}

          <Button type="submit" className="w-full" loading={loading} icon={<ArrowRight className="size-4" />}>
            Crear mi cuenta y entrar
          </Button>
        </form>
      ) : null}

      <div className="text-center"><BackToLogin /></div>
    </AuthShell>
  )
}
