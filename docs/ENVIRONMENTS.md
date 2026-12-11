# Entornos y configuración

## Resumen

| Entorno | Base de datos | Correo | Uso |
| --- | --- | --- | --- |
| Local (por defecto) | EF Core InMemory | `Log` | Desarrollo diario, sin Docker. |
| Local con PostgreSQL | PostgreSQL 16 (Docker) | `Log` | Probar migraciones y SQL real. |
| CI | InMemory aislada por test | `Log` | GitHub Actions. |
| Producción | PostgreSQL (Supabase u otro) | `Resend` | Negocios reales. |

## Local con InMemory

```bash
# Backend (desde la raíz)
dotnet run --project src/NexComerce.Api --urls http://localhost:5150

# Frontend (otra terminal)
cd frontend
npm install
npm run dev
```

`appsettings.Development.json` ya define `Database:Provider=InMemory`, `Seed:Enabled=true`, `Email:Provider=Log` y CORS para `localhost:5173`/`4173`. Los correos (incluidos los enlaces de verificación, reset e invitación) se escriben en la consola del backend.

Credenciales demo: `demo@nexcomerce.app` / `Demo1234!`.

## Local con PostgreSQL

```bash
docker compose up -d
```

```powershell
$env:ASPNETCORE_ENVIRONMENT="Production"
$env:Database__Provider="Postgres"
$env:ConnectionStrings__Default="Host=localhost;Port=5432;Database=nexcomerce;Username=nexcomerce;Password=nexcomerce_dev"
$env:Jwt__Key="<64+ caracteres aleatorios>"
$env:WhatsApp__EncryptionKey="<32+ caracteres aleatorios>"
$env:App__FrontendUrl="http://localhost:5173"
$env:Email__FrontendUrl="http://localhost:5173"
$env:Cors__Origins__0="http://localhost:5173"
$env:Email__Provider="Log"   # la validación de producción lo rechaza; usa Development o un proveedor real
$env:Seed__Enabled="true"

dotnet run --project src/NexComerce.Api --urls http://localhost:5150
```

> La validación estricta de configuración solo corre con `ASPNETCORE_ENVIRONMENT=Production`. Para desarrollo con PostgreSQL es más simple usar `Development` y una cadena de conexión local.

Las migraciones se aplican automáticamente al arrancar. Para crear una nueva:

```bash
dotnet ef migrations add NombreDescriptivo \
  --project src/NexComerce.Infrastructure \
  --startup-project src/NexComerce.Infrastructure \
  --output-dir Migrations
```

`DesignTimeDbContextFactory` vive en Infrastructure, por eso puede usarse como proyecto de arranque sin levantar el API.

## Configuración

### Backend

| Clave | Entorno | Descripción |
| --- | --- | --- |
| `ASPNETCORE_ENVIRONMENT` | Todos | `Development` o `Production`. |
| `Database__Provider` | Todos | `InMemory` o `Postgres`. |
| `ConnectionStrings__Default` | Postgres | Cadena de conexión Npgsql. |
| `Jwt__Key` | Todos | Secreto HS256. **Mínimo 64 caracteres** y distinto por entorno. |
| `Jwt__Issuer` / `Jwt__Audience` | Todos | Valores por defecto `NexComerce` / `NexComerceApp`. |
| `Jwt__ExpirationMinutes` | Todos | Vida del access token (30 por defecto). |
| `Jwt__RefreshTokenDays` | Todos | Refresh con «recordarme» (30). |
| `Jwt__RefreshTokenHoursWithoutRemember` | Todos | Refresh sin «recordarme» (12). |
| `Auth__MaxFailedAttempts` | Todos | Fallos antes de bloquear (5). |
| `Auth__LockoutMinutes` | Todos | Duración del bloqueo (15). |
| `Auth__PasswordResetMinutes` | Todos | Vigencia del enlace de reset (30). |
| `Auth__EmailVerificationHours` | Todos | Vigencia de verificación (48). |
| `Auth__InvitationDays` | Todos | Vigencia de invitaciones (7). |
| `Email__Provider` | Producción | `Resend` (obligatorio en producción). `Log` solo desarrollo/tests. |
| `Email__From` | Producción | Remitente con dominio verificado. |
| `Email__ReplyTo` | Opcional | Reply-To de los correos. |
| `Email__ApiKey` | Producción | API key de Resend. |
| `Email__FrontendUrl` | Todos | URL pública usada en los enlaces. En producción no puede ser `localhost`. |
| `App__PublicUrl` | Producción | URL pública del API (webhooks de WhatsApp). |
| `App__FrontendUrl` | Producción | URL pública del frontend (CORS/redirecciones). |
| `Cors__Origins__0`, `__1`… | Producción | Orígenes exactos con credenciales. Sin comodines. |
| `WhatsApp__EncryptionKey` | Todos | Clave AES-GCM de tokens de Meta (32+). |
| `WhatsApp__AiApiKey` | Opcional | Proveedor compatible con OpenAI. |
| `WhatsApp__GraphBaseUrl` | Opcional | Graph API de Meta. |
| `Seed__Enabled` | Todos | `true` solo en desarrollo; en producción suele ser `false`. |

