# Desplegar con Railway + Netlify

Arquitectura recomendada:

```text
Navegador
   │  https://tu-app.netlify.app
   ▼
Netlify (React/Vite)
   │  proxy /api/*  (cookies first-party)
   ▼
Railway (.NET 10 + Docker)
   │
   ▼
PostgreSQL (servicio de Railway)
```

Ventajas frente a llamar al API directamente desde el navegador:

- Las cookies de sesión (`nex_refresh`, `nex_csrf`) quedan en el dominio de Netlify.
  Safari y Firefox bloquean cookies de terceros, así que el login es mucho más fiable.
- El navegador no necesita CORS para las llamadas normales.
- El frontend y el API se despliegan por separado, pero comparten un único origen público.

> **Opción más rápida (un solo servicio Railway).** El `Dockerfile` compila React y
> copia `dist/` a `wwwroot`. Si prefieres no usar Netlify, despliega solo el servicio
> del API y configura `App__PublicUrl`, `App__FrontendUrl`, `Email__FrontendUrl` y
> `Cors__Origins__0` con la URL pública de Railway
> (`https://<servicio>.up.railway.app`). La SPA se sirve en la raíz y las cookies son
> first-party sin necesidad de proxy. Es la ruta que se usó para dejar la app en línea.

## Requisitos

- Cuenta de Railway. Para este proyecto se recomienda **Hobby** (aprox. US$5/mes con
  crédito de uso): el plan Free duerme los servicios y el arranque en frío rompe el
  refresh de sesión.
