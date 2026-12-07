# ADR-004: Límites de intentos, vida máxima de la sesión y login sin diferencia de tiempos

| Campo | Valor |
|---|---|
| Estado | **Aceptado** (en producción desde `7f44340`, 7 dic 2026). El punto 2 (middleware en memoria) lo reemplaza [ADR-006](ADR-006-limite-de-intentos-compartido.md) |
| Fecha | 4 dic 2026 |
| Decisores | Luis Cátala (propone), Diego Aguayo y Fernando Colombo (revisan) |
| Requisitos afectados | FR-AUT-001, FR-AUT-002, FR-ERR-001, NFR-SEC-001, NFR-SEC-002, BR-AUT-001 |
| Hallazgos que lo originan | H6-14 (enumeración de usuarios por tiempo), H6-15 (sin límite de intentos), H6-16 (sesión sin vida máxima), H6-17 (creación masiva de reservas) |

## Contexto

La revisión de vacíos explotables del 4 dic 2026 encontró cuatro problemas que el SRS no prohíbe pero que van contra su intención:

1. **Enumeración de usuarios por tiempo.** Si el usuario no existía, el login respondía en ~1 ms. Si existía, calculaba PBKDF2 y tardaba ~47 ms. Midiendo, se sabía qué usuarios existen, y FR-AUT-001 pide no revelar qué credencial falló.
2. **Sin límite de intentos.** Se podían probar contraseñas sin freno. `docs/week5/02-hardening.md` lo tenía como riesgo pendiente porque un 429 necesita un `type` de error que el contrato (FR-ERR-001, CLAUDE.md regla 5) no tenía.
3. **Sesión sin vida máxima.** La cookie dura 60 min con renovación deslizante, así que una cookie robada que se usa sin parar nunca vence. El logout sí la invalida, porque rota el SecurityStamp.
4. **Creación masiva de reservas.** Un Student con un script podía crear y cancelar en bucle. Cada vuelta deja filas e historial que no se borran (BR-RES-008), y las listas no paginan en el servidor.

## Decisión

1. **Login sin diferencia de tiempos.** Si el usuario no existe, se verifica la contraseña contra un hash ficticio calculado una vez (`AuthController.TimingDummyHash`). Así siempre se hace el mismo trabajo PBKDF2 y la respuesta es la misma.
2. **Límites de intentos** con el middleware estándar de ASP.NET Core (`Microsoft.AspNetCore.RateLimiting`, ventana fija de 1 minuto, sin cola):

   | Política | Dónde | Partición | Por defecto | Configuración |
   |---|---|---|---|---|
   | `login` | `POST /api/auth/login` | IP del cliente (la que deja ForwardedHeaders) | 20 / min | `RateLimiting__LoginPerMinute` |
   | `reservations` | `POST /api/reservations` | Usuario de la sesión (BR-AUT-001) | 30 / min | `RateLimiting__ReservationsPerMinute` |

   Al pasarse, el API responde **429** con ProblemDetails `type: "rate-limited"` y la cabecera `Retry-After`. Las políticas viven en `Auth/RateLimits.cs`. Es infraestructura, como `RequireAntiforgeryFilter`, y no una capa de casos de uso, así que no contradice el Profile A (ADR-001).
3. **Nuevo tipo de error `rate-limited`.** Amplía el contrato de FR-ERR-001 con una categoría distinta de las cinco del SRS: no es un error de datos, de permisos ni de estado. CLAUDE.md regla 5 se actualiza para incluirlo. La SPA lo muestra como "Espera un minuto" y no como error del servidor.
4. **Vida máxima absoluta de la sesión: 8 h** (`Auth__AbsoluteSessionMinutes`, por defecto 480). El login guarda la hora de inicio en el claim `celd:issued`, que la renovación de la cookie no cambia. `OnValidatePrincipal` rechaza la sesión al vencer, igual que con un SecurityStamp viejo. Las cookies emitidas antes de este cambio no tienen el claim y piden login una vez.
5. **Fail fast con contraseñas demo débiles.** En producción el API no arranca si una contraseña demo configurada tiene menos de 12 caracteres (`Seed.WeakPasswordKeys`).
6. **Cabeceras `Cross-Origin-Resource-Policy` y `Cross-Origin-Opener-Policy: same-origin`** en todas las respuestas del API.
7. **CR-01 apagado por defecto.** `Reservations__MaxActivePerStudent` limita las reservas activas por Student y, con `0` (el valor por defecto), no hay límite, así que el comportamiento es el del SRS v1.1.1. Se activa solo si el profesor aprueba CR-01 (`docs/week6/03-change-requests.md`). Encendido, la cuenta se hace en una transacción con `pg_advisory_xact_lock` por Student, para que dos reservas simultáneas del mismo Student no pasen el límite.

## Alternativas consideradas

| Opción | Por qué no |
|---|---|
| Bloquear la cuenta después de N fallos | Cualquiera podría bloquear a otro usuario escribiendo mal su contraseña (denegación de servicio dirigida). El límite por IP frena la fuerza bruta sin ese efecto. |
| Límite distribuido (Redis o una tabla en PostgreSQL) | Agrega un servicio o escrituras en cada login. Con el tráfico de CELD, el límite por instancia basta. Queda anotado como riesgo. |
| Firewall o límites de la plataforma (Vercel) | No se puede probar en CI ni en local, y depende del plan de la plataforma. |
| Reutilizar `validation` (400) para el 429 | Mentiría sobre la causa: no hay nada mal en los datos. FR-ERR-001 pide distinguir categorías. |
| Paginar en el servidor las listas de reservas | Cambia el contrato del API y de la SPA. Con el límite de creación, el crecimiento queda acotado. Se puede revisar en el Day 7. |
| Vencimiento automático de reservas | Fuera de alcance (SRS §1.2: *due dates, overdue rules*) y necesita una transición nueva (BR-RES-003). Va como CR-02, sin implementar. |

## Consecuencias

- **Positivas:** se acaba la enumeración de usuarios por tiempo; la fuerza bruta queda frenada; una cookie robada vence a las 8 h; el abuso por script tiene techo; el contrato de errores sigue distinguiendo categorías.
- **Negativas:**
  - El límite es **por instancia del API**: si Vercel levanta 3 instancias, el tope efectivo puede llegar a 3 × 20 intentos por minuto.
  - Detrás de un NAT compartido (por ejemplo, la red del campus) muchas personas comparten IP. Con 20 logins por minuto debería alcanzar, pero si no, se sube con una variable.
  - Toda sesión tiene que volver a iniciarse a las 8 h.
- **Pruebas:** IT-SEC-07, IT-SEC-07b, IT-SEC-08, IT-SEC-09, IT-RES-12, IT-RES-12b (PostgreSQL real), UT-CFG-02 y la prueba de Vitest del 429. La diferencia de tiempos se midió en local (`docs/week6/04-revision-vacios.md`) y no tiene prueba automática, porque una prueba de tiempos en CI sería inestable.

## Historial

| Fecha | Cambio |
|---|---|
| 4 dic 2026 | Propuesto con la revisión de vacíos (H6-14 a H6-18). |
| 7 dic 2026 | Aceptado y desplegado en `7f44340` (PR #20, DEP-01 10/10). |
| 7 dic 2026 | **Punto 2 reemplazado por ADR-006:** en producción el límite en memoria contaba por instancia (H7-09: 70 intentos alternaban 401 y 429). El contador pasa a PostgreSQL y los logins correctos ya no gastan el límite. La decisión original queda arriba como registro. |
