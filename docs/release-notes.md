# Release notes de CELD

Cada release en producción (https://celd-grupo1.vercel.app) se identifica por el SHA que devuelve [`/api/version`](https://celd-grupo1.vercel.app/api/version). Cómo desplegar, verificar (DEP-01) y hacer rollback: [`docs/operaciones.md`](operaciones.md). Evidencia de cada verificación: [`docs/week5/03-pruebas-y-evidencia.md`](week5/03-pruebas-y-evidencia.md) y [`docs/rtm.md`](rtm.md).

## `683e8b3` (7 dic 2026, 23:55 UTC): release final del Day 7, merge del PR #26

**Estado:** en producción. CI de `main`: [run 47948582805](https://github.com/diegoaguayooo/celd/actions/runs/47948582805) (API **221/221**, Vitest **25/25**, E2E **10/10**). Clon limpio en una máquina nueva: [run 47948582800](https://github.com/diegoaguayooo/celd/actions/runs/47948582800) (registro en `docs/week7/evidencia/clon-limpio-683e8b3.md`). DEP-01 contra producción: E2E **10/10**, 4 usuarios, CR-01 y CR-02 verificados en vivo y el límite de login probado ([evidencia](week5/03-pruebas-y-evidencia.md#dep-01-verificación-del-despliegue-en-producción-ac-15)).

Responde al feedback del profesor al Day 6 (PRs #22 a #26):
- **CR-01 y CR-02 aprobados por el profesor y encendidos** (SRS v1.2, [cambios](srs/CELD-SRS-v1.2-cambios.md), ADR-007): cupo de 3 reservas activas por Student, vencimiento a las 48 h sin recoger (evento `Expired` del sistema) y devolución a los 7 días con aviso "Atrasado".
- **Límite de intentos compartido** por todas las instancias, con el contador en PostgreSQL (ADR-006, corrige H7-09). Los logins correctos no gastan el límite. La IP del cliente sale de `x-vercel-forwarded-for` (`RateLimiting__ClientIpHeader`, H7-10).
- **Log de seguridad** de cada 429, con huellas SHA-256 de las cabeceras de IP: nunca la IP.
- **Filtro de propiedad único** `CurrentUser.OwnedBy` (ADR-005), con IT-SEC-10 y UT-ARCH-01.
- **Despliegue continuo** con DEP-01 automático y rollback (falta que el dueño configure los secretos), **clon limpio con registro paso a paso**, **ensayo de respaldo de producción** automatizado y **monitoreo de abuso** (solo lectura).

**Variables nuevas en producción:** `Reservations__MaxActivePerStudent=3`, `Reservations__PickupWindowHours=48`, `Reservations__LoanDays=7`, `RateLimiting__ClientIpHeader=x-vercel-forwarded-for`.

**Rollback:** las migraciones `ThrottleCounters` y `ReservationDeadlines` solo agregan una tabla y columnas nulas, así que el código anterior funciona sobre este esquema. Para volver al comportamiento de la v1.1.1 sin redesplegar código, las tres variables `Reservations__*` se ponen en `0`.

**Releases intermedios del mismo día:** `86bd138` (PR #24, CRs encendidos; DEP-01 10/10) y `ce07026` (PR #25, cabecera de IP). Se reemplazaron por `683e8b3`.

## `7f44340` (7 dic 2026 UTC): release del Day 7 antes del feedback, merge del PR #20

**Estado:** en producción desde las 01:46 UTC del 7 dic 2026 (6 dic en hora de PR). CI de `main`: [run 47730334470](https://github.com/diegoaguayooo/celd/actions/runs/47730334470) (API 147/147, Vitest 25/25, E2E 10/10). DEP-01: E2E 10/10 contra producción, 4 usuarios, persistencia y 429 en vivo ([evidencia](week5/03-pruebas-y-evidencia.md#dep-01-verificación-del-despliegue-en-producción-ac-15)).

**Seguridad (ADR-004, hallazgos H6-14 a H6-16):**
- El login tarda lo mismo exista o no el usuario: ya no se puede saber quién tiene cuenta midiendo tiempos (antes 47.6 ms contra 1.3 ms; ahora 47.4 contra 47.6 ms).
- Límite de intentos: login 20 por minuto por IP y crear reservas 30 por minuto por usuario. Al pasarse, responde **429** con `type: "rate-limited"` y `Retry-After`.
- La sesión vence a las 8 h aunque se siga usando. **Al desplegar, las sesiones abiertas piden login una vez.**
- En producción el API no arranca si una contraseña demo tiene menos de 12 caracteres.
- Cabeceras `Cross-Origin-Resource-Policy` y `Cross-Origin-Opener-Policy: same-origin`.

**Reglas de negocio:**
- **CR-01** (límite de reservas activas por Student) implementado y **apagado** (`Reservations__MaxActivePerStudent=0`). El comportamiento es el del SRS v1.1.1.
- **CR-02** (plazo de recogida y fecha de devolución) solo propuesto: el SRS lo deja fuera de alcance.

**Pruebas:** API 147 (+7), Vitest 25 (+1), E2E 10. CI del PR: [run 47379626427](https://github.com/diegoaguayooo/celd/actions/runs/47379626427); CI de `main`: [run 47730334470](https://github.com/diegoaguayooo/celd/actions/runs/47730334470).

**Documentación:** auditoría final de AC-01 a AC-16, arquitectura original contra final, registro de IA, hallazgos del Day 7 (`docs/week7/`) y deck del Day 7.

**Variables nuevas (todas opcionales, con valor por defecto):** `RateLimiting__LoginPerMinute` (20), `RateLimiting__ReservationsPerMinute` (30), `Auth__AbsoluteSessionMinutes` (480), `Reservations__MaxActivePerStudent` (0).

## `de8b944` (3 dic 2026 UTC), merge del PR #18

- Corrección de H6-13: una búsqueda en vivo atrasada deshacía el clic al detalle de un item. Prueba de regresión E2E-06.
- CI de `main`: [run 47000714319](https://github.com/diegoaguayooo/celd/actions/runs/47000714319) (API 140/140, Vitest 24/24, E2E 10/10). DEP-01 en producción: 10/10.

## `c328c9f` (2 dic 2026), merge del PR #17

- Modo accesible (botón arriba a la derecha) y paleta navy con contraste AA/AAA (PR #15, H6-11).
- Student opcional `bruckman`, creado por seed solo si existe su variable (PR #17).
- CI de `main`: [run 46992248838](https://github.com/diegoaguayooo/celd/actions/runs/46992248838). DEP-01: E2E 8/8.

## `fbcf4cc` (2 dic 2026), release de cierre del Day 6

- Contraseñas demo nuevas de 4 palabras + 2 dígitos (H6-09), con `Seed:ResetPasswords` que rota el `SecurityStamp`.
- Corrección de la prueba `openItem` (H6-10).
- CI: [run 46693183844](https://github.com/diegoaguayooo/celd/actions/runs/46693183844) (139/139). DEP-01: E2E 6/6.

## `ba4e951` (1 dic 2026), primer release desde `main`, merge del PR #8

- Pruebas de UI y de accesibilidad automatizadas (E2E-04, E2E-05, A11Y-01), plantilla `.env.example` y ensayo de restauración.
- CI: [run 46558414740](https://github.com/diegoaguayooo/celd/actions/runs/46558414740). DEP-01: E2E 6/6. **Recorrido con testigo de AC-15** sobre este release.

## `8ffcbe8` (30 nov – 1 dic 2026), Day 5, cabeza del PR #6

- Primer despliegue en Vercel + Supabase (ADR-002): migraciones (ADR-003), health/version, cabeceras, Data Protection compartida (H5-09), transaction pooler (H5-10).
- Se reemplazó por `ba4e951` porque un release debe ser un commit de `main` (H6-07).

## Rollback

Volver a desplegar el SHA anterior con la CLI (`docs/operaciones.md` §5). Ninguna migración de estos releases borra columnas, así que el esquema nuevo es compatible con el código anterior.
