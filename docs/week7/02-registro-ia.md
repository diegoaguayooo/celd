# Registro de desarrollo asistido por IA (Day 7)

**Grupo 1** · Asistente principal: **Claude Code** (Anthropic) · Responsable de revisar lo que propone: el miembro que abre el PR, y la persona dueña del área revisa (Luis: backend, Fernando: frontend y QA, Diego: docs y entrega)

## 1. Cuánto se usó y con qué reglas

- **56 de 76 commits** de `main` (al 6 dic 2026) llevan `Co-Authored-By: Claude`, y 10 tienen a Claude como autor. Se puede ver con `git log --format=%B origin/main | grep -c "Co-Authored-By: Claude"`.
- **Las reglas para la IA están en el repo:**
  - [`CLAUDE.md`](../../CLAUDE.md): el SRS manda; nunca debilitar un requisito para que pase el código; sin InMemory; sin secretos; no inventar resultados; un Pass solo con run y SHA.
  - [`docs/week6/02-revision-final-claude-code.md`](../week6/02-revision-final-claude-code.md): instrucciones de una revisión final.
- **Lo que genera la IA es una propuesta.** Entra a `main` solo por PR, con CI en verde, y una persona del equipo lo mergea.
- **Lo que ejecuta la IA por MCP** (Supabase, Vercel) no cuenta como evidencia de pruebas. La evidencia es el CI o una corrida con su SHA.

## 2. Propuestas de la IA que se corrigieron, rechazaron o mejoraron

Cada fila tiene su evidencia en el repo.

