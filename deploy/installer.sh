#!/usr/bin/env bash
# Sur le serveur, sous root : installe une version, vérifie qu'elle répond, revient seule en arrière sinon.
# Usage : installer.sh <archive.tar.gz> | --retour
set -euo pipefail
umask 022

racine="${TESSERA_RACINE:-/opt/tessera}"
donnees="${TESSERA_DATA:-/var/lib/tessera}"
adresse="${TESSERA_URL:-http://127.0.0.1:8800}"
fuseaux="${TESSERA_FUSEAUX:-/usr/share/zoneinfo}"
utilisateur="${TESSERA_UTILISATEUR:-tessera}"
versions="$racine/releases"
actuelle="$racine/current"
precedente="$racine/previous"
garder=5
essais="${TESSERA_ESSAIS:-40}"          # une demi-seconde entre deux

echec() { echo "$1" >&2; exit 1; }

# Un lien se remplace d'un coup : à aucun moment « current » ne manque
pointer() {
  local lien="$1" cible="$2"
  rm -f "$lien.nouveau"
  ln -s "$cible" "$lien.nouveau"
  mv -fT "$lien.nouveau" "$lien" 2>/dev/null || { rm -f "$lien"; mv -f "$lien.nouveau" "$lien"; }
}

# Le programme livré n'est jamais lancé sous root : une archive signée peut quand même contenir une dépendance piégée
en_utilisateur() {
  if [ "$(id -u)" -eq 0 ]; then runuser -u "$utilisateur" -- "$@"; else "$@"; fi
}

lire() { readlink "$1" 2>/dev/null || true; }

# Redémarre et attend la version voulue : l'ancien processus ne doit pas répondre à sa place
demarrer() {
  local attendue reponse
  attendue=$(en_utilisateur "$1/tessera" version)
  systemctl restart tessera || return 1
  for _ in $(seq 1 "$essais"); do
    reponse=$(curl --silent --fail --max-time 2 "$adresse/health" || true)
    case "$reponse" in
      *"\"status\":\"ok\",\"version\":\"$attendue\""*) echo "En service : $attendue"; return 0 ;;
    esac
    sleep 0.5
  done
  return 1
}

copier_base() {
  [ -f "$donnees/comptes.db" ] || return 0
  en_utilisateur "$racine/outils/copier-base.sh" "$donnees" bascule
}

archive="${1:-}"
[ ! -f "$archive" ] || archive=$(realpath "$archive")
cd /          # l'utilisateur du service ne peut pas lire le dossier de départ, et « find » échouerait

if [ "$archive" = "--retour" ]; then
  cible=$(lire "$precedente")
  [ -n "$cible" ] && [ -x "$cible/tessera" ] || echec "Aucune version précédente : rien n'a été changé."
  quittee=$(lire "$actuelle")
  copier_base
  pointer "$actuelle" "$cible"
  pointer "$precedente" "$quittee"
  demarrer "$cible" && exit 0
  pointer "$actuelle" "$quittee"
  pointer "$precedente" "$cible"
  demarrer "$quittee" || echec "Aucune des deux versions ne répond : voir journalctl -u tessera."
  echec "La version précédente ne répond pas : celle d'avant le retour est de nouveau en service."
fi

[ -f "$archive" ] || echec "Usage : installer.sh <archive.tar.gz> | --retour"

# Tout est contrôlé avant de toucher à quoi que ce soit
for fichier in Europe/Paris Africa/Dakar US/Eastern; do
  [ -e "$fuseaux/$fichier" ] || echec "Le fuseau $fichier manque : installer les paquets tzdata et tzdata-legacy. Rien n'a été changé."
done
command -v sqlite3 >/dev/null || echec "sqlite3 manque. Rien n'a été changé."

mkdir -p "$versions"
nouvelle="$versions/$(date -u +%Y%m%dT%H%M%SZ)-$$"
mkdir "$nouvelle"
if ! tar -xzf "$archive" -C "$nouvelle" --no-same-owner --no-same-permissions \
  || ! chmod -R u-s,g-s,a+rX,go-w "$nouvelle" \
  || ! en_utilisateur "$nouvelle/tessera" version >/dev/null; then
  rm -rf "$nouvelle"
  echec "Archive illisible ou programme inutilisable. Rien n'a été changé."
fi

if ! copier_base; then
  rm -rf "$nouvelle"
  echec "La base n'a pas pu être copiée. Rien n'a été changé."
fi

ancienne=$(lire "$actuelle")
pointer "$actuelle" "$nouvelle"
if ! demarrer "$nouvelle"; then
  if [ -z "$ancienne" ]; then
    systemctl stop tessera || true
    rm -f "$actuelle"
    rm -rf "$nouvelle"
    echec "La première version ne répond pas : elle est retirée."
  fi
  pointer "$actuelle" "$ancienne"
  rm -rf "$nouvelle"
  demarrer "$ancienne" || echec "La nouvelle version ne répond pas, et l'ancienne non plus : voir journalctl -u tessera."
  echec "La nouvelle version ne répond pas : l'ancienne est de nouveau en service."
fi
[ -z "$ancienne" ] || pointer "$precedente" "$ancienne"

# Ménage : jamais la version en service, ni la précédente
find "$versions" -mindepth 1 -maxdepth 1 -type d | sort -r | tail -n "+$((garder + 1))" | while IFS= read -r vieille; do
  if [ "$vieille" != "$nouvelle" ] && [ "$vieille" != "$ancienne" ]; then rm -rf "$vieille"; fi
done
