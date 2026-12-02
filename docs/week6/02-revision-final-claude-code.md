# CELD Day 6: revisión final para Claude Code

2 dic 2026 · Luis Cátala · Copia del doc https://claude.ai/artifact/8H9xxVcyyVL37HnZrHoh2s

## Cómo usar este doc

Este doc es la **orden de trabajo** para que Claude Code revise el repo contra la rúbrica del Day 6 y actualice lo que esté desactualizado. Está escrito para que Claude Code lo siga paso a paso y para que el equipo vea qué se revisó.

Abre Claude Code en la carpeta del repo y pega este prompt:

```
Lee CLAUDE.md y docs/week6/02-revision-final-claude-code.md. Sigue ese documento en orden:
1) corre el checklist de verificación y anota el resultado observado de cada punto;
2) haz los cambios de la sección "Cambios a hacer" en una rama nueva y abre UN PR hacia main
   que mencione los IDs de requisitos y hallazgos;
3) no toques nada de la sección "Lo que solo puede hacer una persona": déjalo listado;
4) termina con el reporte en el formato de la última sección.
No inventes resultados. Si un comando no se puede correr, dilo y sigue.
```

**Orden recomendado:** primero el checklist (solo lectura), después los cambios y al final el reporte. Si algo del checklist sale distinto a lo esperado, Claude Code debe **parar y avisar** antes de cambiar documentos que dependan de ese dato (por ejemplo, si `/api/version` ya no dice `fbcf4cc`).

