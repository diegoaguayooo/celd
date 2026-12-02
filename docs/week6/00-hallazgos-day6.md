# Review Findings Log — Day 6 (hardening, CI/CD y despliegue)

**Grupo 1** · Profile A · Responsable de notas: **Fernando** · Revisa: **Diego** · Convierte en cambios: **Luis**

> Igual que en semanas anteriores: la sección A tiene evidencia (commit, run o archivo); la sección B se llena **durante la discusión del Day 6** con lo que digan el profesor y los otros grupos, y **no se inventa**. La sección C es el plan "revisar y verificar" antes del Day 7.

## A. Hallazgos de la preparación del Day 6

| # | Hallazgo | Evidencia | Requisito | Severidad | Acción | Estado |
|---|---|---|---|---|---|---|
| H6-01 | **El repositorio es privado.** Un visitante anónimo recibe 404 en `github.com/diegoaguayooo/celd`. Las reglas de la guía dicen que un enlace privado de GitHub es **0/F para toda la entrega**. | `curl` anónimo → 404; `gh repo view` → `PRIVATE` | Entregable 1 | **Crítica** | Revisado el historial completo: el único "secreto" es la contraseña desechable del contenedor de CI (`celd-ci-only`, ya retirada en el PR #4, no protege nada real). El dueño del repo (`diegoaguayooo`) debe cambiarlo a **público**: *Settings → General → Danger Zone → Change visibility*. | **Cerrado** (1 dic 2026): el dueño lo hizo público. Un visitante anónimo recibe 200, y un clon anónimo de `79aaeff` compila sin errores, pasa 108/108 pruebas unitarias y el cliente compila. |
| H6-02 | AC-14 tenía solo fallas reales, no la falla **deliberada** que pide el criterio. | PR #7 | NFR-CI-001, AC-14 | Media | Defecto puesto a propósito (Staff puede cancelar) → [run 46554342336](https://github.com/diegoaguayooo/celd/actions/runs/46554342336) **rojo** (8/138 fallan) → `git revert` → [run 46555418421](https://github.com/diegoaguayooo/celd/actions/runs/46555418421) **verde**. PR cerrado sin mergear. | Cerrado |
| H6-03 | MAN-UI-01, MAN-UI-02 y MAN-A11Y-01 eran pruebas manuales que nunca se ejecutaron: AC-01 y AC-11 quedaban parciales. | RTM | FR-CAT-002, FR-ERR-002, BR-RES-007, NFR-USAB-001 | Media | Automatizadas como E2E-04, E2E-05 y A11Y-01 (Playwright + axe-core), en CI en cada PR | Cerrado |
| H6-04 | **Contraste AA insuficiente**: el número del chip de categoría activo tenía 4.13:1 (WCAG AA pide 4.5:1). Lo encontró A11Y-01 con axe-core. | Salida de axe: `.chip-count`, `#6d746c` sobre `#f5eed2` | NFR-USAB-001 | Baja | Opacidad 0.6 → 0.75 (≈ 5.9:1) | Cerrado (`dfe47b0`) |
| H6-05 | No había plantilla de configuración (`.env.example`); la tabla solo estaba en la documentación. | Deck del Day 6, slide 6 | NFR-SEC-002, NFR-DOC-001 | Baja | `.env.example` con todas las variables por entorno, sin secretos | Cerrado |
| H6-06 | La restauración de respaldos estaba escrita pero **nunca ensayada**. | `docs/operaciones.md` §6 | NFR-DEP-001 | Media | Ensayo en local: `pg_dump` → `pg_restore` en una BD nueva → API Healthy sobre la copia, mismos conteos y la misma sesión sirve. Producción: **falta** un respaldo de Supabase antes del próximo release con migración | Parcial |
| H6-07 | Producción corría `8ffcbe8` (cabeza del PR #6), no el commit de `main` después del merge. El contenido era el mismo salvo docs, pero el "release SHA" debe ser un commit de `main`. | `/api/version` vs `git log origin/main` | NFR-DEP-001, AC-15 | Baja | Redeploy desde `main` (`ba4e951`, merge del PR #8) y re-verificación DEP-01: E2E 6/6 contra producción | Cerrado |
| H6-08 | En DOC-01 (AC-13), Fernando notó que las credenciales que genera el repo (`scripts/run-local`) **son distintas** a las de producción, y el README no lo decía. | DOC-01, 1 dic 2026, `ab5facb` | NFR-DOC-001, AC-13 | Baja | README §1 y `docs/correr-local.md` explican que cada copia local genera las suyas y que las de producción se entregan aparte | Cerrado |
| H6-09 | Las contraseñas demo eran aleatorias de 20–28 caracteres: difíciles de dictar en la demo. El equipo pidió simplificarlas **sin que dejen de proteger la cuenta**. | Pedido del equipo | NFR-USAB-001, NFR-SEC-002 | Baja | 4 palabras de una lista de 512 (`scripts/palabras-demo.txt`) + 2 dígitos, elegidas con un generador criptográfico: ≈ **42.6 bits** (6.6 × 10¹² combinaciones; ej. `pino-cacao-faro-trigo-47`). Un primer intento (2 palabras de 48 + 2 dígitos) daba solo 17.8 bits y se descartó antes de usarlo. En línea, sin *rate limiting*, a ~100 intentos/s haría falta del orden de mil años en promedio; si se filtrara la BD, cada intento cuesta un PBKDF2-HMAC-SHA512 de 100 000 iteraciones (`PasswordHasher` de .NET 8). Cambio en producción con `Seed:ResetPasswords` (rota el `SecurityStamp`, IT-SEC-05). Nunca en el repo | Cerrado |
| H6-10 | **E2E-02 falló en `main`** (`cefa773`, [run 46689048766](https://github.com/diegoaguayooo/celd/actions/runs/46689048766), 2 intentos) con el mismo árbol que pasó en el PR: el helper `openItem` hacía clic en la tarjeta mientras React reemplazaba la lista de la búsqueda, el clic caía en un elemento que desaparecía y no navegaba. Falla de la prueba, no de la app. | Captura y `error-context.md` del run | NFR-TEST-002, NFR-CI-001 | Media | `openItem` espera a que la lista tenga solo el resultado buscado antes del clic. No se desplegó nada hasta tener `main` en verde | Cerrado al quedar `main` en verde |
| H6-11 | **Reflow a 320 px (WCAG 1.4.10, AA):** en Mis reservas y en la Cola de Staff la lista se salía 80 px de la pantalla y el estado de cada reserva quedaba oculto, y en la barra "Mis reservas" se encimaba con el avatar. axe no lo detecta: salió en la auditoría manual del 2 dic. La misma auditoría dio WCAG 2.2 A/AA sin violaciones y lo que falta para AAA (contraste 7:1, objetivos de 44 px) | [Auditoría](01-accesibilidad.md) | NFR-USAB-001, AC-11 | Media | `minmax(0, 1fr)` en panel y login, navegación en su propia fila bajo 520 px, tamaño base en `100%`, `scroll-padding-top`. Además, **modo accesible** opcional (botón arriba a la derecha) que cumple AAA de contraste y objetivos. Pruebas A11Y-02 y A11Y-03 | Cerrado: PR #15, CI de `main` en verde ([run 46992248838](https://github.com/diegoaguayooo/celd/actions/runs/46992248838)) y en producción desde `c328c9f` |
| H6-12 | README, RTM y evidencia tenían estados viejos de AC-13/AC-15 y el deck del repo no era el que se presenta. README §10 decía que faltaba el testigo y Q-01; §12 que AC-13 estaba pendiente y que cambiar una contraseña requería tocar la BD; la nota "Evidencia vigente" del RTM seguía en `ba4e951` y 138/138; la tabla del testigo decía "AC-13 sigue parcial"; el repo tenía el deck de 16 slides y no el de 9 que se presenta. Encontrado con la revisión final del 2 dic contra `56f56f1` (`docs/week6/02-revision-final-claude-code.md`) | Checklist de la revisión final (PR #16) | NFR-DOC-001, NFR-TRC-001 | Baja | README §10/§12 al día y §12 alineado con la slide de limitaciones; RTM con nota vigente (run 46758590642) y la de `ba4e951` como histórica; SHA de NFR-TRC-001 y AC-15 corregidos; nota agregada en la tabla del testigo; deck conciso en `docs/week6/` con link en el README | Cerrado en PR #16 |
| H6-13 | **E2E-02 falló una vez en el PR #18** ([run 46995530318](https://github.com/diegoaguayooo/celd/actions/runs/46995530318), `7ba3b54`, solo docs): en el segundo `openItem` (student2) Playwright registró el clic sobre el enlace del item ("click action done"), pero la SPA no navegó ni pidió el detalle (`/api/equipment/{id}`); la página quedó en el catálogo. El mismo código pasó en el CI de `main` (`c328c9f`, run 46992248838), en `ec9c270` y en DEP-01 contra producción (8/8). Se descartó con la traza la hipótesis del temporizador de la búsqueda en vivo (no hubo navegación que revertir) y no se reprodujo en local (90 corridas, CPU ×6 y clic forzado entre 200 y 255 ms después de escribir) | Traza, `error-context.md` y red del artefacto del run | NFR-TEST-002, NFR-CI-001 | Media | Causa sin confirmar. Candidata: `TransitionLink` cancela el clic nativo y navega dentro de `startViewTransition`; si ese callback no corre, el clic se pierde. Siguiente paso: registrar `pageerror`/consola en las E2E y evaluar un respaldo en `withViewTransition` si el callback no corre. No se debilitó la prueba | Abierto |

## B. Discusión del Day 6 (profesor y otros grupos)

> **Pendiente de completar por el equipo durante la clase.** Anotar quién lo dijo, qué dijo, si se acepta o se rechaza (con razón) y la evidencia del cambio.

| # | Quién | Comentario | Requisito | ¿Se acepta? | Acción / razón del rechazo | Evidencia (run, SHA) |
|---|---|---|---|---|---|---|
| D6-01 | | | | | | |
| D6-02 | | | | | | |
| D6-03 | | | | | | |
| D6-04 | | | | | | |

Preguntas que la guía sugiere usar para revisarnos entre grupos: riesgos de seguridad no vistos, hardening insuficiente, complejidad innecesaria, debilidades de CI/CD, riesgos de despliegue, pruebas faltantes y problemas de mantenibilidad.

## C. Después de la discusión: revisar y verificar (antes del Day 7)

| Paso de la guía | Qué haremos | Estado |
|---|---|---|
| Evaluar hallazgos e implementar hardening adicional justificado | Sección B + candidatos de abajo | Pendiente |
| Corregir defectos y mejorar CI/CD y despliegue | Configurar `VERCEL_TOKEN`, `VERCEL_ORG_ID`, `VERCEL_PROJECT_ID`, `CELD_PROD_URL` para el job `deploy`; *branch protection* en `main` | Pendiente (requiere admin del repo) |
| Regresión y verificación en producción | CI completo + DEP-01 sobre el nuevo SHA: hecho para `ba4e951` y para `fbcf4cc` (contraseñas nuevas, H6-09/H6-10). Repetir si la discusión trae más cambios | Hecho para `fbcf4cc` y para `c328c9f` (2 dic, DEP-01 8/8) |
| Actualizar docs, ADRs, RTM y este log | — | Continuo |
| Redeploy y evidencia de cierre con el nuevo SHA | `fbcf4cc` y después `c328c9f` desplegados y verificados (E2E 6/6 y 8/8, `docs/week5/03-pruebas-y-evidencia.md`) | Hecho para `c328c9f` |

### Candidatos que todavía no se implementan (riesgo aceptado, con razón)

| Recomendación | Decisión por ahora | Razón |
|---|---|---|
| Limitar intentos de login (*rate limiting*) | Aceptado como riesgo, propuesto para Day 7 | Necesita una respuesta 429 y FR-ERR-001 / CLAUDE.md fijan 6 tipos de error: es una decisión de contrato del equipo. Las contraseñas demo tienen ≈ 42.6 bits (H6-09): adivinarlas en línea no es práctico, pero el *rate limiting* sigue siendo defensa en profundidad para el Day 7. |
| Fijar las GitHub Actions por SHA | Rechazado por ahora | Más seguro, pero sin Dependabot es difícil de mantener; se usan versiones mayores oficiales. |
| Varias regiones / plan pago | Rechazado | El plan Hobby es una región (`iad1`); el SRS no pide alta disponibilidad. |
| Respaldo automático programado | Pendiente de evaluar | El plan gratis de Supabase tiene opciones limitadas; por ahora `pg_dump` manual antes de cada release con migración. |
