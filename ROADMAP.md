# NexComerce — Roadmap para convertirlo en un SaaS profesional

> **Objetivo:** operar varios negocios reales, cobrar suscripciones recurrentes con Mercado Pago y crecer sin reescribir la app.
>
> **Supuestos:** mercado inicial Colombia (COP, IVA 19 %, Nequi/Daviplata), interfaz en español, un desarrollador full-time, monolito modular actual (.NET 10 + React 19).
>
> **Regla de oro:** la base de datos definitiva y Mercado Pago van al final, como pediste. Todo lo anterior se puede construir y probar con la base InMemory; el esquema se cierra en la Fase 5.

---

## 0. Diagnóstico rápido

### Lo que ya está bien

- Aislamiento multiempresa real: filtros globales de EF Core + validación en `SaveChanges` (`AppDbContext.cs`).
- Roles, permisos, sedes y refresco de permisos en cada request (`Program.cs`, `TenantEndpoints.cs`).
- Dominio separado por módulos (Tenancy, Catalog, Sales, Inventory, Finance, WhatsApp, Billing).
- POS, inventario, caja, cartera, pedidos, reportes y WhatsApp ya funcionan de extremo a extremo.
- Tokens de WhatsApp cifrados con AES-GCM y validación de firma del webhook cuando hay `AppSecret`.
- PWA instalable y UI mobile-first decente.
- Migraciones EF Core y despliegue documentado (Render/Netlify/Supabase).

### Brechas críticas antes de cobrarle a un negocio real

| # | Hallazgo | Riesgo | Dónde |
|---|----------|--------|-------|
| 1 | No hay verificación de correo, recuperación de contraseña ni invitaciones. El propietario crea la contraseña de sus empleados. | No se puede operar con clientes reales ni recuperar cuentas. | `AuthEndpoints.cs`, `TenantEndpoints.cs` |
| 2 | Los límites del plan solo se aplican a usuarios y sucursales. `ProductLimit` no se usa y un trial vencido no bloquea nada. | Se puede usar el SaaS gratis indefinidamente. | `AuthEndpoints.cs:186`, `TenantEndpoints.cs:88`, `BusinessOperations.cs:13` |
| 3 | La facturación es una simulación: valida tarjeta y guarda una factura demo, sin PSP, webhooks, recurrencia ni conciliación. | No hay ingresos reales ni estado de suscripción confiable. | `BillingEndpoints.cs`, `BillingCatalog.cs` |
| 4 | No existe panel de plataforma/superadmin (negocios, MRR, uso, suspender, impersonar). | No puedes operar el SaaS ni dar soporte. | — |
| 5 | Seguridad de producción incompleta: JWT de 24 h en `localStorage`, sin refresh/revocación, PBKDF2 120k, sin rate limit, CORS abierto si falta configuración, sin forwarded headers/HTTPS/HSTS/CSP y claves por defecto. | Robo de sesión, fuerza bruta, URLs de webhook incorrectas detrás de proxy. | `Program.cs`, `Security.cs`, `frontend/src/lib/api.ts` |
| 6 | El stock es global por producto, no por sede; un usuario con sede puede consultar otras sedes; no hay rowversion ni transacción serializable. | Sobreventa, descuadres y fuga de información entre sedes. | `OperationsEndpoints.cs:101`, `CatalogEndpoints.cs`, `AppDbContext.cs` |
| 7 | Sin tests, CI, staging, observabilidad, backups ni runbook. Render está en plan free. | Cada cambio es una apuesta; no hay forma de detectar regresiones ni incidentes. | `Dockerfile`, `render.yaml`, repo sin `.github/` |
| 8 | WhatsApp acepta webhooks sin firma si no hay `AppSecret`, no deduplica por `message.id` y no limita el costo de IA por negocio. | Mensajes falsos/duplicados y costos de IA sin control. | `WhatsAppEndpoints.cs:300`, `WhatsAppInboxService.cs` |
| 9 | No hay landing, precios, términos ni privacidad reales; los enlaces son texto. No hay flujo comercial de alta. | Un negocio no puede descubrir, entender ni contratar el producto. | `AuthPages.tsx` |
| 10 | Advertencia de vulnerabilidad alta en `Microsoft.Bcl.Cryptography` 10.0.2. | Deuda de seguridad conocida. | `NexComerce.Infrastructure.csproj` |
| 11 | Hay dos fuentes de esquema: migraciones EF Core y `supabase-schema.sql`. | Deriva de esquema entre entornos. | `src/NexComerce.Infrastructure/Migrations`, `supabase-schema.sql` |

