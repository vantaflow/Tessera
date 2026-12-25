# Déploiement

Le service tourne sur le serveur, derrière Caddy, sous l'utilisateur `tessera`. GitHub construit et signe l'archive
(`ci.yml`, sur `main`) mais n'a aucun accès au serveur : c'est le poste du propriétaire qui déploie.

| Besoin | Commande |
|---|---|
| Déployer la dernière version de `main` | `deploy/deployer.sh` |
| Revenir à la version précédente | `deploy/deployer.sh --retour` |
| Publier le site (`kalyxo.cc/tessera`) | `deploy/publier-site.sh` |
| Créer une clé | `ssh vps sudo -u tessera /opt/tessera/current/tessera keys create <nom>` |
| Comptes des clients | même commande avec `accounts list`, `accounts create <e-mail>`, `accounts set-limit <n°> <appels>`, `accounts link <n°>`, `accounts delete <n°>` |
| Lister, révoquer | même commande avec `keys list`, `keys revoke <numéro>` |
| Lire les journaux | `ssh vps sudo journalctl -u tessera` |

Une version qui ne répond pas est retirée d'elle-même, et la précédente reprend. La base est copiée avant chaque bascule et
chaque nuit à 3 h 30 (UTC), dans `/var/lib/tessera/copies` ; 14 copies de chaque sorte sont gardées, **sur le même disque**.
La copie de la nuit part ensuite chiffrée hors du serveur (`tessera-dehors`, 30 copies gardées), et l'adresse publique est
appelée toutes les deux minutes (`tessera-veille`) : une alerte part après trois échecs, une autre au retour.

Restaurer une copie : la marche à suivre est en tête de `copier-base.sh`. **Les clés révoquées depuis cette copie
redeviennent actives** : les révoquer de nouveau.

Le programme embarque .NET : les mises à jour du serveur ne le corrigent pas. Après un correctif de sécurité de .NET,
relever `global.json`, puis déployer.

## Première installation

1. DNS : enregistrement A `api.kalyxo.cc`.
2. `apt install sqlite3 tzdata tzdata-legacy` ; `useradd --system --no-create-home --shell /usr/sbin/nologin tessera`.
3. Copier les trois unités dans `/etc/systemd/system`, puis `systemctl daemon-reload` et
   `systemctl enable tessera tessera-copie.timer`.
4. `deploy/deployer.sh`, puis `systemctl start tessera-copie.timer`.
5. Ajouter `Caddyfile.tessera` au Caddyfile, après copie ; `caddy validate`, puis `systemctl reload caddy`.

## Espace client

Les liens de connexion partent par Resend. Poser à la main `/etc/tessera/service.env` (root, 0600), puis redémarrer :

```
RESEND_API_KEY=…
# Laisser n'importe qui créer un compte :
# TESSERA_INSCRIPTIONS=ouvertes
```

Le suivi des clics doit être désactivé chez Resend : il ferait passer chaque lien de connexion par leurs serveurs.
Importer `caddy-journal.caddy` dans les options globales de Caddy, pour qu'aucun lien ne reste dans son journal.

Un retour à une version sans espace client laisse marcher les clés des clients, mais sans quota : ne pas y rester plus d'une journée.

## Copie hors du serveur et alertes

Il faut un dépôt rclone chiffré (`rclone crypt`), réglé pour root, et une commande qui envoie une alerte
(`<titre> <priorité> <étiquette> <message>`).

1. Copier les quatre unités `tessera-dehors.*` et
   `tessera-veille.*` dans `/etc/systemd/system`.
2. Régler par des fichiers propres au serveur : `TESSERA_DEHORS` dans `tessera-dehors.service.d/serveur.conf`,
   `TESSERA_ALERTE` dans `tessera-veille.service.d/serveur.conf`, et `OnFailure=` pour `tessera-copie` et `tessera-dehors`.
3. `systemctl daemon-reload`, puis `systemctl enable --now tessera-dehors.timer tessera-veille.timer`.

La surveillance tourne sur le même serveur : elle ne voit pas une panne du serveur entier.
