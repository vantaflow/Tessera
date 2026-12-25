#!/usr/bin/env bash
# Joue de vrais déploiements avec le service publié, dans un dossier jetable. systemctl est remplacé par une doublure
# qui lance et arrête vraiment le programme pointé par « current ».
# Usage : essayer-deploiement.sh <dossier publié>
set -euo pipefail

publie=$(cd "${1:?dossier publié manquant}" && pwd)
depot=$(cd "$(dirname "$0")/../.." && pwd)
essai=$(mktemp -d)
export TESSERA_RACINE="$essai/opt" TESSERA_DATA="$essai/donnees" TESSERA_URL="http://127.0.0.1:8896" PID="$essai/pid"
export TESSERA_ESSAIS=10
arreter() { if [ -f "$PID" ]; then kill "$(cat "$PID")" 2>/dev/null || true; rm -f "$PID"; fi; }
trap 'arreter; rm -rf "$essai"' EXIT

mkdir -p "$TESSERA_DATA" "$TESSERA_RACINE/outils" "$essai/bin" "$essai/bonne" "$essai/mauvaise"
cp "$depot/deploy/copier-base.sh" "$depot/deploy/installer.sh" "$TESSERA_RACINE/outils/"
chmod +x "$TESSERA_RACINE"/outils/*.sh
cat > "$essai/bin/systemctl" <<'FIN'
#!/usr/bin/env bash
[ -f "$PID" ] && { kill "$(cat "$PID")" 2>/dev/null; rm -f "$PID"; sleep 0.5; }
[ "$1" = "restart" ] || exit 0
"$TESSERA_RACINE/current/tessera" >/dev/null 2>&1 &
echo $! > "$PID"
FIN
cat > "$essai/mauvaise/tessera" <<'FIN'
#!/usr/bin/env bash
[ "${1:-}" = "version" ] && { echo "9.9.9"; exit 0; }
exit 1
FIN
chmod +x "$essai/bin/systemctl" "$essai/mauvaise/tessera"
export PATH="$essai/bin:$PATH"

tar -czf "$essai/bonne.tar.gz" -C "$publie" .
tar -czf "$essai/mauvaise.tar.gz" -C "$essai/mauvaise" .
echo "rien" > "$essai/abimee.tar.gz"
installer="$TESSERA_RACINE/outils/installer.sh"
en_service() { readlink "$TESSERA_RACINE/current"; }
repond() { [[ "$(curl --silent --fail "$TESSERA_URL/health")" == *'"status":"ok"'* ]]; }
verifier() { if ! "${@:2}"; then echo "ÉCHEC : $1" >&2; exit 1; fi; echo "ok : $1"; }
refuse() { if bash "$installer" "$@" 2>"$essai/erreur"; then return 1; fi; }
dit() { grep -q "$1" "$essai/erreur"; }

verifier "--retour sans version précédente est refusé" refuse --retour
verifier "le message le dit" dit "Aucune version précédente"
verifier "une première version qui ne répond pas est retirée" refuse "$essai/mauvaise.tar.gz"
verifier "il n'en reste rien" test ! -e "$TESSERA_RACINE/current"

bash "$installer" "$essai/bonne.tar.gz"
verifier "la première version répond" repond
premiere=$(en_service)
"$TESSERA_RACINE/current/tessera" keys create essai >/dev/null 2>&1

verifier "un fuseau manquant arrête tout" env TESSERA_FUSEAUX="$essai" bash -c '! bash "$0" "$1" 2>/dev/null' "$installer" "$essai/bonne.tar.gz"
verifier "une archive abîmée est refusée" refuse "$essai/abimee.tar.gz"
verifier "rien n'a changé" test "$(en_service)" = "$premiere"

verifier "une version qui ne répond pas est refusée" refuse "$essai/mauvaise.tar.gz"
verifier "l'ancienne est de nouveau en service" dit "l'ancienne est de nouveau en service"
verifier "elle répond" repond
verifier "c'est bien elle" test "$(en_service)" = "$premiere"
verifier "la base a été copiée avant la bascule" test -n "$(ls "$TESSERA_DATA/copies")"

bash "$installer" "$essai/bonne.tar.gz"
seconde=$(en_service)
verifier "la seconde version a pris la place" test "$seconde" != "$premiere"
bash "$installer" --retour
verifier "le retour rend la première" test "$(en_service)" = "$premiere"
verifier "elle répond après le retour" repond

# Copies pendant des écritures, puis restauration réelle
for i in $(seq 1 20); do "$TESSERA_RACINE/current/tessera" keys create "cle $i" >/dev/null 2>&1; done &
ecritures=$!
for _ in $(seq 1 16); do bash "$TESSERA_RACINE/outils/copier-base.sh" "$TESSERA_DATA" >/dev/null; done
wait "$ecritures"
copie=$(bash "$TESSERA_RACINE/outils/copier-base.sh" "$TESSERA_DATA")
verifier "14 copies au plus" test "$(find "$TESSERA_DATA/copies" -name '*.db' | wc -l | tr -d ' ')" = 14
verifier "aucune copie partielle" test -z "$(find "$TESSERA_DATA/copies" -name '*.partiel')"
arreter; sleep 0.5
rm -f "$TESSERA_DATA"/comptes.db*
cp "$copie" "$TESSERA_DATA/comptes.db"
verifier "la copie restaurée est saine" test "$(sqlite3 "$TESSERA_DATA/comptes.db" 'PRAGMA integrity_check;')" = ok
verifier "elle contient les 21 clés" test "$("$TESSERA_RACINE/current/tessera" keys list | wc -l | tr -d ' ')" = 21
echo "Déploiement, retour et restauration : tout est passé."
