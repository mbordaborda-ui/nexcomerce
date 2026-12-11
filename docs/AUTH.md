# Autenticación, sesiones y correo

Esta guía describe cómo entra un usuario, cómo se mantiene la sesión y cómo se recupera el acceso. Es la referencia para soporte, seguridad y desarrollo del frontend.

## Modelo de sesión

| Pieza | Dónde vive | Duración | Notas |
| --- | --- | --- | --- |
| Access token | Memoria del frontend | 30 min (`Jwt:ExpirationMinutes`) | JWT HS256 con tenant, rol, permisos y `security_stamp`. |
| Refresh token | Cookie `nex_refresh` HttpOnly | 30 días con «recordarme»; 12 h sin él | Opaco; en la base solo se guarda su hash SHA-256. |
| CSRF token | Cookie `nex_csrf` legible por JS | Igual que el refresh | Se envía en `X-CSRF-Token` en peticiones con cookie. |

Cookies:

- `nex_refresh`: `Path=/api/auth`, `HttpOnly`, `SameSite=None; Secure` sobre HTTPS y `SameSite=Lax` en HTTP local.
- `nex_csrf`: `Path=/`, legible por JS, misma política `SameSite`.
- El frontend **nunca** guarda el access token en `localStorage` ni en una cookie.

La validación CSRF acepta dos pruebas: el doble envío (`nex_csrf` + `X-CSRF-Token`) cuando el frontend y el API comparten origen, o un `Origin`/`Sec-Fetch-Site` estrictamente permitido cuando están en dominios distintos (el JS no puede leer la cookie del API). Los orígenes se toman de `Cors:Origins`.

> **Recomendación de despliegue:** sirve frontend y API bajo el mismo dominio registrable (`app.tudominio.com` y `api.tudominio.com`). Así las cookies son same-site y no dependen de cookies de terceros. Con dominios separados (Netlify + Render) el flujo usa `SameSite=None`, que algunos navegadores restringen; en ese caso conviene configurar un dominio propio para el API.

### Rotación y detección de robo

1. `POST /api/auth/refresh` valida CSRF, busca el hash del refresh y comprueba expiración/revocación.
2. Emite un refresh nuevo y marca el anterior como reemplazado.
3. Si llega un refresh ya rotado, se considera reutilización: se revoca **toda la familia** de esa sesión y se limpian cookies.
4. Cada refresh devuelve también un access token nuevo.

### Invalidación inmediata

El claim `security_stamp` se compara con `User.SecurityStamp` en cada request autenticado. Cambiar contraseña, resetearla o desactivar al usuario rota el stamp y todos los access tokens vigentes dejan de servir. Lo mismo ocurre al revocar la sesión o al desactivar el usuario (se comprueba `IsActive` en el middleware).

## Flujos

### Registro

`POST /api/auth/register` crea en una transacción lógica:

- Negocio (`Tenant`) en plan Starter con 14 días de prueba.
- Sede principal (`MAIN`).
- Usuario `Owner` con todos los permisos.
- Categoría general y cuenta de WhatsApp deshabilitada.
- Suscripción inicial y correo de verificación.

Devuelve `AuthResponse` con access token, usuario, negocio, sede y permisos. El correo se envía de forma tolerante a fallos: si el proveedor falla, el registro no se cae y el usuario puede reenviar la verificación.

### Login

`POST /api/auth/login` con `email`, `password` y `rememberMe` opcional.

- Correo normalizado a minúsculas.
- Contraseña verificada con PBKDF2-SHA256 (600 000 iteraciones). Si el hash es antiguo, se rehash transparente.
- Tras 5 fallos (`Auth:MaxFailedAttempts`) la cuenta se bloquea 15 minutos (`Auth:LockoutMinutes`) y responde `429 account_locked`.
- Correos inexistentes verifican contra un hash dummy para no filtrar tiempos.
- Usuario inactivo o negocio suspendido → `403`.

### Refresh, logout y sesiones

| Método | Ruta | Descripción |
| --- | --- | --- |
| `POST` | `/api/auth/refresh` | Rota el refresh y devuelve un access token. Requiere CSRF si hay cookie. |
| `POST` | `/api/auth/logout` | Revoca la sesión actual y limpia cookies. |
| `POST` | `/api/auth/logout-all` | Revoca todas las sesiones del usuario. |
| `GET` | `/api/auth/sessions` | Lista sesiones activas e indica la actual. |
| `DELETE` | `/api/auth/sessions/{id}` | Revoca una sesión concreta. |

El frontend llama a `refresh` al arrancar (restauración de sesión), antes de expirar el access token y cuando una petición recibe `401` por token vencido.

### Recuperación de contraseña

1. `POST /api/auth/forgot-password { email }` genera un token de un solo uso (30 min, `Auth:PasswordResetMinutes`) y envía el enlace `/reset-password?token=...`.
2. La respuesta es idéntica exista o no la cuenta.
3. `POST /api/auth/reset-password { token, newPassword }` valida el token, rota el hash, rota el `security_stamp`, revoca todas las sesiones y envía un aviso de contraseña cambiada.
4. El token se borra al usarse; reutilizarlo devuelve `400 invalid_token`.

