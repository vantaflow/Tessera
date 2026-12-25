#!/usr/bin/env bash
# Depuis le poste du propriétaire : déploie la dernière version construite par GitHub sur main.
# Usage : deployer.sh [--retour]     (serveur : variable TESSERA_SERVEUR, « vps » par défaut)
set -euo pipefail

serveur="${TESSERA_SERVEUR:-vps}"
depot="vantaflow/Tessera"

if [ "${1:-}" = "--retour" ]; then
  exec ssh "$serveur" sudo /opt/tessera/outils/installer.sh --retour
fi

travail=$(mktemp -d)
trap 'rm -rf "$travail"' EXIT

execution=$(gh run list --repo "$depot" --workflow livraison.yml --branch main --event push --status success \
  --limit 1 --json databaseId --jq '.[0].databaseId // empty')
[ -n "$execution" ] || { echo "Aucune livraison réussie sur main." >&2; exit 1; }
gh run download "$execution" --repo "$depot" --name tessera-linux-x64 --dir "$travail"

# L'attestation prouve que l'archive vient de ce workflow, sur main : une archive d'une autre origine est refusée
gh attestation verify "$travail/tessera-linux-x64.tar.gz" --repo "$depot" \
  --signer-workflow "$depot/.github/workflows/livraison.yml" --source-ref refs/heads/main

distant=$(ssh "$serveur" mktemp -d)
scp -q "$travail/tessera-linux-x64.tar.gz" "$serveur:$distant/"
code=0
# shellcheck disable=SC2029  # le chemin distant est bien développé ici
ssh "$serveur" sudo /opt/tessera/outils/installer.sh "$distant/tessera-linux-x64.tar.gz" || code=$?
ssh "$serveur" rm -rf "$distant"
exit "$code"
