# Contribuir

Gracias por mejorar NexComerce. Este documento resume el flujo de trabajo, las convenciones y lo que se espera antes de abrir un pull request.

## Requisitos

- .NET SDK **10.0.400** (`global.json`).
- Node.js **24** (`.nvmrc`) y npm 10+.
- PostgreSQL 16 solo si vas a probar migraciones/SQL real (Docker opcional).

## Puesta en marcha

```bash
dotnet restore NexComerce.slnx
dotnet build NexComerce.slnx

cd frontend
npm ci
npm run dev
```

Backend en `http://localhost:5150`, frontend en `http://localhost:5173`. La base InMemory se siembra automáticamente en desarrollo.

> En equipos con Windows Smart App Control, `dotnet run` y `dotnet test` pueden fallar con `0x800711C7` al cargar DLL sin firma. Usa CI, WSL2/Linux o un contenedor. Ver [`docs/RUNBOOK.md`](./docs/RUNBOOK.md).

## Flujo de ramas

- `main` siempre desplegable. No se hace push directo.
- Ramas cortas desde `main`:
  - `feat/<tema>` — funcionalidad.
  - `fix/<tema>` — corrección.
  - `chore/<tema>` — infraestructura, dependencias, docs.
  - `security/<tema>` — cambios sensibles de seguridad.
- Un PR = un tema revisable. Evita mezclar refactors masivos con cambios funcionales.
- Rebase o merge de `main` antes de pedir revisión; resuelve conflictos en tu rama.

## Commits

Usamos [Conventional Commits](https://www.conventionalcommits.org/) en español, con alcance cuando aporte claridad:

```
<tipo>(<área>): <resumen en imperativo>

<cuerpo opcional: por qué, no qué>

<footer opcional: refs, breaking changes>
```

Tipos: `feat`, `fix`, `docs`, `test`, `refactor`, `perf`, `chore`, `ci`, `build`, `security`.

Ejemplos:

```
feat(auth): invitar al equipo con enlace de un solo uso
fix(api): revocar sesiones al desactivar un usuario
docs(ops): documentar rotación de secretos
test(tenant): cubrir aislamiento de invitaciones entre negocios
```

Reglas:

- Un commit debe compilar y dejar el árbol coherente.
- No incluyas secretos, `.env`, `bin/`, `obj/`, `node_modules/` ni `dist/`.
- No reescribas historia de una rama ya compartida sin avisar.

## Qué revisar antes de abrir el PR

Ejecuta localmente (o deja que CI lo haga):

```bash
dotnet build NexComerce.slnx -warnaserror
dotnet test NexComerce.slnx

cd frontend
npm run typecheck
npm run build
```

Checklist:

- [ ] El cambio está cubierto por tests cuando toca lógica de negocio, auth o aislamiento.
- [ ] No hay advertencias nuevas de compilación.
- [ ] El aislamiento por negocio y sede sigue intacto.
- [ ] Los endpoints nuevos validan permisos y datos de entrada.
- [ ] No se registran contraseñas, tokens ni datos personales en logs.
- [ ] La documentación (`docs/`, `README.md`, `ROADMAP.md`) se actualizó si cambió configuración, endpoints o flujo.
- [ ] El PR describe cómo probarlo y su riesgo/rollback.

## Convenciones de código

### Backend

- Minimal APIs; agrupa endpoints por módulo y usa `.RequireAuthorization()` / `.RequirePermission(...)`.
- DTOs en `Contracts/Dtos.cs`; no expongas entidades de EF directamente.
- Validación con `Guard` y errores con `ApiException` (`ProblemDetails` uniforme).
- Toda entidad de negocio debe ser `ITenantScoped` y llevar `TenantId`.
- No uses `IgnoreQueryFilters()` salvo en auth/seed/webhooks, y justifícalo con un comentario.
- Mantén el estilo existente (archivos `sealed`, DI por constructor, nombres en inglés en código y textos de UI en español).
- Nunca devuelvas `PasswordHash`, tokens ni secretos en un DTO.

### Frontend

- React 19 + TypeScript estricto; sin `any` innecesario.
- Datos del servidor con TanStack Query; invalida las claves afectadas tras mutaciones.
- El access token solo vive en memoria (`lib/api.ts`). No uses `localStorage` para sesión.
- Reutiliza los componentes de `components/ui` y los tokens visuales existentes.
- Textos de interfaz en español, mobile-first.
- Maneja errores con `ApiError.message` y muestra feedback con `useToast`.

### Base de datos

- Cambios de esquema siempre con migración de EF Core.
- Revisa el SQL y el `Down`; no edites migraciones ya aplicadas en producción.
- Añade índices para búsquedas por tenant/correo/token cuando corresponda.
- Los filtros globales y las relaciones deben seguir el patrón de `AppDbContext`.

### Tests

- Integración con `WebApplicationFactory` y base InMemory aislada.
- Cubre el camino feliz y los casos de seguridad: sin sesión, otro tenant, token usado/expirado, permisos insuficientes.
- Los tests no deben depender del orden de ejecución ni compartir estado.
- No llames a servicios externos reales: usa `Email:Provider=Log` y dobles de prueba.

## Documentación

- `README.md`: visión general, inicio rápido, variables principales.
- `docs/ARCHITECTURE.md`: capas, tenancy y pipeline.
- `docs/AUTH.md`: sesiones, contraseñas, invitaciones y correo.
- `docs/ENVIRONMENTS.md`: configuración local/CI/producción.
- `docs/RUNBOOK.md`: operación e incidentes.
- `ROADMAP.md`: prioridades del producto.

Si agregas una variable de configuración, actualiza `appsettings.json`, `.env.example`, `render.yaml` (si aplica) y `docs/ENVIRONMENTS.md`.

## Seguridad

- Reporta vulnerabilidades en privado; no abras un issue público con detalles explotables.
- Los cambios de autenticación, cookies, CSRF, permisos o aislamiento requieren revisión adicional y tests.
- No incluyas datos reales de negocios en tests, capturas o logs.
- Ante duda, elige la opción más restrictiva y documenta la decisión en el PR.