### Verificación de correo

- Al registrarse se envía `/verify-email?token=...` (48 h, `Auth:EmailVerificationHours`).
- `POST /api/auth/verify-email { token }` marca `EmailVerifiedAt` y consume el token.
- `POST /api/auth/resend-verification { email }` es idempotente y no revela si la cuenta existe.
- Los usuarios invitados quedan verificados al aceptar la invitación (el correo ya fue validado por el enlace).

### Cambio de contraseña

`POST /api/auth/change-password` requiere sesión y `currentPassword`. Rota el hash, el stamp y revoca **todas** las sesiones; luego emite una sesión nueva para el dispositivo actual. El frontend reemplaza su sesión con la respuesta.

## Invitaciones de equipo

El propietario/administrador ya no crea contraseñas de empleados. Envía una invitación y el empleado define su propia clave.

| Método | Ruta | Descripción |
| --- | --- | --- |
| `GET` | `/api/team/invitations` | Lista invitaciones del negocio con estado. |
| `POST` | `/api/team/invitations` | Crea y envía invitación. |
| `POST` | `/api/team/invitations/{id}/resend` | Rota token, extiende vencimiento y reenvía. |
| `DELETE` | `/api/team/invitations/{id}` | Revoca la invitación. |
| `GET` | `/api/auth/invitations/preview?token=` | Público: negocio, correo, rol y sede. |
| `POST` | `/api/auth/invitations/accept` | Público: crea el usuario y devuelve sesión. |

Reglas:

- Vigencia por defecto 7 días (`Auth:InvitationDays`).
- El token es de un solo uso y se guarda hasheado.
- Si la invitación no define permisos, se aplican los del rol (`Permissions.DefaultFor`).
- El correo debe ser único en toda la plataforma; si ya existe una cuenta, la aceptación devuelve `409 email_taken`.
- Al aceptar, el usuario se crea con `EmailVerifiedAt` y `SecurityStamp`, y recibe sesión iniciada.
- Reenviar invalida el enlace anterior. Revocar lo deja inutilizable.
- Estados mostrados: `Pending`, `Accepted`, `Revoked`, `Expired`.

## Roles y permisos

Roles: `Owner`, `Admin`, `Manager`, `Cashier`, `Warehouse`, `Advisor`.

- `Owner` tiene el catálogo completo.
- Los demás reciben permisos por defecto según el rol y el propietario puede ajustarlos al invitar o editar.
- El backend vuelve a leer rol, sede y permisos desde la base en cada request, así que un cambio aplica sin re-login.
- Los endpoints declaran `.RequirePermission(...)`; no confíes solo en ocultar botones en el frontend.

## Correo

`IEmailSender` abstrae el envío:

- `Log` (desarrollo y tests): escribe el correo completo, incluido el enlace, en el log.
- `Resend` (producción): usa la API HTTP de Resend.

Configuración:

```json
{
  "Email": {
    "Provider": "Resend",
    "From": "NexComerce <no-reply@tudominio.com>",
    "ReplyTo": "soporte@tudominio.com",
    "ApiKey": "re_...",
    "FrontendUrl": "https://app.tudominio.com"
  }
}
```

Pasos para Resend:

1. Crea una cuenta y verifica el dominio remitente (registros SPF/DKIM).
2. Crea una API key con permiso de envío.
3. Define `Email__ApiKey`, `Email__From` (con dominio verificado), `Email__Provider=Resend` y `Email__FrontendUrl`.
4. Envía un correo de prueba desde registro o recuperación y revisa el log de Resend.

`Email:FrontendUrl` construye los enlaces `/verify-email`, `/reset-password` e `/invite`. En producción la validación de arranque rechaza `localhost`, `Provider=Log` y claves faltantes.

## Pruebas manuales rápidas

```bash
# Registro
curl -i -X POST http://localhost:5150/api/auth/register \
  -H "Content-Type: application/json" \
  -d '{"businessName":"Demo","fullName":"Ana","email":"ana@demo.com","password":"Demo1234!","businessType":"Retail","country":"Colombia","currency":"COP","currencySymbol":"$"}'

# En desarrollo el enlace de verificación aparece en el log del backend.
```

Para probar refresh/CSRF desde el navegador usa la app; el cliente ya envía la cookie y el header automáticamente. Sin `nex_csrf` o sin `X-CSRF-Token`, `POST /api/auth/refresh` responde `403 csrf_failed`.

## Errores esperables

| Código | `code` | Significado |
| --- | --- | --- |
| `401` | `invalid_credentials` | Correo o contraseña incorrectos. |
| `429` | `account_locked` | Cuenta bloqueada temporalmente. |
| `403` | `csrf_failed` | Falta el token CSRF o no coincide. |
| `401` | `no_session` / `session_expired` | No hay refresh válido; vuelve a iniciar sesión. |
| `409` | `email_taken` | El correo ya tiene cuenta. |
| `410` | `invitation_expired` | La invitación venció. |
| `400` | `invalid_token` | Token de reset/verificación inválido o usado. |
