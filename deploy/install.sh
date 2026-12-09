#!/bin/sh
# Einrichtung von 3DPrintLib: legt .env mit zufälligen Passwörtern an und startet die Dienste.
set -eu
cd "$(dirname "$0")"

command -v docker >/dev/null || { echo "Docker fehlt. Bitte zuerst Docker mit dem Compose-Plugin installieren." >&2; exit 1; }
docker compose version >/dev/null 2>&1 || { echo "Das Compose-Plugin fehlt (docker compose)." >&2; exit 1; }
command -v openssl >/dev/null || { echo "openssl fehlt." >&2; exit 1; }

if [ -f .env ]; then
  echo ".env existiert bereits und bleibt unverändert."
else
  printf "E-Mail-Adresse des ersten Admins: "; read -r admin
  printf "Adresse, unter der die Anwendung erreichbar sein wird [http://localhost:8080]: "; read -r url
  url=${url:-http://localhost:8080}
  cp .env.example .env
  set_value() { sed -i.bak "s|^$1=.*|$1=$2|" .env; }
  set_value DB_PASSWORD "$(openssl rand -hex 24)"
  set_value DB_ROOT_PASSWORD "$(openssl rand -hex 24)"
  set_value JWT_SIGNING_KEY "$(openssl rand -hex 32)"
  set_value ADMIN_EMAIL "$admin"
  set_value ADMIN_PASSWORD "$(openssl rand -hex 8)"
  set_value PUBLIC_URL "$url"
  rm -f .env.bak
  chmod 600 .env
  echo "Admin-Konto: $admin"
  echo "Startpasswort: $(grep '^ADMIN_PASSWORD=' .env | cut -d= -f2)  (steht in .env, bitte nach der Anmeldung ändern)"
fi

mkdir -p import
docker compose pull
docker compose up -d --wait --wait-timeout 180
echo "Fertig. Oberfläche: $(grep '^PUBLIC_URL=' .env | cut -d= -f2)"
