# NexComerce

Plataforma SaaS multiempresa para gestionar cualquier tipo de negocio: inventario, ventas, clientes, equipo, finanzas, reportes y atención automatizada por WhatsApp Business con IA.

Interfaz **mobile-first** en español, con estética blanca/violeta, navegación inferior en móvil y dashboard visual con indicadores y gráficas.

---

## Stack

| Capa | Tecnología |
| --- | --- |
| Frontend | React 19 · TypeScript · Vite 8 · Tailwind CSS 4 · TanStack Query · React Router 7 · Recharts · Lucide |
| Backend | ASP.NET Core (.NET 10) · Minimal APIs · JWT |
| Persistencia | PostgreSQL 16 · EF Core 10 (proveedor InMemory para desarrollo) |
| WhatsApp | Meta Cloud API (Graph v21.0) · webhooks · bot determinista + IA opcional (OpenAI-compatible) |

## Funcionalidades

- **Multiempresa real**: registro independiente por negocio, datos aislados por `TenantId` con filtros globales de EF Core y validación de escritura.
- **Roles y sedes**: propietario, administrador, gerente, cajero, bodega y asesor; permisos granulares por módulo y sucursal.
- **Punto de venta (POS)**: búsqueda por nombre/SKU/código, variantes, carrito, descuentos, impuestos, múltiples métodos de pago, ticket y devolución de stock al anular.
- **Catálogo e inventario**: productos y servicios, categorías, variantes, stock mínimo, alertas, movimientos (entrada, salida, ajuste, devolución, traslado) con trazabilidad.
- **Ventas y finanzas**: historial filtrable, detalle, anulación, gastos por categoría/proveedor/sede y reportes de ventas, inventario y rentabilidad.
- **Contactos**: clientes con historial, puntos y etiquetas; proveedores.
- **Equipo**: usuarios, permisos, sedes y límites del plan.
- **Acceso del equipo por invitación**: el propietario invita por correo, asigna rol, sede y permisos, y el empleado define su propia contraseña desde un enlace de un solo uso. Cada persona solo ve los módulos habilitados y puede revisar o cerrar sus sesiones en **Mi cuenta**. Los cambios de permisos, las desactivaciones y las revocaciones se aplican de inmediato en el backend.
- **WhatsApp Business**: conexión por negocio, bandeja de conversaciones, respuestas automáticas, FAQs por prioridad, consulta de productos/precios/stock, horarios, ubicación, pagos, handoff humano, simulador y métricas.
- **Dashboard**: KPIs, evolución de ingresos, métodos de pago, productos más vendidos y acciones rápidas.

## Arquitectura

Monolito modular con separación por capas:

```
NexComerce/
├─ src/
│  ├─ NexComerce.Domain/          # Entidades, enums y reglas de dominio
│  ├─ NexComerce.Infrastructure/  # EF Core, tenancy, seguridad, WhatsApp, IA, seed
│  └─ NexComerce.Api/             # Minimal APIs, DTOs, middleware, DI
├─ frontend/                      # SPA React + TypeScript
├─ tests/                         # Pruebas de integración (xUnit)
├─ docs/                          # Arquitectura, auth, entornos y runbook
├─ docker-compose.yml             # PostgreSQL local
├─ .env.example
└─ NexComerce.slnx
```

**Aislamiento por negocio**

1. El JWT incluye el claim `tenant_id`.
2. `TenantContext` lo expone durante la petición.
3. EF Core aplica un filtro global a toda entidad `ITenantScoped`.
4. `SaveChanges` rechaza escrituras con un `TenantId` distinto al de la sesión.

Los tokens de WhatsApp se cifran con AES-GCM antes de guardarse.

---

## Requisitos

- .NET SDK 10 (ver `global.json`)
- Node.js 24 y npm (ver `.nvmrc`)
- PostgreSQL 16 (opcional en desarrollo; Docker recomendado)

## Inicio rápido (desarrollo, base en memoria)

```bash
# Backend
cd src/NexComerce.Api
dotnet run --urls http://localhost:5150
```

```bash
# Frontend (otra terminal)
cd frontend
npm install
npm run dev
```

Abre http://localhost:5173. El backend siembra automáticamente un negocio demo. Los correos de verificación, reset e invitación se escriben en la consola del backend porque en desarrollo `Email:Provider=Log`.

**Credenciales demo**

```
Correo:  demo@nexcomerce.app
Clave:   Demo1234!
```

También puedes usar **Probar con negocio demo** en la pantalla de login.

Documentación interactiva de la API: http://localhost:5150/docs · Health: http://localhost:5150/health