---

## 1. Principios para esta etapa

1. **No reescribir.** El monolito modular actual es una buena base; se endurece, no se reemplaza.
2. **El backend manda.** Permisos, límites de plan, sede y estados de suscripción se validan en el API, nunca solo en React.
3. **Multi-tenant por defecto.** Toda consulta y escritura nueva debe respetar `TenantId` y, cuando aplique, `BranchId`.
4. **Todo cambio entra con test y CI.** Sin red de seguridad no hay velocidad sostenible.
5. **Cobrar es un proceso, no un botón.** Suscripción, factura, pago, reintento, gracia y cancelación son una máquina de estados.
6. **Operar el SaaS también es producto.** Superadmin, métricas, soporte y auditoría son parte del MVP profesional.

---

## 2. Secuencia recomendada

| Fase | Duración estimada | Resultado |
|------|-------------------|-----------|
| 0. Red de seguridad y estándares | 1 semana | CI, tests base, configuración segura, Docker limpio |
| 1. Cuentas y acceso profesional | 2 semanas | Email, verificación, reset, invitaciones, sesiones seguras |
| 2. Núcleo SaaS | 2–3 semanas | Superadmin, planes/límites reales, trial, onboarding, legal |
| 3. Operación a prueba de balas | 3–4 semanas | Stock por sede, concurrencia, POS, reportes, WhatsApp producción |
| 4. Infraestructura y lanzamiento controlado | 1–2 semanas | Staging, observabilidad, backups, CI/CD, seguridad |
| 5. Base de datos definitiva | 1–2 semanas | PostgreSQL productivo, esquema final, performance, DR |
| 6. Mercado Pago | 2 semanas | Cobro recurrente real, webhooks, facturas, conciliación |
| 7. Lanzamiento y crecimiento | continuo | Métricas, soporte, adquisición y retención |

**Total realista con 1 dev full-time:** 12–16 semanas hasta poder cobrar de forma estable. A medio tiempo: 5–7 meses.

---

## 3. Backlog detallado

Leyenda: **P0** = bloquea clientes reales · **P1** = necesario para escalar · **P2** = mejora posterior. Esfuerzo: **S** (< 1 día), **M** (1–3 días), **L** (4–8 días).

### Fase 0 — Red de seguridad y estándares (Semana 1)

- [x] **F0-01 · CI en GitHub Actions** (P0 · M)
  - `dotnet build NexComerce.slnx`, `dotnet test`, `npm ci`, `npm run typecheck`, `npm run build` en cada push/PR.
  - Cache de NuGet y npm. Bloquear merge si falla.
- [ ] **F0-02 · Proyectos de test** (P0 · L)
  - `tests/NexComerce.UnitTests` (dominio y reglas).
  - `tests/NexComerce.IntegrationTests` con `WebApplicationFactory` y Testcontainers/PostgreSQL.
  - Frontend: Vitest para lógica y Playwright para los flujos críticos.
  - _Estado: integración con `WebApplicationFactory` + InMemory lista. Faltan unit tests, Testcontainers (Docker) y pruebas de frontend._
- [x] **F0-03 · Tests de aislamiento multiempresa** (P0 · M)
  - Negocio A no puede leer ni escribir datos de B.
  - Usuario de sede A no puede operar en sede B.
  - Sin `tenant_id` no se crean registros.
  - _Estado: cubierto el aislamiento entre negocios y la creación anónima. El alcance estricto por sede se completa en F3-02._
- [x] **F0-04 · Versiones y estándares** (P0 · S)
  - `global.json` con SDK 10.0.400, `engines` en `package.json`, `.editorconfig`, plantilla de PR y convención de commits.
- [x] **F0-05 · Dependencias** (P0 · S)
  - Actualizar `Microsoft.Bcl.Cryptography` (NU1903) y activar Dependabot.
- [ ] **F0-06 · Logs y health checks** (P0 · M)
  - Serilog JSON, `correlation-id`, duración de requests y errores con contexto.
  - `/health/live` y `/health/ready` (incluye base de datos); dejar `/docs` solo en Development.
  - _Estado: `/health`, `/health/live` y `/health/ready` listos. Falta logging estructurado con correlation-id._
