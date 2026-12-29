# Runs by itself before every commit in the author's folder (.git\hooks\pre-commit): puts the mod that is installed here into the repository.
param([string]$Tmod = "$([Environment]::GetFolderPath('MyDocuments'))\My Games\Terraria\tModLoader\Mods\AnglerShop.tmod")
if ($env:ANGLERSHOP_TMOD) { $Tmod = $env:ANGLERSHOP_TMOD } # a build made in another folder while the game was running
$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $Tmod)) { "ready: $Tmod not found, nothing packed"; exit 1 }
$hash = (Get-FileHash -LiteralPath $Tmod -Algorithm SHA256).Hash.ToLower(); $file = "$PSScriptRoot\version.txt"
if ((Test-Path -LiteralPath $file) -and (Get-Content -LiteralPath $file -TotalCount 1) -eq $hash) { 'ready: up to date'; exit 0 }
Copy-Item -LiteralPath $Tmod -Destination "$PSScriptRoot\AnglerShop.tmod" -Force
$built = (Get-Item -LiteralPath $Tmod).LastWriteTime.ToString('yyyy-MM-dd HH:mm')
[IO.File]::WriteAllText($file, "$hash`n$built`n")
"ready: packed the build of $built"
