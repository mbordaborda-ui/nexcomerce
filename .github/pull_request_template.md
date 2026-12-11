<!--
Título: <tipo>(<área>): <resumen corto>
Ejemplo: feat(auth): invitaciones de equipo con enlace de un solo uso
-->

## Qué cambia

<!-- Explica el problema y la solución en 2-4 líneas. -->

## Tipo de cambio

- [ ] Corrección de bug
- [ ] Nueva funcionalidad
- [ ] Refactor sin cambio de comportamiento
- [ ] Documentación / CI / infraestructura
- [ ] Cambio de seguridad (descríbelo abajo)

## Cómo probarlo

<!-- Pasos concretos para revisar el cambio. -->

1.
2.
3.

## Checklist

- [ ] `dotnet build NexComerce.slnx` sin errores ni advertencias.
- [ ] `dotnet test NexComerce.slnx` pasa.
- [ ] `npm run typecheck` y `npm run build` pasan en `frontend/`.
- [ ] El aislamiento por negocio y por sede sigue intacto (tests o revisión manual).
- [ ] No hay secretos, credenciales ni datos reales en el diff.
- [ ] Documentación actualizada si cambia configuración, endpoints o despliegue.

## Riesgos y rollback

<!-- ¿Qué puede fallar? ¿Cómo se revierte? -->
