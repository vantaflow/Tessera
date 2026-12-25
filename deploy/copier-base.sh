#!/usr/bin/env bash
# Copie cohérente de la base, même pendant une écriture. Garde les 14 dernières copies.
# Usage : copier-base.sh <dossier des données>
# Restaurer : arrêter le service, remplacer comptes.db par une copie, supprimer comptes.db-wal et comptes.db-shm, redémarrer.
# Les clés révoquées depuis la copie redeviennent actives : les révoquer de nouveau (keys list, keys revoke).
set -euo pipefail

donnees=$(cd "${1:?dossier des données manquant}" && pwd)
cd /
base="$donnees/comptes.db"
copies="$donnees/copies"
garder=14

[ -f "$base" ] || { echo "Pas de base dans $donnees." >&2; exit 1; }

umask 077
mkdir -p "$copies"
nom="$copies/comptes-$(date -u +%Y%m%dT%H%M%SZ)-$$.db"

# Le nom définitif n'apparaît qu'une fois la copie vérifiée
sqlite3 "$base" ".timeout 10000" "VACUUM INTO '$nom.partiel';"
etat=$(sqlite3 "$nom.partiel" "PRAGMA integrity_check;")
if [ "$etat" != "ok" ]; then
  rm -f "$nom.partiel"
  echo "Copie refusée : $etat" >&2
  exit 1
fi
mv "$nom.partiel" "$nom"

# Les noms portent la date : l'ordre alphabétique est l'ordre des copies
find "$copies" -maxdepth 1 -name 'comptes-*.db' | sort -r | tail -n "+$((garder + 1))" | while IFS= read -r ancienne; do
  rm -f "$ancienne"
done

echo "$nom"
