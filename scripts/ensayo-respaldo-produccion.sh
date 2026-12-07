#!/usr/bin/env bash
# Respaldo de producción + ensayo de restauración controlado (feedback del Day 6, NFR-DEP-001, NFR-REL-002).
#
# 1. Respaldo: pg_dump del schema "celd" de producción (Supabase) en formato custom, en una carpeta privada.
# 2. Restauración: pg_restore en una base de datos NUEVA y desechable de tu PostgreSQL local.
# 3. Verificación: compara origen y copia sin mostrar datos de personas:
#    - conteo de filas por tabla;
#    - una huella (md5) del contenido de cada tabla, calculada igual en los dos lados;
#    - historial de migraciones idéntico;
#    - restricciones válidas, y que el índice único parcial siga rechazando una 2.ª reserva activa (BR-RES-002).
# 4. Escribe un informe en Markdown (solo conteos, huellas, tiempos y versiones) y borra la copia y el respaldo,
#    salvo que se pida conservarlo.
#
# La cadena de conexión NUNCA se imprime ni se guarda: se lee de la variable CELD_PROD_DB_URL.
# Usa la URI del "Session pooler" (puerto 5432) de Supabase: pg_dump no funciona con el transaction pooler (6543).
#
# Uso:
#   read -rs CELD_PROD_DB_URL && export CELD_PROD_DB_URL      # pegar la URI; no se ve ni queda en el historial
#   scripts/ensayo-respaldo-produccion.sh docs/week7/evidencia/ensayo-respaldo.md [--keep-dump]
# Opcional: CELD_LOCAL_PG (por defecto "postgresql:///postgres") para el PostgreSQL local donde se restaura.
set -euo pipefail

REPORT="${1:?Falta la ruta del informe, p. ej. docs/week7/evidencia/ensayo-respaldo.md}"
KEEP_DUMP="${2:-}"
: "${CELD_PROD_DB_URL:?Exporta CELD_PROD_DB_URL con la URI del Session pooler de Supabase (no se imprime)}"
LOCAL="${CELD_LOCAL_PG:-postgresql:///postgres}"
SCHEMA=celd
STAMP="$(date -u +%Y%m%d%H%M%S)"
SCRATCH_DB="celd_restore_$STAMP"
PRIV="$(mktemp -d)"; chmod 700 "$PRIV"
DUMP="$PRIV/celd-produccion-$STAMP.dump"

cleanup() {
  psql "$LOCAL" -qAtc "DROP DATABASE IF EXISTS \"$SCRATCH_DB\"" >/dev/null 2>&1 || true
  if [ "$KEEP_DUMP" = "--keep-dump" ]; then
    echo "Respaldo conservado (privado, fuera del repo): $DUMP"
  else
    rm -rf "$PRIV"
  fi
}
trap cleanup EXIT

q()  { psql "$CELD_PROD_DB_URL" -X -qAt -v ON_ERROR_STOP=1 -c "$1"; }
ql() { psql "$LOCAL_DB" -X -qAt -v ON_ERROR_STOP=1 -c "$1"; }
major() { sed -E 's/^([0-9]+).*/\1/'; }

SERVER_VERSION="$(q 'SHOW server_version')"
DUMP_VERSION="$(pg_dump --version | awk '{print $3}')"
if [ "$(echo "$DUMP_VERSION" | major)" -lt "$(echo "$SERVER_VERSION" | major)" ]; then
  echo "pg_dump $DUMP_VERSION es más viejo que el servidor ($SERVER_VERSION). Instala el cliente de esa versión (macOS: brew install postgresql@$(echo "$SERVER_VERSION" | major))."
  exit 1
fi

