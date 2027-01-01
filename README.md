# Terrama Launcher

Launcher Windows pour Minecraft Java 1.21.4 avec NeoForge 21.4.157.

## Utiliser l'application

1. Construire ou publier le launcher avec `publish.ps1`.
2. Ouvrir `TerraMaLauncher.exe`.
3. Cliquer sur **INSTALLER & JOUER** lors de la première utilisation.
4. Se connecter avec un compte Microsoft possédant Minecraft: Java Edition.
5. Le jeu rejoint le serveur.

L'instance est isolée dans `%LOCALAPPDATA%\TerraMa\game`. Les mods et le pack de menu Terrama sont intégrés à l'exécutable et remis en place à chaque lancement. Les mods ajoutés à la main sont déplacés dans `%LOCALAPPDATA%\TerraMa\fichiers-retires` (rien n'est supprimé) et les autres packs de textures sont désactivés. Le launcher inscrit également le serveur Terrama dans le menu multijoueur si aucune liste de serveurs n'existe déjà.

## Changelog

Modifie `changelog.txt` (format expliqué en haut du fichier), puis relance `publish.ps1`.
À l'ouverture, le launcher compare sa version et son changelog avec la dernière release GitHub. Il propose la mise à jour si une version plus récente est disponible ou si des entrées du changelog publiées lui manquent.

## Changer l'IP ou les mods (développeur uniquement)

| Quoi | Où |
| --- | --- |
| Adresse du serveur, versions | `ServerConfig.cs` |
| Mods client | `Assets\Mods\*.jar`, puis la liste affichée dans `ModCatalog.cs` |
| Mods serveur compilés | `Assets\ServerMods\TAB v5.5.0 1.21.4 - 1.21.5.jar` |
| Pack du menu | `Ui\terrama-menu.zip` |

Il faut ensuite republier avec `publish.ps1`.

TAB est copié dans `%LOCALAPPDATA%\TerraMa\server-mods` et doit être transféré manuellement dans le dossier `mods` du serveur dédié. SimpleLogin déclare une licence « All-Rights-Reserved » : il n'est pas intégré au launcher. N'utilise qu'une copie que tu es autorisé à installer et distribuer.
Les fichiers `serveur\server-icon.png` et `serveur\motd.properties.txt` sont accompagnés d'instructions dans `serveur\LISEZ-MOI.txt`.

Le launcher ne peut pas empêcher un changement fait après le lancement (menu Options du jeu, ou démarrage sans le launcher). Pour l'imposer réellement, le serveur doit vérifier les mods et utiliser `require-resource-pack` dans `server.properties`.

Les JAR tiers gardent leurs licences ; vérifie-les avant de diffuser le launcher. Le JAR Multiworld vise Minecraft 1.21.2 : teste-le en jeu.

## Développement

Prérequis : Windows x64 et .NET 10 SDK.

```powershell
dotnet restore
dotnet run
```

Pour générer une application Windows autonome :

```powershell
.\publish.ps1
```

Le résultat est placé dans `publish\TerraMaLauncher.exe`.

Pour créer l'installateur Inno Setup (nécessite Inno Setup 6 ou 7) :

```powershell
.\setup\build.ps1
```

L'installateur x64 est généré dans `setup\Output`. Il contient la publication autonome du launcher ; Minecraft, NeoForge et Java 21 sont téléchargés par le launcher lors de sa première installation du jeu.

Pour publier une version accessible aux joueurs, incrémente d'abord la version en tête de `changelog.txt` et connecte-toi à GitHub avec `gh auth login`. Puis lance :

```powershell
.\publish.ps1 -Release
```

Le script crée automatiquement un commit pour les changements reconnus du projet, compile le launcher et son installateur, pousse la branche avec `--force-with-lease` et crée une GitHub Release avec l'installateur et son empreinte SHA-256. La branche publiée reprend ainsi l'historique local ; les commits présents uniquement sur GitHub sont retirés de cette branche. Le lease empêche d'écraser un nouveau push arrivé pendant la publication. Le script refuse les fichiers hors périmètre pour éviter un commit involontaire. Les joueurs déjà installés verront la mise à jour au prochain démarrage.
