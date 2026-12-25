#!/usr/bin/env bash
# Envoie la dernière copie quotidienne de la base hors du serveur, puis vérifie qu'elle y est, identique.
# La destination est un dépôt rclone chiffré : la copie est illisible chez l'hébergeur.
# Usage : TESSERA_DEHORS=<dépôt:dossier> copier-dehors.sh <dossier des données>
set -euo pipefail

destination="${TESSERA_DEHORS:?destination manquante}"
copies="${1:?dossier des données manquant}/copies"
garder=30
jours=30

# D'abord les copies trop vieilles, même si celle du jour manque : une adresse supprimée ne reste pas
rclone delete "$destination" --include "/comptes-*.db" --min-age "${jours}d" --drive-use-trash=false --log-level ERROR

# Sans cette liste (numéros et dates, sans adresse), une base restaurée ici ferait revivre les comptes supprimés depuis
[ ! -f "$1/comptes-supprimes.txt" ] || rclone copyto "$1/comptes-supprimes.txt" "$destination/comptes-supprimes.txt" --log-level ERROR

derniere=$(find "$copies" -maxdepth 1 -name 'comptes-*.db' | sort | tail -1)
[ -n "$derniere" ] || { echo "Aucune copie à envoyer." >&2; exit 1; }

# Une vieille copie ne doit pas passer pour la sauvegarde du jour
[ -n "$(find "$derniere" -mmin -1500)" ] || { echo "La dernière copie a plus de 25 heures : $derniere" >&2; exit 1; }

nom=$(basename "$derniere")
rclone copy "$copies" "$destination" --include "/$nom" --log-level ERROR
rclone cryptcheck "$copies" "$destination" --include "/$nom" --one-way --log-level ERROR
arrivee=$(rclone lsf "$destination" --files-only | grep -xF "$nom" || true)
[ "$arrivee" = "$nom" ] || { echo "La copie n'est pas arrivée." >&2; exit 1; }

rclone lsf "$destination" --files-only | grep '^comptes-.*\.db$' | sort -r | tail -n "+$((garder + 1))" | while IFS= read -r ancienne; do
  rclone deletefile "$destination/$ancienne" --drive-use-trash=false --log-level ERROR
done
echo "Copie hors du serveur vérifiée : $nom"