## Desarrollo con PostgreSQL

```bash
docker compose up -d
```

```bash
# Variables de entorno (PowerShell)
$env:ASPNETCORE_ENVIRONMENT="Production"
$env:Database__Provider="Postgres"
$env:ConnectionStrings__Default="Host=localhost;Port=5432;Database=nexcomerce;Username=nexcomerce;Password=nexcomerce_dev"
$env:Seed__Enabled="true"

cd src/NexComerce.Api
dotnet run --urls http://localhost:5150
```

Las migraciones se aplican automáticamente al iniciar. Para crear una nueva migración:

```bash
dotnet ef migrations add NombreMigracion \
  --project src/NexComerce.Infrastructure \
  --startup-project src/NexComerce.Infrastructure \
  --output-dir Migrations
```

> `Seed:Enabled=true` inserta el negocio demo si la base está vacía; en producción suele dejarse en `false`.

## Variables de configuración

Copia `.env.example` como referencia. Las claves más relevantes:

| Variable | Descripción |
| --- | --- |
| `Database:Provider` / `Database__Provider` | `InMemory` o `Postgres` |
| `ConnectionStrings:Default` / `ConnectionStrings__Default` | Cadena de conexión PostgreSQL |
| `Jwt:Key` / `Jwt__Key` | Secreto HS256 (mín. 64 caracteres en producción) |
| `Jwt:RefreshTokenDays` / `Jwt__RefreshTokenDays` | Días de sesión con «recordarme» (30) |
| `Jwt:RefreshTokenHoursWithoutRemember` / `Jwt__RefreshTokenHoursWithoutRemember` | Horas de sesión sin «recordarme» (12) |
| `Auth:MaxFailedAttempts` / `Auth__MaxFailedAttempts` | Intentos fallidos antes del bloqueo (5) |
| `Auth:LockoutMinutes` / `Auth__LockoutMinutes` | Minutos de bloqueo (15) |
| `Auth:PasswordResetMinutes` / `Auth__PasswordResetMinutes` | Vigencia del enlace de reset (30) |
| `Auth:EmailVerificationHours` / `Auth__EmailVerificationHours` | Vigencia de verificación (48) |
| `Auth:InvitationDays` / `Auth__InvitationDays` | Vigencia de invitaciones (7) |
| `Email:Provider` / `Email__Provider` | `Log` en desarrollo, `Resend` en producción |
| `Email:ApiKey` / `Email__ApiKey` | API key de Resend |
| `Email:From` / `Email__From` | Remitente verificado |
| `Email:FrontendUrl` / `Email__FrontendUrl` | URL pública para enlaces de correo |
| `App:FrontendUrl` / `App__FrontendUrl` | URL pública del frontend |
| `Cors:Origins:0` / `Cors__Origins__0` | Origen exacto permitido (sin comodines) |
| `WhatsApp:EncryptionKey` / `WhatsApp__EncryptionKey` | Clave para cifrar tokens de Meta |
| `WhatsApp:AiApiKey` / `WhatsApp__AiApiKey` | Clave opcional del proveedor de IA |
| `App:PublicUrl` / `App__PublicUrl` | URL pública para el webhook |
| `Seed:Enabled` / `Seed__Enabled` | Sembrar datos demo |
| `VITE_API_URL` | URL del API si no se usa el proxy de Vite. Déjalo vacío con Netlify + proxy |
| `NEXCOMERCE_API_URL` | Solo build de Netlify: destino del proxy `/api/*` (Railway/Render) |

## WhatsApp Business

1. En **WhatsApp → Conexión**, guarda el *WABA ID*, *Phone Number ID*, número visible y el token permanente de Meta.
2. Copia la **Callback URL** (`/api/webhooks/whatsapp`) y el **Verify Token** en tu app de Meta Developers.
3. Suscribe el webhook a los eventos `messages`.
4. Sin credenciales, el sistema funciona en modo simulación: la bandeja, el bot y el simulador registran mensajes localmente sin enviar nada a clientes reales.

El bot responde por:
- Preguntas frecuentes ordenadas por prioridad.
- Productos del catálogo (precio y stock).
- Horarios, ubicación, métodos de pago y servicios configurados.
- Transferencia a un asesor cuando no hay coincidencia (o si se solicita).
- IA opcional si `WhatsApp:AiApiKey` está configurada; si falla, vuelve al bot determinista.

## Scripts útiles

```bash
# Frontend
npm run dev        # servidor de desarrollo
npm run typecheck  # verificación de tipos
npm run build      # build de producción en frontend/dist

# Backend
dotnet build NexComerce.slnx
dotnet test NexComerce.slnx
```

