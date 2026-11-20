# Plan de trabajo y división de tareas

**Principio:** Diego coordina (PM). Fernando y Luis construyen. **Todos** deben poder explicar el diseño completo en la defensa individual.

## Calendario de Week 1

| Día | Fecha | Qué pasa |
|---|---|---|
| Day 1 | Lunes 2 nov | Propuesta inicial (este paquete) |
| Day 2 | **Miércoles 4 nov** | Presentar y defender |
| Day 3 | Lunes 9 nov | Defender la revisión |

## Week 1: tareas por persona

### Luis Cátala (Backend Lead)
- [ ] Investigar y confirmar que el **índice único parcial** funciona en PostgreSQL con EF Core (`HasIndex(...).IsUnique().HasFilter(...)`) y cómo detectar la violación (`PostgresException.SqlState == "23505"`).
- [ ] Investigar **concurrency token** en EF Core (`Version` con `IsConcurrencyToken()`) y cuándo lanza `DbUpdateConcurrencyException`.
- [ ] Investigar **cookie auth + Antiforgery** en ASP.NET Core para una SPA (401 en vez de redirect, header `X-CSRF-TOKEN`).
- [ ] Presentar en Day 2: slides 3–6 (profile, arquitectura, ciclo de vida, request paso a paso: **Pregunta 1**), 12 (pruebas) y 13 (despliegue).
- [ ] Después del Day 2: actualizar diagrama y ADR-001 según hallazgos.

### Fernando Colombo (Frontend + QA Lead)
- [ ] Investigar **Vercel services + Container runtime** (`vercel.json` con `rewrites`) y confirmar que la cookie queda first-party.
- [ ] Bosquejar las pantallas: Catálogo, Detalle, Login, Mis Reservas, Cola Staff, con sus estados loading/empty/failure.
- [ ] Presentar en Day 2: slides 7–9 (**Pregunta 2**: reglas, concurrencia, guardado atómico), 11 (estado de requisitos) y 14 (**Pregunta 4**: riesgos).
- [ ] Tomar notas de los hallazgos en Day 2 (`03-hallazgos-revision.md`).
- [ ] Después del Day 2: actualizar el RTM.

### Diego (Project Manager)
- [ ] Crear el repo e invitar a Fernando y Luis.
- [ ] Llevar las preguntas del SRS al profesor (en especial Q-01 Vercel y Q-02 environment sheet) y anotar respuestas.
- [ ] Presentar en Day 2: slides 1–2 (apertura y contexto), 10 (**Pregunta 3**: ADR-001 y alternativa), 15 y 16 (cierre).
- [ ] Revisar y aprobar PRs.

## Weeks 2–5 (resumen)

| Week | Luis (Backend) | Fernando (Frontend + QA) | Diego |
|---|---|---|---|
| 2: Implementación y pruebas | API completo, EF Core, seed, pruebas de integración | SPA completo, Playwright E2E | Revisar PRs, mover tablero |
| 3: Documentación | Contrato de API, ADRs técnicos | README, troubleshooting, verificar docs contra código | Revisión final de docs |
| 4: CI/CD y despliegue | GitHub Actions (build + tests + falla deliberada) | Despliegue Vercel + Supabase, rollback | Coordinar demo de despliegue |
| 5: Revisión final | Evidencia de pruebas backend en RTM | Evidencia E2E, PERF-01, RTM final | Ensayo de defensa |

## Cómo usar Claude Code (desde Week 2)

1. Cada quien trabaja en su branch (`feat/backend-...`, `feat/frontend-...`) y abre PR.
2. Claude Code lee `CLAUDE.md` del repo, que tiene las reglas del proyecto.
3. **Lo generado por IA es propuesta.** Antes de abrir PR: correr las pruebas, leer el código y poder explicarlo.
4. Nunca marcar un requisito como "Pass" en el RTM sin evidencia ejecutada.
