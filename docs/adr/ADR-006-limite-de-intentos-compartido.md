# ADR-006: Límite de intentos compartido por todas las instancias (contador en PostgreSQL)

| Campo | Valor |
|---|---|
| Estado | **Aceptado** (7 dic 2026). Reemplaza el punto 2 de ADR-004 (middleware en memoria); el resto de ADR-004 sigue igual |
| Decisores | Luis Cátala (propone), Diego Aguayo y Fernando Colombo (revisan en el PR) |
| Origen | Feedback del Day 6 (*"implement appropriate server-side authentication throttling… document the limits, rejection responses, and tests demonstrating that legitimate users are not unnecessarily blocked"*) y hallazgo **H7-09** |
| Requisitos | FR-AUT-001, NFR-SEC-001, FR-ERR-001 |

## Contexto

ADR-004 puso límites de intentos con el middleware estándar de ASP.NET Core, que cuenta **en la memoria de cada instancia**. ADR-004 ya lo anotaba como riesgo: con varias instancias, el tope real se multiplica.

**El 7 dic 2026 se midió en producción (H7-09):**
- **Varias instancias:** 70 logins fallidos seguidos desde una IP alternaban 401 y 429 (por ejemplo `1:401 2:401 3:429 4:401 5:429…`). Vercel repartía las peticiones entre al menos dos instancias, cada una con su propio contador.
- **Instancias en frío:** otra corrida de 22 intentos dio 401 en todos.

El límite no era confiable justo donde importa.

Además, el límite contaba **todos** los intentos de login, también los correctos. En una red compartida (el campus, detrás de una sola IP pública) 20 personas que entran bien en el mismo minuto habrían bloqueado a la 21.ª.

## Decisión

1. **El contador vive en PostgreSQL**, en la tabla `celd."ThrottleCounters"` (llave, inicio de ventana, conteo), que comparten todas las instancias.
   - Cada intento hace un `INSERT … ON CONFLICT … DO UPDATE … RETURNING`: es atómico y no tiene carreras.
   - La hora de la ventana la pone PostgreSQL (`date_bin`), así todas las instancias usan el mismo reloj.
   - La tabla entra con una migración (`20261207200000_ThrottleCounters`) con SQL propio. No está en el modelo de EF Core, así que el snapshot no cambia.
2. **Límites, sin cambios de valor:**

   | Qué | Llave | Límite por defecto | Ventana | Configuración |
   |---|---|---|---|---|
   | Login | IP del cliente | 20 intentos **fallidos** | 60 s | `RateLimiting__LoginPerMinute` |
   | Crear reservas | Usuario de la sesión | 30 creaciones | 60 s | `RateLimiting__ReservationsPerMinute` |
   | Ventana (ambos) | — | — | 60 s | `RateLimiting__WindowSeconds` (las pruebas usan 3600 para no cruzar el borde de una ventana) |

3. **Los logins correctos no gastan el límite.** El intento se cuenta antes de verificar la contraseña; si fue correcto, se devuelve (`ReleaseAsync`). Pasado el límite, ni la contraseña correcta entra desde esa IP hasta que termina la ventana. Esto evita que un atacante pruebe sin freno.
4. **No se bloquea la cuenta**, solo la IP (igual que ADR-004). El dueño de la cuenta atacada entra desde otra red.
5. **Respuesta al pasarse:** `429` con ProblemDetails `type: "rate-limited"`, el título "Demasiados intentos. Espera un momento y vuelve a intentarlo." y `Retry-After` con los segundos que faltan para que termine la ventana. La SPA muestra "Espera un minuto".
6. **Limpieza:** las ventanas que terminaron hace más de 10 minutos se borran solas. La tabla no guarda nada más que la llave (IP o Id de usuario) y el número.
7. **Se quita el middleware en memoria** (`AddRateLimiter` / `UseRateLimiter`). Cada acción llama al límite al empezar, igual que el resto de Profile A: se lee en la acción.

## Pruebas (PostgreSQL real)

| ID | Qué demuestra |
|---|---|
| IT-SEC-07 | Pasado el límite por IP: 429 `rate-limited` con `Retry-After`, aunque la contraseña sea correcta |
| IT-SEC-07b | Crear reservas: 429 al pasar el límite por usuario; otro Student no se afecta; el 429 no deja nada a medias |
| **IT-SEC-07c** | **No bloquea a usuarios legítimos:** 8 logins correctos seguidos con límite 3 entran todos; otra red que falla 3 veces queda frenada sin afectar a nadie más; la cuenta atacada entra desde otra red |
| **IT-SEC-07d** | **Compartido entre instancias:** 3 fallos repartidos entre dos instancias del API suman, y el 4.º da 429 en cualquiera de las dos (el defecto de H7-09) |

## Alternativas

| Opción | Por qué no |
|---|---|
| Dejar el middleware en memoria | Es el defecto medido en producción (H7-09) |
| Redis u otro servicio | Un servicio más que operar y pagar. PostgreSQL ya está y cada login ya consulta la BD |
| Firewall o límites de Vercel | No se puede probar en CI ni en local, y depende del plan |
| Bloquear la cuenta tras N fallos | Cualquiera podría bloquear a otra persona a propósito (ADR-004) |
| Contar por usuario además de por IP | Un ataque repartido entre muchas IPs contra una cuenta seguiría sin freno. Pero un límite por cuenta permitiría bloquear a alguien a propósito. Con contraseñas de ≈ 42 bits (H6-09) se acepta el riesgo |

## Consecuencias

- **Positivas:** el límite es el mismo con 1 o con 10 instancias; los usuarios legítimos de una red compartida no se bloquean; todo está probado en CI con PostgreSQL real.
- **Negativas:**
  - Cada login y cada reserva hacen una escritura más en la BD. Son unos pocos milisegundos, frente a los ~47 ms del PBKDF2 del login.
  - Si la BD no responde, el login falla igual que antes (ya dependía de la BD).
  - Detrás de un NAT, un atacante y una persona legítima comparten la IP. Mientras dure la ventana del atacante, la persona legítima también recibe 429 (como máximo 60 s).

## Historial

| Fecha | Cambio |
|---|---|
| 7 dic 2026 | Aceptado con el feedback del Day 6 y H7-09 (PR #23). |
| 7 dic 2026 | **H7-10:** en producción, el contador ya era compartido (20 × 401 y luego 429, sin alternar), pero una conexión IPv6 de la misma máquina también recibió 429: detrás de Vercel, `RemoteIpAddress` es la IP de un proxy, no la del cliente, así que el límite valía para todos. Se agrega `RateLimiting__ClientIpHeader`: con él, la IP sale de la cabecera que pone la plataforma (la primera de la lista). Sin configurar, cualquier cabecera se ignora (no se puede falsificar). Prueba IT-SEC-07e. |
| 7 dic 2026 | **H7-10 cerrado con evidencia (PR #26):** las huellas del log de cada 429 mostraron que Vercel ve la petición IPv4 y la IPv6 de la misma máquina como la misma IP de cliente; no era un defecto. En producción la IP sale de `x-vercel-forwarded-for`, que Vercel sobrescribe (falsificarla no salta el límite). |