## Despliegue en un solo servicio

El API sirve la SPA si encuentra `wwwroot/index.html`:

```bash
cd frontend
npm run build
# copia el build dentro del API
xcopy /E /I /Y dist ..\src\NexComerce.Api\wwwroot
```

Luego publica el backend:

```bash
dotnet publish src/NexComerce.Api -c Release -o publish
```

Con `Database__Provider=Postgres`, el arranque aplica migraciones y deja la app disponible en el puerto configurado. Para producción configura HTTPS, un `Jwt__Key` y `WhatsApp__EncryptionKey` propios, `Cors__Origins__0` con tu dominio y `Seed__Enabled=false`.

## Despliegue separado: Netlify + Railway

Guía paso a paso en [`docs/DEPLOY_RAILWAY.md`](./docs/DEPLOY_RAILWAY.md). Railway detecta el `Dockerfile`, añade PostgreSQL y genera un dominio. Netlify proxya `/api/*` con `NEXCOMERCE_API_URL`, así las cookies de sesión siguen siendo first-party y el login funciona también en Safari/Firefox.

## Despliegue separado: Netlify + Render + Supabase

- **Base de datos**: ejecuta `supabase-schema.sql` en el SQL Editor de Supabase. Ver [`SUPABASE.md`](./SUPABASE.md).
- **Backend**: crea un Blueprint en Render con [`render.yaml`](./render.yaml) y configura `ConnectionStrings__Default` con la cadena del Session Pooler de Supabase.
- **Frontend**: Netlify usa [`netlify.toml`](./netlify.toml) y `frontend/public/_redirects`. Define la URL del API en `frontend/index.html`:

```html
window.__NEXCOMERCE_API_URL__ = "https://tu-servicio.onrender.com";
```

El ZIP de despliegue manual se puede generar con:

```powershell
cd frontend
npm run build
# comprime el contenido de dist en un ZIP para Netlify
```

## Seguridad

- Contraseñas con PBKDF2-SHA256 (600 000 iteraciones) y rehash transparente.
- Access token JWT de 30 minutos que el frontend mantiene **solo en memoria**.
- Refresh token rotativo en cookie HttpOnly, con detección de reutilización y revocación de toda la sesión.
- CSRF double-submit (`nex_csrf` + `X-CSRF-Token`) en los endpoints que usan cookies.
- Bloqueo temporal tras intentos fallidos y mensajes que no revelan si un correo existe.
- Verificación de correo, recuperación de contraseña e invitaciones con tokens de un solo uso almacenados como hash.
- `security_stamp`: cambiar contraseña, resetear o desactivar invalida de inmediato los access tokens vigentes.
- Listado y revocación de sesiones activas por dispositivo.
- Consultas filtradas por negocio a nivel de EF Core y guardas adicionales al guardar.
- Tokens de WhatsApp cifrados en reposo (AES-GCM).
- Cabeceras de seguridad, CSP/HSTS en producción y manejo uniforme de errores (`ProblemDetails`).
- Permisos verificados en el backend para cada módulo; rol, sede y permisos se refrescan desde la base en cada request.
- Validación estricta de configuración en producción (secretos, CORS, correo y URLs públicas).

## Documentación

- [`docs/ARCHITECTURE.md`](./docs/ARCHITECTURE.md): capas, aislamiento multiempresa y pipeline HTTP.
- [`docs/AUTH.md`](./docs/AUTH.md): sesiones, contraseñas, invitaciones y correo.
- [`docs/ENVIRONMENTS.md`](./docs/ENVIRONMENTS.md): configuración local, CI y producción.
- [`docs/RUNBOOK.md`](./docs/RUNBOOK.md): operación, incidentes y rotación de secretos.
- [`CONTRIBUTING.md`](./CONTRIBUTING.md): flujo de ramas, commits, tests y revisión.

## Roadmap

El plan priorizado para llevar NexComerce a un SaaS productivo —incluyendo base de datos definitiva y cobros recurrentes con Mercado Pago al final— está en [`ROADMAP.md`](./ROADMAP.md).

## Estado del proyecto

Funcional de extremo a extremo: registro, login con refresh rotativo, aislamiento entre negocios, POS con variantes, ventas, inventario, clientes, proveedores, gastos, reportes, equipo con invitaciones, configuración y WhatsApp con bot/simulador. El entorno de desarrollo usa EF InMemory; las migraciones `InitialCreate`, `OperationsAndBilling` y `AuthSecurity` están generadas para PostgreSQL. La suite de integración cubre auth, invitaciones y aislamiento multiempresa.
