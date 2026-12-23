# Rare Cutter

Rare Cutter est un éditeur vidéo Windows x64 en C# et WPF, avec une interface en anglais. Il permet de découper un clip, de séparer plusieurs segments et de les exporter localement.

## Reprendre le développement

Commence par le **[manifeste de Rare Cutter](../MANIFESTO.md)**. Il rassemble les captures, la direction artistique, les animations, les choix déjà validés et les tests à effectuer. Les fichiers [AGENTS.md](../AGENTS.md) et [CLAUDE.md](../CLAUDE.md) y renvoient.

Si tu partages le projet dans une conversation, joins le dépôt complet ou donne accès aux sources et demande « Lis MANIFESTO.md et ses captures avant de modifier Rare Cutter. »

## Démarrage

La version 1.0 succède à la 21.20. Le bouton **Check for updates** des versions 21.x compare les numéros et les croit donc à jour : installe la 1.0 avec Rare Launcher ou son installateur.

- Télécharge le fichier **RareCut-Setup-v*.exe** dans [la dernière version publiée](https://github.com/1600miai-cmyk/rare-cutter/releases/latest) pour Windows 10 (1809 ou plus récent) et Windows 11 x64. Lance cet installateur puis ouvre **Rare Cutter** depuis le menu Démarrer et dépose un MP4 dans la fenêtre. Le moteur et le paquet du menu contextuel sont inclus.
- Pour retirer Rare Cutter, utilise **Paramètres → Applications → Applications installées → Rare Cutter**.
- Dans la fiche **I**, **Check for updates** consulte GitHub à la demande. Exporte tes modifications avant de cliquer sur **Update**. Ce clic confirme le téléchargement, la vérification SHA-256, puis la mise à jour silencieuse et le redémarrage. **Cancel** reste disponible pendant le téléchargement. Un lancement manuel du fichier Setup montre la fenêtre commune aux apps Rare. **Uninstall** retire l’intégration Windows après confirmation. Les exécutables portables restent sur le disque.
- Les sorties vont dans `Vidéos\trimmed` et les doublons sont numérotés.
- La timeline comporte deux poignées indépendantes de la tête de lecture. L’aperçu suit la poignée pendant le glissement, puis revient à sa position de lecture.
- **C** coupe au curseur, **Ctrl+Z** annule la dernière coupe et **Espace** lance ou met en pause. Chaque segment est exporté dans un fichier.
- Le contrôle de volume règle l’aperçu. L’export conserve sa propre piste audio.
- L’interpolation RIFE à 60 ou 90 FPS est locale. Elle dépend d’un GPU Vulkan et du chemin d’encodage NVIDIA NVENC sur cette version. Le moteur est embarqué. Le bouton NVIDIA Replay dépend de la superposition NVIDIA App et de son raccourci Alt+Z.

## Menu de l’Explorateur Windows

Dans Rare Cutter, clique sur **Install right-click** ou **Update right-click**. L’application inscrit **Rare Cutter** dans **Open with** pour les fichiers MP4, MKV, MOV et M4V. Si le paquet doit être installé ou mis à jour, Windows demande l’autorisation administrateur. Le paquet ajoute **Trim with Rare Cutter** au premier menu contextuel. Rare Cutter vérifie sa présence sur le compte Windows courant et conserve le détail d’un échec de déploiement dans `%LOCALAPPDATA%\Programs\RareCut`. La version installée utilise directement son exécutable pour le clic droit.

Sous Windows 10, le même bouton crée une entrée classique du même nom dans le registre de l’utilisateur (`SystemFileAssociations\<extension>\shell\RareCut.Cutter`), sans paquet ni droits administrateur. La désinstallation la retire.

Si l’Explorateur conserve l’ancien menu, fermer la session et la rouvrir force son rechargement.

[Documentation Microsoft sur le menu contextuel Windows 11](https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/integrate-packaged-app-with-file-explorer)

## Compiler

- Pour recompiler la version publiée, place les deux fichiers `engine.zip` et `CutterMenu.msix` de la même version dans `dependencies/`. Pour préparer tes propres dépendances, prépare `dependencies/engine.zip` avec `ffmpeg.exe`, `rife-ncnn-vulkan.exe`, `vcomp140.dll`, les licences et le dossier de modèle `rife-v4.6` à la racine. Construis ensuite le paquet Windows avec la commande ci-dessous.
- Lance `build.ps1` dans PowerShell depuis le dossier du projet. Il produit `bin/RareCut.exe` en utilisant le compilateur .NET Framework et les métadonnées Windows.
- La première compilation compresse le moteur avec `tools/pack-engine.ps1` (LZMS, intégré à Windows). Le tar.exe de Windows 10 ne sait pas lire XZ. Le cache local dans `work/` est indexé par le SHA-256 du ZIP. Le rendu à fréquence personnalisée extrait le moteur dans un dossier temporaire avec tar.exe.
- Pour générer un installateur, exécute `ISCC.exe RareCut.iss` avec Inno Setup 6.7.3 après compilation. Le fichier `RareCut-Setup-v*.exe` apparaît dans `bin/`.
- Pour modifier l’extension native, utilise `build-menu.ps1 -Zig <chemin-vers-zig.exe> -MakeAppx <chemin-vers-makeappx.exe>` avec Zig 0.14.1 et MakeAppx du SDK Windows x64. Relance ensuite `build.ps1` pour intégrer le paquet.
- Pour tester une compilation, crée un dossier `work` et lance `bin/RareCut.exe --test` depuis la racine. Un échec écrit `work/test-error.txt`. Les fichiers de test sont synthétiques.
- Pour une prochaine version du paquet, incrémente la version dans le manifeste et dans la vérification d’installation du code C#.

## Structure du projet

| Emplacement | Contenu |
|---|---|
| `src/RareCut.cs` | Point d’entrée, version, fenêtre et ouverture d’un clip |
| `src/Layout.cs` | XAML de la fenêtre et des menus |
| `src/Motion.cs` | Animations |
| `src/Playback.cs`, `src/Timeline.cs`, `src/Waveform.cs` | Lecture et volume, timeline et coupes, forme d’onde |
| `src/Export.cs`, `src/Engine.cs` | Qualité, FPS et export, moteur FFmpeg et RIFE |
| `src/Explorer.cs`, `src/Updates.cs` | Intégration Windows, fiche **I** et mises à jour |
| `src/NvidiaReplay.cs` | Bouton NVIDIA Replay |
| `src/Tests.cs` | Tests lancés par `--test` |
| `src/windows/` | Source C++, manifeste MSIX et icônes de l’extension Explorateur |
| `dependencies/engine.zip` | FFmpeg, RIFE NCNN Vulkan, modèle RIFE v4.6 et runtime associé |
| `dependencies/CutterMenu.msix` | Paquet local de l’extension Windows 11 |
| `design/RareCutter.ico` | Icône de l’application et de la commande Windows |

Références de conception et du moteur. [Very Rare Sniffer v2.9.0](https://github.com/1600miai-cmyk/rare-sniffer/tree/v2.9.0) · [RIFE NCNN Vulkan](https://github.com/nihui/rife-ncnn-vulkan/releases/tag/20221029) · [FFmpeg Builds](https://github.com/BtbN/FFmpeg-Builds)
