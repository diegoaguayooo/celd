# Guía de presentación y defensa individual (Day 7)

**Grupo 1** · 10 minutos en total, demos incluidas · Todos presentan y **todos deben poder explicar todo el producto**

> **Esto no es un guion.** Leer de un guion cuesta −15 puntos. Son ideas clave para estudiar y decir con tus palabras. La evidencia está en el repo y en el deck ([`CELD_Day7_Grupo1.pptx`](CELD_Day7_Grupo1.pptx)).

## 1. Reparto y tiempos

| Min | Slide / pregunta | Presenta | Demo en vivo (preparada antes) |
|---|---|---|---|
| 0:00–0:30 | Portada: release final, links | Diego | Pestaña con `/api/version` mostrando el SHA |
| 0:30–1:50 | P1 Requisitos y trazabilidad | Diego | Producción: Student reserva un item (AC-03) y se ve en Mis reservas |
| 1:50–3:10 | P2 Arquitectura | Luis | `ReservationsController.Create` y `ReservationTransitions` en el editor |
| 3:10–4:30 | P3 Integración full-stack | Luis | DevTools → Network: `POST /api/reservations`, 201 y luego 409 con otro Student. **No mostrar cookies** |
| 4:30–5:50 | P4 Verificación y validación | Fernando | Run de CI del release final: 147/147, 25/25, 10/10, PERF-01 |
| 5:50–7:10 | P5 Mejora iterativa y hardening | Luis | `scripts/demo-rate-limit.sh` contra producción: 20 × 401 y luego 429 con `Retry-After` (**va al final**, bloquea el login de la red por 1 min). Antes: Staff hace pickup y return del item reservado |
| 7:10–8:30 | P6 Mantenibilidad | Fernando | Dónde va CR-02: tabla `Legal`, migración, pruebas |
| 8:30–9:40 | P7 IA | Diego | Diff de H6-13 (`6697107`) o el registro de IA |
| 9:40–10:00 | Cierre: limitaciones honestas | Diego | — |

**Orden de la demo en producción** (un solo hilo, con el profesor de testigo de AC-15):
1. Mostrar el SHA en `/api/version`.
2. Entrar como `student1` y reservar un item.
3. En otra ventana privada, `student2` abre **antes** el detalle del mismo item. Después de que `student1` reserva, pulsa Reservar con la página vieja → 409 "El item no está disponible" (el servidor decide, no la pantalla).
4. Entrar como `staff1`: pickup y luego return.
5. Recargar: el historial sigue ahí (persistencia).
6. Al final, `scripts/demo-rate-limit.sh https://celd-grupo1.vercel.app 22`.

**Antes de la clase:** hacer la prueba de H7-08 (otra persona con datos móviles inicia sesión mientras el script tiene la IP en 429; si también recibe 429, el límite es global y el script **no** se corre en la demo: se muestra IT-SEC-07 en el CI). Abrir las pestañas, tener las contraseñas de producción a mano **sin mostrarlas**, confirmar el SHA del release y que haya un item Available.

## 2. Ideas clave por pregunta

### P1 Requisitos y trazabilidad
- Cada requisito del SRS tiene una fila en el RTM con dónde está, qué prueba lo cubre, resultado, run y SHA. Ejemplo: **BR-RES-002** → índice único parcial en `CeldDbContext` → IT-RES-03 (10 en paralelo, 1 gana) → Pass en CI.
- 43 de 44 requisitos y 16 de 16 AC en Pass. NFR-TRC-001 se cierra con la evidencia del release final.
- Los 5 casos de uso funcionan de punta a punta en producción (DEP-01).
- Cuando un pedido chocaba con el SRS (vencimiento de reservas), no se cambió el código a escondidas: CR-01 y CR-02.

### P2 Arquitectura
- Profile A: cada caso de uso en una acción de controller; sin servicios ni repositorios.
- Lo que no se puede duplicar vive en helpers: `CurrentUser` (identidad) y `ReservationTransitions` (3 transiciones legales).
- La concurrencia la garantiza PostgreSQL, no el código: índice único parcial y `xmin`.
- Evolución: `Apply` en el helper cuando apareció la duplicación (H-03), migraciones (ADR-003), Data Protection compartida (H5-09), rate limiter (ADR-004).
- Trade-off: alta cohesión por caso de uso a cambio de acoplamiento a EF Core, que es aceptable porque el SRS lo fija.

### P3 Integración full-stack
- SPA → `POST /api/reservations` con cookie HttpOnly + `X-CSRF-TOKEN`. El body solo trae `equipmentItemId`.
- Middleware: cookie válida contra la BD (SecurityStamp, 8 h), antiforgery, rol Student, rate limit.
- Controller: `studentId` sale de la sesión; inserta reserva + evento en un `SaveChanges`.
- Si la BD rechaza por el índice → 409 ProblemDetails. Si no llega respuesta → la SPA consulta Mis reservas antes de decir nada.

