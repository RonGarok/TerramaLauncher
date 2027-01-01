param(
    [switch]$Release
)

$ErrorActionPreference = 'Stop'

$projectRoot = $PSScriptRoot
$changelog = Get-Content -LiteralPath (Join-Path $projectRoot 'changelog.txt') -Raw
$versionMatch = [regex]::Match($changelog, '(?m)^# Version\s+([0-9]+(?:\.[0-9]+){1,3})')
if (-not $versionMatch.Success) {
    throw 'Impossible de déterminer la version depuis changelog.txt.'
}

$appVersion = $versionMatch.Groups[1].Value
$tag = "v$appVersion"

if ($Release) {
    $branch = git -C $projectRoot branch --show-current
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($branch)) {
        throw 'Impossible de déterminer la branche Git à publier.'
    }

    git -C $projectRoot fetch origin
    if ($LASTEXITCODE -ne 0) {
        throw 'Impossible de récupérer l’état actuel de la branche GitHub.'
    }

    $remoteCommit = git -C $projectRoot rev-parse "refs/remotes/origin/$branch"
    if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($remoteCommit)) {
        throw "Impossible de déterminer le commit actuel de origin/$branch."
    }

    gh auth status
    if ($LASTEXITCODE -ne 0) {
        throw 'Connecte-toi avec gh auth login avant de publier une release GitHub.'
    }

    $latestTag = gh release list --limit 1 --exclude-drafts --exclude-pre-releases --repo RonGarok/TerramaLauncher --json tagName --jq '.[0].tagName // empty'
    if ($LASTEXITCODE -ne 0) {
        throw 'Impossible de vérifier la dernière release GitHub.'
    }
    if (-not [string]::IsNullOrWhiteSpace($latestTag)) {
        $latestVersion = $null
        if (-not [Version]::TryParse($latestTag.TrimStart('v', 'V'), [ref]$latestVersion) -or [Version]$appVersion -le $latestVersion) {
            throw "La version $appVersion doit être supérieure à la dernière release ($latestTag)."
        }
    }

    $changedPaths = @()
    $changedPaths += git -C $projectRoot diff --name-only
    $changedPaths += git -C $projectRoot diff --cached --name-only
    $changedPaths += git -C $projectRoot ls-files --others --exclude-standard
    if ($LASTEXITCODE -ne 0) {
        throw 'Impossible de lister les fichiers à inclure dans le commit.'
    }
    $changedPaths = @($changedPaths | Where-Object { -not [string]::IsNullOrWhiteSpace($_) } | Sort-Object -Unique)

    $rootFiles = @('.gitignore', 'README.md', 'THIRD-PARTY-NOTICES.txt', 'changelog.txt', 'publish.ps1')
    $allowedDirectories = '^(Assets|Properties|serveur|setup|tests|Ui|\.github)/'
    $outsideScope = @($changedPaths | Where-Object {
        $path = $_.Replace('\', '/')
        $allowed = ($rootFiles -contains $path) -or
            ($path -match '^[^/]+\.(cs|xaml|csproj|sln|props|targets)$') -or
            ($path -match $allowedDirectories)
        $generated = $path -match '(^|/)(bin|obj|publish|Output)(/|$)'
        -not $allowed -or $generated
    })
    if ($outsideScope.Count -gt 0) {
        throw "Commit automatique annulé : fichiers hors périmètre du launcher : $($outsideScope -join ', ')."
    }

    if ($changedPaths.Count -gt 0) {
        git -C $projectRoot add -- $changedPaths
        if ($LASTEXITCODE -ne 0) {
            throw 'Impossible de préparer les fichiers pour le commit automatique.'
        }

        git -C $projectRoot commit -m "Release $tag" -m "Co-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>"
        if ($LASTEXITCODE -ne 0) {
            throw 'La création du commit automatique a échoué.'
        }
    }

    $remainingChanges = git -C $projectRoot status --porcelain
    if ($LASTEXITCODE -ne 0 -or -not [string]::IsNullOrWhiteSpace(($remainingChanges -join "`n"))) {
        throw 'Le dépôt contient encore des changements après le commit automatique.'
    }
}

dotnet publish (Join-Path $projectRoot 'TerramaLauncher.csproj') -c Release -r win-x64 --self-contained true "-p:Version=$appVersion" -o (Join-Path $projectRoot 'publish')
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Copy-Item -LiteralPath (Join-Path $projectRoot 'README.md') -Destination (Join-Path $projectRoot 'publish\README.md') -Force
Copy-Item -LiteralPath (Join-Path $projectRoot 'THIRD-PARTY-NOTICES.txt') -Destination (Join-Path $projectRoot 'publish\THIRD-PARTY-NOTICES.txt') -Force
Write-Output "Launcher publié dans $((Resolve-Path (Join-Path $projectRoot 'publish')).Path)"

if (-not $Release) {
    return
}

& (Join-Path $projectRoot 'setup\build.ps1') -SkipPublish
if ($LASTEXITCODE -ne 0) {
    throw "La compilation de l’installateur a échoué (code $LASTEXITCODE)."
}

$installer = Join-Path $projectRoot 'setup\Output\TerramaLauncher-Setup-x64.exe'
if (-not (Test-Path -LiteralPath $installer)) {
    throw "L’installateur attendu n’a pas été créé : $installer"
}

$checksum = (Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash.ToLowerInvariant()
$checksumPath = "$installer.sha256"
Set-Content -LiteralPath $checksumPath -Value $checksum -NoNewline -Encoding ascii
$notesPath = Join-Path $env:TEMP "TerramaLauncher-release-$appVersion.txt"
$releaseNotes = [regex]::Match($changelog, '(?ms)^# Version[^\r\n]*\r?\n.*?(?=^# Version|\z)').Value.Trim()
if ([string]::IsNullOrWhiteSpace($releaseNotes)) {
    throw 'Impossible de préparer les notes de cette release.'
}
Set-Content -LiteralPath $notesPath -Value $releaseNotes -Encoding utf8

try {
    $pushArguments = @(
        '-C', $projectRoot, 'push',
        "--force-with-lease=refs/heads/$branch`:$remoteCommit",
        'origin', "HEAD:refs/heads/$branch"
    )
    git @pushArguments
    if ($LASTEXITCODE -ne 0) {
        throw "L’envoi forcé de la branche a échoué. Vérifie si origin/$branch a reçu un nouveau commit depuis le début de la publication."
    }

    gh release create $tag $installer $checksumPath --repo RonGarok/TerramaLauncher --target $branch --title $releaseNotes.Split("`n")[0].TrimStart('#', ' ') --notes-file $notesPath
    if ($LASTEXITCODE -ne 0) {
        throw "La création de la release $tag a échoué."
    }
}
finally {
    Remove-Item -LiteralPath $checksumPath, $notesPath -Force -ErrorAction SilentlyContinue
}

Write-Output "Release $tag publiée avec son installateur et son empreinte SHA-256."
