# Puts a finished build and its extra files into the zip people download, which is also what the app updates itself from.
param([Parameter(Mandatory)][string]$Build, [Parameter(Mandatory)][string]$Zip)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$folder = Join-Path ([IO.Path]::GetTempPath()) "package-$([Guid]::NewGuid())/GameMusicOverlay"
New-Item -ItemType Directory "$folder/fonts-licenses" | Out-Null
Copy-Item "$Build/GameMusicOverlay.exe", "$Build/GameMusicOverlay.exe.config", "$PSScriptRoot/README.txt" $folder
Copy-Item "$root/src/fonts/OFL-*.txt" "$folder/fonts-licenses"
Compress-Archive $folder $Zip -Force
