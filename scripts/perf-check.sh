#!/usr/bin/env bash
# PERF-01 local (NFR-PERF-001, AC-16): mide catálogo y listas de reservas por HTTP real contra la app
# corriendo, con al menos 50 items y 100 reservas históricas en la BD. Límite: 2 s por petición.
#
# Uso (con el API corriendo, ver README):
#   CELD_DB_URL="postgresql://celd:<contraseña>@localhost:5432/celd" \
#   CELD_STUDENT1_PASSWORD=... CELD_STAFF_PASSWORD=... scripts/perf-check.sh [--base-url http://localhost:5080]
#
# - Completa la BD hasta 50 items (PERF-001…) y 100 reservas terminadas (Returned) con su historial.
#   Es idempotente: si ya hay suficientes, no agrega nada. NUNCA lo corras contra producción.
# - Calienta cada endpoint 3 veces y luego mide 20 peticiones (p50, p95, máx).
# - Sale con código 1 si alguna petición pasa de 2 s; imprime una tabla lista para el RTM.
set -euo pipefail

BASE_URL="http://localhost:5080"
SAMPLES=20
LIMIT_MS=2000
while [[ $# -gt 0 ]]; do
  case "$1" in
    --base-url) BASE_URL="$2"; shift 2 ;;
    --samples) SAMPLES="$2"; shift 2 ;;
    *) echo "Opción desconocida: $1" >&2; exit 2 ;;
  esac
done

: "${CELD_DB_URL:?Falta CELD_DB_URL (cadena de conexión de psql a la BD LOCAL)}"
: "${CELD_STUDENT1_PASSWORD:?Falta CELD_STUDENT1_PASSWORD}"
: "${CELD_STAFF_PASSWORD:?Falta CELD_STAFF_PASSWORD}"
command -v psql >/dev/null || { echo "Falta psql en el PATH" >&2; exit 2; }

