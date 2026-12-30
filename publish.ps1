$ErrorActionPreference = 'Stop'

dotnet publish .\TerramaLauncher.csproj -c Release -r win-x64 --self-contained true -o .\publish
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

Copy-Item -LiteralPath .\README.md -Destination .\publish\README.md -Force
Copy-Item -LiteralPath .\THIRD-PARTY-NOTICES.txt -Destination .\publish\THIRD-PARTY-NOTICES.txt -Force
Write-Output "Launcher publié dans $((Resolve-Path .\publish).Path)"
