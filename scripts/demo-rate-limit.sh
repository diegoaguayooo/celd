#!/usr/bin/env bash
# Demostración del límite de intentos de login (ADR-004, H6-15, IT-SEC-07).
#
# Manda N logins con un usuario que NO existe y una contraseña inventada, y muestra el código HTTP de cada uno.
# Esperado con los valores por defecto: 1–20 → 401 (credenciales inválidas), 21 en adelante → 429 rate-limited
# con la cabecera Retry-After.
#
# No usa credenciales reales ni imprime cookies o tokens.
# OJO: el límite es por IP. Después de correrlo, desde esta red no se puede iniciar sesión durante ~1 minuto,
# así que en una demo va AL FINAL.
#
# Uso: scripts/demo-rate-limit.sh [URL base] [intentos]
#      scripts/demo-rate-limit.sh https://celd-grupo1.vercel.app 22
set -euo pipefail

BASE="${1:-http://localhost:5080}"
TRIES="${2:-22}"
JAR="$(mktemp)"
trap 'rm -f "$JAR"' EXIT

# Token CSRF: lo exige todo POST, login incluido (NFR-SEC-002).
TOKEN="$(curl -fsS -c "$JAR" -b "$JAR" "$BASE/api/auth/csrf" | sed -E 's/.*"token":"([^"]+)".*/\1/')"

for i in $(seq 1 "$TRIES"); do
  headers="$(curl -sS -o /dev/null -D - -c "$JAR" -b "$JAR" \
    -H "Content-Type: application/json" -H "X-CSRF-TOKEN: $TOKEN" \
    -d '{"userName":"no-existe-demo","password":"contrasena-inventada"}' \
    "$BASE/api/auth/login")"
  code="$(printf '%s' "$headers" | head -1 | awk '{print $2}')"
  retry="$(printf '%s' "$headers" | tr -d '\r' | awk -F': ' 'tolower($1)=="retry-after"{print $2}')"
  printf 'intento %2d → %s%s\n' "$i" "$code" "${retry:+  (Retry-After: ${retry}s)}"
done