- [x] **F0-07 · Validación de configuración al arrancar** (P0 · S)
  - En Production: fallar si `Jwt:Key` o `WhatsApp:EncryptionKey` son los valores por defecto, si faltan orígenes CORS o `App:PublicUrl`.
- [x] **F0-08 · Docker de producción** (P1 · S)
  - Usuario no root, `HEALTHCHECK`, imágenes base fijadas, `.dockerignore` revisado.
- [x] **F0-09 · Documentación operativa** (P1 · S)
  - `docs/` con arquitectura, entornos, cómo correr, cómo desplegar y cómo probar.

**Salida de fase:** un PR no puede romper build, tipos ni tests; la app arranca con configuración inválida solo en Development.

---

### Fase 1 — Cuentas y acceso profesional (Semanas 2–3)

- [x] **F1-01 · Proveedor de email** (P0 · M)
  - Resend/Postmark/SendGrid + dominio verificado (SPF, DKIM, DMARC) y plantillas base.
- [ ] **F1-02 · Verificación de correo** (P0 · M)
  - Token de un uso, expiración, reenvío y bloqueo suave de acciones sensibles hasta verificar.
  - _Estado: token, expiración, reenvío y pantalla de verificación listos. Falta bloquear acciones sensibles hasta verificar._
- [x] **F1-03 · Recuperación de contraseña** (P0 · M)
  - Token hasheado en base, 30 min, un solo uso, rate limit y email genérico (no revelar si el correo existe).
- [x] **F1-04 · Invitaciones de equipo** (P0 · L)
  - El propietario invita por correo con rol, sede y permisos; el empleado define su contraseña.
  - Eliminar el flujo actual donde el propietario conoce la contraseña del empleado.
- [x] **F1-05 · Sesiones y refresh tokens** (P0 · L)
  - Access token de 15–30 min + refresh rotation en cookie `HttpOnly; Secure; SameSite`.
  - Logout real, “cerrar todas las sesiones” y revocación al cambiar contraseña o desactivar usuario.
- [x] **F1-06 · Revocación por `security stamp`/token version** (P0 · M)
  - Un JWT viejo deja de servir aunque no haya expirado.
- [ ] **F1-07 · Protección de login** (P0 · M)
  - Rate limit por IP y por cuenta, bloqueo temporal, CAPTCHA (Turnstile) en registro/login y auditoría de intentos fallidos.
  - _Estado: rate limit por IP, bloqueo temporal y auditoría listos. Faltan rate limit por cuenta y CAPTCHA._
- [x] **F1-08 · Hash de contraseñas** (P1 · S)
  - Subir PBKDF2 a 600k iteraciones (o Argon2id) y rehash transparente al iniciar sesión.
- [ ] **F1-09 · 2FA opcional para Owner/Admin** (P2 · M)
  - TOTP + códigos de recuperación.
- [x] **F1-10 · Endurecer transporte y cabeceras** (P0 · S)
  - `UseForwardedHeaders`, HTTPS/HSTS, CSP, `Permissions-Policy`, CORS estricto sin fallback abierto.
- [x] **F1-11 · Sesión en el frontend** (P0 · M)
  - Dejar de guardar el JWT en `localStorage`; access token en memoria + refresh cookie, o cookie `HttpOnly` con CSRF.
  - Manejo central de 401, refresh silencioso y logout automático.
- [ ] **F1-12 · Auditoría de seguridad** (P1 · S)
  - Registrar login, logout, cambios de contraseña, 2FA, invitaciones y accesos denegados.
  - _Estado: se registran login, reset/cambio de contraseña, verificación, invitaciones y logout-all. Faltan 2FA y accesos denegados._

**Salida de fase:** un negocio real puede registrarse, verificar su correo, invitar empleados y recuperar su cuenta sin intervención tuya.

---

### Fase 2 — Núcleo SaaS: planes, plataforma y onboarding (Semanas 4–5)

- [ ] **F2-01 · Panel de plataforma / superadmin** (P0 · L)
  - Área separada (`/api/platform`) con política propia, fuera del tenant.
  - Listar negocios, estado, plan, uso, MRR, último acceso; suspender/reactivar; impersonar con auditoría; notas internas.
- [ ] **F2-02 · Catálogo de planes en base de datos** (P0 · L)
  - `PlanDefinition`, `PlanFeature`, `PlanLimit`, `PlanPrice` con moneda, ciclo y vigencia.
  - Reemplazar `BillingCatalog` hardcodeado y el `switch` de `AuthEndpoints.BuildPlan`.
  - Editor de planes solo para superadmin.
