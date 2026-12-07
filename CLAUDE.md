# CLAUDE.md: reglas del proyecto CELD (Grupo 1)

Contexto para Claude Code. Léelo antes de cualquier tarea.

## Qué es
Campus Equipment Lending Desk (CELD), COMP 3402. El documento que manda es `docs/srs/CELD-SRS-v1.1.1.md` más los cambios aprobados de `docs/srs/CELD-SRS-v1.2-cambios.md` (CR-01 y CR-02). **Nunca debilites ni reinterpretes un requisito del SRS para que el código pase.** Si algo no se puede cumplir, dilo y propón un Change Request.

## Equipo
- Diego Aguayo: Project Manager
- Fernando Colombo: Frontend + QA Lead
- Luis Cátala: Backend Lead

## Profile asignado: A
Controller-centered / handler logic / API-integration test emphasis.
- La lógica de cada caso de uso vive en la acción del controller. Sin capa de servicios ni repositorios genéricos.
- Helpers compartidos permitidos: `CurrentUser` y `ReservationTransitions`. No agregues abstracciones nuevas sin un ADR.
- Pruebas principales: integración con `WebApplicationFactory` + PostgreSQL real (Testcontainers). Nunca uses el proveedor InMemory para probar concurrencia o transacciones.

## Stack fijo (SRS §2.2)
- Cliente: React + TypeScript (Vite) en `client/`
- Servidor: ASP.NET Core Web API en `server/` (C#)
- Persistencia: EF Core + PostgreSQL en **Supabase** (schema `celd`, no `public`). **No usar Supabase Auth.**
- Despliegue: Vercel, un proyecto con services `frontend` y `backend` (container de ASP.NET Core) y `rewrites` de `/api/*` (ADR-002)
- Auth: cookie authentication de ASP.NET Core + Antiforgery. **No JWT.**
- CI: GitHub Actions

## Reglas que no se negocian
1. Identidad y rol salen **solo** de la sesión (claims). Ningún DTO acepta `studentId` ni `role`.
2. Una sola reserva activa por item: garantizada por índice único parcial en la BD. Violación → 409.
3. Transiciones legales: solo `Reserved→CheckedOut` (Staff), `Reserved→Cancelled` (Student dueño), `CheckedOut→Returned` (Staff) y, desde la v1.2 (CR-02), `Reserved→Cancelled` por el Sistema cuando vence el plazo de recogida. Todo pasa por `ReservationTransitions`.
4. Cambio de estado + History Event en **un solo `SaveChanges`**.
5. Errores como ProblemDetails con `type`: validation, unauthenticated, forbidden, not-found, conflict, server-error, y rate-limited (429, ADR-004).
6. No hay DELETE de reservas ni historial.
7. Sin secretos ni contraseñas en el repo. Credenciales demo y cadena de conexión por variables de entorno.
8. Logout rota el `SecurityStamp` del usuario; la cookie se valida contra la BD en cada request.
9. Los MCP de Supabase y Vercel solo se usan contra un entorno de desarrollo. Lo que se ejecute por MCP no es evidencia de pruebas.

## Forma de trabajar
- Docs y comentarios en **español**. Nombres de código en inglés.
- Branch por tarea, PR hacia `main`. No hagas push directo a `main`.
- Cada PR menciona los IDs de requisitos que toca (ej. `BR-RES-002`).
- Lo generado por IA es una propuesta. No inventes resultados de pruebas. En `docs/rtm.md` solo se marca "Pass" con evidencia ejecutada y SHA.
- Si cambias una decisión de arquitectura, agrega un ADR nuevo en `docs/adr/` o una fila en el historial del ADR existente. No borres la decisión original.

## Estado actual
Week 2: implementación y pruebas (PR #1, `docs/week2/01-implementacion.md`). Las pruebas de AC-04 y AC-10 siempre contra PostgreSQL real.
