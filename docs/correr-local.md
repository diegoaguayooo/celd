# Correr CELD en tu laptop

Un solo comando levanta todo: la base de datos PostgreSQL, el API (http://localhost:5080) y la web (http://localhost:5173), y te da los usuarios demo para entrar.

## 1. Lo que necesitas instalado

| Programa | Versión | Cómo revisarlo | Descarga |
|---|---|---|---|
| .NET SDK | **8** (el repo lo fija en `global.json`; uno 9 o 10 solo no sirve) | `dotnet --list-sdks` | https://dotnet.microsoft.com/download/dotnet/8.0 |
| Node.js | **20.19 o más nuevo** (lo pide Vite 8; ver `.nvmrc`) | `node --version` | https://nodejs.org |
| Git | cualquiera | `git --version` | https://git-scm.com |

**Base de datos:** no hace falta instalarla aparte. El script usa, en este orden:

1. La base de datos de la variable `CELD_CONNECTION`, si la defines.
2. **Docker**, si Docker Desktop está abierto.
3. **Windows:** PostgreSQL 16 *portable*. Antes de descargarlo (unos 300 MB, de get.enterprisedb.com) el script te pregunta. Se guarda dentro del repo en `.local\pgsql`: no instala servicios ni toca nada de Windows.
   **macOS / Linux:** el PostgreSQL 16 que tengas instalado (por ejemplo `brew install postgresql@16`).

## 2. Bajar el código

```bash
git clone https://github.com/diegoaguayooo/celd.git
cd celd
```

## 3. Levantar todo

**Windows:** doble clic en `correr-celd.cmd`, en la raíz del repo.
O desde PowerShell:

```powershell
.\scripts\run-local.ps1
```

**macOS / Linux:**

```bash
scripts/run-local.sh
```

La primera vez tarda unos minutos (descarga de paquetes NuGet y npm, y en Windows sin Docker, la de PostgreSQL). Al terminar se abre el navegador en http://localhost:5173 y el script muestra algo así:

```
================ CELD está corriendo ================
Web: http://localhost:5173    API: http://localhost:5080

Usuarios demo (contraseñas generadas en esta computadora):
  student1  (Student)  k3j9...
  student2  (Student)  p0x2...
  staff1    (Staff)    a8m1...
```

Las contraseñas se generan al azar en tu computadora (4 palabras + 2 dígitos, p. ej. `pino-cacao-faro-trigo-47`: fácil de dictar y ≈ 42.6 bits) y se guardan en `.local/` (esa carpeta está en `.gitignore`: nunca se sube al repo). **No son las de producción:** cada copia local tiene las suyas y las de https://celd-grupo1.vercel.app las entrega el equipo por un canal privado (H6-08). Si ya habías corrido el script antes, sigues con tus contraseñas viejas hasta que hagas el reset del paso 5.

## 4. Qué probar (guion de 3 minutos)

1. **Sin iniciar sesión:** el catálogo muestra los 8 items y su estado. Prueba buscar "camera" y filtrar por "Laptop".
2. **Entra como `student1`:** abre "Manfrotto Tripod" → **Reservar**. El estado cambia a *Unavailable*.
3. **Mis reservas → Ver detalle:** aparece el historial (`Created → Reserved`, por Student One).
4. **Cierra sesión y entra como `student2`:** el mismo item sale *Unavailable* y el botón Reservar está deshabilitado.
5. **Entra como `staff1` → Cola de Staff:** filtra por *Reserved*, abre la reserva y haz **Registrar pickup** y luego **Registrar return**.
6. **Vuelve al catálogo:** el trípode está *Available* otra vez, y el historial tiene 3 eventos.
7. **Extra:** con `student1`, reserva y cancela algo, y revisa que el item vuelve a estar disponible.

## 5. Apagar, reiniciar, empezar de cero

| Qué | Windows | macOS / Linux |
|---|---|---|
| Apagar | Cierra las ventanas "CELD API" y "CELD Web", y luego `.\scripts\run-local.ps1 -Stop` | `scripts/run-local.sh --stop` |
| Volver a levantar | `correr-celd.cmd` (reusa la BD y las contraseñas) | `scripts/run-local.sh` |
| Borrar los datos y las contraseñas | `.\scripts\run-local.ps1 -Reset` | `scripts/run-local.sh --reset` |

## 6. Problemas comunes

| Síntoma | Solución |
|---|---|
| "Falta el .NET SDK 8" o "Falta Node.js" | Instálalo con el link de la tabla del paso 1 y abre una ventana nueva. |
| Windows no deja ejecutar el script | Usa `correr-celd.cmd`: ya lo corre con `-ExecutionPolicy Bypass` solo para ese proceso. |
| "El API no respondió" | Mira la ventana "CELD API" (macOS/Linux: `.local/api.log`). Lo más común: el puerto 5080 ya está ocupado. |
| No puedo entrar con las contraseñas que salen | La BD se creó con otras contraseñas. Corre el reset del paso 5 y vuelve a levantar. |
| El puerto 5433 está ocupado | Hay otro PostgreSQL ahí. Apágalo o define `CELD_CONNECTION` con tu propia base de datos. |
| Quiero usar mi propia base de datos | Define `CELD_CONNECTION`, por ejemplo `Host=localhost;Port=5432;Database=celd;Username=postgres;Password=...`. El API crea el schema `celd` solo. |

## 7. Cómo sabemos que el script funciona

El CI corre estos mismos scripts en cada PR, en modo `--smoke-test` / `-SmokeTest`: levantan la BD, el API y la web, revisan el catálogo y hacen login de `student1` y `staff1` a través de la web, y luego apagan todo. Se prueban tres variantes: Windows con PostgreSQL portable, Linux con Docker y Linux con PostgreSQL instalado. Ver los jobs `run-local.*` en `.github/workflows/ci.yml`.

Esto es para **ver y probar la app**. La evidencia de los requisitos sigue siendo la de las pruebas automatizadas (`docs/rtm.md`).