**Nota:** este archivo se creó sin commit en la carpeta local mientras estaba activa la rama `week6/modo-accesible` (PR #15). Al crear la rama `week6/revision-final` desde `origin/main`, llevar este archivo a esa rama y **no** incluirlo en el PR #15.

## Estado verificado (2 dic 2026, 18:45 hora de PR)

Datos comprobados contra GitHub. Claude Code debe **re-confirmarlos** (checklist) antes de usarlos.

| Dato | Valor | Fuente |
| --- | --- | --- |
| Repo | `diegoaguayooo/celd`, **público** | `gh api repos/diegoaguayooo/celd` |
| HEAD de `main` | `56f56f1` (merge del PR #14) | `git log origin/main` |
| Release en producción | `fbcf4cc` (merge del PR #12) | `/api/version`, `docs/week5/03-pruebas-y-evidencia.md` |
| CI de `main` vigente | run `46758590642` en `56f56f1`: todos los jobs en verde; `deploy` **skipped** (sin secrets de Vercel) | `gh run view 46758590642` |
| Conteos | 139/139 API (PostgreSQL real) · 18/18 Vitest · E2E 6/6 | mismo run |
| CI del release | run `46693183844` en `fbcf4cc`, 139/139 | `docs/rtm.md` |
| AC-14 | `46553805708` verde (`a5153c7`) → `46554342336` rojo, 8/138 (`a95bd86`) → `46555418421` verde (`418f20b`) | PR #7 |
| AC-15 | Pass: DEP-01 sobre `fbcf4cc` (E2E 6/6, persistencia, nuevas 200 / viejas 401) + testigo sobre `ba4e951` + Q-01 aprobado | `docs/week5/03-pruebas-y-evidencia.md` |
| AC-13 | Pass: DOC-01 de Fernando desde clon limpio de `ab5facb` (H6-08) | mismo archivo, sección DOC-01 |
| RTM | 16/16 AC en Pass · 43/44 requisitos (NFR-TRC-001 en progreso) | `docs/rtm.md` |
| PR abierto | #15 `week6/modo-accesible` (NFR-USAB-001, AC-11, H6-11) | `gh api repos/diegoaguayooo/celd/pulls?state=open` |
| Deck en el repo | `docs/week6/CELD_Day6_Grupo1.pptx` = deck **viejo de 16 slides** | `git log -- docs/week6/*.pptx` |
| Deck nuevo | 9 slides (portada + 7 preguntas + cierre), fuera del repo: `~/Desktop/celd/Day6/CELD_Day6_Grupo1_conciso.pptx`; también existe `CELD_Day6_Grupo1_v2.pptx` | carpeta local |
| Ejemplo de contraseña en README/operaciones | `pino-cacao-faro-trigo-47` **no** es una contraseña real (comparado sin imprimir) | `.local/produccion-credenciales.txt` |

**No verificado desde la nube:** que `https://celd-grupo1.vercel.app` responda ahora mismo (la sesión de Claude no podía llegar al dominio). Es el primer punto del checklist.

## Reglas que no se rompen

Vienen de `CLAUDE.md` y de la guía del Day 6. Si una tarea choca con una regla, gana la regla y se reporta.

1. **No push directo a `main`.** Rama nueva (sugerida: `week6/revision-final`) y un PR. El PR menciona los IDs que toca (ej. `NFR-TRC-001`, `NFR-DOC-001`, `AC-13`, `AC-15`).
2. **No desplegar.** Nada de `vercel deploy`, promote ni cambios de variables. Producción debe seguir en `fbcf4cc` para que coincida con las slides.
3. **No inventar resultados.** Solo se escribe "Pass" con un run o evidencia ejecutada y su SHA. Lo que no se pudo correr se reporta como "No verificado".
4. **Cero secretos.** No abrir, imprimir ni copiar valores de `.local/`, variables de Vercel, GitHub Secrets ni cadenas de conexión. Para comparar algo, usar `grep -q` sin mostrar el contenido.
5. **No debilitar el SRS** (`docs/srs/CELD-SRS-v1.1.1.md`) ni reinterpretar un requisito para que algo pase.
6. **MCP de Supabase y Vercel:** no se usan para esta revisión. Lo que se ejecute por MCP no es evidencia.
7. **No borrar historia.** Las notas viejas del RTM y de la evidencia (ej. el release `ba4e951`) se marcan como históricas, no se eliminan. Las decisiones de arquitectura cambian solo con un ADR nuevo o una fila en su historial.
8. **Docs y comentarios en español**; nombres de código en inglés.
9. **No tocar el PR #15** (`week6/modo-accesible`): es de otro miembro. Solo se reporta su estado.

## Checklist de verificación contra la rúbrica

Solo lectura. Para cada punto, anotar **resultado observado** (no el esperado) y si cumple. `R=diegoaguayooo/celd`.

### A. Penalidades 0/F (revisar primero)

| # | Qué se revisa | Comando o acción | Esperado |
| --- | --- | --- | --- |
| A1 | Repo público | `gh api repos/$R --jq .visibility` y `git clone https://github.com/$R /tmp/celd-anon` sin credenciales | `public`; el clon funciona |
| A2 | Repo compila desde clon limpio | En `/tmp/celd-anon`: `dotnet build Celd.sln -c Release` y `cd client && npm ci && npm run build` (si hay SDK 8 y Node 20) | Build OK. Si no hay herramientas, citar los jobs verdes de `run-local` ×3 del run `46758590642` |
| A3 | Deploy accesible | `curl -s https://celd-grupo1.vercel.app/api/health` y `curl -s https://celd-grupo1.vercel.app/api/version` | `Healthy`; SHA que empieza con `fbcf4cc` |
| A4 | Deploy carga sin sesión | `curl -s -o /dev/null -w '%{http_code}' https://celd-grupo1.vercel.app/` | `200` |
| A5 | Link de la presentación | Confirmar qué deck se entrega y que su URL abre sin login (ver tarea C1) | URL pública del deck correcto |

Si A1, A3 o A4 fallan: **parar y avisar al equipo de inmediato.**

### B. Repositorio (50 pts)

| # | Criterio | Qué revisar | Esperado |
| --- | --- | --- | --- |
| B1 | Requisitos y trazabilidad (5) | `docs/rtm.md`: conteo de filas Pass vs total; cada Pass tiene run y SHA | 43/44 y 16/16 AC; NFR-TRC-001 "En progreso" |
| B2 | Arquitectura (10) | `docs/adr/ADR-001..003`, `docs/week5/01-arquitectura-evolucion.md`; los controllers no tienen capa de servicios; solo `CurrentUser` y `ReservationTransitions` como helpers | Coincide con Profile A |
| B3 | Implementación (10) | Ningún DTO de `server/Celd.Api/Contracts/Dtos.cs` recibe `studentId` ni `role`; todas las transiciones llaman `ReservationTransitions.Apply`; cambio + historial en un solo `SaveChangesAsync`; no hay `HttpDelete` | Sin violaciones |
| B4 | V&V (10) | `gh run view 46758590642 --json jobs`; buscar `UseInMemoryDatabase` en `tests/` | Todo verde; cero InMemory |
| B5 | Hardening (5) | `server/Celd.Api/Program.cs`: cabeceras (`nosniff`, `DENY`, CSP, `no-store`), límite 64 KB, HSTS en producción, Data Protection en BD, fail fast | Presentes y citados en `docs/week5/02-hardening.md` |
| B6 | CI/CD (5) | `.github/workflows/ci.yml`: triggers, gates, deploy solo en `main` con environment `production` | Coincide con la slide 6 |
| B7 | Documentación (5) | README, `docs/operaciones.md` (rollback, respaldos), `.env.example` sin valores | Sin contradicciones con el estado real (ver C2–C5) |
| B8 | Secretos | `git grep -n -I -i -e "Password=" -e "pwd=" -e "postgres://" -e "VERCEL_TOKEN=" origin/main` | Solo nombres de variables o ejemplos, ningún valor real |

### C. Deploy (15 pts), revisión manual en ventana privada

| # | Criterio | Acción | Esperado |
| --- | --- | --- | --- |
| D1 | Funcional (5) | student1 reserva → staff1 pickup → return | Historial con 3 eventos |
| D2 | Seguridad (3) | Como student1: `fetch('/api/staff/reservations').then(r=>r.status)`; sin sesión | `403`; `401` |
| D3 | Integridad (3) | Recargar con F5 después del return | Los datos siguen |
| D4 | Usabilidad/rendimiento (2) | Catálogo carga; navegación con teclado | Sin errores en consola |
| D5 | Integridad del deploy (2) | `/api/version` | `fbcf4cc…` |

Claude Code puede hacer A3/A4/D5 con `curl`; D1–D4 los hace una persona (ver sección de personas).

### D. Presentación (35 pts)

Abrir el deck elegido con `python -m markitdown` o un extractor de texto y revisar:

| # | Qué revisar | Esperado |
| --- | --- | --- |
| P1 | Una slide por pregunta (7) + portada + cierre | ~9 slides |
| P2 | Cada slide trae la evidencia que pide la guía: Q1 tabla antes/después; Q2 diagrama de fronteras; Q3 concurrencia y transacción; Q4 dev vs prod; Q5 workflow + AC-14; Q6 pipeline + AC-15 + SHA; Q7 arquitectura + pros/contras + AC-13 | Todo presente |
| P3 | Todos los números del deck coinciden con la tabla de estado (SHA, runs, 139/18/6, 16/16, 43/44) | Sin diferencias |
| P4 | Los tres miembros tienen slides asignadas | Diego, Luis y Fernando |
| P5 | Slide de limitaciones declara lo incompleto | Coincide con README §12 y el RTM |
| P6 | Ninguna contraseña ni valor secreto en slides o notas | Cero |

## Cambios a hacer (C1–C7)

Todo en **una rama** (`week6/revision-final`) y **un PR**. Cada tarea dice qué archivo tocar y cuándo está terminada. Los números de línea son de `56f56f1`; buscar por el texto si cambiaron.

### C1. Presentación en el repo con link público (evita 0/F)

- **Antes de empezar, preguntar al equipo cuál deck se presenta:** `CELD_Day6_Grupo1_conciso.pptx` (9 slides, generado con Claude) o `CELD_Day6_Grupo1_v2.pptx`. No elegir por cuenta propia.
- Copiar el deck elegido a `docs/week6/CELD_Day6_Grupo1.pptx` (reemplaza el de 16 slides; el viejo queda en el historial de git, mencionarlo en el commit).
- Validar que abre: `python -c "from pptx import Presentation; p=Presentation('docs/week6/CELD_Day6_Grupo1.pptx'); print(len(p.slides))"`.
- Revisar slides **y notas** buscando contraseñas o valores secretos (P6).
- En el README, cerca de la línea de "Aplicación desplegada", agregar: `**Presentación del Day 6:** [docs/week6/CELD_Day6_Grupo1.pptx](https://github.com/diegoaguayooo/celd/blob/main/docs/week6/CELD_Day6_Grupo1.pptx)`.
- **Terminado:** el archivo abre, tiene el número de slides esperado y el link del README apunta a él.

### C2. README §10 (línea ~162): quitar "falta la verificación con testigo"

Cambiar la última oración por algo como: *"AC-15 en Pass: Q-01 aprobado por el profesor (1 dic 2026), recorrido con testigo sobre `ba4e951` y DEP-01 automatizado sobre el release de cierre `fbcf4cc` (E2E 6/6, persistencia). Evidencia en `docs/week5/03-pruebas-y-evidencia.md`."* **Terminado:** §10 no contradice al RTM.

### C3. README §12 (línea ~181): AC-13 ya no está pendiente

Reemplazar la viñeta de AC-13 por: *"AC-13 en Pass (DOC-01 de Fernando desde un clon limpio de `ab5facb`, H6-08); falta el registro paso a paso con capturas."* Esto coincide con la slide de limitaciones. **Terminado:** §12 lista solo limitaciones reales y coincide con la slide 9.

### C4. `docs/rtm.md`: encabezado de evidencia vigente

- La nota "**Evidencia vigente (1 dic 2026)**" (línea ~7) todavía habla de `ba4e951` y 138/138. Convertirla en histórica ("Evidencia del release `ba4e951` (histórica)") y agregar arriba una nota vigente: CI de `main` en `56f56f1`, run `46758590642`, 139/139 API, 18/18 Vitest, E2E 6/6, `deploy` omitido por falta de secrets; release en producción `fbcf4cc` (run `46693183844`). **Antes de escribir los conteos, confirmarlos en el log del run.**
- Fila **NFR-TRC-001** (línea ~85): columna SHA dice `ba4e951`; actualizar al SHA del commit de este PR después del merge, o a `56f56f1` si se revisa contra ese.
- Fila **AC-15** (línea ~108): columna SHA `ba4e951` → `fbcf4cc (testigo en ba4e951)`.
- **No cambiar ningún resultado a Pass.** Solo se corrigen referencias. **Terminado:** las tres notas de arriba del RTM no se contradicen y el conteo sigue en 43/44 y 16/16.

### C5. `docs/week5/03-pruebas-y-evidencia.md` (línea ~165)

La tabla del testigo dice "AC-13 sigue parcial". No borrar: agregar al final de esa celda *"(actualizado 1 dic: AC-13 en Pass con DOC-01 de Fernando, ver sección DOC-01)"*. **Terminado:** quien lea la tabla no concluye que AC-13 está incompleto.

### C6. Registrar el hallazgo en `docs/week6/00-hallazgos-day6.md`

Agregar una fila en la sección A con el siguiente ID libre (probablemente **H6-12**; revisar que el PR #15 no lo haya usado): *"README, RTM y evidencia tenían estados viejos de AC-13/AC-15 y el deck del repo no era el que se presenta"*, severidad Baja, requisito `NFR-DOC-001`, `NFR-TRC-001`, estado "Cerrado en PR #<n>". **No llenar la sección B**: es para la discusión del Day 6.

### C7. PR y verificación posterior

- Título sugerido: *"Revisión final del Day 6: deck en el repo y estados de AC-13/AC-15 al día (NFR-DOC-001, NFR-TRC-001, AC-13, AC-15)"*.
- Cuerpo: lista de cambios C1–C6 y el resultado del checklist.
- Esperar CI verde y anotar el run ID.
- **No hacer merge sin aprobación de un miembro del equipo.** Después del merge, confirmar que el job `deploy` salió *skipped* y que `/api/version` sigue en `fbcf4cc`.

## Lo que solo puede hacer una persona

Claude Code las deja listadas en el reporte, con el estado que observó. No las intenta.

| # | Quién | Qué | Por qué no Claude Code |
| --- | --- | --- | --- |
| H1 | Equipo | Decidir qué deck se presenta (C1) | Es una decisión del grupo |
| H2 | Cualquiera | Abrir en **ventana privada**: repo, deploy y link del deck | La rúbrica pide verificarlo como lo verá el profesor |
| H3 | Cualquiera | Recorrido D1–D4 en producción (login, Reserve → Pickup → Return, 403, F5) | Requiere las contraseñas demo, que Claude no debe escribir |
| H4 | Revisor del PR | Aprobar y hacer merge del PR de C7 | Regla del equipo: revisión humana |
| H5 | Diego (admin) | Branch protection en `main` | Requiere permisos de admin |
| H6 | Autor del PR #15 | Decidir si se hace merge antes de clase; **no desplegarlo** antes de la presentación | Cambiaría el SHA de producción |
| H7 | Luis | Confirmar en Supabase la rotación de la contraseña de la BD (H5-11) | Es una credencial |
| H8 | Equipo | Después del Day 6: llenar la sección B de `00-hallazgos-day6.md` con lo discutido y seguir los pasos "After discussion" de la guía (cambios, regresión, redeploy con nuevo SHA) | Depende de la discusión en clase |

## Formato del reporte final

Claude Code termina con este reporte en el chat y lo pega también en el cuerpo del PR. Corto, sin relleno.

```
## Revisión final Day 6, <fecha y hora>, contra <SHA de main>

### 0/F
A1 repo público: <observado> · Cumple / No cumple
A2 build limpio: <observado o run citado>
A3 /api/health y /api/version: <observado>
A4 deploy sin sesión: <código HTTP>
A5 link del deck: <URL> · <abre / no verificado>

### Repositorio (B1–B8)
<una línea por punto: observado · Cumple / No cumple / No verificado>

### Deploy (D1–D5)
D5: <observado>
D1–D4: pendiente de persona (H3)

### Presentación (P1–P6)
<una línea por punto; si P3 falla, listar cada número distinto>

### Cambios hechos
PR #<n>, rama week6/revision-final, CI run <id>: <verde/rojo>
C1 … C6: <hecho / no hecho y por qué>

### Para personas
H1–H8 con el estado observado

### Riesgos que quedan
<lista corta, sin repetir lo anterior>
```

**Reglas del reporte:** cada "Cumple" lleva lo observado (comando y salida resumida, o run ID). Lo que no se pudo correr dice "No verificado" y la razón. Nunca se pega un valor secreto.
