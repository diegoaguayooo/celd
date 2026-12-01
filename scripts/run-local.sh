#!/usr/bin/env bash
# Levanta CELD completo en macOS o Linux: PostgreSQL, API y web.
#
# Base de datos, en este orden:
#   a) la que pongas en CELD_CONNECTION, o
#   b) Docker (docker-compose.yml) si está corriendo, o
#   c) PostgreSQL 16 instalado en tu máquina (initdb/pg_ctl en el PATH, por ejemplo
#      `brew install postgresql@16`): se crea un cluster solo para CELD en .local/pgdata.
#
# Uso:
#   scripts/run-local.sh            levantar todo
#   scripts/run-local.sh --stop     apagar API, web y base de datos local
#   scripts/run-local.sh --reset    lo mismo y además borrar la BD local y las contraseñas demo
#   Opciones: --no-docker --no-browser --smoke-test (para CI)
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
LOCAL="$ROOT/.local"
PGDATA_DIR="$LOCAL/pgdata"
PG_PORT=5433
CRED="$LOCAL/demo-credentials.env"
COMPOSE="$ROOT/docker-compose.yml"
mkdir -p "$LOCAL"

SMOKE=0; NO_BROWSER=0; NO_DOCKER=0; STOP=0; RESET=0
for arg in "$@"; do
  case "$arg" in
    --smoke-test) SMOKE=1; NO_BROWSER=1 ;;
    --no-browser) NO_BROWSER=1 ;;
    --no-docker) NO_DOCKER=1 ;;
    --stop) STOP=1 ;;
    --reset) STOP=1; RESET=1 ;;
    *) echo "Opción desconocida: $arg" >&2; exit 2 ;;
  esac
done

step() { printf '\n\033[36m==> %s\033[0m\n' "$1"; }
fail() { printf '\n\033[31mERROR: %s\033[0m\n' "$1" >&2; exit 1; }
wait_url() { local url=$1 secs=$2 i=0; while [ "$i" -lt "$secs" ]; do curl -sf "$url" >/dev/null 2>&1 && return 0; sleep 2; i=$((i + 2)); done; return 1; }
docker_ready() { [ "$NO_DOCKER" = 0 ] && command -v docker >/dev/null 2>&1 && docker info >/dev/null 2>&1; }

stop_all() {
  for f in api web; do
    if [ -f "$LOCAL/$f.pid" ]; then kill "$(cat "$LOCAL/$f.pid")" 2>/dev/null || true; rm -f "$LOCAL/$f.pid"; fi
  done
  pkill -f "$ROOT/client/node_modules" 2>/dev/null || true
  pkill -f "Celd.Api" 2>/dev/null || true
  if [ -f "$PGDATA_DIR/PG_VERSION" ] && command -v pg_ctl >/dev/null 2>&1; then pg_ctl -D "$PGDATA_DIR" stop -m fast >/dev/null 2>&1 || true; fi
  if docker_ready; then docker compose -f "$COMPOSE" stop >/dev/null 2>&1 || true; fi
}

if [ "$STOP" = 1 ]; then
  step "Apagando API, web y base de datos local"
  stop_all
  if [ "$RESET" = 1 ]; then
    step "Borrando la BD local y las contraseñas demo"
    rm -rf "$PGDATA_DIR" "$CRED"
    if docker_ready; then docker compose -f "$COMPOSE" down -v >/dev/null 2>&1 || true; fi
  fi
  echo "Listo."
  exit 0
fi

# ---------------------------------------------------------------- 1. Requisitos
step "Revisando requisitos"
command -v dotnet >/dev/null 2>&1 || fail "Falta el .NET SDK 8: https://dotnet.microsoft.com/download/dotnet/8.0"
# global.json fija el SDK de .NET 8 (rollForward latestFeature): un SDK 9 o 10 solo no sirve.
dotnet --list-sdks | grep -Eq '^8\.' || fail "Necesitas el .NET SDK 8 (global.json lo fija). Encontré: $(dotnet --list-sdks | tr '\n' ' ')"
command -v node >/dev/null 2>&1 || fail "Falta Node.js 20.19 o superior: https://nodejs.org"
NODE_MAJOR="$(node --version | sed -E 's/^v([0-9]+)\.([0-9]+).*/\1/')"
NODE_MINOR="$(node --version | sed -E 's/^v([0-9]+)\.([0-9]+).*/\2/')"
{ [ "$NODE_MAJOR" -gt 20 ] || { [ "$NODE_MAJOR" -eq 20 ] && [ "$NODE_MINOR" -ge 19 ]; }; } || fail "Necesitas Node.js 20.19 o superior (Vite 8; tienes $(node --version))."
command -v curl >/dev/null 2>&1 || fail "Falta curl."
echo ".NET OK · Node $(node --version) OK"

