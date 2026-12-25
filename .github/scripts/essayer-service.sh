#!/usr/bin/env bash
# Lance le service publié et vérifie qu'il répond.
# Usage : essayer-service.sh <dossier publié>
set -euo pipefail

dossier="${1:?dossier publié manquant}"
donnees=$(mktemp -d)
adresse="http://127.0.0.1:8899"

TESSERA_DATA="$donnees" TESSERA_URL="$adresse" "$dossier/tessera" &
service=$!
trap 'kill "$service" 2>/dev/null || true; rm -rf "$donnees"' EXIT

for _ in $(seq 1 30); do
  if reponse=$(curl --silent --fail "$adresse/health"); then
    echo "$reponse"
    grep -q '"status":"ok"' <<<"$reponse"
    exit 0
  fi
  kill -0 "$service" 2>/dev/null || { echo "Le service s'est arrêté." >&2; exit 1; }
  sleep 0.5
done

echo "Le service n'a pas répondu." >&2
exit 1
