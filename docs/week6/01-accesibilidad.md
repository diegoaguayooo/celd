# Auditoría de accesibilidad y modo accesible (2 dic 2026)

**Requisitos:** NFR-USAB-001, AC-11 · **Hallazgo:** H6-11 · **Pruebas nuevas:** A11Y-02, A11Y-03, `a11yPrefs.test.ts`

## 1. Cómo se revisó

Contra la app local completa (API + PostgreSQL + SPA), con `student1` y `staff1`. Pantallas revisadas: catálogo (anónimo y con sesión), login, login con errores, 404, detalle de un item, Mis reservas, Cola de Staff y Cola de Staff a 375 px.

| Revisión | Herramienta | Qué mide |
|---|---|---|
| Automática | axe-core 4 (Playwright) con WCAG 2.0, 2.1 y 2.2 A/AA, best-practice y AAA | Contraste, nombres accesibles, landmarks, ARIA, tamaño de objetivos (2.5.8) |
| Teclado | Playwright, recorrido con Tab | Orden del foco y foco visible |
| Reflow (1.4.10) | Ventana de 320 px | Que nada se salga de la pantalla en horizontal |
| Espaciado de texto (1.4.12) | Estilos de prueba: interlineado 1.5, letras 0.12em, palabras 0.16em | Que no se recorte texto |
| Objetivos | Medición de cada control | Mínimo 24 px (AA, 2.5.8) y 44 px (AAA, 2.5.5) |

## 2. Resultados antes del cambio

| Nivel | Resultado |
|---|---|
| WCAG 2.2 A/AA (axe) | **0 violaciones** en todas las pantallas, con la página ya cargada. Hubo fallos de contraste con texto `#000000` en una primera corrida, pero se debían a que axe midió antes de que el servidor de desarrollo de Vite aplicara el CSS. Con el build de producción (el que usa el CI) no aparecen |
| best-practice (axe) | 0 violaciones |
| Teclado | Orden lógico, con el enlace "Saltar al contenido" primero. Todo control tiene foco visible: anillo de 3 px, o `:focus-within` en el buscador |
| Espaciado de texto | Nada se recorta |
| Objetivos AA (24 px) | Cumple. Las tarjetas del catálogo son clicables completas |
| **Reflow a 320 px** | **Falla (AA).** En Mis reservas y en la Cola de Staff, la lista se salía 80 px a la derecha y el estado de cada reserva quedaba fuera de la pantalla. En la barra superior, "Mis reservas" se encimaba con el avatar |
| AAA contraste 7:1 (1.4.6) | No cumple: texto secundario 5.2–5.9:1, verde "Available" 6.6:1, insignias de estado 5.8:1 |
| AAA objetivos 44 px (2.5.5) | No cumple: chips, paginación y botones pequeños miden 34–36 px |

## 3. Correcciones para todos (sin activar nada)

- **Reflow:** las columnas del panel y del login usan `minmax(0, 1fr)` en vez de `1fr`, así el título más largo ya no estira la columna. Bajo 520 px, la navegación pasa a su propia fila.
- **Tamaño base `100%` en vez de `16px`:** se respeta el tamaño de letra que la persona configuró en su navegador (antes se ignoraba).
- **`scroll-padding-top`:** al moverse con Tab, lo enfocado no queda debajo de la barra fija (2.4.11).
- **"Saltar al contenido"** se esconde con `transform` y no con `top: -48px`, que con texto grande dejaba asomar el enlace.
- **Desplazamientos suaves** (`scrollIntoView`): pasan a instantáneos si la persona pidió menos movimiento.
- **Colores forzados** (Alto contraste de Windows): los switches, chips e insignias tienen borde propio, porque antes su estado dependía solo de un color de fondo que el sistema reemplaza.

## 4. Modo accesible

Botón **Accesibilidad** en la esquina superior derecha de la barra, en todas las pantallas y también sin sesión. Abre un panel no modal (patrón *disclosure*): Escape lo cierra y devuelve el foco al botón, y un clic fuera también lo cierra. Cada cambio se anuncia en una región `role="status"`.

- **Modo accesible:** un solo switch que activa todo lo de abajo.
- **Alto contraste:** paleta propia con texto de al menos 7:1 (AAA), bordes de 3:1, fondos sólidos y sin la escena desenfocada ni transparencias.
- **Tamaño del texto:** Normal, Grande (125 %) o Muy grande (150 %), sobre el tamaño del navegador. Con "Muy grande", la barra deja de ser fija para no tapar media pantalla del teléfono.
- **Sin animaciones:** quita animaciones, transiciones entre pantallas (View Transitions), la deriva del fondo y los desplazamientos suaves.
- **Lectura fácil:** fuente Atkinson Hyperlegible (pensada para baja visión), interlineado de 1.7, más espacio entre letras y palabras, y los nombres largos se muestran completos en vez de recortarse con "…".
- **Enlaces y botones visibles:** enlaces subrayados, foco de 4 px con un anillo oscuro alrededor (se ve sobre cualquier fondo) y controles de al menos 44 × 44 px (AAA).

