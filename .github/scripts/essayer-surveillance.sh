#!/usr/bin/env bash
# Joue la copie hors du serveur et la surveillance avec des doublures : rclone (un vrai dossier) et l'alerte (un journal).
# Usage : essayer-surveillance.sh
set -euo pipefail

depot=$(cd "$(dirname "$0")/../.." && pwd)
essai=$(mktemp -d)
trap 'rm -rf "$essai"' EXIT
export LOIN="$essai/loin" ALERTES="$essai/alertes" STATE_DIRECTORY="$essai/etat" TESSERA_DEHORS=distant:tessera
export TESSERA_ALERTE="$essai/bin/alerter"
mkdir -p "$essai/bin" "$LOIN" "$STATE_DIRECTORY" "$essai/donnees/copies"
: > "$ALERTES"

cat > "$essai/bin/rclone" <<'FIN'
#!/usr/bin/env bash
nom=""; for ((i = 1; i <= $#; i++)); do [ "${!i}" = "--include" ] && { j=$((i + 1)); nom="${!j#/}"; }; done
case "$1" in
  mkdir) mkdir -p "$LOIN" ;;
  copyto) cp "$2" "$LOIN/$(basename "$3")" ;;
  copy) [ -n "${PANNE:-}" ] || cp "$2/$nom" "$LOIN/" ;;
  cryptcheck) [ -n "${PANNE:-}" ] || cmp -s "$2/$nom" "$LOIN/$nom" ;;
  lsf) ls "$LOIN" ;;
  delete) echo "$*" >> "$LOIN/../effacements"; [ -z "${MENAGE_RATE:-}" ] ;;
  deletefile) rm "$LOIN/$(basename "$2")" ;;
esac
FIN
cat > "$essai/bin/curl" <<'FIN'
#!/usr/bin/env bash
[ -f "$STATE_DIRECTORY/../en-panne" ] && exit 22
echo '{"status":"ok","version":"1"}'
FIN
cat > "$essai/bin/journalctl" <<'FIN'
#!/usr/bin/env bash
[ -f "$STATE_DIRECTORY/../envoi-rate" ] && echo "Lien de connexion non envoyé : 401"
exit 0
FIN
cat > "$essai/bin/alerter" <<'FIN'
#!/usr/bin/env bash
[ -f "$STATE_DIRECTORY/../alerte-perdue" ] && exit 1
echo "$1" >> "$ALERTES"
FIN
chmod +x "$essai"/bin/*
export PATH="$essai/bin:$PATH"

verifier() { if ! "${@:2}"; then echo "ÉCHEC : $1" >&2; cat "$ALERTES" >&2; exit 1; fi; echo "ok : $1"; }
envoyer() { bash "$depot/deploy/copier-dehors.sh" "$essai/donnees" >/dev/null 2>&1; }
veiller() { bash "$depot/deploy/surveiller.sh" https://exemple.test/health 2>/dev/null; }
non() { if "$@"; then return 1; fi; }
alertes() { wc -l < "$ALERTES" | tr -d ' '; }

verifier "sans copie, c'est un échec" non envoyer
verifier "les copies de plus de 30 jours partent quand même" grep -q "min-age 29d" "$essai/effacements"
echo un > "$essai/donnees/copies/comptes-20200101T000000Z-1.db"
touch -t 202001010000 "$essai/donnees/copies/comptes-20200101T000000Z-1.db"
verifier "une vieille copie est refusée" non envoyer
for i in $(seq 10 45); do echo "$i" > "$LOIN/comptes-202101${i}T000000Z-1.db"; done
echo autre > "$LOIN/notes.txt"
echo deux > "$essai/donnees/copies/comptes-20261225T000000Z-1.db"
echo "1 2026-12-25" > "$essai/donnees/comptes-supprimes.txt"
verifier "la copie du jour part" envoyer
verifier "la liste des comptes supprimés aussi" test -f "$LOIN/comptes-supprimes.txt"
verifier "elle est arrivée" test -f "$LOIN/comptes-20261225T000000Z-1.db"
rm "$LOIN/comptes-20261225T000000Z-1.db"
verifier "un ménage raté se voit" non env MENAGE_RATE=1 bash "$depot/deploy/copier-dehors.sh" "$essai/donnees"
verifier "mais la copie du jour est partie" test -f "$LOIN/comptes-20261225T000000Z-1.db"
verifier "30 copies au plus" test "$(find "$LOIN" -name 'comptes-*.db' | wc -l | tr -d ' ')" = 30
verifier "le reste n'est pas touché" test -f "$LOIN/notes.txt"
rm "$LOIN/comptes-20261225T000000Z-1.db"
verifier "un envoi qui ne fait rien est un échec" non env PANNE=1 bash "$depot/deploy/copier-dehors.sh" "$essai/donnees"

veiller
verifier "tout va bien, aucune alerte" test "$(alertes)" = 0
touch "$essai/en-panne"
veiller; veiller
verifier "deux échecs, pas encore d'alerte" test "$(alertes)" = 0
touch "$essai/alerte-perdue"
verifier "alerte qui ne part pas : échec visible" non veiller
rm "$essai/alerte-perdue"
veiller
verifier "elle est retentée" test "$(alertes)" = 1
veiller; veiller
verifier "une seule alerte par panne" test "$(alertes)" = 1
rm "$essai/en-panne"
veiller
verifier "le retour est annoncé" grep -q "de nouveau en service" "$ALERTES"
veiller
verifier "une seule fois" test "$(alertes)" = 2
touch "$essai/envoi-rate"
veiller; veiller
verifier "un lien non envoyé prévient une fois" test "$(grep -c "non envoyés" "$ALERTES")" = 1
echo "Copie hors du serveur et surveillance : tout est passé."
