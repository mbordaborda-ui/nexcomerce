# Arquitectura

NexComerce es un **monolito modular** pensado para operar muchos negocios desde un solo despliegue. Cada negocio (tenant) tiene usuarios, sedes, catálogo, ventas y configuración propios; nada se comparte entre negocios salvo el proceso y la base de datos.

```
src/
├─ NexComerce.Domain/          Entidades, enums, reglas e interfaces de dominio
├─ NexComerce.Infrastructure/  EF Core, tenancy, seguridad, correo, WhatsApp, seed
└─ NexComerce.Api/             Minimal APIs, DTOs, middleware, composición (DI)
frontend/                      SPA React 19 + TypeScript + Vite
tests/                         Pruebas de integración (xUnit + WebApplicationFactory)
docs/                          Documentación operativa y de seguridad
```

## Capas y dependencias

- **Domain** no depende de nadie. Contiene entidades `ITenantScoped`, enums de rol y el catálogo de permisos.
- **Infrastructure** depende de Domain. Implementa persistencia (`AppDbContext`), hashing (`PasswordHasher`), JWT (`JwtTokenService`), sesiones (`AuthSessionService`), correo (`IEmailSender`) y cifrado de tokens de WhatsApp.
- **Api** depende de Infrastructure. Expone endpoints, DTOs, validación, cookies y el pipeline HTTP.
- **Frontend** solo habla con `/api`. Guarda el access token en memoria y restaura la sesión con la cookie de refresco.

## Aislamiento multiempresa

El aislamiento se aplica en cuatro capas independientes:

1. **JWT**: el access token incluye `tenant_id`, `branch_id`, rol, permisos, `security_stamp` y `email_verified`.
2. **Contexto ambiental**: un middleware lee `tenant_id` y lo publica en `ITenantContext` para toda la petición.
3. **Filtros globales de EF Core**: toda entidad `ITenantScoped` agrega `TenantId == CurrentTenantId` a cada consulta. `TenantBypass` solo se usa en login, registro, webhooks y seed.
4. **Guarda de escritura**: `AppDbContext.SaveChanges` rechaza entidades nuevas o modificadas con un `TenantId` distinto al de la sesión.

Las sedes (`BranchId`) se validan además en los endpoints que reciben una sede: un usuario no puede operar sobre una sede de otro negocio ni sobre una sede a la que no tiene acceso.

> Regla de oro: **nunca** consultes entidades de negocio con `IgnoreQueryFilters()`. Solo auth, seed y migraciones lo hacen de forma justificada.

## Pipeline HTTP

El orden en `Program.cs` importa:

1. `ForwardedHeaders` (Render, Netlify, proxies).
2. `SecurityHeadersMiddleware` (CSP, HSTS en producción).
3. `ApiExceptionMiddleware` (`ProblemDetails` uniforme).
4. HSTS + redirección HTTPS en producción.
5. CORS con orígenes explícitos y `AllowCredentials`.
6. Rate limiter (`auth`: 30 req/min por IP).
7. Autenticación JWT.
8. Resolución de `ITenantContext` desde el token.
9. Refresco de rol, sede y permisos desde la base de datos en cada request; valida `security_stamp` y usuario activo.
10. Endpoints y SPA (`wwwroot`) si está publicada.

El refresco del paso 9 hace que desactivar un usuario, cambiarle el rol/permisos o revocar su sesión surta efecto de inmediato, sin esperar a que expire el access token.

## Sesiones

- El **access token** es un JWT de 30 minutos que el frontend mantiene solo en memoria.
- El **refresh token** es opaco, aleatorio, se guarda hasheado (SHA-256) en `RefreshTokens` y viaja en la cookie `nex_refresh` (HttpOnly, `Path=/api/auth`).
- Cada refresh rota el token. Si se reutiliza un token ya rotado, se revoca toda la familia de sesión (detección de robo).
- El cliente puede listar y revocar sesiones activas. `logout-all` revoca todas.
- `security_stamp` permite invalidar todos los access tokens de un usuario tras cambiar contraseña, resetearla o desactivarlo.

Detalle completo en [`AUTH.md`](./AUTH.md).

## Persistencia

- **Desarrollo y tests**: EF Core InMemory (`Database:Provider=InMemory`). Se crea con `EnsureCreated` y se siembra datos demo si `Seed:Enabled=true`.
- **Producción**: PostgreSQL 16 con Npgsql. Al arrancar se ejecutan las migraciones (`Database.MigrateAsync`).
- Las migraciones viven en `src/NexComerce.Infrastructure/Migrations`.
- Los tokens de WhatsApp se cifran con AES-GCM antes de persistirse.

## Pruebas

`tests/NexComerce.IntegrationTests` levanta la API real con `WebApplicationFactory` y una base InMemory aislada por instancia. Cubre:

- Registro, login, `/me`, bloqueo por intentos fallidos y CSRF en refresh.
- Reset de contraseña con token de un solo uso.
- Invitaciones: preview, aceptación y usuario resultante verificado.
- Aislamiento: un negocio no puede leer ni modificar datos de otro.

Ver [`CONTRIBUTING.md`](../CONTRIBUTING.md) para los comandos.

## Decisiones de diseño

- **Sin contraseñas compartidas**: el propietario invita; el empleado define su contraseña desde un enlace de un solo uso.
- **Access token en memoria**: reduce el impacto de XSS frente a `localStorage`; el refresh usa cookie HttpOnly.
- **CSRF double-submit**: obligatorio en endpoints que usan la cookie (`refresh`, `logout`, etc.) mediante `nex_csrf` + `X-CSRF-Token`.
- **Correo abstraído**: `LogEmailSender` en desarrollo/tests y `ResendEmailSender` en producción.
- **Migraciones al arrancar**: cómodo para un solo servicio; en equipos grandes puede moverse a un paso de despliegue dedicado.
