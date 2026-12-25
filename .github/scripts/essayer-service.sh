#!/usr/bin/env bash
# Lance le service publié et vérifie qu'il répond.
# Usage : essayer-service.sh <dossier publié>
set -euo pipefail

dossier="${1:?dossier publié manquant}"
donnees=$(mktemp -d)
adresse="http://127.0.0.1:8899"

# Sans données de langue ou sans fuseaux, le service doit refuser de démarrer et dire ce qui manque
refuse() {
  local manque="$1" sortie
  shift
  if sortie=$(env TESSERA_DATA="$donnees" TESSERA_URL="$adresse" "$@" timeout 20 "$dossier/tessera" 2>&1); then
    echo "Le service a démarré sans : $manque" >&2; exit 1
  fi
  grep -q "il manque : .*$manque" <<<"$sortie" || { echo "$sortie" >&2; exit 1; }
  echo "refus correct sans : $manque"
}
mkdir "$donnees/vide"
refuse "les données de langue" DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1
refuse "les fuseaux horaires" TZDIR="$donnees/vide"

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
