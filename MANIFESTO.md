# Rare Cutter · Manifeste de conception

**Objectif** — Ouvrir une vidéo, garder les bons moments et exporter en quelques gestes. La vidéo occupe l’espace. Les commandes restent proches de la timeline. Tout le traitement vidéo s’effectue sur le PC.

Ce document décrit les choix validés pour **Rare Cutter**. Lis-le avant de modifier l’interface, puis vérifie la version du code que tu as reçue. Une demande explicite du propriétaire peut faire évoluer ces choix. Si elle change une règle durable, mets aussi ce guide à jour.

> Les captures et les mouvements ci-dessous correspondent à la conception 21.17. La version 21.16 porte encore le nom « Rare Cut » et possède des animations plus simples. Ne suppose pas qu’une méthode ou une ressource de 21.17 existe dans un ancien export du dépôt.

## 1. Ce qu’on doit reconnaître au premier regard

**Rare Cutter** est le nom visible dans la fenêtre, la fiche d’information, les raccourcis, l’installateur et Windows. L’interface est en anglais. Préserve les identifiants techniques existants tels que `RareCut.exe`, `RareCut.Desktop` et `RareCut.CutterExplorer` pour garder la compatibilité des mises à jour.

### Accueil

![Accueil de Rare Cutter avec le titre Open a clip au centre](docs/design/home.png)

- Garde **Open a clip** au centre de la zone utile. En dessous, **Choose a video** en gris suivi de **or drop it here.** en blanc gras. Le clic et le glisser-déposer ouvrent un clip.
- En haut à gauche, petit point blanc lumineux, nom, puis bouton **I**. À droite, installation ou mise à jour du clic droit, **NVIDIA Replay** en texte seul et commandes de fenêtre sans pastilles.
- Laisse le fond noir respirer. Le rappel permanent « Ready · Right-click a video… », la roue dentée NVIDIA et le bouton **Open clip** en double sur l’accueil ont été écartés.

### Éditeur

![Éditeur de Rare Cutter et timeline sur un clip de test gris](docs/design/editor.png)

Le gris uniforme est une vidéo synthétique. La vidéo réelle conserve ses proportions sur fond noir. Une fois un clip chargé, **Open clip** rejoint les actions du haut. Place le fichier et le temps courant au-dessus de la timeline, les bornes et la durée en dessous. Lecture et volume à gauche, qualité, FPS et **Export MP4** à droite. L’export est l’action blanche principale.

### Contraste et proportions

| Élément | Référence en unités WPF, à 100 % |
| --- | --- |
| Fenêtre | 970 × 720, minimum 760 × 500. Rayon 8, bord 1 en `#292929`, coins droits quand la fenêtre est maximisée |
| Police | Helvetica Neue, Helvetica, puis Arial. Titre 57 gras, sous-titre 15, marque 15 gras, boutons 13 gras |
| Palette | Fond `#000000`, texte `#FFFFFF`, secondaire `#9A9A9A`. Réserver les contrastes forts aux éléments utiles |
| Boutons | Hauteur 31, rayon 16, marge horizontale entre boutons 8, fond `#151515`, contour `#2A2A2A`. Inversion claire au survol |
| Timeline | Rail `#242424` de hauteur 20, sélection `#BDBDBD`, poignées blanches 20 × 36, curseur blanc fin |
| Fiches | Panneau blanc, texte noir, rayon 16. Lignes claires `#F4F4F4`, option active noire. Fiche **I** de largeur 270 |

![Menu de qualité avec l’option Source sélectionnée](docs/design/quality.png)

![Icône validée de Rare Cutter avec crochets courts](docs/design/icon.png)

**Icône** — Même silhouette noire, mêmes marges et même liseré arrondi que Rare Sniffer. Deux crochets blancs courts entourent un carré gris. Conserver l’espace noir au-dessus et au-dessous des crochets. La variante étirée à la hauteur du pictogramme Sniffer a été retirée. Vérifier particulièrement les traits parasites à 20, 24 et 40 px et les quatre angles à 256 px. Le fichier à modifier est `design/RareCutter.ico`. Pour comparer une ancienne version à la forme validée, utiliser l’image ci-dessus. L’extension Explorateur possède aussi des ressources dans son MSIX.

## 2. Comment l’interface bouge

