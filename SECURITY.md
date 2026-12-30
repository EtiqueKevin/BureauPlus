# Sécurité

Résumé de l'audit du 30 décembre 2026 : relecture du code par son auteur (assisté par IA), pas un audit externe.

## Ce que fait l'application

- Elle tourne avec les droits de l'utilisateur, sans élévation, sans service et sans télémétrie.
- Elle n'utilise aucun paquet NuGet tiers.
- Internet n'est contacté que pour les widgets configurés : `api.github.com`, `open-meteo.com`, les services publics d'Epic Games (jeux gratuits) et de Steam (promos, joueurs en ligne), et les liens iCal ou RSS choisis. Aucun compte ni jeton n'est envoyé à Epic ou Steam. Le widget « Joueurs en ligne » indique à Steam les identifiants des jeux récents affichés.
- Le jeton GitHub, le lien d'agenda et les réglages de connexion sont chiffrés par Windows (DPAPI, compte courant) dans `secrets.dat`. Ils ne sont copiés ni dans les bureaux sauvegardés ni dans les thèmes exportés.
- Les requêtes sont en HTTPS seulement, limitées à 4 Mo et une quinzaine de secondes, sans cookies. Le jeton n'est envoyé qu'à `api.github.com` et ne suit aucune redirection.
- Les flux XML sont lus sans DTD ni ressource externe. Un lien reçu d'Internet ne s'ouvre que s'il est en http(s).

## Corrigé pendant l'audit

- Un thème importé pouvait contenir un chemin réseau (`\\serveur\image`), ce qui aurait fait envoyer des identifiants Windows à ce serveur. Seuls les chemins locaux sont acceptés.
- `explorer.exe` était lancé sans chemin complet.
- Un type de widget inconnu dans la configuration pouvait bloquer l'affichage.

## Limites connues

- DPAPI protège contre les autres comptes et la copie du fichier, pas contre un programme malveillant déjà lancé dans la même session.
- L'exécutable n'est pas signé : Windows SmartScreen peut afficher un avertissement.
- `config.json` et les miniatures des bureaux sauvegardés contiennent les noms des icônes, en clair.
