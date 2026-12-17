# Rare Cut

Rare Cut est un éditeur vidéo Windows x64 en C# et WPF, avec une interface en anglais. Il permet de découper un clip, de séparer plusieurs segments et de les exporter localement.

## Démarrage

- Lance `bin/RareCut.exe` après compilation et dépose un MP4 dans la fenêtre.
- Dans la fiche **I**, **Check for updates** consulte GitHub à la demande. Si une version plus récente existe, **View release** ouvre sa page de téléchargement. **Uninstall** retire l’intégration Windows après confirmation. Les exécutables portables restent sur le disque.
- Les sorties vont dans `Vidéos\trimmed` et les doublons sont numérotés.
- La timeline comporte deux poignées indépendantes de la tête de lecture. L’aperçu suit la poignée pendant le glissement, puis revient à sa position de lecture.
- **C** coupe au curseur, **Ctrl+Z** annule la dernière coupe et **Espace** lance ou met en pause. Chaque segment est exporté dans un fichier.
- Le contrôle de volume règle l’aperçu. L’export conserve sa propre piste audio.
- L’interpolation RIFE à 60 ou 90 FPS est locale. Elle dépend d’un GPU Vulkan et du chemin d’encodage NVIDIA NVENC sur cette version. Le moteur est embarqué. Le bouton NVIDIA Replay dépend de la superposition NVIDIA App et de son raccourci Alt+Z.

## Menu de l’Explorateur Windows 11

Dans Rare Cut, clique sur **Install right-click** ou **Update right-click**. L’application inscrit **Rare Cut** dans **Open with** pour les fichiers MP4, MKV, MOV et M4V. Si le paquet doit être installé ou mis à jour, Windows demande l’autorisation administrateur. Le paquet ajoute **trim with Rare cutter** au premier menu contextuel. Rare Cut vérifie sa présence sur le compte Windows courant et conserve le détail d’un échec de déploiement dans `%LOCALAPPDATA%\Programs\RareCut`. Le bouton met à jour le chemin de la copie locale de l’exécutable.

Si l’Explorateur conserve l’ancien menu, fermer la session et la rouvrir force son rechargement.

[Documentation Microsoft sur le menu contextuel Windows 11](https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/integrate-packaged-app-with-file-explorer)

## Compiler

- Prépare `dependencies/engine.zip` avec `ffmpeg.exe`, `rife-ncnn-vulkan.exe`, `vcomp140.dll`, les licences et le dossier de modèle `rife-v4.6` à la racine. Construis ensuite le paquet Windows avec la commande ci-dessous.
- Lance `build.ps1` dans PowerShell depuis le dossier du projet. Il produit `bin/RareCut.exe` en utilisant le compilateur .NET Framework et les métadonnées Windows.
- Pour modifier l’extension native, utilise `build-menu.ps1 -Zig <chemin-vers-zig.exe> -MakeAppx <chemin-vers-makeappx.exe>` avec Zig 0.14.1 et MakeAppx du SDK Windows x64. Relance ensuite `build.ps1` pour intégrer le paquet.
- Pour tester une compilation, crée un dossier `work` et lance `bin/RareCut.exe --test` depuis la racine. Un échec écrit `work/test-error.txt`. Les fichiers de test sont synthétiques.
- Pour une prochaine version du paquet, incrémente la version dans le manifeste et dans la vérification d’installation du code C#.

## Structure du projet

| Emplacement | Contenu |
|---|---|
| `src/RareCut.cs` | Application complète, XAML embarqué, timeline, Media Foundation, animation, rendu et installation Windows |
| `src/windows/` | Source C++, manifeste MSIX et icônes de l’extension Explorateur |
| `dependencies/engine.zip` | FFmpeg, RIFE NCNN Vulkan, modèle RIFE v4.6 et runtime associé |
| `dependencies/CutterMenu.msix` | Paquet local de l’extension Windows 11 |
| `design/RareCutter.ico` | Icône de l’application et de la commande Windows |

Références de conception et du moteur. [Very Rare Sniffer v2.9.0](https://github.com/1600miai-cmyk/rare-sniffer/tree/v2.9.0) · [RIFE NCNN Vulkan](https://github.com/nihui/rife-ncnn-vulkan/releases/tag/20221029) · [FFmpeg Builds](https://github.com/BtbN/FFmpeg-Builds)
