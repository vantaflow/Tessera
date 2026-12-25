#!/usr/bin/env bash
# Essaie la configuration de Caddy, avec la version du serveur (2.6.2) : page et JSON quand l'API est arrêtée, attente
# pendant un redémarrage, et aucun jeton de connexion dans le journal.
# Usage : essayer-caddy.sh
set -euo pipefail

depot=$(cd "$(dirname "$0")/../.." && pwd)
essai=$(mktemp -d)
caddy=""; service=""
trap 'kill $caddy $service 2>/dev/null || true; rm -rf "$essai"' EXIT
adresse=http://127.0.0.1:8895
jeton=JETONSECRETxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx

mkdir "$essai/site"
echo '<h1>arrêt</h1>' > "$essai/site/arret.html"
{
  printf '{\n\tadmin off\n\tauto_https off\n}\n'
  # Témoin, sans page d'erreur : il prouve que ce journal écrirait bien l'adresse et le lien
  printf ':8892 {\n\treverse_proxy 127.0.0.1:8894\n}\n'
  sed -e 's|^api.kalyxo.cc {|:8895 {|' -e 's|127.0.0.1:8800|127.0.0.1:8894|' -e "s|/srv/www-tessera|$essai/site|" "$depot/deploy/Caddyfile.tessera"
} > "$essai/Caddyfile"

verifier() { if ! "${@:2}"; then echo "ÉCHEC : $1" >&2; cat "$essai/journal" >&2; exit 1; fi; echo "ok : $1"; }
absent() { ! grep -q -- "$1" "$essai/journal"; }

version=$(caddy version)
[[ "$version" == *2.6.2* ]] || { echo "Cet essai vaut pour Caddy 2.6.2, celui du serveur ; ici : $version" >&2; exit 1; }
XDG_DATA_HOME="$essai" XDG_CONFIG_HOME="$essai" caddy run --config "$essai/Caddyfile" --adapter caddyfile > "$essai/journal" 2>&1 &
caddy=$!
for _ in $(seq 1 40); do curl --silent --output /dev/null --max-time 1 "$adresse/" && break; kill -0 "$caddy" || { cat "$essai/journal"; exit 1; }; sleep 0.25; done

curl --silent --max-time 20 -H 'Accept: text/html' "$adresse/compte/connexion?lang=fr&jeton=$jeton" > "$essai/page" &
page=$!
curl --silent --max-time 20 -X POST -H "Referer: $adresse/compte/connexion?jeton=$jeton" -H "Cookie: __Host-tessera=$jeton" -d "jeton=$jeton" "$adresse/compte/connexion" > "$essai/json" &
wait "$page" "$!"
verifier "un visiteur voit la page d'arrêt" grep -q "arrêt" "$essai/page"
verifier "un programme reçoit l'erreur en JSON" grep -q '"code":"unavailable"' "$essai/json"
verifier "le jeton n'est pas au journal" absent "$jeton"
verifier "l'adresse IP non plus" absent '"remote_ip"'
curl --silent --max-time 10 --output /dev/null "http://127.0.0.1:8892/compte/connexion?jeton=TEMOIN" || true
verifier "le site témoin, lui, écrit tout" grep -q 'remote_ip.*jeton=TEMOIN' "$essai/journal"

# Même si la page d'arrêt manque
mv "$essai/site/arret.html" "$essai/site/ailleurs.html"
curl --silent --max-time 20 -H 'Accept: text/html' "$adresse/compte/connexion?jeton=${jeton}2" > "$essai/json"
mv "$essai/site/ailleurs.html" "$essai/site/arret.html"
sleep 1
verifier "sans page d'arrêt, la réponse est en JSON" grep -q '"code":"unavailable"' "$essai/json"
verifier "sans page d'arrêt, le jeton n'est toujours pas au journal" absent "$jeton"

# Le service revient pendant l'attente : l'appel aboutit
curl --silent --max-time 20 "$adresse/" --output /dev/null --write-out '%{http_code}' > "$essai/code" &
appel=$!
sleep 2
python3 -m http.server 8894 --bind 127.0.0.1 --directory "$essai/site" >/dev/null 2>&1 &
service=$!
wait "$appel"
verifier "un appel attend la fin d'un redémarrage" test "$(cat "$essai/code")" = 200
echo "Caddy : tout est passé."
