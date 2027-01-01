# BureauPlus

Un bureau Windows de remplacement, très personnalisable : il recouvre le bureau (jamais la barre des tâches), range les icônes en groupes virtuels sans déplacer un seul fichier, et s'ouvre avec Windows en moins d'une seconde environ. Tout est en C# / WPF, sans dépendance externe.

![Passage d'un affichage à l'autre](docs/images/demo.gif)

[Voir la vidéo en meilleure qualité](docs/images/demo.mp4) (30 s, sans son)

## Aperçu

| | |
|---|---|
| ![Sections verticales](docs/images/sections.jpg) Sections verticales | ![Section ouverte](docs/images/sections-ouverte.jpg) Une section ouverte |
| ![Bandes horizontales](docs/images/horizontal.jpg) Bandes horizontales | ![Carrousel 3D](docs/images/carrousel.jpg) Carrousel 3D |
| ![Console](docs/images/console.jpg) Console | ![Mosaïque](docs/images/mosaique.jpg) Mosaïque |
| ![Libre](docs/images/libre.jpg) Libre, avec des zones et des widgets | ![Panneau des widgets](docs/images/widgets.jpg) Panneau des widgets |

<img src="docs/images/reglages.jpg" alt="Réglages, page Embellir" width="600">

*Ce sont de vraies captures de l'application, sur un bureau de démonstration : jeux, illustrations, musique et pull requests sont inventés. Avec des jeux Steam, ce sont leurs propres illustrations qui s'affichent.*

## Installation

Il faut Windows 10 (2004) ou 11 en 64 bits et le [SDK .NET 11](https://dotnet.microsoft.com/download/dotnet/11.0).

1. Récupérer le code (bouton **Code > Download ZIP**, ou `git clone`), puis ouvrir PowerShell dans le dossier.
2. Compiler et installer :

   ```powershell
   dotnet publish BureauPlus -c Release -o "$env:USERPROFILE\.bureauplus\app"
   ```

3. Lancer :

   ```powershell
   & "$env:USERPROFILE\.bureauplus\app\BureauPlus.exe"
   ```

4. Pour l'ouvrir avec Windows : clic droit sur le bureau > **Embellir… > Disposition > Lancer BureauPlus avec Windows**.

**Mettre à jour** : quitter BureauPlus (icône près de l'horloge > Quitter), récupérer le nouveau code, refaire les étapes 2 et 3. Les réglages sont conservés.

**Désinstaller** : décocher le lancement avec Windows, quitter, puis supprimer `%USERPROFILE%\.bureauplus`. Le bureau Windows réapparaît tel quel.

## Affichages

| Affichage | Principe |
|---|---|
| Libre | Icônes, dossiers virtuels et zones placés où l'on veut |
| Sections verticales | Panneaux inclinés illustrés par les jeux Steam du groupe, qui s'ouvrent au clic |
| Bandes horizontales | Même principe, en largeur, avec les grandes illustrations |
| Carrousel 3D | Cartes en perspective avec reflet, à faire tourner à la molette ou aux flèches |
| Console | Onglets, grande illustration et rangée de jaquettes |
| Mosaïque | Tuiles de tailles variées qui s'agrandissent au clic |

On change d'affichage avec le premier bouton de la barre, ou par clic droit > **Affichage**. Une ambiance animée (étoiles, neige, bulles, braises) peut s'ajouter par-dessus.

## Plusieurs écrans

**Personnaliser > Disposition > Écrans** (ou clic droit > Écrans) : écran principal seul, tous les écrans, ou seulement le fond sur les autres. Chaque écran garde son propre groupe ouvert et son propre panneau ; le reste est commun.

## Widgets et connexions

Horloge, note, musique en cours (Spotify, Deezer, navigateur), météo, GitHub, agenda, derniers jeux Steam, système, tâches, compte à rebours, actualités RSS, volume par application, jeux gratuits Epic, promos Steam, joueurs en ligne, « À quoi je joue ? », minuteur, cadre photo, alimentation du PC. Dans le panneau, glisse un widget pour le déplacer ; la croix au survol le supprime. Les connexions se règlent dans **Personnaliser > Widgets** :

- **GitHub** : un jeton d'accès *fine-grained* en lecture seule (Pull requests, Commit statuses) montre les pull requests à relire, les siennes et l'état des tests. Sans jeton, un simple pseudo montre les pull requests publiques.
- **Agenda** : le lien iCal secret de Google Agenda, Outlook ou iCloud.
- **Météo** : une ville. Données [Open-Meteo.com](https://open-meteo.com/) (CC BY 4.0).

## Raccourcis

`Ctrl+Alt+B` afficher ou masquer · `Ctrl+Z` annuler · `Ctrl+G` regrouper · `Ctrl+1` à `9` charger un bureau sauvegardé · flèches : changer de groupe · `Échap` refermer · `F5` actualiser

## Développement

Le code est dans `BureauPlus/`. Les tests pilotent la vraie fenêtre, dans un dossier de données séparé :

```powershell
dotnet build BureauPlus -c Release -o test -p:DefineConstants=SELFTEST
$env:BUREAUPLUS_DATA = "$env:TEMP\bureauplus-test"; $env:IGNORE_CAPTURE = 1
$env:TEST = "layouts"; $env:LAYOUT = "Carrousel"   # Sections, Horizontal, Carrousel, Console, Mosaïque ou logique
.\test\BureauPlus.exe                              # résultat dans selftest.txt
```

Les images de ce README se refont avec `TEST=demo` et un dossier de données vide (ajouter `VIDEO=1` pour la vidéo) ; elles arrivent dans son sous-dossier `images`.

Un dossier de données neuf convient à `logique` ; les autres tests supposent une configuration avec au moins deux groupes. Voir aussi [SECURITY.md](SECURITY.md).

## Licence

[MIT avec Commons Clause](LICENSE.md), © EtiqueKevin. En résumé :

- **Permis** : utiliser BureauPlus gratuitement, chez soi comme au travail, le modifier, le partager et réutiliser son code, en gardant la notice de licence.
- **Interdit** : vendre BureauPlus, une version modifiée, ou un produit ou service payant qui repose pour l'essentiel dessus.

Le code est public, mais ce n'est pas une licence « open source » au sens strict, puisque la vente est exclue. Seul le texte de [LICENSE.md](LICENSE.md) fait foi.