### P4 Verificación y validación
- Pirámide: unit (transiciones, 48 combinaciones), integración HTTP + PostgreSQL real (la mayoría), E2E en Chromium, accesibilidad con axe, rendimiento (PERF-01).
- Las pruebas importantes usan el proveedor real: concurrencia (IT-RES-03), atomicidad con falla real (IT-RES-09), carrera con `xmin` (IT-RES-08b).
- AC-14: el CI se puso rojo con un defecto deliberado y verde al revertir.
- **Limitaciones:** sin lector de pantalla real, testigo de AC-15 sobre un release anterior, sin pruebas de carga más allá de PERF-01.

### P5 Mejora iterativa y hardening
- Hallazgos del Day 6: E2E intermitente que resultó un defecto real (H6-13), reflow a 320 px (H6-11), contraseñas difíciles de dictar (H6-09).
- Hardening adicional (ADR-004): login sin diferencia de tiempos (47.6/1.3 → 47.4/47.6 ms), 429 con `Retry-After`, sesión de 8 h, fail fast con contraseñas débiles, CORP/COOP.
- Rechazado: bloquear cuentas (DoS dirigido), Redis. Diferido: paginación, CR-02.
- Sin regresiones: las 140 pruebas anteriores más 7 nuevas, E2E sin cambios.

### P6 Mantenibilidad
- Un cambio de regla = una fila en `Legal` + una prueba; UT-LIFE-01 recorre toda la tabla.
- Gates de CI: vulnerabilidades, migración faltante, pruebas, imagen y scripts en Linux y Windows.
- Deuda: sin paginación en el servidor, sin *branch protection* ni deploy automático, `ReservationMapping` sin aprobar.

### P7 IA
- La mayoría de los commits llevan `Co-Authored-By: Claude` (56 de 76 al 6 dic). Las reglas para la IA están en `CLAUDE.md`.
- Ejemplo fuerte: H6-13. La IA dijo "causa sin confirmar" y el atajo era hacer la prueba más tolerante. Se pidió la causa raíz, se reprodujo 6/6 y era un defecto real.
- Otros: `[Required]` en records (CI rojo, 20 fallas), interceptor que no probaba el rollback, "Pass (UI)" sin evidencia, ID de prueba duplicado.
- Juicio humano: alcance (CR), destino del despliegue, aceptar riesgos, contraseñas.

## 3. Preguntas probables de la defensa individual (con dónde está la respuesta)

