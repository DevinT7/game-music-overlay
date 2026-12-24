# Runs a real app and lets it update itself from a fake release page on this computer. Windows only.
# It starts and stops the overlay and uses its settings folder, so it is meant for the build server.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$work = Join-Path ([IO.Path]::GetTempPath()) "update-test-$PID"
$site = "$work/site"; $app = "$work/app"; $exe = "$app/GameMusicOverlay.exe"
$log = "$env:APPDATA/GameMusicOverlay/log.txt"
$port = 8765
New-Item -ItemType Directory $site | Out-Null

function Build($version, $to) {
    dotnet build "$root/src" -c Release -o $to -p:Version=$version "-p:ReleaseFeed=http://localhost:$port/latest.json" "-p:ReleaseDownloads=http://localhost:$port/" --nologo -v q
    if ($LASTEXITCODE) { throw "Build failed" }
}
function Offer($build, $digest) {
    & "$root/package/make-zip.ps1" -Build $build -Zip "$site/GameMusicOverlay.zip"
    if (!$digest) { $digest = 'sha256:' + (Get-FileHash "$site/GameMusicOverlay.zip").Hash.ToLower() }
    @{ tag_name = 'v1.0.1'; assets = @(@{ name = 'GameMusicOverlay.zip'; browser_download_url = "http://localhost:$port/GameMusicOverlay.zip"; digest = $digest }) } |
        ConvertTo-Json -Depth 5 | Set-Content "$site/latest.json"
}
function Running { @(Get-Process GameMusicOverlay -ErrorAction SilentlyContinue) }
function Wait-For($what, $seconds, [scriptblock]$test) {
    for ($i = 0; $i -lt $seconds * 2; $i++) { if (& $test) { "  ok: $what"; return }; Start-Sleep -Milliseconds 500 }
    throw "Did not happen: $what"
}
function Start-Old {
    Running | Stop-Process -Force
    Wait-For 'nothing running' 10 { !(Running) }
    if (Test-Path $app) { Remove-Item $app -Recurse -Force }
    if (Test-Path $log) { Remove-Item $log }
    Copy-Item "$work/old" $app -Recurse
    Set-Content "$app/my-notes.txt" 'mine'
    Start-Process $exe '--quiet --update-now' -PassThru
}
function Version { (Get-Item $exe).VersionInfo.FileVersion }
function Assert-Kept($old) {
    if ((Version) -ne '1.0.0.0') { throw "Expected version 1.0.0, found $(Version)" }
    if ($old.HasExited -or (Running).Count -ne 1) { throw 'The old version should be the only one running' }
    if (Test-Path "$app/README.txt") { throw 'Files of the new version were left behind' }
    '  ok: the old version is still there and running'
}

$server = $null
try {
    Build 1.0.0 "$work/old"
    Build 1.0.1 "$work/new"
    $server = Start-Process python "-m http.server $port --bind 127.0.0.1 --directory `"$site`"" -PassThru -WindowStyle Hidden

    'A good update'
    Offer "$work/new"
    $old = Start-Old | Select-Object -Last 1
    Wait-For 'the old version closed' 60 { $old.HasExited }
    if ((Version) -ne '1.0.1.0' -or (Running).Count -ne 1) { throw "Version $(Version), $((Running).Count) running" }
    '  ok: the new version is in place and running'
    if (!(Test-Path "$app/README.txt") -or !(Test-Path "$app/fonts-licenses/OFL-Archivo.txt")) { throw 'Files are missing' }
    if ((Get-Content "$app/my-notes.txt") -ne 'mine') { throw 'Other files in the folder were touched' }
    Wait-For 'the old files were removed' 40 { !(Test-Path "$app/GameMusicOverlay.previous") }

    'A damaged download'
    Offer "$work/new" ('sha256:' + '0' * 64)
    $old = Start-Old | Select-Object -Last 1
    Wait-For 'it was refused' 60 { (Test-Path $log) -and (Select-String 'The download is damaged' $log -Quiet) }
    Start-Sleep 2
    Assert-Kept $old

    'A new version that crashes when it starts'
    New-Item -ItemType Directory "$work/broken" | Out-Null
    Set-Content "$work/broken.cs" '[assembly: System.Reflection.AssemblyVersion("1.0.1.0")] class P { static int Main() { return 1; } }'
    & "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe" /nologo /target:winexe "/out:$work\broken\GameMusicOverlay.exe" "$work\broken.cs"   # csc misreads forward slashes
    if ($LASTEXITCODE) { throw 'Could not build the broken version' }
    Copy-Item "$work/new/GameMusicOverlay.exe.config" "$work/broken"
    Offer "$work/broken"
    $old = Start-Old | Select-Object -Last 1
    Wait-For 'it was noticed' 60 { (Test-Path $log) -and (Select-String 'The new version did not start' $log -Quiet) }
    Start-Sleep 2
    Assert-Kept $old
    'All update tests passed'
}
finally {
    if (Test-Path $log) { 'App log:'; Get-Content $log }
    Running | Stop-Process -Force
    if ($server) { $server | Stop-Process -Force }
}
