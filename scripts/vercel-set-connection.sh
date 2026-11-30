#!/usr/bin/env bash
# Guarda la cadena de conexión de Supabase como secreto de Vercel (ConnectionStrings__Celd) sin que
# aparezca en pantalla, en el historial, en un mensaje de error ni en el repo (NFR-SEC-002).
#
# 1) Supabase → proyecto → Connect → "Session pooler" (IPv4; NO el transaction pooler 6543) → copia la URI
#    TAL CUAL, con [YOUR-PASSWORD] adentro. No pongas la contraseña en la URI.
# 2) Corre  scripts/vercel-set-connection.sh : pega la URI (una vez) y luego escribe la contraseña
#    cuando la pida. Ninguna de las dos se ve al escribir. La contraseña puede tener cualquier carácter.
set -euo pipefail
command -v node >/dev/null || { echo "Falta Node.js" >&2; exit 2; }

read -r -s -p "URI del session pooler (con [YOUR-PASSWORD]): " CELD_URI; echo
read -r -s -p "Contraseña de la base de datos: " CELD_PWD; echo
export CELD_URI CELD_PWD

# Nunca se imprime la entrada: ante cualquier error solo sale un mensaje fijo.
if ! npgsql="$(node -e '
  const fail = (m) => { process.stderr.write(m + "\n"); process.exit(1); };
  const uri = (process.env.CELD_URI || "").trim();
  if ((uri.match(/postgres(ql)?:\/\//g) || []).length !== 1) fail("Pega la URI una sola vez.");
  const m = uri.match(/^postgres(?:ql)?:\/\/([^:@\/]+)(?::[^@]*)?@([^:\/]+):(\d+)\/([^?\s]*)/);
  if (!m) fail("La URI no tiene la forma postgresql://usuario:[YOUR-PASSWORD]@host:5432/postgres");
  const [, user, host, port, db] = m;
  if (port === "6543") fail("Es el transaction pooler (6543): usa el Session pooler (5432).");
  const pwd = process.env.CELD_PWD || "";
  if (!pwd) fail("Falta la contraseña.");
  if (/[;"]/.test(pwd)) fail("La contraseña tiene ; o \" : genera otra sin esos caracteres.");
  process.stdout.write([
    "Host=" + host, "Port=" + port, "Database=" + (decodeURIComponent(db) || "postgres"),
    "Username=" + decodeURIComponent(user), "Password=" + pwd,
    "SSL Mode=Require", "Trust Server Certificate=false", "Command Timeout=30",
  ].join(";"));
' 2>/tmp/celd-conn-err.$$)"; then
  echo "Error: $(cat /tmp/celd-conn-err.$$ | head -1)" >&2
  rm -f /tmp/celd-conn-err.$$
  unset CELD_URI CELD_PWD
  exit 1
fi
rm -f /tmp/celd-conn-err.$$
unset CELD_URI CELD_PWD

# Solo producción: los despliegues de preview NO deben usar la BD de producción (sin esta variable,
# el API de un preview no arranca, que es lo seguro).
npx --yes vercel env rm ConnectionStrings__Celd production --yes >/dev/null 2>&1 || true
printf %s "$npgsql" | npx --yes vercel env add ConnectionStrings__Celd production >/dev/null
echo "ConnectionStrings__Celd guardada en production"
unset npgsql