**Dónde se guarda:** solo en el navegador (`localStorage`, clave `celd.a11y`). No viaja al servidor ni cambia nada de la cuenta, la sesión o los permisos. Se aplica antes del primer render, así que no parpadea. Si la persona nunca tocó el panel, se respeta lo que pida el sistema (`prefers-contrast: more`, `prefers-reduced-motion`).

**Resultado con el modo activo:** axe con WCAG A/AA, AAA y best-practice da **0 violaciones** en catálogo, login, detalle y Mis reservas. A 320 px con texto al 150 %, ninguna pantalla se desborda.

## 5. Pruebas

| ID | Qué verifica |
|---|---|
| A11Y-02 | El botón está arriba a la derecha y se opera con teclado. El switch activa los cinco ajustes y lo anuncia. Escape cierra el panel y devuelve el foco. El modo sigue activo al recargar. axe AAA + best-practice da 0 violaciones en 4 pantallas. A 320 px con 150 % no hay desborde. "Restablecer" quita todo |
| A11Y-03 | Sin el modo: a 320 px no hay desborde en catálogo, Mis reservas ni login, y la navegación no se encima con el botón |
| `a11yPrefs.test.ts` | Lectura de lo guardado (tolera valores rotos), valores del sistema, cuándo el modo está completo y qué atributos se aplican |

**Corrida local (2 dic 2026), con la SPA construida y servida como en el CI (`vite build` + `vite preview`):**
- A11Y-01, A11Y-02, A11Y-03, E2E-04 y E2E-05 pasan, en dos corridas seguidas.
- E2E-02 falla en las dos, por un dato de la base local: el "Rode NT-USB Microphone" quedó reservado de una corrida anterior del 30 de noviembre. No tiene que ver con este cambio.
- La evidencia que cuenta es la del CI con una base nueva, y se anota en el RTM con su run y su SHA.

## 6. Lo que esto no cubre

- No reemplaza una prueba con lector de pantalla real (VoiceOver o NVDA) ni con personas usuarias. La estructura (landmarks, nombres, regiones `status`/`alert`) está verificada por axe y por los selectores de Playwright, que usan roles y nombres accesibles.
- La paleta AAA se verificó con axe sobre las pantallas principales. Los avisos (toasts) y los estados de error usan los mismos tokens, pero no se escanearon uno por uno.

## 7. Paleta navy (2 dic 2026)

Por pedido del equipo, todo el proyecto pasa de la paleta "bosque" (EBAE29 · 589C80 · 132228 · F5EED2) a esta: **031627 · FDFFFC · 389F91 · E8373A · EF6C01**. Las razones de contraste se midieron con la fórmula de WCAG 2.2 y después con axe sobre el build de producción.

| Uso | Color | Contraste medido |
|---|---|---|
| Fondo / texto principal | 031627 / FDFFFC | 18.2:1 |
| Texto secundario (FDFFFC al 68 %) | sobre vidrio en la zona más clara de la escena | 6.0:1 |
| Botón principal | EF6C01 con texto 031627 | 5.9:1 |
| Enlaces y "Tu reserva" (texto naranja) | FF9A52, más claro que EF6C01 | 5.2:1 en el peor fondo. EF6C01 como texto daba 3.55:1 |
| Disponible (texto verde) | 4FC1B1, más claro que 389F91 | 5.0:1 en el peor fondo. 389F91 se usa en puntos e íconos (4.8:1, mínimo 3:1) |
| Error y cancelar (texto rojo) | FF8E90, más claro que E8373A | ≥ 4.9:1. E8373A como texto daba 4.39:1 |
| Botón destructivo | C8242A, más oscuro que E8373A, con texto blanco | 5.6:1. E8373A daba 4.15:1 |
| Foco | Anillo EF6C01 | 5.9:1 (mínimo 3:1) |

**Regla:** los cinco colores de la paleta se usan tal cual como fondos, bordes e íconos. Cuando alguno no llega a 4.5:1 como texto, se usa un tono más claro u oscuro del mismo matiz, nunca un color distinto. El modo de alto contraste tiene sus propios tonos de la misma paleta, con 7:1 o más (AAA).

**Corrección extra:** el botón "Cancelar reserva", sobre una fila seleccionada, quedaba en 3.4:1 porque se aclaraba con blanco translúcido. Ahora tiene un fondo navy, así que da ≥ 4.9:1 en cualquier fila.

**Verificación (build de producción, local):**
- **Tema base:** axe con WCAG 2.2 A/AA y best-practice da 0 violaciones en 13 combinaciones de pantalla y estado: catálogo con y sin sesión, login, login con errores, 404, detalle, Mis reservas (normal, con fila seleccionada y con hover), hover sobre "Cancelar reserva", Cola de Staff (escritorio y 375 px) y panel de Accesibilidad.
- **Modo accesible:** A11Y-02 pasa, con 0 violaciones también en AAA.
- **Suite E2E:** 7 de 8 en dos corridas. Falla solo E2E-02, por el dato de la base local descrito en la sección 5.
