#!/usr/bin/env bash
# Envoie la dernière copie quotidienne de la base hors du serveur, puis vérifie qu'elle y est, identique.
# La destination est un dépôt rclone chiffré : la copie est illisible chez l'hébergeur.
# Usage : TESSERA_DEHORS=<dépôt:dossier> copier-dehors.sh <dossier des données>
set -euo pipefail

destination="${TESSERA_DEHORS:?destination manquante}"
copies="${1:?dossier des données manquant}/copies"
garder=30
jours=29
code=0

# Le dossier n'existe pas encore à la première copie, et rclone refuserait alors d'y faire le ménage
rclone mkdir "$destination" --log-level ERROR || code=1

# D'abord les copies trop vieilles, même si celle du jour manque : une adresse supprimée ne reste pas. Un ménage raté
# n'empêche pas la copie du jour de partir, mais la tâche finit en erreur.
rclone delete "$destination" --include "/comptes-*.db" --min-age "${jours}d" --drive-use-trash=false --log-level ERROR || code=1

# Sans cette liste (numéros et dates, sans adresse), une base restaurée ici ferait revivre les comptes supprimés depuis
[ ! -f "$1/comptes-supprimes.txt" ] || rclone copyto "$1/comptes-supprimes.txt" "$destination/comptes-supprimes.txt" --log-level ERROR || code=1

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
[ "$code" -eq 0 ] || echo "La copie est partie, mais le ménage ou la liste des comptes supprimés a échoué." >&2
exit "$code"
