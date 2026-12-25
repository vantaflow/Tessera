#!/usr/bin/env bash
# Depuis le poste du propriétaire : génère le site depuis le code et le publie sur le serveur.
# Usage : publier-site.sh     (serveur : variable TESSERA_SERVEUR, « vps » par défaut)
set -euo pipefail

serveur="${TESSERA_SERVEUR:-vps}"
depot=$(cd "$(dirname "$0")/.." && pwd)
travail=$(mktemp -d)
trap 'rm -rf "$travail"' EXIT

[ -z "$(git -C "$depot" status --porcelain)" ] || { echo "Des changements ne sont pas commités. Rien n'a été publié." >&2; exit 1; }
git -C "$depot" fetch --quiet origin main
[ "$(git -C "$depot" rev-parse HEAD)" = "$(git -C "$depot" rev-parse origin/main)" ] || { echo "Le site se publie depuis main, à jour. Rien n'a été publié." >&2; exit 1; }

dotnet run --project "$depot/tools/Kalyxo.Tessera.DocGen" --configuration Release -- "$travail/site" --strict
# Les pages d'abord, le ménage ensuite : aucun lien ne casse pendant la copie
chmod -R u=rwX,go=rX "$travail/site"
rsync --recursive --perms --checksum --delete-after --rsync-path="sudo rsync" "$travail/site/" "$serveur:/srv/www-tessera/"
echo "Site publié : $(git -C "$depot" rev-parse --short HEAD)"