- [ ] **F2-03 · Servicio de entitlements** (P0 · L)
  - Una sola fuente de verdad para límites y features.
  - Aplicar en cada escritura: usuarios, sedes, productos, ventas/mes, mensajes, tokens de IA, almacenamiento.
  - Tests por plan y por límite.
  - _Estado: usuarios, sedes y productos aplicados desde `PlanLimits`/`PlanEntitlements`, con tests de integración. Faltan ventas/mes, mensajes, IA y almacenamiento._
- [ ] **F2-04 · Ciclo de vida del trial** (P0 · L)
  - Job diario: recordatorios a 7/3/1 días, vencimiento, modo solo lectura, downgrade a Starter.
  - `SubscriptionStatus`: `Trialing → Active → PastDue → Cancelled` con fechas y auditoría.
  - _Estado: vencimiento con modo solo lectura y aviso en la app listos (`TrialEnforcementMiddleware`). Faltan job de recordatorios, downgrade automático y emails de aviso._
- [ ] **F2-05 · Máquina de estados de suscripción** (P0 · M)
  - Ningún endpoint escribe el estado directamente; todo pasa por un servicio con transiciones válidas.
- [ ] **F2-06 · Modelo de facturación preparado para PSP** (P0 · M)
  - IDs externos, `IdempotencyKey`, `PaymentEvent`, outbox, secuencia de facturas por negocio, impuestos y moneda.
- [ ] **F2-07 · Cupones reales** (P1 · M)
  - Base de datos, vigencia, usos máximos, una vez por negocio; quitar el cupón hardcodeado.
- [ ] **F2-08 · Feature flags y modo mantenimiento** (P1 · M)
  - Flags por plan/negocio y kill switch para IA/WhatsApp.
- [ ] **F2-09 · Onboarding y modo demo** (P0 · M)
  - Checklist (negocio, sede, primer producto, primera venta, WhatsApp), datos demo opcionales y “empezar de cero”.
- [ ] **F2-10 · Auditoría visible y exportable** (P1 · M)
  - Pantalla de actividad, filtros y CSV. Log inmutable para acciones sensibles.
- [ ] **F2-11 · Legal y datos personales** (P0 · M)
  - Términos, privacidad, tratamiento de datos (Habeas Data Colombia), consentimiento y cookies.
  - Exportar datos del negocio y solicitud de eliminación de cuenta.
- [ ] **F2-12 · Sitio comercial** (P0 · L)
  - Landing, precios, FAQ, casos de uso y CTA de prueba; SEO/OG; separado de la app autenticada.
  - Enlazar “Términos” y “Privacidad” de verdad.

**Salida de fase:** puedes gestionar clientes, planes y trials desde un panel; un negocio entiende el producto y se registra solo.

---

### Fase 3 — Operación a prueba de balas (Semanas 6–8)

- [ ] **F3-01 · Stock por sede** (P0 · L)
  - Entidad `BranchStock` (producto/variante/sede/cantidad) y movimientos con origen/destino.
  - Migrar la lógica de venta, compra, ajuste y traslado.
- [ ] **F3-02 · Alcance por sede en el backend** (P0 · L)
  - Usuario con `BranchId` solo ve y opera su sede en ventas, caja, inventario, pedidos y reportes.
  - No confiar en el filtro del frontend.
- [ ] **F3-03 · Concurrencia e integridad** (P0 · L)
  - `rowversion` en stock/producto, actualizaciones atómicas o transacción serializable.
  - Tests de dos ventas simultáneas sobre la última unidad.
- [ ] **F3-04 · Numeración e idempotencia** (P0 · M)
  - Secuencia por negocio para ventas/pedidos/facturas; `Idempotency-Key` en POST críticos; reintento ante conflicto único.
- [ ] **F3-05 · POS de producción** (P1 · L)
  - Pagos divididos, denominaciones, propinas si aplica, descuentos con permiso, impresión de ticket (ESC/POS), lector de código de barras y atajos.
- [ ] **F3-06 · Devoluciones y notas crédito** (P1 · L)
  - Parciales/totales, reglas de reingreso a stock, impacto en caja/cartera y auditoría.
