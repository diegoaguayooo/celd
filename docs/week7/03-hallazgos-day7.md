# Review Findings Log del Day 7 (revisión final antes de la defensa)

**Grupo 1** · Revisa: Luis con Claude Code · Confirman: Fernando (QA) y Diego (PM) · Base: PR #20 (release `7f44340`) y, desde la sección D, el feedback del profesor al Day 6 (PR #23)

> Igual que en las semanas anteriores: cada hallazgo tiene evidencia y nada se marca cerrado sin ella. Los hallazgos de seguridad del Day 6/7 (H6-14 a H6-18) están en [`week6/00-hallazgos-day6.md`](../week6/00-hallazgos-day6.md) y en la [revisión de vacíos](../week6/04-revision-vacios.md).

## A. Hallazgos

| # | Hallazgo | Evidencia | Requisito | Severidad | Acción | Estado |
|---|---|---|---|---|---|---|
| H7-01 | **ID de prueba duplicado:** IT-RES-11 era a la vez "no existe DELETE" (BR-RES-008) y "límite CR-01". Lo introdujo la IA en el PR #20 | Catálogo del RTM, `ReservationFlowTests.cs:207` y `HardeningTests.cs:88` | NFR-TRC-001 | Media | Las de CR-01 pasan a **IT-RES-12** e **IT-RES-12b** en código, RTM, ADR-004, CR y log | Cerrado (PR #20, en producción en `7f44340`) |
| H7-02 | **En la Mac de Luis no corre .NET:** el SDK es x64 y Rosetta no está activo (`bad CPU type in executable`). Si la demo de pruebas fuera local, fallaría | Clon limpio del Day 7 ([arquitectura §5](01-arquitectura-y-mantenimiento.md#5-verificación-de-reproducibilidad-del-day-7)) | AC-13 (operativo) | Media | Para la demo, mostrar las pruebas en el **run de CI** (no dependen de la máquina). Para correrlas local: instalar Rosetta (`softwareupdate --install-rosetta`) o el .NET 8 SDK para Apple Silicon | Abierto (lo resuelve Luis en su máquina) |
| H7-03 | AC-02 decía "Pass (API)", pero E2E-01 (entrar con Student y Staff) y E2E-02 (sesión cerrada) ya lo prueban en el navegador | `e2e/tests/lending-flow.spec.ts` | AC-02, NFR-TRC-001 | Baja | RTM: AC-02 cita también E2E-01 y E2E-02 | Cerrado (PR #20, en producción en `7f44340`) |
| H7-04 | La guía del Day 7 pide registros de interacción con IA y *release notes*; no existían como documento | Guía Day 7, entregable 1 y pregunta 7 | NFR-DOC-001 | Media | [`02-registro-ia.md`](02-registro-ia.md) (10 casos con evidencia) y [`release-notes.md`](../release-notes.md) | Cerrado (PR #20, en producción en `7f44340`) |
| H7-05 | El README apuntaba al deck del Day 6 y no decía cuál es el release final | `README.md` línea 17 | NFR-DOC-001 | Baja | README con el deck del Day 7, *release notes* y docs del Day 7 | Cerrado (PR #20, en producción en `7f44340`) |
| H7-06 | El recorrido **con testigo** de AC-15 fue sobre `ba4e951`; los releases siguientes solo con DEP-01 automatizado | RTM AC-15 | AC-15, NFR-DEP-001 | Baja | La demo del Day 7 sobre el release final, frente al profesor, repite el recorrido (login, reservar, pickup, return, persistencia, SHA) | Planeado para la presentación |
| H7-07 | El RTM tenía NFR-TRC-001 "En progreso: falta la revisión final del Day 7" | `docs/rtm.md` | NFR-TRC-001 | Baja | Revisión hecha ([auditoría](00-auditoria-final.md)); CI de `main` y DEP-01 sobre `7f44340` en verde | **Cerrado:** NFR-TRC-001 en Pass (`7f44340`) |
| H7-08 | **Sin verificar en producción: qué IP ve el límite de login detrás de Vercel.** El API toma la IP de `X-Forwarded-For` (`ASPNETCORE_FORWARDEDHEADERS_ENABLED`). Una prueba con la cabecera falsificada dio 429, pero **no es concluyente**: entonces cada instancia tenía su propio contador (H7-09). No se pudo comprobar desde una sola red que dos personas en redes distintas tengan contadores separados: si el proxy de Vercel colapsara todo en una IP, el límite de 20/min sería global | DEP-01 de `7f44340` | NFR-SEC-001, ADR-004 | Media | Prueba de 2 minutos con otra red: Luis corre `scripts/demo-rate-limit.sh` hasta el 429 y, en ese minuto, otra persona desde su celular con datos móviles inicia sesión. Si recibe 429, el contador es global: subir `RateLimiting__LoginPerMinute` en Vercel o particionar por la cabecera propia de Vercel (ADR nuevo) | Se vuelve a medir después de ADR-006: con un solo contador, la prueba IPv4 contra IPv6 (dos IPs de cliente desde la misma máquina) distingue si el límite es por IP real |
| H7-09 | **El límite de login contaba por instancia en producción.** 70 logins fallidos seguidos desde una IP alternaban 401 y 429 (`1:401 2:401 3:429 4:401 5:429…`): Vercel repartía las peticiones entre al menos dos instancias del API, cada una con su contador en memoria. Otra corrida de 22 intentos dio 401 en todos. ADR-004 lo tenía como riesgo; la medición mostró que el límite no era confiable | Corrida contra producción el 7 dic 2026, 18:49 UTC (`7f44340`) | FR-AUT-001, NFR-SEC-001 | **Alta** | [ADR-006](../adr/ADR-006-limite-de-intentos-compartido.md): contador en PostgreSQL compartido por todas las instancias; los logins correctos no gastan el límite. Pruebas IT-SEC-07c e IT-SEC-07d | Corregido en el PR #23; se cierra con su verificación en producción |
| H7-10 | **Detrás de Vercel, el límite de login contaba por proxy, no por cliente.** Con ADR-006 desplegado, IPv4 dio exactamente 20 × 401 y luego 429 (el contador ya era compartido), pero una conexión **IPv6** de la misma máquina también recibió 429: el API veía la IP de un proxy interno, así que todos los usuarios compartían el contador y un atacante podía bloquear el login de todos por hasta 60 s | Corrida contra producción `86bd138`, 7 dic 2026, 23:30 UTC | FR-AUT-001, NFR-SEC-001 | **Alta** | `RateLimiting__ClientIpHeader`: la IP sale de la cabecera que pone la plataforma; sin configurar, se ignora cualquier cabecera. Prueba IT-SEC-07e. Se verifica en producción con la misma prueba IPv4 contra IPv6 y con la cabecera falsificada | Corregido en el código; se cierra con la verificación en producción |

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

## D. Feedback del profesor al Day 6 (94/100): riesgo, control, verificación y estado

| # | Área del feedback | Riesgo | Prioridad | Control | Cómo se verifica | Estado |
|---|---|---|---|---|---|---|
| F-01 | **Despliegue continuo:** el job `deploy` estaba apagado por falta de secretos | Un release se publica a mano, sin la verificación posterior automática | Alta | El job `deploy` de `ci.yml` despliega el SHA de `main`, espera a que producción lo sirva, hace smoke, corre **DEP-01 automático** (E2E contra producción) y, si algo falla, **rollback automático**. La prueba E2E-02 cancela la reserva que crea, para no ensuciar producción | Un push a `main` que llega a verde sin nadie en medio; reporte `dep01-report-<sha>` | Código listo (PR #23). **Falta que Diego configure** variables y secretos (`docs/operaciones.md` §3) |
| F-02 | **Protección de `main`:** sin *branch protection* | Alguien mergea o hace push sin CI ni revisión | Alta | Regla en `main`: PR obligatorio con 1 aprobación, checks de CI obligatorios, sin push directo ni force push | Intentar un push directo a `main` → rechazado; un PR sin aprobación no se puede mergear | **Falta Diego** (solo el dueño puede); pasos en `docs/operaciones.md` §8 |
| F-03 | **Recuperación de desastres:** restauración ensayada solo en local | No saber si un respaldo de producción sirve | Alta | `scripts/ensayo-respaldo-produccion.sh`: `pg_dump` del schema `celd` → restauración en una BD nueva → compara conteos, huellas md5 por tabla y migraciones, y comprueba que el índice único sigue rechazando una 2.ª reserva activa. El informe no lleva datos de personas | Informe en `docs/week7/evidencia/` con "idéntica a producción" | Script probado en local. **Falta correrlo contra producción** con la URI de Supabase (la tiene el dueño del proyecto) |
| F-04 | **Throttling de autenticación:** documentar límites, respuestas y que no se bloquea a usuarios legítimos | Fuerza bruta; o, al revés, bloquear a la gente del campus | Alta | ADR-006: contador compartido; los logins correctos no cuentan; sin bloqueo de cuenta; 429 `rate-limited` con `Retry-After` | IT-SEC-07, 07b, **07c** (usuarios legítimos), **07d** (entre instancias) y medición en producción | Corregido en el PR #23 (además cerró **H7-09**) |
| F-05 | **Trazabilidad y evidencia:** el clon limpio no dejó registro paso a paso, y "todo verificado" era demasiado | No poder demostrar AC-13; afirmar más de lo probado | Media | `scripts/verificar-clon-limpio.sh` y el workflow **Clon limpio (DOC-01)**: clonan en una máquina nueva, siguen el README y guardan comandos, códigos de salida, salida, entorno y SHA. El RTM distingue "Pass" de "Pass con limitación" | Registro como artefacto del workflow y copia en `docs/week7/evidencia/` | Hecho en el PR #23 |
| F-06 | **Mantenibilidad:** el filtro de propiedad estaba repetido en el controller | Una acción nueva olvida el filtro y expone reservas ajenas | Media | ADR-005: `CurrentUser.OwnedBy(User)` como único filtro | **IT-SEC-10** (matriz de propiedad por HTTP) y **UT-ARCH-01** (ninguna consulta salta el filtro) | Hecho en el PR #23 |

## E. Abuso de las reglas de negocio (pedido del Day 6)

Sin cambiar el SRS aprobado: lo que cambia una regla va como Change Request y espera al profesor.

| Escenario | Riesgo hoy | Prioridad | Control que ya existe | Control propuesto (necesita aprobación) | Cómo se vigila sin cambiar reglas | Decisión |
|---|---|---|---|---|---|---|
| Un Student **acapara** equipo con reservas sin límite | Todo el catálogo bloqueado por una persona | Alta | Límite de **30 creaciones por minuto** por usuario (frena el script, no al acaparamiento lento) | **CR-01:** cupo de 3 reservas activas. Código listo y **apagado**; probado con IT-RES-12/12b | Consulta 1 de `scripts/monitoreo-abuso.sql` (Students con 3 o más activas) | Riesgo aceptado hasta que el profesor apruebe CR-01 |
| **Reservar y cancelar en bucle** | Filas e historial que no se borran (BR-RES-008); ruido para el personal | Media | Límite de 30 creaciones por minuto, compartido entre instancias (ADR-006) | Si el monitoreo lo muestra: un límite por hora (sería otro CR, porque el SRS no limita cancelaciones) | Consulta 2 (5 o más cancelaciones en 24 h) | Riesgo aceptado con monitoreo |
| **No recoger** lo reservado | El item queda bloqueado para siempre | Alta | Ninguno en el SRS v1.1.1 (§1.2 deja fuera los vencimientos) | **CR-02:** vence a las 48 h sin recoger (transición del sistema; cambia BR-RES-003). Código listo y **apagado** (PR #24, ADR-007; IT-RES-13…16) | Consulta 3 (Reserved de más de 48 h) para que el personal llame o pida cancelar | Riesgo aceptado hasta que el profesor apruebe CR-02; encenderlo son dos variables |
| Medir la **ocupación** | Decidir sin datos | Baja | — | — | Consulta 4 (items ocupados sobre el total) | Se mide |

El monitoreo es **solo lectura** y no muestra nombres (cada Student aparece como un hash de su Id): `psql "$CELD_PROD_DB_URL" -X -f scripts/monitoreo-abuso.sql`.

## F. Deuda técnica que queda

| Deuda | Costo si no se paga | Propuesta |
|---|---|---|
| Listas de reservas sin paginar en el servidor | Lentitud con miles de reservas | Paginación por cursor (cambia el contrato del API) |
| CR-01 y CR-02 sin respuesta | Acaparamiento y reservas que no vencen | Pedir la aprobación; el código de los dos ya está y se enciende con variables (ADR-007) |
| Monitoreo manual (consulta SQL) | Nadie mira si no se acuerda | Programarlo (por ejemplo, con `pg_cron` de Supabase) y alertar |
| UT-ARCH-01 revisa texto | Un cambio de nombres obliga a ajustarla (falla de forma visible) | Aceptado: es barato y protege lo importante |
| Sin prueba con lector de pantalla real | Accesibilidad verificada solo con axe y teclado | Una sesión con VoiceOver antes de un release grande |