RELEASE="$(curl -sf https://celd-grupo1.vercel.app/api/version | sed -E 's/.*"sha":"([^"]+)".*/\1/' || echo desconocido)"
# ThrottleCounters (ADR-006) cambia con cada login: se respalda, pero no se compara.
TABLES="$(q "SELECT table_name FROM information_schema.tables WHERE table_schema = '$SCHEMA' AND table_type = 'BASE TABLE' AND table_name <> 'ThrottleCounters' ORDER BY 1")"

# Huella de una tabla: md5 de todas sus filas como texto, en un orden fijo. Igual huella = mismo contenido.
fingerprint_sql() { echo "SELECT count(*) || ' ' || coalesce(md5(string_agg(t::text, '|' ORDER BY t::text)), '-') FROM $SCHEMA.\"$1\" t"; }

# Huellas de producción antes y después del respaldo: si alguien usó la app en medio, se avisa.
snapshot() { for t in $TABLES; do printf '%s\t%s\n' "$t" "$(q "$(fingerprint_sql "$t")")"; done; }
SRC_BEFORE="$(snapshot)"
SRC_MIGRATIONS="$(q "SELECT string_agg(\"MigrationId\", ',' ORDER BY 1) FROM $SCHEMA.\"__EFMigrationsHistory\"")"

# 1. Respaldo
T0=$(date +%s)
pg_dump "$CELD_PROD_DB_URL" --schema="$SCHEMA" --format=custom --no-owner --no-acl --file="$DUMP"
T1=$(date +%s)
DUMP_SIZE="$(du -h "$DUMP" | cut -f1)"
DUMP_SHA="$(shasum -a 256 "$DUMP" | cut -c1-16)"
SRC_AFTER="$(snapshot)"
if [ "$SRC_BEFORE" != "$SRC_AFTER" ]; then
  echo "Producción cambió mientras se hacía el respaldo (alguien usó la app). Repite el ensayo."
  exit 1
fi

# 2. Restauración en una BD nueva
psql "$LOCAL" -X -qAt -v ON_ERROR_STOP=1 -c "CREATE DATABASE \"$SCRATCH_DB\"" >/dev/null
LOCAL_DB="$(echo "$LOCAL" | sed -E "s#/[^/?]*(\?|$)#/$SCRATCH_DB\1#")"
T2=$(date +%s)
pg_restore --dbname="$LOCAL_DB" --no-owner --no-acl --exit-on-error "$DUMP"
T3=$(date +%s)

# 3. Verificación
ROWS=""
ALL_OK=1
while IFS="$(printf '\t')" read -r t src; do
  [ -n "$t" ] || continue
  dst="$(ql "$(fingerprint_sql "$t")")"
  ok="sí"; [ "$src" = "$dst" ] || { ok="**NO**"; ALL_OK=0; }
  ROWS="$ROWS| \`$t\` | ${src%% *} | ${dst%% *} | \`${src#* }\` | $ok |
"
done <<EOF2
$SRC_BEFORE
EOF2
DST_MIGRATIONS="$(ql "SELECT string_agg(\"MigrationId\", ',' ORDER BY 1) FROM $SCHEMA.\"__EFMigrationsHistory\"")"
[ "$SRC_MIGRATIONS" = "$DST_MIGRATIONS" ] && MIG_OK="sí" || { MIG_OK="**NO**"; ALL_OK=0; }
INVALID="$(ql "SELECT count(*) FROM pg_constraint c JOIN pg_namespace n ON n.oid = c.connamespace WHERE n.nspname = '$SCHEMA' AND NOT c.convalidated")"
INDEX="$(ql "SELECT indexdef FROM pg_indexes WHERE schemaname = '$SCHEMA' AND indexname = 'ux_reservations_one_active_per_item'")"
[ -n "$INDEX" ] && IDX_OK="sí" || { IDX_OK="**NO**"; ALL_OK=0; }

# El índice sigue funcionando en la copia: una 2.ª reserva activa del mismo item debe fallar con 23505.
GUARD="$(psql "$LOCAL_DB" -X -qAt 2>&1 <<SQL || true
BEGIN;
INSERT INTO $SCHEMA."Reservations" ("Id", "EquipmentItemId", "StudentId", "Status", "CreatedAtUtc")
SELECT gen_random_uuid(), i."Id", u."Id", 'Reserved', now()
FROM $SCHEMA."EquipmentItems" i CROSS JOIN (SELECT "Id" FROM $SCHEMA."Users" ORDER BY "UserName" LIMIT 2) u
ORDER BY i."AssetCode" LIMIT 2;
ROLLBACK;
SQL
)"
echo "$GUARD" | grep -q "ux_reservations_one_active_per_item" && GUARD_OK="sí (23505, rechazada)" || { GUARD_OK="**NO**"; ALL_OK=0; }

mkdir -p "$(dirname "$REPORT")"
{
  echo "# Ensayo de respaldo y restauración de producción"
  echo
  echo "Generado por \`scripts/ensayo-respaldo-produccion.sh\`. Solo contiene conteos, huellas md5, tiempos y versiones: **ningún dato de personas** ni la cadena de conexión."
  echo
  echo "| Campo | Valor |"
  echo "|---|---|"
  echo "| Fecha (UTC) | $(date -u '+%Y-%m-%d %H:%M:%S') |"
  echo "| Quién | ${CELD_VERIFIER:-$(whoami)} |"
  echo "| Release en producción | \`$RELEASE\` |"
  echo "| Origen | PostgreSQL $SERVER_VERSION (producción: Supabase), schema \`$SCHEMA\` |"
  echo "| Destino | BD nueva \`$SCRATCH_DB\` en PostgreSQL local $(ql 'SHOW server_version'), borrada al terminar |"
  echo "| Herramientas | pg_dump / pg_restore $DUMP_VERSION, formato custom, sin dueños ni permisos |"
  echo "| Respaldo | $DUMP_SIZE, sha256 \`$DUMP_SHA…\`, $( [ "$KEEP_DUMP" = "--keep-dump" ] && echo 'conservado fuera del repo' || echo 'borrado al terminar' ) |"
  echo "| Tiempo de respaldo | $((T1 - T0)) s |"
  echo "| Tiempo de restauración | $((T3 - T2)) s |"
  echo
  echo "## Comparación origen contra copia"
  echo
  echo "| Tabla | Filas en producción | Filas en la copia | Huella md5 (producción) | ¿Igual? |"
  echo "|---|---|---|---|---|"
  printf "%s" "$ROWS"
  echo
  echo "| Verificación | Resultado |"
  echo "|---|---|"
  echo "| Historial de migraciones idéntico (\`$SRC_MIGRATIONS\`) | $MIG_OK |"
  echo "| Restricciones sin validar en la copia | $INVALID |"
  echo "| Índice único parcial presente | $IDX_OK |"
  echo "| El índice rechaza una 2.ª reserva activa del mismo item (BR-RES-002) | $GUARD_OK |"
  echo
  if [ "$ALL_OK" = 1 ]; then
    echo "**Resultado: la copia restaurada es idéntica a producción y conserva sus reglas.**"
  else
    echo "**Resultado: hubo diferencias (ver arriba). Esto es una falla del ensayo, no un Pass.**"
  fi
} > "$REPORT"

echo "Informe: $REPORT"
[ "$ALL_OK" = 1 ]