- [ ] **F3-07 · Cartera profesional** (P1 · M)
  - Aging, abonos parciales, recordatorios, castigo de cartera y estado de cuenta.
- [ ] **F3-08 · Reportes y exportaciones** (P1 · L)
  - Zona horaria correcta, rangos, costo/utilidad, impuestos, CSV/PDF y envío programado.
- [ ] **F3-09 · Importación/exportación CSV** (P1 · M)
  - Productos, clientes, proveedores y stock inicial con vista previa y validación.
- [ ] **F3-10 · Notificaciones** (P1 · M)
  - In-app + email: stock bajo, cartera vencida, trial, pago fallido, pedido nuevo; preferencias por usuario.
- [ ] **F3-11 · WhatsApp a producción** (P0 · L)
  - Exigir `AppSecret` en Production y rechazar webhooks sin firma.
  - Deduplicar por `message.id`, procesar status callbacks, plantillas, opt-in/opt-out, ventana de 24 h, media y reintentos.
  - Cuotas y costo de IA por negocio; handoff humano con SLA.
- [ ] **F3-12 · Almacenamiento de archivos** (P1 · M)
  - Logo/avatar/comprobantes en S3/R2/Cloudinary, validación de tipo/tamaño y URLs firmadas.
- [ ] **F3-13 · Búsqueda global** (P2 · M)
  - Productos, clientes y ventas desde un solo buscador.
- [ ] **F3-14 · Calidad de frontend** (P1 · M)
  - Lazy loading por ruta, `ErrorBoundary`, skeletons, estados vacíos, accesibilidad y revisión móvil.
- [ ] **F3-15 · PWA avanzada** (P2 · L)
  - Caché de lectura, cola offline para POS y sincronización al reconectar.
- [ ] **F3-16 · Multi-moneda/impuestos por país** (P2 · L)
  - Solo si vas a salir de Colombia; no antes.

**Salida de fase:** dos cajeros pueden vender al mismo tiempo sin sobreventa, cada sede ve lo suyo y WhatsApp no genera costos ni mensajes fuera de control.

---

### Fase 4 — Infraestructura y lanzamiento controlado (Semanas 9–10)

- [ ] **F4-01 · Staging y producción separados** (P0 · M)
  - Mismos procesos, datos distintos, dominio propio por entorno.
- [ ] **F4-02 · Hosting definitivo** (P0 · M)
  - API en plan pago (Render/Fly/AWS), PostgreSQL gestionado, storage de objetos y CDN.
  - Nada de free tier para clientes reales (cold starts y límites).
- [ ] **F4-03 · Gestión de secretos** (P0 · S)
  - Secret manager del proveedor; rotación de JWT, cifrado, email y Mercado Pago; prohibido `.env` en el repo.
- [ ] **F4-04 · Observabilidad y alertas** (P0 · M)
  - OpenTelemetry + Sentry, métricas de latencia/errores/DB, uptime y alertas a email/Slack/WhatsApp.
- [ ] **F4-05 · Backups y restauración** (P0 · M)
  - Backup diario + PITR, retención y **prueba de restauración** documentada.
- [ ] **F4-06 · Endurecimiento final** (P0 · M)
  - Rate limiting global/por IP/por tenant, límites de tamaño, CSP, HSTS, forwarded headers, escaneo de dependencias y secretos.
- [ ] **F4-07 · Pruebas de carga** (P1 · M)
  - k6: 50 cajeros concurrentes, dashboard y webhooks; cuellos de botella y locks.
- [ ] **F4-08 · CI/CD con migraciones seguras** (P0 · L)
  - Staging → aprobación → producción, migraciones expand/contract, rollback y smoke tests.
- [ ] **F4-09 · Runbook y soporte** (P1 · S)
  - Incidentes, backups, pagos, WhatsApp, status page y canales de soporte.
- [ ] **F4-10 · Pentest externo** (P2 · L)
  - Antes de escalar a decenas de negocios, no antes del primer cliente.

**Salida de fase:** puedes desplegar un viernes sin miedo, detectar un error en minutos y restaurar la base si algo sale mal.

---

### Fase 5 — Base de datos definitiva (Semanas 11–12)

- [ ] **F5-01 · Una sola fuente de verdad del esquema** (P0 · S)
  - Elegir migraciones EF Core como fuente oficial y generar/validar `supabase-schema.sql` desde ellas (o eliminar el SQL manual).
  - Job de CI que detecte deriva entre migraciones y el esquema desplegado.