if [[ "$BASE_URL" != http://localhost* && "$BASE_URL" != http://127.0.0.1* ]]; then
  echo "Este script es para el entorno local (siembra datos de prueba). BASE_URL=$BASE_URL" >&2
  exit 2
fi

work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

echo "== Datos de rendimiento"
psql "$CELD_DB_URL" -v ON_ERROR_STOP=1 -q <<'SQL'
INSERT INTO celd."EquipmentItems" ("Id", "AssetCode", "Name", "Category", "Description")
SELECT gen_random_uuid(), 'PERF-' || lpad(g::text, 3, '0'), 'Perf item ' || lpad(g::text, 3, '0'),
       (ARRAY['Camera', 'Laptop', 'Projector', 'Audio', 'Accessory'])[1 + g % 5], 'Item de la prueba PERF-01.'
FROM generate_series(1, (SELECT greatest(0, 50 - count(*))::int FROM celd."EquipmentItems")) g
ON CONFLICT DO NOTHING;

CREATE TEMP TABLE perf_r AS
WITH items AS (SELECT "Id", row_number() OVER (ORDER BY "AssetCode") - 1 AS k, count(*) OVER () AS total FROM celd."EquipmentItems"),
     students AS (SELECT "Id", row_number() OVER (ORDER BY "UserName") - 1 AS k, count(*) OVER () AS total FROM celd."Users" WHERE "Role" = 'Student')
SELECT gen_random_uuid() AS id,
       (SELECT "Id" FROM items WHERE k = g % total) AS item,
       (SELECT "Id" FROM students WHERE k = g % total) AS student,
       now() - interval '60 days' + g * interval '12 hours' AS created
FROM generate_series(1, (SELECT greatest(0, 100 - count(*))::int FROM celd."Reservations" WHERE "Status" IN ('Returned', 'Cancelled'))) g;

INSERT INTO celd."Reservations" ("Id", "EquipmentItemId", "StudentId", "Status", "CreatedAtUtc")
SELECT id, item, student, 'Returned', created FROM perf_r;

INSERT INTO celd."ReservationHistoryEvents" ("Id", "ReservationId", "EventType", "ResultingStatus", "ActorUserId", "OccurredAtUtc")
SELECT gen_random_uuid(), id, 'Created', 'Reserved', student, created FROM perf_r
UNION ALL
SELECT gen_random_uuid(), id, 'PickedUp', 'CheckedOut', (SELECT "Id" FROM celd."Users" WHERE "Role" = 'Staff' ORDER BY "UserName" LIMIT 1), created + interval '2 hours' FROM perf_r
UNION ALL
SELECT gen_random_uuid(), id, 'Returned', 'Returned', (SELECT "Id" FROM celd."Users" WHERE "Role" = 'Staff' ORDER BY "UserName" LIMIT 1), created + interval '4 hours' FROM perf_r;
SQL
psql "$CELD_DB_URL" -At -c "SELECT 'items=' || (SELECT count(*) FROM celd.\"EquipmentItems\") || ' reservas=' || (SELECT count(*) FROM celd.\"Reservations\") || ' históricas=' || (SELECT count(*) FROM celd.\"Reservations\" WHERE \"Status\" IN ('Returned','Cancelled')) || ' eventos=' || (SELECT count(*) FROM celd.\"ReservationHistoryEvents\")"

login() {  # $1 = jar, $2 = usuario, $3 = contraseña
  local token
  token="$(curl -sf -b "$1" -c "$1" "$BASE_URL/api/auth/csrf" | sed -E 's/.*"token":"([^"]+)".*/\1/')"
  curl -sf -o /dev/null -b "$1" -c "$1" -H "X-CSRF-TOKEN: $token" -H 'Content-Type: application/json' \
    --data "{\"userName\":\"$2\",\"password\":\"$3\"}" "$BASE_URL/api/auth/login"
}
login "$work/student" student1 "$CELD_STUDENT1_PASSWORD"
login "$work/staff" staff1 "$CELD_STAFF_PASSWORD"
: > "$work/visitor"

echo
echo "== Medición: $SAMPLES peticiones por endpoint después de 3 de calentamiento · $(date -u +%FT%TZ) · $(git rev-parse --short HEAD 2>/dev/null || echo sin-git)"
echo
echo "| Endpoint | Sesión | p50 (ms) | p95 (ms) | máx (ms) | ≤ ${LIMIT_MS} ms |"
echo "|---|---|---|---|---|---|"
failed=0
for spec in \
  "visitor|/api/equipment" \
  "visitor|/api/equipment?search=item&category=Camera" \
  "student|/api/reservations/mine" \
  "staff|/api/staff/reservations" \
  "staff|/api/staff/reservations?status=Returned"; do
  jar="$work/${spec%%|*}"; path="${spec#*|}"
  for _ in 1 2 3; do curl -sf -o /dev/null -b "$jar" "$BASE_URL$path"; done
  : > "$work/t"
  for _ in $(seq 1 "$SAMPLES"); do
    out="$(curl -s -o /dev/null -b "$jar" -w '%{http_code} %{time_total}' "$BASE_URL$path")"
    [[ "${out%% *}" == 200 ]] || { echo "HTTP ${out%% *} en $path" >&2; exit 1; }
    awk -v t="${out#* }" 'BEGIN { printf "%.1f\n", t * 1000 }' >> "$work/t"
  done
  read -r p50 p95 max < <(sort -n "$work/t" | awk '{ v[NR] = $1 } END { i95 = int(NR * 0.95 + 0.999); printf "%s %s %s\n", v[int((NR + 1) / 2)], v[i95], v[NR] }')
  ok="Sí"; awk -v m="$max" -v l="$LIMIT_MS" 'BEGIN { exit !(m >= l) }' && { ok="**No**"; failed=1; }
  echo "| \`GET $path\` | ${spec%%|*} | $p50 | $p95 | $max | $ok |"
done

echo
if [[ $failed -eq 0 ]]; then echo "PERF-01: cumple (todas las peticiones < ${LIMIT_MS} ms)"; else echo "PERF-01: NO cumple"; exit 1; fi