| Pregunta | Respuesta corta | Dónde mirarlo |
|---|---|---|
| Dos Students reservan el mismo item en el mismo milisegundo. ¿Qué pasa? | Los dos pasan el chequeo previo; PostgreSQL acepta un INSERT y el otro viola el índice único parcial (23505) → 409 | `ReservationsController.cs:91`, `CeldDbContext.cs:102`, IT-RES-03 |
| ¿Por qué no basta el `AnyAsync` previo? | Es leer y luego escribir: entre las dos cosas entra otra petición. Solo da el mensaje rápido | H-02 del Day 1 |
| Staff hace pickup mientras el Student cancela. ¿Qué pasa? | Los dos leen `Reserved`; el primero guarda y cambia `xmin`; el segundo falla por concurrencia → 409, sin evento | `StaffReservationsController.Transition`, IT-RES-08b |
| ¿Cómo sabes que el History Event no queda a medias? | Estado y evento van en el mismo `SaveChanges` (una transacción). IT-RES-09 fuerza una falla dentro de PostgreSQL y no queda nada | `ConcurrencyAndAtomicityTests` |
| ¿Por qué no se prueba con InMemory? | No tiene índices parciales, transacciones ni `xmin`: daría falsa confianza | H-03 del Day 1, CLAUDE.md |
| Un Student manda `"studentId": "<otro>"` en el body. ¿Qué pasa? | Se ignora: el DTO no tiene ese campo y el id sale de la cookie | `CurrentUser`, IT-AUT-03 |
| ¿Por qué 404 y no 403 ante una reserva ajena? | 403 confirmaría que el id existe | Q-06, IT-RES-04 |
| Alguien copia la cookie y el usuario hace logout. ¿Sirve la copia? | No: logout rota el SecurityStamp y cada request lo compara con la BD | `Program.cs:57`, IT-AUT-02 |
| ¿Qué cambia con la vida máxima de 8 h? | La hora del login va en el claim `celd:issued`, que la renovación no cambia; pasadas 8 h → 401 | `Program.cs:68`, IT-SEC-08 |
| ¿Por qué el login hace PBKDF2 aunque el usuario no exista? | Para que tarde lo mismo y no se pueda saber quién existe | `AuthController.TimingDummyHash`, H6-14 |
| ¿Por qué el límite de login es por IP y el de reservas por usuario? | En el login todavía no hay usuario; para reservar sí, y así un NAT compartido no bloquea a todos | `RateLimits.cs`, ADR-004 |
| ¿Por qué no bloquear la cuenta tras 5 fallos? | Cualquiera podría bloquear a otro escribiendo mal su contraseña | ADR-004, alternativas |
| ¿Qué pasa si se encienden CR-01 con N = 3 y llegan 2 reservas simultáneas del 3.er item? | `pg_advisory_xact_lock` por Student las cuenta en fila: solo una pasa | IT-RES-12b |
| ¿Dónde agregarías una nueva transición? | En la tabla `Legal` de `ReservationTransitions` + prueba; con una 4.ª transición se pasaría a domain methods (ADR-001) | `ReservationTransitions.cs:38` |
| ¿Qué hace el CI y qué lo hace fallar? | Build, gates de vulnerabilidades y migraciones, unit + integración, Vitest, E2E, PERF-01, imagen, scripts. Cualquier paso rojo → job rojo | `.github/workflows/ci.yml`, AC-14 |
| ¿Cómo sabes qué versión corre en producción? | `/api/version` devuelve el SHA con el que se desplegó (`Release__Sha`) | `Program.cs:204`, DEP-01 |
| ¿Cómo se hace rollback? | Redesplegar el SHA anterior con la CLI; las migraciones no borran columnas | `docs/operaciones.md` §5 |
| ¿Cómo se manejan los secretos? | Variables de entorno de Vercel y user-secrets en local; nunca en el repo. Fail fast si falta algo crítico | `.env.example`, README §5 |
| ¿Qué pasa si la red se cae justo al reservar? | La SPA no dice éxito ni error: consulta Mis reservas y dice lo que realmente pasó | `reserve.ts`, E2E-05 |
| ¿Por qué Vercel + Supabase y no Azure? | Aprobado por el profesor (Q-01); el mismo `Dockerfile` sirve de plan B | ADR-002 |
| ¿Qué deuda técnica queda? | Sin paginación en el servidor, reservas que no vencen (CR-02), monitoreo de abuso manual | `week7/01-arquitectura-y-mantenimiento.md` §8 |
| Nombra un error de la IA que corrigieron | H6-13: había que buscar la causa, no hacer la prueba más tolerante (o IA-01: CI rojo con 20 fallas) | `week7/02-registro-ia.md` |
| ¿Por qué la SPA vuelve a consultar después de cada cambio? | El servidor es la fuente de verdad (BR-RES-007); otra persona pudo cambiar el estado | `apiClient.ts`, `useLoad.ts` |
| ¿Cómo se demostró el rendimiento? | PERF-01: 50 items y 100 reservas, 3 de calentamiento y 20 medidas, límite 2 s; corre en cada CI | `PerformanceTests.cs`, `scripts/perf-check.sh` |
| ¿Cómo vence una reserva si no hay procesos en segundo plano? (CR-02) | Al consultar: `[ExpireOverdueReservations]` aplica la transición `(Reserved, Expire, System)` antes de la acción, con su evento en el mismo `SaveChanges`. Una reserva vencida queda `Cancelled`, así que el índice y la disponibilidad no cambian | `ReservationPolicies.cs`, ADR-007, IT-RES-14 |
| ¿Por qué el vencimiento no es un estado nuevo? | Habría que cambiar el ciclo de vida, el índice parcial y la SPA. Como `Cancelled` con evento `Expired`, cabe en la tabla de transiciones | ADR-007 |
| ¿Cómo se activaron los CR sin romper el SRS? | Primero la aprobación del profesor (SRS v1.2); el código ya estaba apagado y probado; se encendió con 3 variables. En `0` vuelve a la v1.1.1 | `docs/srs/CELD-SRS-v1.2-cambios.md` |
| ¿Por qué el límite de login está en la BD? | En Vercel hay varias instancias; en memoria cada una contaba aparte (70 intentos alternaban 401/429, H7-09) | ADR-006, IT-SEC-07d |
| ¿De dónde sale la IP del cliente y por qué no se puede falsificar? | De `x-vercel-forwarded-for`, que Vercel sobrescribe; se probó falsificarla y la huella en el log no cambió (H7-10) | `RateLimits.ClientIp`, IT-SEC-07e |
| ¿Cómo se evita exponer la reserva de otro Student al agregar una acción? | Toda consulta pasa por `CurrentUser.OwnedBy(User)`; UT-ARCH-01 falla en CI si alguna no lo hace | ADR-005, IT-SEC-10 |
| Describe un cambio seguro y acotado | Activar CR-01: solo una variable en Vercel, redespliegue y DEP-01; ya está probado | `week6/03-change-requests.md` |
