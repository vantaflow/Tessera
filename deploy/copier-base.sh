#!/usr/bin/env bash
# Copie cohérente de la base, même pendant une écriture. Garde les 14 dernières copies.
# Usage : copier-base.sh <dossier des données> [comptes|bascule]
# « bascule » : copie faite avant un déploiement, comptée à part pour ne pas chasser les copies quotidiennes.
# Restaurer : arrêter le service, remplacer comptes.db par une copie, supprimer comptes.db-wal et comptes.db-shm, redémarrer.
# Les clés révoquées depuis la copie redeviennent actives : les révoquer de nouveau (keys list, keys revoke).
# Les sessions fermées aussi : les fermer toutes (accounts end-sessions). Les comptes supprimés le sont de nouveau au démarrage,
# d'après comptes-supprimes.txt, qui doit rester à côté de la base.
set -euo pipefail

donnees=$(cd "${1:?dossier des données manquant}" && pwd)
cd /
base="$donnees/comptes.db"
copies="$donnees/copies"
garder=14
jours=30          # au-delà, une copie disparaît même si les suivantes ont échoué : une adresse supprimée ne reste pas
serie="${2:-comptes}"
case "$serie" in comptes|bascule) ;; *) echo "Série inconnue : $serie" >&2; exit 2 ;; esac

umask 077
mkdir -p "$copies"
find "$copies" -maxdepth 1 -name '*.db' -mtime "+$((jours - 1))" -exec rm -f {} +
[ -f "$base" ] || { echo "Pas de base dans $donnees." >&2; exit 1; }

nom="$copies/$serie-$(date -u +%Y%m%dT%H%M%SZ)-$$.db"

# Une copie interrompue ne laisse rien ; celles qu'un arrêt brutal a laissées partent ici
trap 'rm -f "$nom.partiel" "$nom.partiel-journal"' EXIT
find "$copies" -maxdepth 1 -name '*.partiel*' -mmin +60 -exec rm -f {} +

# Le nom définitif n'apparaît qu'une fois la copie vérifiée
sqlite3 -cmd ".timeout 10000" "$base" "VACUUM INTO '$nom.partiel';"
etat=$(sqlite3 "$nom.partiel" "PRAGMA integrity_check;")
if [ "$etat" != "ok" ]; then
  echo "Copie refusée : $etat" >&2
  exit 1
fi
mv "$nom.partiel" "$nom"

# Les noms portent la date : l'ordre alphabétique est l'ordre des copies
find "$copies" -maxdepth 1 -name "$serie-*.db" | sort -r | tail -n "+$((garder + 1))" | while IFS= read -r ancienne; do
  rm -f "$ancienne"
done

echo "$nom"
