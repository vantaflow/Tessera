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

# Seulement la livraison du dernier commit : sinon un correctif encore en construction serait cru déployé
commit=$(gh api "repos/$depot/commits/main" --jq .sha)
execution=$(gh run list --repo "$depot" --workflow ci.yml --branch main --event push --status success \
  --commit "$commit" --limit 1 --json databaseId --jq '.[0].databaseId // empty')
[ -n "$execution" ] || { echo "La CI de main (${commit:0:7}) n'est pas terminée, ou a échoué. Rien n'a été changé." >&2; exit 1; }
echo "Version à déployer : ${commit:0:7}"
gh run download "$execution" --repo "$depot" --name tessera-linux-x64 --dir "$travail"

# L'attestation prouve que l'archive vient de ce workflow, sur main : une archive d'une autre origine est refusée
gh attestation verify "$travail/tessera-linux-x64.tar.gz" --repo "$depot" \
  --signer-workflow "$depot/.github/workflows/ci.yml" --source-ref refs/heads/main --source-digest "$commit"

# Les scripts lancés sous root viennent du commit relu, pas de l'archive : une dépendance piégée aurait pu les y modifier
mkdir "$travail/outils"
for script in installer.sh copier-base.sh; do
  gh api -H "Accept: application/vnd.github.raw" "repos/$depot/contents/deploy/$script?ref=$commit" > "$travail/outils/$script"
  bash -n "$travail/outils/$script"
done

distant=$(ssh "$serveur" mktemp -d)
scp -q "$travail/tessera-linux-x64.tar.gz" "$travail/outils/installer.sh" "$travail/outils/copier-base.sh" "$serveur:$distant/"
# shellcheck disable=SC2029  # le chemin distant est bien développé ici
ssh "$serveur" "sudo install -D -o root -g root -m 0755 -t /opt/tessera/outils '$distant/installer.sh' '$distant/copier-base.sh'"
code=0
# shellcheck disable=SC2029  # le chemin distant est bien développé ici
ssh "$serveur" sudo /opt/tessera/outils/installer.sh "$distant/tessera-linux-x64.tar.gz" || code=$?
ssh "$serveur" rm -rf "$distant"
exit "$code"