| # | Qué propuso o hizo la IA | Cómo se detectó el problema | Decisión | Evidencia |
|---|---|---|---|---|
| IA-01 | **Week 2:** DTOs como `record` con `[Required]` en las propiedades. Compilaba, pero **todo POST con body respondía 500** | El primer run de CI: 20 pruebas de integración fallaron | Validación en los parámetros del `record`; desde entonces, 76/76. Lección: el código que compila no está probado | H-10 (Week 2), [run 42524265799](https://github.com/diegoaguayooo/celd/actions/runs/42524265799) rojo → `a5da6fd` |
| IA-02 | **Day 1:** probar la atomicidad (AC-10) con un interceptor de EF Core que lanza una excepción en `SaveChanges` | Revisión del Week 2: el interceptor falla **antes** de mandar SQL, así que nunca prueba el rollback de PostgreSQL | Rechazado. Se cambió a *fault injection* en la BD (`CHECK … NOT VALID`) en IT-RES-09 | H-05, ADR-001 (historial) |
| IA-03 | **Week 2:** el RTM marcaba BR-RES-007 como "Pass (UI)" sin que la prueba manual se hubiera ejecutado | Revisión del equipo contra la regla "Pass solo con evidencia" | Bajado a "Parcial" hasta que E2E-05 lo automatizó y pasó en CI | H-13 (Week 2), `404be77` → PR #4 → E2E-05 |
| IA-04 | **Day 5:** el primer script para configurar la conexión de Vercel **imprimía la URI con la contraseña** cuando venía mal pegada | Se vio en la terminal durante la configuración | El script ya no imprime nunca la entrada. Se pidió rotar la contraseña de la BD (**sin confirmar**, H5-11) | H5-11, `docs/week5/00-hallazgos.md` |
| IA-05 | **Day 6:** contraseñas demo de 2 palabras de una lista de 48 + 2 dígitos | Cálculo de entropía antes de usarlas: **17.8 bits**, adivinables | Rechazado antes de usarlo. 4 palabras de 512 + 2 dígitos (≈ 42.6 bits) | H6-09 |
| IA-06 | **Day 6:** la IA reportó fallas de contraste AA de axe con texto `#000000` | Antes de "arreglar", se repitió contra el build de producción: era el servidor de desarrollo de Vite midiendo antes de aplicar el CSS | No se cambió nada por ese falso positivo; el CI usa el build de producción | [`week6/01-accesibilidad.md`](../week6/01-accesibilidad.md) §2 |
| IA-07 | **Day 6:** ante E2E-02 intermitente, la primera conclusión fue "causa sin confirmar", con la hipótesis correcta descartada. La salida fácil era agregar reintentos a la prueba | El equipo pidió investigar la causa. Se volvió a leer la traza y se reprodujo de forma **determinista** (6/6 fallas) | Era un **defecto real de la app** (temporizador de búsqueda contra React Router 7). Se corrigió la app, no se debilitó la prueba, y se agregó E2E-06 | H6-13, `391a5a5` → `6697107` |
| IA-08 | **Day 6/7:** el equipo pidió "límites y fecha de vencimiento de reserva" | La IA comparó el pedido con el SRS: §1.2 deja *due dates* fuera de alcance y el vencimiento necesita una transición que BR-RES-003 prohíbe | **Decisión humana** (Luis): CR-01 implementado y apagado, CR-02 solo propuesto. No se cambió el SRS en silencio | [`week6/03-change-requests.md`](../week6/03-change-requests.md), ADR-004 |
| IA-09 | **Day 7:** en el PR #20 la IA nombró las pruebas de CR-01 como **IT-RES-11**, un ID que ya usaba la prueba de DELETE (BR-RES-008) | La auditoría del Day 7 recorrió el catálogo de pruebas del RTM | Renombradas a IT-RES-12/12b. Un ID repetido rompe la trazabilidad (NFR-TRC-001) | H7-01 |
| IA-10 | **Day 6/7:** para el límite de intentos, la IA propuso el middleware estándar de ASP.NET Core, que cuenta en memoria, y lo dio por bueno con la nota "con varias instancias el tope se multiplica, riesgo aceptado" (ADR-004). Después afirmó que falsificar `X-Forwarded-For` no saltaba el límite, con una prueba hecha en esas mismas condiciones | El feedback del profesor pidió probar el throttling en serio. Se midió en producción: 70 intentos seguidos alternaban 401 y 429, porque cada instancia tenía su contador (H7-09). La prueba de la cabecera falsa no era concluyente | **Corregido:** contador en PostgreSQL compartido (ADR-006), los logins correctos no gastan el límite, prueba IT-SEC-07d con dos instancias reales y medición repetida en producción. La afirmación sobre la cabecera se marcó como no concluyente hasta repetirla | H7-09, ADR-006, PR #23 |
| IA-11 | **Day 7:** después de desplegar ADR-006, la IA interpretó que una conexión IPv6 con 429 probaba que el límite era global ("el API ve la IP de un proxy") y cambió la cabecera de IP dos veces (`x-vercel-forwarded-for` y `X-Forwarded-For`), sin que el resultado cambiara | En vez de seguir probando a ciegas, se agregó un log de cada 429 con huellas SHA-256 de las cabeceras. Las huellas mostraron que Vercel veía **la misma IP de cliente** para la petición IPv4 y para la IPv6 | **Hipótesis rechazada con evidencia:** no era un defecto del API, la prueba no servía para separar clientes. Se dejó la cabecera explícita de Vercel (no falsificable, comprobado) y el log como monitoreo. La prueba con dos redes reales queda para una persona (H7-08). Lección: medir antes de concluir | H7-10, PR #26 |

## 3. Decisiones que necesitaron juicio humano

| Decisión | Por qué no la podía tomar la IA |
|---|---|
| Destino de despliegue (Vercel + Supabase en vez de Azure, Q-01) | Necesitaba aprobación del profesor |
| Agregar el tipo de error `rate-limited` al contrato (ADR-004) | Cambia un acuerdo del equipo (CLAUDE.md regla 5) y lo que ve la SPA |
| CR-01 apagado contra encendido | Encenderlo cambia AC-03; solo el profesor puede aprobar un CR |
| Hacer público el repositorio (H6-01) | Lo tenía que hacer el dueño; antes se revisó el historial completo buscando secretos |
| Qué cuenta como testigo de AC-15 | Era una persona real (Jeffrey) y el profesor aprobó el destino |
| Aceptar riesgos (rate limit por instancia, sin paginación en el servidor) | Es un *trade-off* de costo contra riesgo del equipo |
| Pasar las contraseñas de producción | Solo por canal privado; la IA nunca las imprime ni las sube al repo |

## 4. Cómo verificamos lo que genera la IA

1. **CI en cada PR:** 147 pruebas del API con PostgreSQL real, Vitest, E2E y gates de vulnerabilidades y migraciones. IA-01 lo detectó el CI.
2. **Pruebas fieles al proveedor:** nunca InMemory. Lo que la IA "cree" de la concurrencia se prueba con el índice y el `xmin` reales (AC-04, AC-09).
3. **Falla deliberada (AC-14):** se comprobó que el CI de verdad falla cuando la lógica está mal.
4. **Reproducción antes de corregir:** IA-06 e IA-07 se reprodujeron antes de cambiar código.
5. **Auditoría contra el texto del SRS**, no contra lo que dice el código (IA-08, IA-09).
6. **Nada de "Pass" sin run y SHA** en el RTM (IA-03).

## 5. Lecciones que se llevan a otros proyectos

- **Escribir las reglas para la IA en el repo** (CLAUDE.md) desde el día 1. La IA respeta mejor una regla escrita que una dicha una vez en el chat.
- **La IA suele declarar éxito antes de tiempo** (IA-03, IA-07). La defensa es exigir evidencia ejecutada, no un "debería funcionar".
- **Pruebas con el proveedor real:** los errores más caros (IA-01, IA-02) se veían solo con PostgreSQL y HTTP reales.
- **Pedir la causa raíz, no el parche:** con IA-07 era fácil hacer la prueba más tolerante. El defecto real estaba en la app.
- **El alcance lo decide una persona.** La IA puede detectar que un pedido choca con el SRS (IA-08), pero aprobar el cambio no es su decisión.
- **Revisar también la trazabilidad**, no solo el código (IA-09): un ID duplicado no rompe ninguna prueba, pero sí la auditoría.