- [ ] **F5-02 · PostgreSQL productivo** (P0 · M)
  - PostgreSQL 16 gestionado (Supabase/Neon/RDS), SSL, pooler, usuario de app con mínimos privilegios y usuario separado para migraciones.
- [ ] **F5-03 · Esquema final** (P0 · L)
  - `BranchStock`, `rowversion`, secuencias por tenant, índices `(tenant_id, branch_id, fecha)`, email `lower()`, búsqueda de productos (GIN/trigram), FKs y `CHECK` (stock >= 0, totales >= 0).
  - Timestamps `timestamptz`, precisión decimal consistente y borrado lógico donde aplique.
- [ ] **F5-04 · Migraciones y seed** (P0 · M)
  - Baseline para producción, seed solo de datos de referencia (planes), cero datos demo en prod; seed demo separado por entorno.
- [ ] **F5-05 · RLS como defensa en profundidad** (P1 · M)
  - Variable de sesión `app.tenant_id` y políticas por tabla; probar que un bug de aplicación no cruce tenants.
- [ ] **F5-06 · Migración de datos piloto** (P0 · M)
  - Si ya hay negocios usando la app, script de migración, validación de conteos y checksums.
- [ ] **F5-07 · Performance** (P0 · M)
  - `pg_stat_statements`, consultas lentas, proyecciones, `AsNoTracking`, split queries, pool sizing y pruebas de carga reales.
- [ ] **F5-08 · Backups, PITR y DR** (P0 · M)
  - Restauración probada, retención, failover y documento de recuperación.
- [ ] **F5-09 · Retención y archivado** (P2 · M)
  - Particionado/archivo de mensajes, auditoría y ventas históricas cuando el volumen lo justifique.

**Salida de fase:** la base productiva es la única fuente de verdad, aguanta concurrencia real y se puede restaurar.

---

### Fase 6 — Mercado Pago y cobro recurrente (Semanas 13–14)

> Mercado Pago **Suscripciones** (`preapproval` / `preapproval_plan`) está disponible en Colombia y soporta COP. El cobro recurrente se hace con tarjeta; el checkout de MP se encarga de tokenizar y guardar el medio de pago (no manejes datos de tarjeta).

- [ ] **F6-01 · Definición comercial** (P0 · M)
  - Precios en COP (¿IVA incluido o +19 %?), mensual/anual, trial de 14 días, cupones, prorrateo, gracia de 5 días y política de reembolso.
  - Validar comisión vigente de MP + IVA y margen por plan con contador.
- [ ] **F6-02 · Cuenta y credenciales** (P0 · S)
  - Cuenta de vendedor verificada, aplicación en Mercado Pago Developers, credenciales test/prod, usuarios y tarjetas de prueba, URL de webhook.
- [ ] **F6-03 · Planes de suscripción en MP** (P0 · M)
  - Crear `preapproval_plan` por plan/ciclo/moneda y guardar los IDs; sincronización desde el panel de plataforma.
- [ ] **F6-04 · Alta de suscripción** (P0 · L)
  - `POST /preapproval` con `external_reference = tenantId`, `payer_email` del propietario, `back_url` y `init_point` para redirigir.
  - Cambio de plan: nueva suscripción + prorrateo/cancelación controlada.
- [ ] **F6-05 · Webhooks seguros** (P0 · L)
  - Endpoint `/api/webhooks/mercadopago` con validación `x-signature` (ts + x-request-id + data.id), tabla de idempotencia y respuesta 200 rápida.
  - Procesar `subscription_preapproval` y `subscription_authorized_payment`; suscribirse también a pagos/contracargos si aplica.
- [ ] **F6-06 · Conciliación y máquina de estados** (P0 · L)
  - Job diario que consulta `GET /preapproval` y `GET /authorized_payment` para reparar webhooks perdidos.
  - `pending → authorized → paused/cancelled`; pago aprobado extiende período y marca factura; rechazo → `PastDue` + gracia; cancelación al final del período.
- [ ] **F6-07 · Facturas e impuestos** (P0 · L)
  - Una factura por cobro autorizado, numeración, período, IVA, PDF y email.
  - Evaluar facturación electrónica DIAN con proveedor (Alegra/Siigo/Factus) si es obligatoria para tu caso.
