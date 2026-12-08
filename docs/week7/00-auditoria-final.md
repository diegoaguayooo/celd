# Auditoría final del Day 7: AC-01 a AC-16, casos de uso y releases

**Grupo 1** · Profile A · SRS v1.1.1 · Audita: Luis (con Claude Code), revisan Fernando (QA) y Diego (PM) · 6 dic 2026

> Regla: aquí no se marca nada como Pass sin una corrida real con su SHA. Lo que no está verificado se dice. La fuente de verdad sigue siendo [`docs/rtm.md`](../rtm.md); este documento lo audita contra el texto del SRS §8.

## 1. Evidencia que se usó

| Qué | Dónde | SHA | Resultado |
|---|---|---|---|
| CI del hardening final (PR #20) | [run 47379626427](https://github.com/diegoaguayooo/celd/actions/runs/47379626427) | `ae2badf` | API **147/147** (PostgreSQL 16 en Testcontainers) · Vitest **25/25** · E2E **10/10** en Chromium · PERF-01 cumple · imagen Docker y scripts `run-local` en verde |
| CI de `main` del release del Day 6 | [run 47000714319](https://github.com/diegoaguayooo/celd/actions/runs/47000714319) | `de8b944` | API 140/140 · Vitest 24/24 · E2E 10/10 |
| DEP-01 en producción (release del Day 6) | [`week5/03-pruebas-y-evidencia.md`](../week5/03-pruebas-y-evidencia.md#dep-01-verificación-del-despliegue-en-producción-ac-15) | `de8b944` | E2E 10/10 contra https://celd-grupo1.vercel.app, persistencia y SHA en `/api/version` |
| AC-14 (falla deliberada) | PR #7: [rojo 46554342336](https://github.com/diegoaguayooo/celd/actions/runs/46554342336) → [verde 46555418421](https://github.com/diegoaguayooo/celd/actions/runs/46555418421) | `a95bd86` → `418f20b` | Rojo con 8/138 fallas y verde tras el revert |
| CI de `main` del **release final después del feedback** | [run 47948582805](https://github.com/diegoaguayooo/celd/actions/runs/47948582805) | `683e8b3` | API **221/221** · Vitest **25/25** · E2E **10/10** · clon limpio en verde |
| DEP-01 del **release final después del feedback** | [`week5/03-pruebas-y-evidencia.md`](../week5/03-pruebas-y-evidencia.md#dep-01-verificación-del-despliegue-en-producción-ac-15) | `683e8b3` | E2E 10/10, CR-01 y CR-02 en vivo, límite de login sin alternar y no falsificable |
| CI de `main` del release `7f44340` (antes del feedback) | [run 47730334470](https://github.com/diegoaguayooo/celd/actions/runs/47730334470) | `7f44340` | API **147/147** · Vitest **25/25** · E2E **10/10** · imagen y scripts en verde |
| DEP-01 del release `7f44340` | [`week5/03-pruebas-y-evidencia.md`](../week5/03-pruebas-y-evidencia.md#dep-01-verificación-del-despliegue-en-producción-ac-15) | `7f44340` | E2E 10/10 contra producción, 4 usuarios, persistencia, CORP/COOP, 429 en vivo |

## 2. Auditoría de cada criterio

Columna **"¿Fiel al proveedor?"**: indica si la prueba usa PostgreSQL real, no un doble. Nunca se usó InMemory ni SQLite (CLAUDE.md, H-03 del Day 1).

| AC | Qué pide el SRS (resumen) | Cómo se prueba | ¿Fiel al proveedor? | Estado | Lo que falta o hay que decir |
|---|---|---|---|---|---|
| AC-01 | Visitante lista, busca y ve disponibilidad sin sesión; sin resultados e item inexistente controlados | IT-CAT-01, IT-CAT-02, E2E-04 | Sí | **Pass** | — |
| AC-02 | Student y Staff entran y salen; credenciales malas rechazadas; sesión terminada no sirve | IT-AUT-01, IT-AUT-02 (cookie copiada antes del logout), IT-AUT-04, E2E-01 y E2E-02 en el navegador | Sí | **Pass** | El RTM decía "Pass (API)"; E2E-01 entra con Student y Staff y E2E-02 prueba la sesión cerrada en el navegador, así que se cita también la UI |
| AC-03 | Student reserva un item Available, ve `Reserved` y el item queda no disponible para otro | IT-RES-01, IT-RES-02, E2E-01, E2E-02 | Sí | **Pass** | CR-01 (límite por Student) está **apagado**: no cambia AC-03 |
| AC-04 | Dos reservas en competencia → como máximo una activa; la otra falla controlada | IT-RES-03 (10 en paralelo → 1 éxito y 9 × 409), IT-RES-03b (el índice parcial rechaza una 2ª fila insertada por SQL) | **Sí** (índice único parcial real) | **Pass** | — |
| AC-05 | Student lista las suyas y no puede ver ni cancelar las de otro | IT-RES-04 (404, sin revelar que existe) | Sí | **Pass** | — |
| AC-06 | Student cancela su `Reserved` → `Cancelled`, queda en historial, item Available | IT-RES-05, IT-RES-10, E2E-03 | Sí | **Pass** | — |
| AC-07 | Staff lista y registra pickup; Student y Visitor rechazados | IT-RES-06 (403/401), IT-RES-07, E2E-01 | Sí | **Pass** | — |
| AC-08 | Staff registra return; el item vuelve a estar disponible y se puede reservar | IT-RES-07, E2E-01 | Sí | **Pass** | — |
| AC-09 | Transiciones inválidas, repetidas o viejas → rechazo sin transición ni evento duplicado | UT-LIFE-01 (matriz estado × acción × rol), UT-LIFE-02, IT-RES-08, IT-RES-08b (carrera real cancel vs. pickup con `xmin`) | **Sí** (`xmin` real) | **Pass** | — |
| AC-10 | Cada creación y cambio tiene su evento con actor y hora; una falla forzada no deja nada a medias | IT-RES-09 (falla **en PostgreSQL** con `CHECK … NOT VALID`), IT-RES-10 | **Sí** (rollback real) | **Pass** | El plan del Day 1 (interceptor de EF Core) se descartó porque fallaba antes de mandar SQL (H-05) |
| AC-11 | Estados de carga, vacío y falla usables; acciones con teclado; errores controlados | IT-ERR-01, UT-UI-01, E2E-04, E2E-05, A11Y-01/02/03 | — | **Pass** | Sin prueba con lector de pantalla real (VoiceOver/NVDA) |
| AC-12 | Pruebas unit, integración, negativas y E2E ejecutadas y ligadas a IDs; resultados con revisión y entorno | CI-01: artefactos `server-test-results-<sha>` y `e2e-report-<sha>` por run | — | **Pass** | — |
| AC-13 | Un revisor sigue el README para instalar, sembrar, correr y probar sin el chat de IA; docs y ADRs al día | DOC-01 (Fernando, clon limpio de `ab5facb`) · clon limpio del Day 7 (§5) | — | **Pass, con salvedad** | El DOC-01 humano fue sobre `ab5facb`; el del Day 7 lo hizo Claude, no una persona. No hay registro paso a paso con capturas |
| AC-14 | CI falla con un check roto a propósito y pasa al arreglarlo | CI-02 en el PR #7 | — | **Pass** | Sin *branch protection*: un merge con CI rojo depende de la disciplina del equipo |
| AC-15 | El release desplegado dice su SHA y pasa un recorrido **con testigo** de login, reserva, pickup, return y persistencia | DEP-01 automatizado en cada release + testigo (Jeffrey) | Sí (Supabase real) | **Pass, con salvedad** | El testigo fue sobre `ba4e951`; los releases siguientes se verificaron con DEP-01 automatizado. **Plan:** la demo del Day 7 sobre el release final sirve de recorrido con testigo (el profesor) |
| AC-16 | Corrida documentada de 50 items / 100 historiales dentro de 2 s | PERF-01 in-process y por HTTP en cada CI | Sí | **Pass** | Máximo en el run del PR #20: muy por debajo de 2 s. La cifra local es de `650b26b` |

**Resultado: 16 de 16 AC en Pass, reconfirmados en el CI de `main` y en DEP-01 del release final `683e8b3`**, más AC-17 y AC-18 de los CR aprobados (SRS v1.2), dos de ellos con salvedades que se dicen en la presentación (AC-13 y AC-15). **Ninguno** está fallido ni bloqueado.

## 3. Los cinco casos de uso, de punta a punta

| Caso de uso | Camino feliz | Caminos de falla que importan | Pruebas | En producción |
|---|---|---|---|---|
| UC-001 Buscar equipo | Lista, búsqueda sin mayúsculas, filtro, detalle | Sin resultados; item inexistente (404); API caída (texto + Reintentar) | IT-CAT-01/02, E2E-04, E2E-06 | Sí (DEP-01) |
| UC-002 Reservar | `Reserved` + evento; aparece en Mis reservas | Item ocupado (409); carrera (1 gana); respuesta perdida (la SPA verifica); Staff no reserva (403); 429 por abuso | IT-RES-01/02/03/03b, IT-SEC-07b, E2E-01/02/05 | Sí |
| UC-003 Ver y cancelar las mías | Lista propia, historial, cancelar | Reserva ajena (404); cancelar dos veces (409) | IT-RES-04/05/08, E2E-03 | Sí |
| UC-004 Registrar pickup | `Reserved → CheckedOut` | Student o Visitor (403/401); pickup repetido o con pantalla vieja (409); carrera con cancel (xmin) | IT-RES-06/07/08/08b, E2E-01 | Sí |
| UC-005 Registrar return | `CheckedOut → Returned`, el item se libera | Return sin pickup (409); falla de BD a mitad (nada se guarda) | IT-RES-07/08/09, E2E-01 | Sí |

## 4. Release del Day 6 contra release final

| | Day 6 (`de8b944`) | Final (`7f44340`) |
|---|---|---|
| Pruebas del API | 140 | **147** (+IT-SEC-07, 07b, 08, 09, IT-RES-12, 12b, UT-CFG-02) |
| Vitest | 24 | **25** (+429 `rate-limited`) |
| E2E | 10 | 10 (ninguna cambió) |
| Login | Usuario inexistente respondía en 1.3 ms y uno real en 47.6 ms: se podía saber quién existe | Mismo trabajo PBKDF2 siempre: 47.4 vs 47.6 ms (H6-14) |
| Fuerza bruta | Sin límite | 20 logins/min por IP y 30 reservas/min por usuario → 429 con `Retry-After` (H6-15) |
| Sesión robada | Se renovaba para siempre si se seguía usando | Vida máxima de 8 h (H6-16) |
| Contraseña demo débil en producción | Arrancaba igual | El API no arranca (< 12 caracteres) |
| Cabeceras | HSTS, CSP, `nosniff`, `DENY`, `no-store` | + CORP y COOP `same-origin` |
| Contrato de errores | 6 tipos | 7: se agrega `rate-limited` (ADR-004) |
| Límite por Student / vencimiento | No existen | CR-01 implementado y **apagado**; CR-02 propuesto (fuera de alcance del SRS) |
| Defecto de trazabilidad | — | El ID IT-RES-11 estaba repetido (DELETE y CR-01): las de CR-01 pasan a IT-RES-12/12b (H7-01) |

## 5. Reproducibilidad (clon limpio del Day 7)

La guía pide clonar y compilar en un entorno limpio antes de entregar. Resultado en [`01-arquitectura-y-mantenimiento.md`](01-arquitectura-y-mantenimiento.md#5-verificación-de-reproducibilidad-del-day-7) (sección 5).

## 6. Lo que no está verificado o depende de personas

| Tema | Estado | Quién |
|---|---|---|
| Sección B del Review Findings Log del Day 6 | Completada (D6-01 a D6-03); no se registró qué persona dijo cada punto | — |
| Respuesta del profesor a CR-01 y CR-02 (y a Q-04) | Sin respuesta registrada | Diego lo pregunta |
| Rotación de la contraseña de la BD en Supabase (H5-11) | Sin confirmar | Dueño del proyecto Supabase |
| *Branch protection* en `main` | No activada | Diego (admin del repo) |
| `ReservationMapping` como tercer helper (H-07) | Propuesto, sin aprobación del equipo | Equipo |
| Prueba con lector de pantalla | No hecha | Fernando |
| Recorrido con testigo sobre el release final | Planeado para la demo | Equipo, con el profesor |
| Si el límite de login separa por IP real detrás de Vercel (H7-08) | Falsificar `X-Forwarded-For` no lo salta; falta probar desde 2 redes | Equipo, antes de la demo |
