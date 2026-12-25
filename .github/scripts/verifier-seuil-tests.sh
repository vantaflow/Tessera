#!/usr/bin/env bash
# Échoue si moins de tests que prévu ont réellement tourné.
# Usage : verifier-seuil-tests.sh <dossier des fichiers .trx> <seuil>
set -euo pipefail

dossier="${1:?dossier des résultats manquant}"
seuil="${2:?seuil manquant}"

total=0
trouves=0
while IFS= read -r -d '' fichier; do
  trouves=$((trouves + 1))
  # L'attribut « executed » du TRX ne compte pas les tests ignorés.
  # « || true » : un fichier sans compteurs compte pour zéro, et le message final dit le total trouvé.
  executes=$(grep -o '<Counters [^>]*' "$fichier" | grep -o ' executed="[0-9]*"' | grep -o '[0-9][0-9]*' | head -n 1 || true)
  total=$((total + ${executes:-0}))
done < <(find "$dossier" -name '*.trx' -print0 2>/dev/null)

if [ "$trouves" -eq 0 ]; then
  echo "Aucun fichier .trx dans $dossier : les tests n'ont pas tourné." >&2
  exit 1
fi

echo "tests exécutés : $total, attendu au moins : $seuil"
if [ "$total" -lt "$seuil" ]; then
  echo "Seuil non atteint." >&2
  exit 1
fi