# ---------------------------------------------------------------- 2. Contraseñas demo
secret() { LC_ALL=C tr -dc 'a-z0-9' </dev/urandom | head -c 20; }
# Contraseñas demo fáciles de dictar pero fuertes (H6-09): 4 palabras de scripts/palabras-demo.txt (512, o sea
# 9 bits cada una) + 2 dígitos ≈ 42.6 bits, elegidas con /dev/urandom. Ej.: pino-cacao-faro-trigo-47. Nunca en el repo.
WORDS=(); while IFS= read -r w; do [ -n "$w" ] && WORDS+=("$w"); done < "$ROOT/scripts/palabras-demo.txt"   # sin mapfile: bash 3.2 de macOS
[ "${#WORDS[@]}" -eq 512 ] || fail "scripts/palabras-demo.txt debe tener 512 palabras (tiene ${#WORDS[@]})."
rnd() { echo $(( $(od -An -N4 -tu4 /dev/urandom | tr -d ' ') % $1 )); }
demo_password() {
  printf '%s-%s-%s-%s-%02d' "${WORDS[$(rnd 512)]}" "${WORDS[$(rnd 512)]}" "${WORDS[$(rnd 512)]}" "${WORDS[$(rnd 512)]}" "$(rnd 100)"
}
if [ ! -f "$CRED" ]; then
  umask 077
  {
    echo "STUDENT1_PASSWORD=$(demo_password)"
    echo "STUDENT2_PASSWORD=$(demo_password)"
    echo "STAFF_PASSWORD=$(demo_password)"
    echo "DB_PASSWORD=$(secret)"
  } > "$CRED"
fi
# shellcheck disable=SC1090
. "$CRED"

# ---------------------------------------------------------------- 3. Base de datos
step "Base de datos"
if [ -n "${CELD_CONNECTION:-}" ]; then
  CONN="$CELD_CONNECTION"
  echo "Usando la base de datos de CELD_CONNECTION."
elif docker_ready; then
  echo "Usando Docker (docker-compose.yml, puerto $PG_PORT)."
  CELD_DB_PASSWORD="$DB_PASSWORD" docker compose -f "$COMPOSE" up -d db
  for _ in $(seq 1 30); do
    CELD_DB_PASSWORD="$DB_PASSWORD" docker compose -f "$COMPOSE" exec -T db pg_isready -U celd >/dev/null 2>&1 && break
    sleep 2
  done
  CELD_DB_PASSWORD="$DB_PASSWORD" docker compose -f "$COMPOSE" exec -T db pg_isready -U celd >/dev/null 2>&1 || fail "PostgreSQL en Docker no respondió."
  CONN="Host=localhost;Port=$PG_PORT;Database=celd;Username=celd;Password=$DB_PASSWORD"
elif command -v initdb >/dev/null 2>&1 && command -v pg_ctl >/dev/null 2>&1; then
  echo "Usando PostgreSQL instalado ($(pg_ctl --version)). Cluster solo para CELD en .local/pgdata, puerto $PG_PORT."
  if [ ! -f "$PGDATA_DIR/PG_VERSION" ]; then
    initdb -D "$PGDATA_DIR" -U celd -A trust -E UTF8 --no-locale >/dev/null || fail "initdb falló."
  fi
  if ! pg_ctl -D "$PGDATA_DIR" status >/dev/null 2>&1; then
    # Sin socket Unix (todo va por TCP a localhost): en macOS la ruta del socket no puede pasar de
    # 103 bytes y fallaba si el repo estaba clonado en una carpeta profunda (DOC-01, H5-07).
    # LC_ALL válido: en macOS postgres se niega a arrancar sin él ("postmaster became multithreaded").
    LC_ALL="${LC_ALL:-C}" pg_ctl -D "$PGDATA_DIR" -l "$LOCAL/postgres.log" -o "-p $PG_PORT -h localhost -c unix_socket_directories=''" -w start >/dev/null \
      || fail "PostgreSQL no arrancó. Revisa $LOCAL/postgres.log"
  fi
  if [ "$(psql -h localhost -p "$PG_PORT" -U celd -d postgres -tAc "SELECT 1 FROM pg_database WHERE datname = 'celd'")" != "1" ]; then
    psql -h localhost -p "$PG_PORT" -U celd -d postgres -c 'CREATE DATABASE celd' >/dev/null || fail "No se pudo crear la BD celd."
  fi
  CONN="Host=localhost;Port=$PG_PORT;Database=celd;Username=celd"