En `Production` la app **no arranca** si falta o es insegura cualquiera de estas claves: `Jwt:Key`, `WhatsApp:EncryptionKey`, `App:FrontendUrl`, `Email:FrontendUrl`, `Cors:Origins`, `Email:Provider`, `Email:ApiKey` (cuando el proveedor es Resend). Los errores se registran como `Configuración inválida: ...`.

### Frontend

| Variable | Descripción |
| --- | --- |
| `VITE_API_URL` | URL del API cuando el frontend no usa el proxy de Vite. Vacío = mismo origen/proxy. |

El access token vive en memoria; no hay variables para JWT ni cookies en el frontend.

## Generar secretos

PowerShell:

```powershell
[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(64))
[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
```

OpenSSL:

```bash
openssl rand -base64 64
openssl rand -base64 32
```

Nunca reutilices secretos entre local, staging y producción. Nunca los subas al repositorio.

## CI (GitHub Actions)

`.github/workflows/ci.yml` ejecuta en cada push/PR:

1. `dotnet restore`, `dotnet build -c Release -warnaserror` y `dotnet test`.
2. `npm ci`, `npm run typecheck` y `npm run build` en `frontend/`.

Usa .NET 10 desde `global.json` y Node desde `.nvmrc` (24). Dependabot revisa NuGet, npm, GitHub Actions y Docker semanal/mensualmente.

## Producción

### Render + Netlify + Supabase

1. **Base de datos**: crea el proyecto en Supabase y configura `ConnectionStrings__Default` con el Session Pooler. Ver [`SUPABASE.md`](../SUPABASE.md).
2. **Backend en Render**: usa el `Dockerfile` (usuario no root, healthcheck). Define las variables de la tabla, como mínimo:
   - `ASPNETCORE_ENVIRONMENT=Production`
   - `Database__Provider=Postgres`
   - `ConnectionStrings__Default`
   - `Jwt__Key`, `WhatsApp__EncryptionKey`
   - `App__FrontendUrl`, `App__PublicUrl`
   - `Email__Provider=Resend`, `Email__ApiKey`, `Email__From`, `Email__FrontendUrl`
   - `Cors__Origins__0=https://tu-frontend`
   - `Seed__Enabled=false`
3. **Frontend en Netlify**: define `window.__NEXCOMERCE_API_URL__` o `VITE_API_URL` con la URL del API. El API debe permitir ese origen exacto en CORS.
4. Verifica `/health`, registro, verificación de correo y login.

`render.yaml` es una plantilla; añade ahí las variables de correo y URLs públicas para no configurarlas a mano.

### Railway + Netlify

Railway construye directamente el `Dockerfile` y ofrece PostgreSQL en el mismo proyecto. Es la alternativa recomendada si quieres evitar Supabase y mantener API y base de datos juntos. Netlify usa `NEXCOMERCE_API_URL` para proxear `/api/*` y mantener las cookies first-party. Sigue [`DEPLOY_RAILWAY.md`](./DEPLOY_RAILWAY.md).

### Despliegue en un solo servicio

Si el API sirve la SPA desde `wwwroot`:

```bash
cd frontend
npm run build
# copia dist/ a src/NexComerce.Api/wwwroot antes de publicar
dotnet publish src/NexComerce.Api -c Release -o publish
```

En este modo el frontend y el API comparten origen, por lo que CORS no interviene en el navegador (pero la configuración sigue siendo obligatoria al arrancar).

### Salud y observabilidad

| Ruta | Uso |
| --- | --- |
| `GET /health/live` | Proceso vivo (healthcheck de Docker/Render). |
| `GET /health/ready` | Base de datos accesible. |
| `GET /health` | Estado general con conteo de tablas. |
| `GET /docs` | Scalar/OpenAPI fuera de producción o según configuración. |

Logs: `auth.*` en `AuditLogs` (registro, login, reset, verificación, invitaciones). Errores de correo se registran como advertencia y no tumban la petición.

## Checklist antes de desplegar

- [ ] `dotnet build NexComerce.slnx` sin advertencias.
- [ ] `dotnet test NexComerce.slnx` verde.
- [ ] `npm run typecheck` y `npm run build` verdes.
- [ ] Migración nueva revisada y aplicada en staging.
- [ ] Secretos generados y cargados en el proveedor (no en el repo).
- [ ] `Cors__Origins__0` apunta al dominio real.
- [ ] `Email__FrontendUrl` y `App__FrontendUrl` son públicas y HTTPS.
- [ ] `Email__Provider=Resend` con dominio verificado.
- [ ] `Seed__Enabled=false`.
- [ ] Backup reciente de la base.
- [ ] `/health/ready` responde OK después del despliegue.
