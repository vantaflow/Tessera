#!/usr/bin/env bash
# Joue deploy/deployer.sh avec des doublures de gh, ssh et scp : rien ne part vers le serveur sans attestation valable.
# Usage : essayer-deployer.sh
set -euo pipefail

depot=$(cd "$(dirname "$0")/../.." && pwd)
essai=$(mktemp -d)
trap 'rm -rf "$essai"' EXIT
export JOURNAL="$essai/journal" ARCHIVE="$essai/archive.tar.gz" COMMIT=0123456789abcdef
mkdir -p "$essai/bin" "$essai/contenu"
tar -czf "$ARCHIVE" -C "$essai/contenu" .

cat > "$essai/bin/gh" <<'FIN'
#!/usr/bin/env bash
echo "gh $*" >> "$JOURNAL"
case "$*" in
  *contents/deploy/*) echo "echo script"; exit 0 ;;
esac
case "$1 $2" in
  "api "*) echo "$COMMIT" ;;
  "run list") echo "${EXECUTION-42}" ;;
  "run download") cp "$ARCHIVE" "${!#}/tessera-linux-x64.tar.gz" ;;
  "attestation verify") exit "${ATTESTATION:-0}" ;;
esac
FIN
cat > "$essai/bin/ssh" <<'FIN'
#!/usr/bin/env bash
echo "ssh $*" >> "$JOURNAL"
case "$*" in
  *mktemp*) echo /tmp/distant ;;
  *installer.sh*tessera-linux-x64.tar.gz*) exit "${INSTALLATION:-0}" ;;
esac
FIN
cat > "$essai/bin/scp" <<'FIN'
#!/usr/bin/env bash
echo "scp $*" >> "$JOURNAL"
FIN
chmod +x "$essai"/bin/*
export PATH="$essai/bin:$PATH"

verifier() { if ! "${@:2}"; then echo "ÉCHEC : $1" >&2; cat "$JOURNAL" >&2; exit 1; fi; echo "ok : $1"; }
deployer() { : > "$JOURNAL"; env "$@" bash "$depot/deploy/deployer.sh" >/dev/null 2>&1; }
refuse() { if deployer "$@"; then return 1; fi; }
rien_envoye() { ! grep -qE '^(ssh|scp) ' "$JOURNAL"; }
note() { grep -qF -- "$1" "$JOURNAL"; }

verifier "une archive sans attestation valable est refusée" refuse ATTESTATION=1
verifier "rien n'a été envoyé" rien_envoye
verifier "sans CI réussie sur le dernier commit, refus" refuse EXECUTION=
verifier "rien n'a été envoyé" rien_envoye
verifier "un déploiement normal passe" deployer ATTESTATION=0
verifier "l'attestation porte sur ce commit" note "--source-digest $COMMIT"
verifier "elle porte sur main" note "--source-ref refs/heads/main"
verifier "elle porte sur ce workflow" note "--signer-workflow vantaflow/Tessera/.github/workflows/ci.yml"
verifier "les scripts lancés sous root viennent de ce commit" note "contents/deploy/installer.sh?ref=$COMMIT"
verifier "les scripts du serveur sont remplacés" note "/opt/tessera/outils '/tmp/distant'/*.sh"
verifier "les quatre sont pris dans le commit" test "$(grep -c "contents/deploy/" "$JOURNAL")" = 4
verifier "un échec sur le serveur est rendu" refuse INSTALLATION=1
echo "Déploiement depuis le poste : tout est passé."
