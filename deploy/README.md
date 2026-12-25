# Déploiement

Le service tourne sur le serveur, derrière Caddy, sous l'utilisateur `tessera`. GitHub construit et signe l'archive
(`livraison.yml`) mais n'a aucun accès au serveur : c'est le poste du propriétaire qui déploie.

| Besoin | Commande |
|---|---|
| Déployer la dernière version de `main` | `deploy/deployer.sh` |
| Revenir à la version précédente | `deploy/deployer.sh --retour` |
| Créer une clé | `ssh vps sudo -u tessera /opt/tessera/current/tessera keys create <nom>` |
| Lister, révoquer | même commande avec `keys list`, `keys revoke <numéro>` |
| Lire les journaux | `ssh vps sudo journalctl -u tessera` |

Une version qui ne répond pas est retirée d'elle-même, et la précédente reprend. La base est copiée avant chaque bascule et
chaque nuit à 3 h 30 (UTC), dans `/var/lib/tessera/copies` ; 14 copies sont gardées, **sur le même disque**.

Restaurer une copie : la marche à suivre est en tête de `copier-base.sh`. **Les clés révoquées depuis cette copie
redeviennent actives** : les révoquer de nouveau.

Le programme embarque .NET : les mises à jour du serveur ne le corrigent pas. Après un correctif de sécurité de .NET,
relever `global.json`, puis déployer.

## Première installation

1. DNS : enregistrement A `api.kalyxo.cc`.
2. `apt install sqlite3 tzdata tzdata-legacy` ; `useradd --system --no-create-home --shell /usr/sbin/nologin tessera`.
3. Copier `installer.sh` et `copier-base.sh` dans `/opt/tessera/outils` (propriétaire root, 0755).
4. Copier les trois unités dans `/etc/systemd/system`, puis `systemctl daemon-reload` et
   `systemctl enable tessera tessera-copie.timer`.
5. `deploy/deployer.sh`, puis `systemctl start tessera-copie.timer`.
6. Ajouter `Caddyfile.tessera` au Caddyfile, après copie ; `caddy validate`, puis `systemctl reload caddy`.
