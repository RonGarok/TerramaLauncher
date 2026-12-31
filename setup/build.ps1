param(
    [switch]$SkipPublish
)

$ErrorActionPreference = 'Stop'

$projectRoot = Split-Path -Parent $PSScriptRoot
$compiler = Get-Command ISCC.exe -ErrorAction SilentlyContinue

if ($null -eq $compiler) {
    $compilerPaths = @(
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 7\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 7\ISCC.exe",
        "${env:ProgramFiles(x86)}\Inno Setup 7\ISCC.exe"
    )
    $compilerPath = $compilerPaths | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    if ($null -eq $compilerPath) {
        throw "ISCC.exe introuvable. Installe Inno Setup 6 ou 7 depuis https://jrsoftware.org/isinfo.php, puis relance setup\build.ps1."
    }
}
else {
    $compilerPath = $compiler.Source
}

$changelog = Get-Content -LiteralPath (Join-Path $projectRoot 'changelog.txt') -Raw
$versionMatch = [regex]::Match($changelog, '(?m)^# Version\s+([0-9]+(?:\.[0-9]+){1,3})')
if (-not $versionMatch.Success) {
    throw 'Impossible de déterminer la version depuis changelog.txt.'
}
$appVersion = $versionMatch.Groups[1].Value

if (-not $SkipPublish) {
    Push-Location $projectRoot
    try {
        & (Join-Path $projectRoot 'publish.ps1')
        if ($LASTEXITCODE -ne 0) {
            throw "La publication du launcher a échoué (code $LASTEXITCODE)."
        }
    }
    finally {
        Pop-Location
    }
}

if (-not (Test-Path -LiteralPath (Join-Path $projectRoot 'publish\TerraMaLauncher.exe'))) {
    throw 'La publication n’a pas produit publish\TerraMaLauncher.exe.'
}

Push-Location $PSScriptRoot
try {
    & $compilerPath "/DAppVersion=$appVersion" (Join-Path $PSScriptRoot 'TerramaLauncher.iss')
    if ($LASTEXITCODE -ne 0) {
        throw "La compilation Inno Setup a échoué (code $LASTEXITCODE)."
    }
}
finally {
    Pop-Location
}

$installer = Join-Path $PSScriptRoot 'Output\TerramaLauncher-Setup-x64.exe'
if (-not (Test-Path -LiteralPath $installer)) {
    throw "L’installateur attendu n’a pas été créé : $installer"
}
Write-Output "Installateur créé : $installer"
