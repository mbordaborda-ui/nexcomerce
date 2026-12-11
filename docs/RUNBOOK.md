# Runbook operativo

Procedimientos para operar NexComerce en producción y resolver incidentes frecuentes. Para configuración por entorno ver [`ENVIRONMENTS.md`](./ENVIRONMENTS.md); para el detalle de sesiones y correo, [`AUTH.md`](./AUTH.md).

## Verificación rápida

```bash
curl -fsS https://api.tudominio.com/health/live
curl -fsS https://api.tudominio.com/health/ready
curl -fsS https://api.tudominio.com/health
```

- `live` falla → proceso caído, puerto mal configurado o healthcheck del proveedor.
- `ready` falla → base de datos inaccesible, credenciales vencidas o pooler de Supabase saturado.
- Errores de configuración al arrancar → revisa el log `Configuración inválida: ...` y las variables del entorno.

## Sesiones y acceso

### Un usuario no puede entrar

1. Confirma que el correo existe y está activo.
2. Si la respuesta es `429 account_locked`, espera `Auth:LockoutMinutes` (15 min) o pide reset de contraseña.
3. Si es `403`, el usuario o el negocio están desactivados; reactívalo desde **Equipo** o la base.
4. Si el login es correcto pero el frontend vuelve al login, revisa cookies: `nex_refresh` debe existir en `/api/auth`, `secure` debe coincidir con HTTPS y `SameSite=None` requiere HTTPS.

Desbloqueo manual (solo soporte, con auditoría):

```sql
UPDATE "Users" SET "LockoutEnd" = NULL, "AccessFailedCount" = 0 WHERE "Email" = 'persona@dominio.com';
```

### Cerrar todas las sesiones de un usuario

Desde la app: **Mi cuenta → Sesiones activas → Cerrar todas**. Como soporte, pide al usuario que cambie o resetee su contraseña: eso rota `SecurityStamp` y revoca todos los refresh tokens.

### Sospecha de robo de refresh token

1. El sistema ya revoca la familia completa cuando detecta reutilización.
2. Fuerza reset de contraseña del usuario (revoca todas las sesiones y el stamp).
3. Revisa `AuditLogs` (`auth.login`, `auth.password_reset`, `auth.password_changed`) por IPs y horarios anómalos.
4. Si el incidente es amplio, rota `Jwt:Key` (ver abajo).

## Contraseñas y correos

### No llegan los correos

1. Revisa el log del API: los fallos de envío se registran como advertencia sin romper la petición.
2. En Resend: estado del dominio, límites de envío, API key válida y logs de entrega.
3. Verifica SPF/DKIM del dominio remitente y que `Email:From` use ese dominio.
4. Revisa spam y la dirección exacta. `Email:FrontendUrl` debe ser la URL pública real; si apunta a `localhost`, los enlaces no funcionarán.
5. Reenvía la verificación o el reset desde la app; no reutilices enlaces viejos.

### Reset de contraseña

- El usuario usa **¿Olvidaste tu contraseña?** en el login.
- El enlace vence en 30 minutos y es de un solo uso.
- Si el correo no llega, soporte no debe inventar contraseñas: reenvía el reset o, si el correo está mal, corrige el dato por base con autorización y auditoría.

## Invitaciones

- Pendiente: el enlace sigue vigente hasta `ExpiresAt` (7 días).
- Reenviar rota el token anterior; el correo viejo deja de servir.
- Revocar inutiliza el enlace de inmediato.
- Si al aceptar aparece `email_taken`, ya existe una cuenta con ese correo en cualquier negocio. La persona debe iniciar sesión o recuperar su contraseña; no se puede duplicar el correo.

## Base de datos

### Aplicar migraciones

Se aplican al arrancar. Para hacerlo manualmente antes de desplegar:

```bash
dotnet ef database update \
  --project src/NexComerce.Infrastructure \
  --startup-project src/NexComerce.Infrastructure
```

Revisa siempre el SQL generado antes de producción:

```bash
dotnet ef migrations script \
  --project src/NexComerce.Infrastructure \
  --startup-project src/NexComerce.Infrastructure \
  --idempotent -o migrate.sql
```

### Backup y restauración

