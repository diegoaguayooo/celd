# Preguntas sobre el SRS (Day 1)

**Grupo 1** · SRS v1.1.1 (propuesta) · Las suposiciones son **nuestras**, no cambian el SRS. Si el profesor responde distinto, se actualiza aquí y en el RTM.

| # | Referencia | Pregunta | Nuestra suposición mientras tanto | Riesgo si nos equivocamos |
|---|---|---|---|---|
| Q-01 | §2.2, NFR-DEP-001 | ¿Se aprueba como "equivalente" desplegar todo en Vercel (frontend + API .NET en el Container runtime) con PostgreSQL en Supabase? | Sí (ver ADR-002). Plan B: API en Render o Azure con el mismo `Dockerfile`. **Respuesta (1 dic 2026): aprobado por el profesor.** | Alto |
| Q-02 | §2.2 | ¿Dónde está el *instructor environment sheet*? Necesitamos versión de .NET SDK, Node.js y proveedor de base de datos. | .NET 8 LTS, Node 20 LTS, PostgreSQL (Supabase). | Alto |
| Q-03 | Studio Protocol | ¿Dónde está el *Studio Experiment Protocol* (formato de presentación, rúbrica, defensa individual)? | Seguimos el Student Guide de Week 1. | Medio |
| Q-04 | BR-RES-002, UC-002 | ¿Hay límite de reservas activas **por Student**? El SRS solo limita por item. | No hay límite por Student. **4 dic 2026:** se propone como CR-01 (`docs/week6/03-change-requests.md`), implementado y apagado. | Medio |
| Q-05 | UC-001 E6.1, UC-002 E5.1 | Si no hay UI para borrar items, ¿cómo llega a "no existe" un item? | Solo por un Id inválido o un cambio en el seed; respondemos 404 controlado. | Bajo |
| Q-06 | BR-AUT-002, UC-003 E4.1 | Para una reserva ajena, ¿se prefiere 403 o 404? | **404**, para no revelar que existe. | Bajo |
| Q-07 | BR-AUT-002, FR-RES-004 | ¿Staff ve **todas** las reservas (incluye Cancelled y Returned) o solo las activas? | Todas, con filtro por estado. | Bajo |
| Q-08 | FR-RES-004 | ¿Qué datos del Student puede ver Staff en la cola? | Solo `DisplayName`. | Bajo |
| Q-09 | FR-CAT-001 | En el catálogo público, ¿un item Unavailable debe decir quién lo tiene o desde cuándo? | No, solo "Unavailable". | Bajo |
| Q-10 | FR-AUT-002 | ¿Hay un tiempo de expiración de sesión requerido? | 60 min con sliding expiration. | Bajo |
| Q-11 | §2.3 | ¿Cómo se le entregan al profesor las credenciales demo "de forma segura"? | Variables de entorno / secrets del host; se comparten por canal privado, nunca en el repo. | Medio |
| Q-12 | NFR-PERF-001 | ¿Qué cuenta como "ordinary request"? ¿Se requiere paginación? | Catálogo completo y "Mis reservas" / cola Staff sin paginar. | Bajo |
| Q-13 | DR-004 | ¿La creación cuenta como evento con `ResultingStatus = Reserved`? | Sí, evento `Created` con estado `Reserved`. | Bajo |
| Q-14 | FR-RES-007 | ¿Las horas se muestran en UTC o en hora local (AST)? | Se guardan en UTC, se muestran en hora local del navegador. | Bajo |
| Q-15 | §1.3 | Staff "no actúa como borrower": ¿el servidor debe rechazar que Staff reserve? | Sí, 403 (UC-002 E4.2). | Bajo |
| Q-16 | UC-002 E7.1, BR-RES-006 | Si se pierde la respuesta de Reservar y el cliente reenvía la petición, ¿el servidor responde 409 o devuelve la reserva que ya existe del mismo Student? | 409; el cliente re-consulta "Mis reservas" y muestra la reserva existente. | Medio |
| Q-17 | FR-AUT-002 | ¿"Prevenir el uso continuado de la sesión" incluye una cookie copiada antes del logout? | Sí; se invalida con `SecurityStamp` (ver arquitectura §6). | Medio |

## Respuestas del profesor

| # | Respuesta | Fecha | Impacto en diseño/RTM |
|---|---|---|---|
| | | | |
