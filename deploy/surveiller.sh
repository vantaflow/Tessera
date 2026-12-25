#!/usr/bin/env bash
# Appelle /health par l'adresse publique. Prévient après trois échecs de suite, une seule fois, puis au retour.
# Usage : TESSERA_ALERTE=<commande : titre priorité étiquette message> surveiller.sh <adresse>
set -euo pipefail

adresse="${1:?adresse manquante}"
alerte="${TESSERA_ALERTE:?commande alerte manquante}"
etat="${STATE_DIRECTORY:?STATE_DIRECTORY manquant}/echecs"
seuil=3

echecs=$(cat "$etat" 2>/dev/null || echo 0)
[[ "$echecs" =~ ^[0-9]+$ ]] || echecs=0

if [[ "$(curl --silent --fail --max-time 10 "$adresse" || true)" == *'"status":"ok"'* ]]; then
  if [ "$echecs" -ge "$seuil" ]; then
    "$alerte" "Tessera : de nouveau en service" 3 white_check_mark "$adresse répond."
  fi
  echo 0 > "$etat"
  exit 0
fi

echecs=$((echecs + 1))
echo "Échec $echecs : $adresse ne répond pas." >&2
# Le nombre n'est gardé qu'une fois l'alerte partie : une alerte perdue est retentée au passage suivant
if [ "$echecs" -eq "$seuil" ]; then
  "$alerte" "Tessera ne répond plus" 5 rotating_light "$adresse : $seuil échecs de suite. Voir : journalctl -u tessera"
fi
echo "$echecs" > "$etat"