- [ ] **F6-08 · Checkout y gestión en el frontend** (P0 · L)
  - Selección de plan, redirect a MP, retorno success/pending/failure, historial, reintentar pago, cancelar/reactivar y avisos de estado.
- [ ] **F6-09 · Emails transaccionales** (P0 · M)
  - Bienvenida, trial por vencer, pago aprobado, pago fallido, cancelación y recibo.
- [ ] **F6-10 · Pruebas de sandbox** (P0 · M)
  - Ciclo completo, tarjeta rechazada, 3DS, reintento, cancelación, reembolso, webhook duplicado y firma inválida.
- [ ] **F6-11 · Go-live de cobros** (P0 · M)
  - Credenciales productivas, secreto de webhook, alertas de pagos fallidos, reporte de conciliación y runbook de soporte.

**Salida de fase:** un negocio paga su mensualidad con Mercado Pago, el plan se activa/renueva solo y un pago fallido se gestiona sin intervención manual.

---

### Fase 7 — Lanzamiento y crecimiento (continuo)

- [ ] **F7-01 · Analítica de producto** (P1)
  - PostHog/GA4 con consentimiento: registro → primera venta → activación → pago; retención y churn.
- [ ] **F7-02 · Soporte y ayuda** (P1)
  - Centro de ayuda, chat/WhatsApp, macros y onboarding asistido para los primeros 20 clientes.
- [ ] **F7-03 · Adquisición** (P1)
  - SEO, landing por vertical (retail, belleza, restaurante, minimarket), contenido y alianzas con contadores/distribuidores.
- [ ] **F7-04 · Precios y retención** (P1)
  - Experimentos de precio, descuento anual, referidos y encuestas de churn/NPS.
- [ ] **F7-05 · Mobile nativo** (P2)
  - Solo si la PWA demuestra ser insuficiente; no antes.

---

## 4. Quick wins de esta semana (si quieres empezar ya)

1. Montar CI con build + typecheck + tests base. **(F0-01/02)**
2. Validación de configuración y CORS estricto en producción. **(F0-07, F1-10)**
3. Aplicar vencimiento de trial y límite de productos en el backend. **(F2-03/04)**
4. Rate limiting en login/registro. **(F1-07)**
5. Actualizar el paquete con vulnerabilidad conocida. **(F0-05)**
6. Exigir firma de WhatsApp en producción y deduplicar mensajes. **(F3-11)**
7. Crear el esqueleto del panel superadmin (solo lectura). **(F2-01)**
8. Agregar alcance por sede a consultas de ventas/caja/reportes. **(F3-02)**
9. Escribir el documento de decisión de stock por sede. **(F3-01)**
10. Publicar landing + precios + términos/privacidad. **(F2-11/12)**

---

## 5. Decisiones que necesito de ti

1. **Mercado inicial y moneda:** solo Colombia/COP por ahora; los precios de plataforma se guardan en COP.
2. **Precios (definidos en COP):** Starter gratis; Growth $39.900/mes ($399.000/año); Business $89.900/mes ($899.000/año). Pendiente validar con contador si IVA incluido.
3. **Proveedor de email:** recomiendo Resend por simplicidad y precio.
4. **Presupuesto mensual de infraestructura:** mínimo realista ~USD 30–80/mes (API paga + PostgreSQL gestionado + email + monitoreo).
5. **Superadmin:** ¿serás solo tú o habrá un usuario de soporte separado?
6. **Facturación electrónica DIAN:** ¿tus clientes te piden factura? Validar con contador.
7. **Dominio y marca:** ¿`nexcomerce.com`/`.co`? ¿Se queda el nombre actual?

---

## 6. Qué NO hacer todavía

- Microservicios, Kubernetes o multi-región.
- App móvil nativa (la PWA ya cubre).
- Pasarela de pagos propia o guardar tarjetas.
- Contabilidad completa o facturación electrónica casera.
- Reescribir el frontend o el backend “porque sí”.
- Abrir registro masivo antes de tener email, trial, límites y soporte.

---

## 7. Definition of Done para cada tarea

- Código en PR con descripción y capturas si es UI.
- Tests automatizados del caso feliz y de los errores.
- Permisos y aislamiento por tenant/sede verificados.
- Logs y auditoría de acciones sensibles.
- Documentación actualizada si cambia configuración o despliegue.
- Funciona en staging antes de producción.
- Métrica o alerta si la tarea puede fallar en silencio (pagos, emails, webhooks, jobs).
