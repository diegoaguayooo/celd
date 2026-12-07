# Review Findings Log del Day 7 (revisión final antes de la defensa)

**Grupo 1** · Revisa: Luis con Claude Code · Confirman: Fernando (QA) y Diego (PM) · Base: rama `week6/hardening-limites` (PR #20) sobre `main` `6b322b6`; producción en `de8b944`

> Igual que en las semanas anteriores: cada hallazgo tiene evidencia y nada se marca cerrado sin ella. Los hallazgos de seguridad del Day 6/7 (H6-14 a H6-18) están en [`week6/00-hallazgos-day6.md`](../week6/00-hallazgos-day6.md) y en la [revisión de vacíos](../week6/04-revision-vacios.md).

## A. Hallazgos

| # | Hallazgo | Evidencia | Requisito | Severidad | Acción | Estado |
|---|---|---|---|---|---|---|
| H7-01 | **ID de prueba duplicado:** IT-RES-11 era a la vez "no existe DELETE" (BR-RES-008) y "límite CR-01". Lo introdujo la IA en el PR #20 | Catálogo del RTM, `ReservationFlowTests.cs:207` y `HardeningTests.cs:88` | NFR-TRC-001 | Media | Las de CR-01 pasan a **IT-RES-12** e **IT-RES-12b** en código, RTM, ADR-004, CR y log | Cerrado (PR #20, en producción en `7f44340`) |
| H7-02 | **En la Mac de Luis no corre .NET:** el SDK es x64 y Rosetta no está activo (`bad CPU type in executable`). Si la demo de pruebas fuera local, fallaría | Clon limpio del Day 7 ([arquitectura §5](01-arquitectura-y-mantenimiento.md#5-verificación-de-reproducibilidad-del-day-7)) | AC-13 (operativo) | Media | Para la demo, mostrar las pruebas en el **run de CI** (no dependen de la máquina). Para correrlas local: instalar Rosetta (`softwareupdate --install-rosetta`) o el .NET 8 SDK para Apple Silicon | Abierto (lo resuelve Luis en su máquina) |
| H7-03 | AC-02 decía "Pass (API)", pero E2E-01 (entrar con Student y Staff) y E2E-02 (sesión cerrada) ya lo prueban en el navegador | `e2e/tests/lending-flow.spec.ts` | AC-02, NFR-TRC-001 | Baja | RTM: AC-02 cita también E2E-01 y E2E-02 | Cerrado (PR #20, en producción en `7f44340`) |
| H7-04 | La guía del Day 7 pide registros de interacción con IA y *release notes*; no existían como documento | Guía Day 7, entregable 1 y pregunta 7 | NFR-DOC-001 | Media | [`02-registro-ia.md`](02-registro-ia.md) (9 casos con evidencia) y [`release-notes.md`](../release-notes.md) | Cerrado (PR #20, en producción en `7f44340`) |
| H7-05 | El README apuntaba al deck del Day 6 y no decía cuál es el release final | `README.md` línea 17 | NFR-DOC-001 | Baja | README con el deck del Day 7, *release notes* y docs del Day 7 | Cerrado (PR #20, en producción en `7f44340`) |
| H7-06 | El recorrido **con testigo** de AC-15 fue sobre `ba4e951`; los releases siguientes solo con DEP-01 automatizado | RTM AC-15 | AC-15, NFR-DEP-001 | Baja | La demo del Day 7 sobre el release final, frente al profesor, repite el recorrido (login, reservar, pickup, return, persistencia, SHA) | Planeado para la presentación |
| H7-07 | El RTM tenía NFR-TRC-001 "En progreso: falta la revisión final del Day 7" | `docs/rtm.md` | NFR-TRC-001 | Baja | Revisión hecha ([auditoría](00-auditoria-final.md)); CI de `main` y DEP-01 sobre `7f44340` en verde | **Cerrado:** NFR-TRC-001 en Pass (`7f44340`) |
| H7-08 | **Sin verificar en producción: qué IP ve el límite de login detrás de Vercel.** El API toma la IP de `X-Forwarded-For` (`ASPNETCORE_FORWARDEDHEADERS_ENABLED`). Se comprobó que falsificar esa cabecera **no** salta el límite (3 IPs inventadas → 429). No se pudo comprobar desde una sola red que dos personas en redes distintas tengan contadores separados: si el proxy de Vercel colapsara todo en una IP, el límite de 20/min sería global | DEP-01 de `7f44340` | NFR-SEC-001, ADR-004 | Media | Prueba de 2 minutos con otra red: Luis corre `scripts/demo-rate-limit.sh` hasta el 429 y, en ese minuto, otra persona desde su celular con datos móviles inicia sesión. Si recibe 429, el contador es global: subir `RateLimiting__LoginPerMinute` en Vercel o particionar por la cabecera propia de Vercel (ADR nuevo) | Abierto: lo prueba el equipo antes de la demo |

## B. Recomendaciones del Day 6 y de la revisión: qué se hizo con cada una

| Recomendación | Decisión | Razón | Evidencia |
|---|---|---|---|
| Limitar intentos de login (riesgo aceptado en el Day 6) | **Implementada** | Ya existía la decisión de contrato (`rate-limited`, ADR-004) | IT-SEC-07, en vivo 21.º intento → 429 |
| Login sin diferencia de tiempos | **Implementada** | Barata y cierra la enumeración de usuarios | Medición 47.4 vs 47.6 ms |
| Vida máxima de la sesión | **Implementada** | Una cookie robada ya no vale para siempre | IT-SEC-08 |
| Límite de reservas por Student | **Implementada y apagada (CR-01)** | Encenderla cambia AC-03: necesita al profesor | IT-RES-12/12b |
| Vencimiento de reservas | **Diferida (CR-02)** | Fuera de alcance (§1.2) y necesita una transición nueva | CR-02 |
| Bloquear la cuenta tras N fallos | **Rechazada** | Cualquiera podría bloquear a otra persona a propósito | ADR-004, alternativas |
| Límite distribuido (Redis) | **Rechazada por ahora** | Otro servicio para un tráfico que no lo necesita | ADR-004 |
| Paginar en el servidor | **Diferida** | Cambia el contrato; el límite de creación acota el crecimiento | Revisión de vacíos §4 |
| Fijar GitHub Actions por SHA | **Rechazada por ahora** | Sin Dependabot es difícil de mantener | Log del Day 6, sección C |
| *Branch protection* y deploy automático | **Pendiente de un admin** | Requiere permisos que solo tiene Diego y los secretos de Vercel | README §12 |

## C. Verificación de que no hubo regresiones

- El CI del PR #20 corre **todas** las pruebas anteriores (140 del API, 24 Vitest, 10 E2E) más las nuevas: [run 47379626427](https://github.com/diegoaguayooo/celd/actions/runs/47379626427), **147/147**, **25/25**, **10/10**.
- Las 10 E2E siguen sin cambios: el límite de 20 logins por minuto no las afecta (CI y local).
- Con CR-01 apagado, IT-RES-12 comprueba que **no hay límite**, es decir, el comportamiento del SRS v1.1.1.
- CI de `main` sobre el merge `7f44340`: [run 47730334470](https://github.com/diegoaguayooo/celd/actions/runs/47730334470), 147/147, 25/25, 10/10. DEP-01 en producción: E2E 10/10, persistencia intacta (9 Returned, 37 Cancelled).
