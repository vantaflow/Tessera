#!/usr/bin/env bash
# Joue de vrais déploiements avec le service publié, dans un dossier jetable. systemctl est remplacé par une doublure
# qui lance et arrête vraiment le programme pointé par « current ».
# Lancé par sudo, il joue le cas du serveur : installation sous root, service sous un autre utilisateur.
# Usage : [sudo] essayer-deploiement.sh <dossier publié>
set -euo pipefail

publie=$(cd "${1:?dossier publié manquant}" && pwd)
depot=$(cd "$(dirname "$0")/../.." && pwd)
essai=$(mktemp -d)
export TESSERA_RACINE="$essai/opt" TESSERA_DATA="$essai/donnees" TESSERA_URL="http://127.0.0.1:8896" PID="$essai/pid"
export TESSERA_ESSAIS=10
arreter() { if [ -f "$PID" ]; then kill "$(cat "$PID")" 2>/dev/null || true; rm -f "$PID"; fi; }
trap 'arreter; rm -rf "$essai"' EXIT

mkdir -p "$TESSERA_DATA" "$TESSERA_RACINE/outils" "$essai/bin" "$essai/bonne" "$essai/mauvaise" "$essai/fuseaux/Europe" "$essai/fuseaux/Africa"
touch "$essai/fuseaux/Europe/Paris" "$essai/fuseaux/Africa/Dakar"          # il manque US/Eastern
cp "$depot/deploy/copier-base.sh" "$depot/deploy/installer.sh" "$TESSERA_RACINE/outils/"
chmod +x "$TESSERA_RACINE"/outils/*.sh
export TESSERA_UTILISATEUR="${SUDO_USER:-}"
if [ "$(id -u)" -eq 0 ]; then
  [ -n "$TESSERA_UTILISATEUR" ] || { echo "Sous root, passer par sudo." >&2; exit 1; }
  chmod 755 "$essai"
  chown "$TESSERA_UTILISATEUR" "$TESSERA_DATA"
fi
cat > "$essai/bin/comme" <<'FIN'
#!/usr/bin/env bash
# Lance une commande sous l'utilisateur du service, sans processus intermédiaire
if [ "$(id -u)" -eq 0 ]; then
  exec setpriv --reuid "$TESSERA_UTILISATEUR" --regid "$(id -g "$TESSERA_UTILISATEUR")" --clear-groups "$@"
fi
exec "$@"
FIN
cat > "$essai/bin/systemctl" <<'FIN'
#!/usr/bin/env bash
[ -f "$PID" ] && { kill "$(cat "$PID")" 2>/dev/null; rm -f "$PID"; sleep 0.5; }
[ "$1" = "restart" ] || exit 0
comme "$TESSERA_RACINE/current/tessera" >/dev/null 2>&1 &
echo $! > "$PID"
FIN
cat > "$essai/mauvaise/tessera" <<'FIN'
#!/usr/bin/env bash
[ "${1:-}" = "version" ] && { id -u > "$TESSERA_DATA/lance-par"; echo "9.9.9"; exit 0; }
exit 1
FIN
chmod +x "$essai"/bin/* "$essai/mauvaise/tessera"
export PATH="$essai/bin:$PATH"

cp -R "$publie/." "$essai/bonne/"
chmod u+s "$essai/bonne/tessera"          # droit dangereux que l'installation doit retirer
tar -czf "$essai/bonne.tar.gz" -C "$essai/bonne" .
# Une version qui répond, mais pas avec le numéro annoncé
cp -R "$essai/bonne" "$essai/autre"
mv "$essai/autre/tessera" "$essai/autre/tessera-vrai"
cat > "$essai/autre/tessera" <<'FIN'
#!/usr/bin/env bash
[ "${1:-}" = "version" ] && { echo "8.8.8"; exit 0; }
exec "$(dirname "$0")/tessera-vrai"
FIN
chmod +x "$essai/autre/tessera"
tar -czf "$essai/autre.tar.gz" -C "$essai/autre" .
tar -czf "$essai/mauvaise.tar.gz" -C "$essai/mauvaise" .
echo "rien" > "$essai/abimee.tar.gz"
installer="$TESSERA_RACINE/outils/installer.sh"
en_service() { readlink "$TESSERA_RACINE/current"; }
repond() { [[ "$(curl --silent --fail "$TESSERA_URL/health")" == *'"status":"ok"'* ]]; }
verifier() { if ! "${@:2}"; then echo "ÉCHEC : $1" >&2; exit 1; fi; echo "ok : $1"; }
refuse() { if bash "$installer" "$@" 2>"$essai/erreur"; then return 1; fi; }
refuse_copie() { if comme bash "$TESSERA_RACINE/outils/copier-base.sh" "$TESSERA_DATA" 2>/dev/null; then return 1; fi; }
dit() { grep -q "$1" "$essai/erreur"; }

verifier "--retour sans version précédente est refusé" refuse --retour
verifier "le message le dit" dit "Aucune version précédente"
verifier "une première version qui ne répond pas est retirée" refuse "$essai/mauvaise.tar.gz"
verifier "il n'en reste rien" test ! -e "$TESSERA_RACINE/current"

bash "$installer" "$essai/bonne.tar.gz"
verifier "la première version répond" repond
verifier "aucun fichier ne garde le droit setuid" test -z "$(find "$TESSERA_RACINE/releases" -perm -4000)"
verifier "le programme livré n'est pas lancé sous root" test "$(cat "$TESSERA_DATA/lance-par")" != 0
premiere=$(en_service)
comme "$TESSERA_RACINE/current/tessera" keys create essai >/dev/null 2>&1

verifier "un fuseau manquant arrête tout" env TESSERA_FUSEAUX="$essai/fuseaux" bash -c '! bash "$0" "$1" 2>/dev/null' "$installer" "$essai/bonne.tar.gz"
verifier "une archive abîmée est refusée" refuse "$essai/abimee.tar.gz"
verifier "rien n'a changé" test "$(en_service)" = "$premiere"

verifier "une version qui ne répond pas est refusée" refuse "$essai/mauvaise.tar.gz"
verifier "l'ancienne est de nouveau en service" dit "l'ancienne est de nouveau en service"
verifier "elle répond" repond
verifier "c'est bien elle" test "$(en_service)" = "$premiere"
verifier "la base a été copiée" test -n "$(find "$TESSERA_DATA/copies" -name 'bascule-*.db')"
verifier "une version au mauvais numéro est refusée" refuse "$essai/autre.tar.gz"
verifier "l'ancienne répond toujours" repond

mv "$TESSERA_RACINE/outils/copier-base.sh" "$essai/copier-base.sh"
printf '#!/usr/bin/env bash\nexit 1\n' > "$TESSERA_RACINE/outils/copier-base.sh"
chmod +x "$TESSERA_RACINE/outils/copier-base.sh"
verifier "sans copie de la base, pas de bascule" refuse "$essai/bonne.tar.gz"
verifier "le message le dit" dit "La base n'a pas pu être copiée"
verifier "rien n'a changé" test "$(en_service)" = "$premiere"
mv "$essai/copier-base.sh" "$TESSERA_RACINE/outils/copier-base.sh"

bash "$installer" "$essai/bonne.tar.gz"
seconde=$(en_service)
verifier "la seconde version a pris la place" test "$seconde" != "$premiere"
bash "$installer" --retour
verifier "le retour rend la première" test "$(en_service)" = "$premiere"
verifier "elle répond après le retour" repond

cp "$essai/mauvaise/tessera" "$seconde/tessera"
verifier "un retour vers une version cassée est annulé" refuse --retour
verifier "la version quittée est de nouveau en service" test "$(en_service)" = "$premiere"
verifier "elle répond toujours" repond

# Copies pendant des écritures, puis restauration réelle
for i in $(seq 1 20); do comme "$TESSERA_RACINE/current/tessera" keys create "cle $i" >/dev/null 2>&1; done &
ecritures=$!
for _ in $(seq 1 16); do comme bash "$TESSERA_RACINE/outils/copier-base.sh" "$TESSERA_DATA" >/dev/null; done
wait "$ecritures"
copie=$(comme bash "$TESSERA_RACINE/outils/copier-base.sh" "$TESSERA_DATA")
vieille="$TESSERA_DATA/copies/bascule-20200101T000000Z-1.db"
comme touch -t 202001010000 "$vieille"
mv "$TESSERA_DATA/comptes.db" "$essai/ailleurs.db"
verifier "sans base, la copie échoue" refuse_copie
verifier "mais une copie trop vieille disparaît" test ! -e "$vieille"
mv "$essai/ailleurs.db" "$TESSERA_DATA/comptes.db"
verifier "14 copies au plus" test "$(find "$TESSERA_DATA/copies" -name 'comptes-*.db' | wc -l | tr -d ' ')" = 14
verifier "les copies de bascule sont comptées à part" test -n "$(find "$TESSERA_DATA/copies" -name 'bascule-*.db')"
verifier "aucune copie partielle" test -z "$(find "$TESSERA_DATA/copies" -name '*.partiel')"
arreter; sleep 0.5
rm -f "$TESSERA_DATA"/comptes.db*
comme cp "$copie" "$TESSERA_DATA/comptes.db"
verifier "la copie restaurée est saine" test "$(comme sqlite3 "$TESSERA_DATA/comptes.db" 'PRAGMA integrity_check;')" = ok
verifier "elle contient les 21 clés" test "$(comme "$TESSERA_RACINE/current/tessera" keys list | wc -l | tr -d ' ')" = 21
echo "Déploiement, retour et restauration : tout est passé."