else
  fail "No encontré una base de datos. Opciones: abrir Docker, instalar PostgreSQL 16 (macOS: brew install postgresql@16 y agrega su bin al PATH), o definir CELD_CONNECTION."
fi

# ---------------------------------------------------------------- 4. API
export ASPNETCORE_ENVIRONMENT=Development
export ConnectionStrings__Celd="$CONN"
export Seed__Student1Password="$STUDENT1_PASSWORD"
export Seed__Student2Password="$STUDENT2_PASSWORD"
export Seed__StaffPassword="$STAFF_PASSWORD"

step "Compilando y arrancando el API en http://localhost:5080 (la primera vez tarda 1-2 minutos)"
( cd "$ROOT" && nohup dotnet run --project server/Celd.Api --launch-profile http > "$LOCAL/api.log" 2>&1 & echo $! > "$LOCAL/api.pid" )
if ! wait_url http://localhost:5080/api/equipment 300; then tail -n 60 "$LOCAL/api.log"; fail "El API no respondió (log: .local/api.log)."; fi
echo "API OK"

# ---------------------------------------------------------------- 5. Web
step "Instalando y arrancando la web en http://localhost:5173"
if [ ! -d "$ROOT/client/node_modules" ]; then ( cd "$ROOT/client" && npm ci ) || fail "npm ci falló en client/."; fi
( cd "$ROOT/client" && nohup npm run dev -- --strictPort > "$LOCAL/web.log" 2>&1 & echo $! > "$LOCAL/web.pid" )
if ! wait_url http://localhost:5173/ 90; then tail -n 40 "$LOCAL/web.log"; fail "La web no respondió (log: .local/web.log)."; fi
echo "Web OK"

# ---------------------------------------------------------------- 6. Prueba rápida (CI)
if [ "$SMOKE" = 1 ]; then
  step "Prueba rápida: catálogo + login a través del proxy de la web"
  COUNT="$(curl -sf http://localhost:5173/api/equipment | grep -o '"assetCode"' | wc -l | tr -d ' ')"
  [ "$COUNT" -ge 6 ] || fail "El catálogo tiene $COUNT items; se esperaban 6 o más."
  for pair in "student1:$STUDENT1_PASSWORD:Student" "staff1:$STAFF_PASSWORD:Staff"; do
    user="${pair%%:*}"; rest="${pair#*:}"; pass="${rest%%:*}"; role="${rest#*:}"
    jar="$LOCAL/cookies-$user.txt"; rm -f "$jar"
    token="$(curl -sf -c "$jar" -b "$jar" http://localhost:5173/api/auth/csrf | sed -E 's/.*"token":"([^"]+)".*/\1/')"
    me="$(curl -sf -c "$jar" -b "$jar" -H 'Content-Type: application/json' -H "X-CSRF-TOKEN: $token" \
      -d "{\"userName\":\"$user\",\"password\":\"$pass\"}" http://localhost:5173/api/auth/login)" || fail "Login de $user falló."
    echo "$me" | grep -q "\"role\":\"$role\"" || fail "Login de $user devolvió: $me"
    echo "Login $user OK ($role)"
    rm -f "$jar"
  done
  echo "Catálogo OK ($COUNT items)"
  step "Apagando todo"
  stop_all
  printf '\n\033[32mSMOKE TEST OK\033[0m\n'
  exit 0
fi

# ---------------------------------------------------------------- 7. Listo
if [ "$NO_BROWSER" = 0 ]; then
  if command -v open >/dev/null 2>&1; then open http://localhost:5173; elif command -v xdg-open >/dev/null 2>&1; then xdg-open http://localhost:5173 >/dev/null 2>&1 || true; fi
fi
cat <<EOF

================ CELD está corriendo ================
Web: http://localhost:5173    API: http://localhost:5080

Usuarios demo (contraseñas generadas en esta computadora):
  student1  (Student)  $STUDENT1_PASSWORD
  student2  (Student)  $STUDENT2_PASSWORD
  staff1    (Staff)    $STAFF_PASSWORD

Quedan guardadas en .local/demo-credentials.env
Logs: .local/api.log y .local/web.log
Para terminar:  scripts/run-local.sh --stop
EOF
