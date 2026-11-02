# Preguntas sobre el SRS (Day 1)

**Grupo 1** · SRS v1.1.1 (propuesta) · Las suposiciones son **nuestras**, no cambian el SRS. Si el profesor responde distinto, se actualiza aquí y en el RTM.

| # | Referencia | Pregunta | Nuestra suposición mientras tanto | Riesgo si nos equivocamos |
|---|---|---|---|---|
| Q-01 | §2.2, NFR-DEP-001 | ¿Se aprueba Vercel para el frontend + Render/Azure App Service para el API + Neon PostgreSQL como "equivalente"? | Sí, con Vercel rewrites para que `/api` sea mismo origen. Plan B: todo en Azure. | Alto |
| Q-02 | §2.2 | ¿Dónde está el *instructor environment sheet*? Necesitamos versión de .NET SDK, Node.js y proveedor de base de datos. | .NET 8 LTS, Node 20 LTS, PostgreSQL 16. | Alto |
| Q-03 | Studio Protocol | ¿Dónde está el *Studio Experiment Protocol* (formato de presentación, rúbrica, defensa individual)? | Seguimos el Student Guide de Week 1. | Medio |
| Q-04 | BR-RES-002, UC-002 | ¿Hay límite de reservas activas **por Student**? El SRS solo limita por item. | No hay límite por Student. | Medio |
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

## Respuestas del profesor

| # | Respuesta | Fecha | Impacto en diseño/RTM |
|---|---|---|---|
| | | | |