- Supabase: activa backups diarios/PITR según el plan.
- Antes de una migración grande: snapshot manual y prueba de restauración.
- Después de restaurar: valida `/health/ready`, login y una consulta de negocio.

### Migración bloqueada o fallida

1. No reinicies en bucle: anota el error y detén el despliegue.
2. Verifica que la migración sea idempotente y que no haya locks de otra sesión.
3. Si la transacción quedó a medias, restaura el snapshot y corrige la migración.
4. Nunca edites una migración ya aplicada en producción; crea una nueva.

## Rotación de secretos

### `Jwt:Key`

Rotarla invalida todos los access tokens (los refresh siguen válidos hasta que se usen, porque la sesión se revalida contra la base). Procedimiento:

1. Programa una ventana breve.
2. Genera una clave nueva de 64+ caracteres y actualízala en el proveedor.
3. Reinicia el servicio.
4. Los usuarios con refresh válido obtienen un token nuevo sin re-login; el resto vuelve a iniciar sesión.
5. Si además sospechas de refresh comprometidos, revoca sesiones o fuerza reset de contraseñas.

### `WhatsApp:EncryptionKey`

Cifra tokens de Meta en reposo. **No la cambies sin plan**: los tokens existentes dejarían de descifrarse. Rota con un script de migración que descifre con la clave vieja y vuelva a cifrar con la nueva, o pide a cada negocio reconectar WhatsApp.

## Despliegue y rollback

### Desplegar

1. CI en verde (build, tests, typecheck).
2. Backup de base si hay migración.
3. Despliega backend y espera `/health/ready`.
4. Despliega frontend (Netlify) y verifica login, refresh y una operación de negocio.
5. Revisa logs y `AuditLogs` durante los primeros minutos.

### Rollback

1. Vuelve a la imagen/commit anterior en Render/Netlify.
2. Si la migración es incompatible hacia atrás, restaura el snapshot en lugar de revertir solo el código.
3. Comunica el estado y conserva los logs del incidente.

## Seguridad

- Nunca compartas `Jwt:Key`, `Email:ApiKey` ni `WhatsApp:EncryptionKey` por chat o correo.
- No consultes datos de un negocio desde otro contexto salvo soporte autorizado y con auditoría.
- Revisa periódicamente cuentas `Owner` inactivas y sesiones abiertas.
- Ante una brecha: rota secretos, revoca sesiones, fuerza resets, preserva logs y evalúa notificación legal.

## Problemas locales conocidos

### Windows Smart App Control bloquea `dotnet run`/`dotnet test`

Síntoma:

```
System.IO.FileLoadException: ... 0x800711C7
Una directiva de Control de aplicaciones bloqueó este archivo.
```

Smart App Control rechaza ensamblados recién compilados y sin firma. `Unblock-File` no lo soluciona. Opciones:

1. **Recomendado**: ejecutar build y tests en GitHub Actions, WSL2/Linux o un contenedor; allí no aplica SAC.
2. Compilar y ejecutar en una máquina sin SAC o con los binarios firmados por una autoridad de confianza.
3. Desactivar Smart App Control en Windows Security → App & browser control. Windows advierte que volver a activarlo puede requerir reinstalar el sistema; no lo hagas en un equipo corporativo sin aprobación.

El build (`dotnet build`) sí funciona; lo bloqueado es cargar/ejecutar los DLL recién generados.

Si el navegador muestra `El servidor de la API respondió con un error` y las peticiones a `/api/...` devuelven `502`, es el mismo problema: el proxy de Vite no puede alcanzar `http://localhost:5150` porque el API nunca arrancó. No es un error de datos ni de CORS. Compruébalo con:

```powershell
curl.exe -s -o NUL -w "%{http_code}" http://localhost:5150/health/live
```

Si devuelve `000`, el backend no está escuchando; revisa la consola donde intentaste `dotnet run` y busca `0x800711C7`.

### Puerto ocupado

```powershell
Get-NetTCPConnection -LocalPort 5150 -ErrorAction SilentlyContinue | Select-Object OwningProcess
Stop-Process -Id <PID> -Force
```

### Base InMemory reiniciada

En desarrollo la base vive en memoria: al reiniciar el API se pierde todo y se vuelve a sembrar el negocio demo. Es lo esperado. Usa PostgreSQL si necesitas persistencia local.