- Cuenta de Netlify (el plan gratuito sirve).
- Cuenta de [Resend](https://resend.com) y un dominio verificado, o el remitente de
  pruebas `onboarding@resend.dev` (solo entrega al correo dueño de la cuenta).
- La rama con el código subida a GitHub. Railway construye desde el repositorio.

## 1. Subir la rama

```bash
git push -u origin feat/security-foundation
```

No hace falta fusionar a `main` para desplegar: en Railway puedes seleccionar la rama.

## 2. Crear el proyecto en Railway

1. **New Project → Deploy from GitHub repo**.
2. Elige el repositorio y la rama `feat/security-foundation`.
3. Railway detecta el `Dockerfile` de la raíz. En los logs debe aparecer
   `Using detected Dockerfile!`.
4. Dentro del proyecto: **+ New → Database → PostgreSQL**.
5. Abre el servicio del API y ve a **Variables**. Añade las variables del punto 3.
6. En **Settings → Networking → Public Networking**, pulsa **Generate Domain**.
   Guarda la URL, por ejemplo `https://nexcomerce-api.up.railway.app`.
7. En **Settings → Deploy**, configura:
   - **Healthcheck Path**: `/health/ready`
   - **Healthcheck Timeout**: `120`

El `Dockerfile` ya escucha en `PORT` (o `8080` por defecto) y expone `8080`.

## 3. Variables del backend

Sustituye `<...>` por tus valores. Si el servicio de PostgreSQL no se llama `Postgres`,
cambia el prefijo de las referencias (`${{MiBase.PGHOST}}`, etc.).

```env
ASPNETCORE_ENVIRONMENT=Production
Database__Provider=Postgres

# Referencias al servicio PostgreSQL de Railway.
ConnectionStrings__Default=Host=${{Postgres.PGHOST}};Port=${{Postgres.PGPORT}};Database=${{Postgres.PGDATABASE}};Username=${{Postgres.PGUSER}};Password=${{Postgres.PGPASSWORD}};SSL Mode=Require;Trust Server Certificate=true

# Genera secretos nuevos y largos. No reutilices los de desarrollo.
Jwt__Key=<64+ caracteres aleatorios>
WhatsApp__EncryptionKey=<32+ caracteres aleatorios>

# URL pública del API y del frontend.
App__PublicUrl=https://<tu-servicio>.up.railway.app
App__FrontendUrl=https://<tu-sitio>.netlify.app

# Correo transaccional.
Email__Provider=Resend
Email__ApiKey=<re_...>
Email__From=NexComerce <no-reply@tudominio.com>
Email__ReplyTo=soporte@tudominio.com
Email__FrontendUrl=https://<tu-sitio>.netlify.app

# Origen exacto del frontend. Sin barra final y sin comodines.
Cors__Origins__0=https://<tu-sitio>.netlify.app

# Para el primer arranque de prueba puedes poner true y usar la cuenta demo.
# En un lanzamiento real déjalo en false.
Seed__Enabled=false
```

Genera los secretos en PowerShell:

```powershell
[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(64))
[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(32))
```

> La aplicación aplica las migraciones de EF Core automáticamente al arrancar. No hace
> falta ejecutar `supabase-schema.sql` cuando usas PostgreSQL de Railway.

### Cuenta demo (opcional)

Si pones `Seed__Enabled=true` y la base está vacía, se crea el negocio demo:

```text
demo@nexcomerce.app
Demo1234!
```

Después del smoke test cambia `Seed__Enabled=false` y redespliega para no dejar
credenciales conocidas en producción.

## 4. Crear el sitio en Netlify

1. **Add new site → Import an existing project** y conecta el repositorio.
2. Netlify lee [`netlify.toml`](../netlify.toml): base `frontend`, comando de build y
   carpeta `dist`.
3. En **Site configuration → Environment variables**, añade:

```env
NEXCOMERCE_API_URL=https://<tu-servicio>.up.railway.app
```

   **No definas `VITE_API_URL`** si vas a usar el proxy. El frontend debe llamar a
   `/api` en su propio origen.
4. Despliega. El script `frontend/scripts/write-redirects.mjs` genera `dist/_redirects`:

```text
/api/*  https://<tu-servicio>.up.railway.app/api/:splat  200
/*      /index.html  200
```

5. Copia la URL final de Netlify y actualiza en Railway:
   - `App__FrontendUrl`
   - `Email__FrontendUrl`
   - `Cors__Origins__0`

   Vuelve a desplegar el API para aplicar los cambios.

## 5. Verificar

```text
https://<tu-servicio>.up.railway.app/health/live
https://<tu-servicio>.up.railway.app/health/ready
https://<tu-servicio>.up.railway.app/health
```

`/health/ready` debe devolver `status: ready` y `database: Npgsql...`. Después:

1. Abre la URL de Netlify.
2. Inicia sesión con la cuenta demo (si activaste el seed) o registra un negocio.
3. Comprueba que el registro recibe el correo de verificación.
4. Navega al dashboard, crea una venta y recarga la página para validar el refresh.

En los logs de Railway deben aparecer `PostgreSQL migrations applied.` y las peticiones
`/api/...` sin errores 500.

## 6. Dominios propios (recomendado)

Para una imagen profesional y cookies first-party sin depender del proxy:

```text
app.tudominio.com  → Netlify
api.tudominio.com  → Railway
```

Actualiza `App__PublicUrl`, `App__FrontendUrl`, `Email__FrontendUrl` y
`Cors__Origins__0`, y vuelve a desplegar. Al compartir el dominio registrable
(`tudominio.com`), las cookies son same-site aunque llames al API directamente.

## Problemas frecuentes

| Síntoma | Causa probable |
| --- | --- |
| El deploy falla al arrancar con `Configuración inválida` | Falta `Jwt__Key`, `Email__ApiKey`, `Email:FrontendUrl` o `Cors:Origins`. |
| `/health/ready` devuelve 503 | La cadena de conexión o las referencias `${{Postgres.*}}` están mal. |
| Login entra y vuelve a salir | Cookies bloqueadas o CORS mal configurado. Usa el proxy de Netlify o dominios propios. |
| `502` en `/api/*` | El servicio de Railway está dormido, reiniciando o el healthcheck falla. |
| No llegan correos | Dominio de Resend sin verificar o `Email__From` no coincide con el dominio. |
| El frontend llama a `localhost` | `VITE_API_URL` quedó definido en Netlify. Bórralo si usas el proxy. |

## Coste orientativo

- **Railway Hobby**: US$5/mes con US$5 de uso incluido. Siempre encendido.
- **Railway Free**: US$0 con crédito, pero los servicios duermen y el PostgreSQL
  gestionado requiere Hobby.
- **Netlify**: plan gratuito suficiente para el frontend.
- **Resend**: plan gratuito para los primeros correos.

Para una demo privada, Render (free) + Supabase sigue siendo una alternativa sin coste,
pero Render también suspende el servicio por inactividad.
