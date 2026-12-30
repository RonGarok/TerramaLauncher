# Installateur Terrama Launcher

`build.ps1` publie d’abord le launcher en application Windows x64 autonome, puis compile l’installateur Inno Setup dans `setup\Output`.

## Prérequis pour créer l’installateur

- Windows x64
- .NET 10 SDK
- Inno Setup 6 ou 7, avec `ISCC.exe`

Depuis la racine du projet, exécuter :

```powershell
.\setup\build.ps1
```

Le programme généré est `setup\Output\TerramaLauncher-Setup-x64.exe`. L’installeur inclut l’intégralité de `publish` ; aucun runtime .NET séparé n’est nécessaire sur le PC cible. La version est lue depuis la première entrée `# Version` de `changelog.txt`.

Après installation, le launcher télécharge Minecraft 1.21.4, NeoForge et Java 21 lors de la première action **INSTALLER & JOUER**. Cette étape nécessite une connexion Internet et un compte Microsoft possédant Minecraft: Java Edition.
