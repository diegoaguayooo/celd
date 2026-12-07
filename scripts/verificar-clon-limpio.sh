#!/usr/bin/env bash
# DOC-01 / AC-13 / NFR-DOC-001: verificación desde un clon limpio, CON registro paso a paso.
#
# Clona el repo público (sin credenciales) en una carpeta nueva, sigue el README (§4 a §8) y escribe un registro
# en Markdown con: commit probado, entorno (sistema y versiones), cada comando, su código de salida, su duración
# y las últimas líneas de su salida. Los logs completos quedan junto al registro.
#
# Responde al feedback del Day 6: "preserve commands, observed results, environment details and the tested SHA".
#
# Uso:  scripts/verificar-clon-limpio.sh [SHA o rama] [carpeta de salida]
#       scripts/verificar-clon-limpio.sh main ./clon-limpio
# Necesita lo que pide el README §4: .NET SDK 8, Node 20.19+, Docker (pruebas del API y run-local) y Git.
# No imprime secretos: run-local genera contraseñas solo de esa corrida y en modo --smoke-test no las muestra;
# además cualquier "Password=…" de la salida se tapa.
set -uo pipefail

REF="${1:-main}"
OUT="$(mkdir -p "${2:-./clon-limpio}" && cd "${2:-./clon-limpio}" && pwd)"
REPO_URL="${CELD_REPO_URL:-https://github.com/diegoaguayooo/celd.git}"
WORK="$(mktemp -d)"
REPORT="$OUT/registro-clon-limpio.md"
LOGS="$OUT/logs"
mkdir -p "$LOGS"
FAILED=0
N=0

# Tapa contraseñas y quita los colores de la terminal, para que el registro se lea limpio.
redact() { sed -E 's/(Password|PASSWORD)=[^;[:space:]"]+/\1=***/g' | sed -E $'s/\x1b\\[[0-9;]*m//g'; }

version() { "$@" 2>/dev/null | head -1 || echo "no instalado"; }

step() {
  local desc="$1" dir="$2" cmd="$3"
  N=$((N + 1))
  local log="$LOGS/paso-$(printf '%02d' "$N").log"
  local start end code
  start=$(date +%s)
  (cd "$dir" && bash -c "$cmd") 2>&1 | redact > "$log"
  code=${PIPESTATUS[0]}
  end=$(date +%s)
  local verdict="OK"
  [ "$code" -ne 0 ] && { verdict="FALLÓ"; FAILED=1; }
  {
    echo "### Paso $N: $desc ($verdict · código $code · $((end - start)) s)"
    echo
    echo '```text'
    echo "\$ cd ${dir#"$WORK"/}  &&  $cmd"
    echo "# … últimas líneas (log completo: logs/$(basename "$log"))"
    tail -n 12 "$log"
    echo '```'
    echo
  } >> "$REPORT"
  printf '%-3s %-6s %s\n' "$N" "$verdict" "$desc"
}

{
  echo "# Registro de verificación desde un clon limpio (DOC-01, AC-13)"
  echo
  echo "Generado por \`scripts/verificar-clon-limpio.sh\`. Cada paso es un comando del README, con su código de salida y su salida."
  echo
} > "$REPORT"

git clone --quiet "$REPO_URL" "$WORK/celd" 2>"$LOGS/clone.log" || { echo "No se pudo clonar $REPO_URL"; exit 1; }
(cd "$WORK/celd" && git checkout --quiet "$REF") || { echo "No existe $REF"; exit 1; }
SHA="$(cd "$WORK/celd" && git rev-parse HEAD)"
R="$WORK/celd"

{
  echo "| Campo | Valor |"
  echo "|---|---|"
  echo "| Commit probado | \`$SHA\` (pedido: \`$REF\`) |"
  echo "| Repositorio | $REPO_URL (clon anónimo, carpeta nueva) |"
  echo "| Fecha (UTC) | $(date -u '+%Y-%m-%d %H:%M:%S') |"
  echo "| Quién / dónde | ${CELD_VERIFIER:-$(whoami)} · ${GITHUB_ACTIONS:+máquina nueva de GitHub, }$(uname -srm) |"
  echo "| .NET SDK | $(version dotnet --version) |"
  echo "| Node.js / npm | $(version node --version) / $(version npm --version) |"
  echo "| Docker | $(version docker --version) |"
  echo "| Git | $(version git --version) |"
  echo
  echo "## Pasos (README §4 a §8)"
  echo
} >> "$REPORT"

step "Herramientas fijadas del repo (README §7: dotnet tool restore)"            "$R"        "dotnet tool restore"
step "Compilar el API y las pruebas (README §7)"                                  "$R"        "dotnet build Celd.sln -c Release"
step "Levantar BD + API + web, sembrar y probar login (README §1, run-local)"     "$R"        "scripts/run-local.sh --smoke-test"
step "Pruebas del API: unit + integración con PostgreSQL real (README §8)"        "$R"        "dotnet test Celd.sln -c Release --no-build"
step "SPA: dependencias exactas (README §8)"                                      "$R/client" "npm ci --no-audit --no-fund"
step "SPA: tipos (README §8)"                                                     "$R/client" "npm run typecheck"
step "SPA: pruebas unitarias (README §8)"                                         "$R/client" "npm test"
step "SPA: build de producción (README §7)"                                       "$R/client" "npm run build"
step "E2E: dependencias y specs compilan (README §8)"                             "$R/e2e"    "npm ci --no-audit --no-fund && npx tsc --noEmit -p ."

{
  echo "## Resultado"
  echo
  if [ "$FAILED" -eq 0 ]; then
    echo "**Todos los pasos terminaron con código 0** en \`$SHA\`."
  else
    echo "**Hubo pasos que fallaron** en \`$SHA\` (ver arriba). Esto se reporta como falla, no como Pass."
  fi
  echo
  echo "Lo que este registro no cubre: las E2E en navegador necesitan la app corriendo y contraseñas demo (README §8); se ejecutan en el CI y en DEP-01."
} >> "$REPORT"

rm -rf "$WORK"
echo
echo "Registro: $REPORT"
exit "$FAILED"