La référence est [Rare Sniffer](https://github.com/1600miai-cmyk/rare-sniffer/tree/v2.9.0). Reproduire sa cadence avec les animations natives WPF. Animer le texte et les commandes, préserver la netteté et le ratio de la vidéo. La courbe principale est `cubic-bezier(.22, 1, .36, 1)`.

| Moment | Mouvement attendu |
| --- | --- |
| Ouverture | Le titre monte de 24 unités, le flou passe de 6 à 0 et l’opacité de 0 à 1 sur 900 ms. Le sous-titre démarre 160 ms plus tard. Les actions du haut suivent la marque après 80 ms |
| Accueil vers éditeur | Après validation du fichier, l’accueil se réduit vers 94 %, se floute et disparaît. L’éditeur prend le relais après 220 ms. Une ouverture directe depuis Windows saute l’accueil |
| Éditeur | Les rangées montent de 6 unités en 450 ms, espacées de 80 ms au premier clip et de 30 ms au changement de clip |
| Vidéo | À l’ouverture du média, le voile noir disparaît en 500 ms après 50 ms. Au changement de vidéo, fondu sortant de 150 ms |
| Fiche et menus | Apparition en 220 ms avec léger rebond. Fiche de 97 à 100 % depuis le haut, menus de 90 à 100 % depuis le centre |

Respecter `SystemParameters.ClientAreaAnimation`. Si les animations sont désactivées, afficher directement l’état final. Retirer le flou une fois le texte net. Un clip illisible doit laisser une interface utilisable.

## 3. Comportements à préserver

- **Découpe** — La tête de lecture reste dans la sélection. L’aperçu suit la poignée déplacée. Tester les deux bords et la fin de lecture. **C** sépare, **Ctrl+Z** annule une coupe, **Espace** alterne lecture et pause.
- **Export local** — Un fichier par segment dans `Vidéos\trimmed`, avec numérotation en cas de doublon. Le volume de préécoute ne modifie pas la piste exportée. Préserver la qualité et les FPS source, les modes personnalisés, RIFE, NVENC et l’annulation.
- **Windows** — Libellé exact **Trim with Rare Cutter**. Préserver l’ouverture directe et l’enregistrement par utilisateur. Dans la fiche **I**, **Uninstall** retire l’intégration Explorateur. Windows gère la désinstallation complète.
- **Mises à jour** — **Check for updates** consulte GitHub à la demande. **Update** est la seule confirmation. Prévenir avant ce clic que le redémarrage perd les modifications non exportées. Garder **Cancel** pendant le téléchargement. Vérifier taille et SHA-256 avant le lancement silencieux, puis rouvrir l’app. L’installateur lancé manuellement montre la fenêtre commune aux apps Rare.
- **Confidentialité** — Les clips restent locaux. **Active users · Soon** est un libellé en attente. Ne pas en déduire une collecte de données.

## 4. Où intervenir et comment vérifier

| Besoin | Point de départ |
| --- | --- |
| Interface et mouvement | [src/Layout.cs](src/Layout.cs) pour le XAML, [src/Motion.cs](src/Motion.cs) pour les animations (`Rise`, `LeavePage`, `ShowEditor`), [src/RareCut.cs](src/RareCut.cs) pour la fenêtre et `Load` |
| Découpe et rendu | [src/Timeline.cs](src/Timeline.cs), [src/Playback.cs](src/Playback.cs), [src/Export.cs](src/Export.cs) et [src/Engine.cs](src/Engine.cs) |
| Distribution | [build.ps1](build.ps1), [RareCut.iss](RareCut.iss) et [src/Updates.cs](src/Updates.cs). Le mécanisme attend un tag `vX.Y` et un installateur `RareCut-Setup-vX.Y.exe` |
| Menu Windows | [src/windows](src/windows), [build-menu.ps1](build-menu.ps1) et `ExplorerPackageVersion` dans [src/Explorer.cs](src/Explorer.cs). Synchroniser la version du manifeste et celle attendue par le code lors d’une évolution du MSIX |

1. Vérifier la branche, le diff local et la version de l’assembly. Préserver les modifications en cours. Limiter le changement à la demande.
2. Suivre [les instructions de compilation](docs/DEVELOPMENT.md#compiler). Le ZIP du moteur et le MSIX sont des pièces jointes de release, absentes du code source Git. Les récupérer dans la version compatible.
3. Depuis la racine, compiler puis tester. Le programme de test génère ses propres médias dans `work/`. Consulter `work/test-error.txt` en cas d’échec.

```powershell
.\build.ps1
if ($LASTEXITCODE) { throw "Compilation échouée" }
$test = Start-Process .\bin\RareCut.exe -ArgumentList '--test' -Wait -PassThru
if ($test.ExitCode) { throw "Tests échoués" }
```

4. Pour une modification visuelle, comparer l’accueil et l’éditeur aux captures à taille normale et minimale. Vérifier le survol, les menus, l’ouverture directe, le changement de clip et le mode sans animation. Pour le rendu, contrôler le son, les durées et les segments exportés.
5. Dans le compte rendu, distinguer ce qui a été modifié, testé, installé localement et publié. Une modification de code ne vaut pas demande de publication. Garder hors du dépôt les vidéos privées, chemins personnels, journaux, secrets et binaires de travail.
