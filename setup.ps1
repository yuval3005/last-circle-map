[CmdletBinding()]
param([switch]$ValidateOnly)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$server = Join-Path $root 'RoundPreviewServer'
$map = Join-Path $root 'RoundMap\WarzoneV4\lastcircle-warzone-v4.map'
$expectedHash = '39D8241A47149583343D9DE777B467A1C755007474086446F7638A3ED08F422F'

foreach ($file in @(
    'config\LastCircle.json',
    'LastCircleDev\LastCircle.cs',
    'RoundMap\LastCircleArena.cs',
    'RoundMap\WarzoneV4\LastCircleWarzoneV4.json',
    'RoundPreviewServer\carbon\plugins\LastCircle.cs',
    'RoundPreviewServer\carbon\plugins\LastCircleAccess.cs',
    'RoundPreviewServer\carbon\plugins\LastCircleArena.cs',
    'RoundPreviewServer\round-online.py'
)) {
    if (-not (Test-Path -LiteralPath (Join-Path $root $file) -PathType Leaf)) {
        throw "Required project file missing: $file"
    }
}
if ((Get-FileHash -LiteralPath $map -Algorithm SHA256).Hash -ne $expectedHash) {
    throw 'V4 map checksum mismatch; download or clone the complete repository again.'
}
foreach ($pair in @(
    @('LastCircleDev\LastCircle.cs', 'RoundPreviewServer\carbon\plugins\LastCircle.cs'),
    @('RoundMap\LastCircleArena.cs', 'RoundPreviewServer\carbon\plugins\LastCircleArena.cs')
)) {
    if ((Get-FileHash -LiteralPath (Join-Path $root $pair[0])).Hash -ne
        (Get-FileHash -LiteralPath (Join-Path $root $pair[1])).Hash) {
        throw "Published plugin copies differ: $($pair[0])"
    }
}
$loot = Get-Content -LiteralPath (Join-Path $root 'RoundMap\WarzoneV4\LastCircleWarzoneV4.json') -Raw | ConvertFrom-Json
if ($loot.MapName -ne 'lastcircle-warzone-v4.map' -or $loot.WorldSize -ne 6000 -or $loot.Crates.Count -ne 48 -or $loot.BuildingCount -ne 24) {
    throw 'V4 loot metadata does not match the map.'
}
$null = Get-Command python -ErrorAction Stop
& python -c 'import sys; assert sys.version_info >= (3, 10), "Python 3.10 or newer is required"'
if ($LASTEXITCODE -ne 0) { throw 'Python validation failed.' }
Write-Output 'Project files, matching plugins, V4 map checksum, loot metadata, and Python verified.'
if ($ValidateOnly) { return }

if (Test-Path -LiteralPath (Join-Path $server 'RustDedicated.exe')) {
    throw 'This is a fresh-install helper. Rust is already installed here; no files were changed.'
}
$guard = New-Object System.Net.Sockets.Socket(
    [System.Net.Sockets.AddressFamily]::InterNetwork,
    [System.Net.Sockets.SocketType]::Dgram,
    [System.Net.Sockets.ProtocolType]::Udp
)
try {
    $guard.ExclusiveAddressUse = $true
    $guard.Bind((New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Any, 28035)))
    $cache = Join-Path $root '.setup-cache'
    New-Item -ItemType Directory -Path $cache -Force | Out-Null
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $steamZip = Join-Path $cache 'steamcmd.zip'
    Invoke-WebRequest -UseBasicParsing -Uri 'https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip' -OutFile $steamZip
    $steam = Join-Path $cache 'steamcmd'
    Expand-Archive -LiteralPath $steamZip -DestinationPath $steam -Force
    & (Join-Path $steam 'steamcmd.exe') +force_install_dir $server +login anonymous +app_update 258550 validate +quit
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath (Join-Path $server 'RustDedicated.exe')) -or
        -not (Test-Path -LiteralPath (Join-Path $server 'RustDedicated_Data\Managed\Assembly-CSharp.dll'))) {
        throw 'SteamCMD did not install a complete Rust Dedicated Server. Inspect its output; do not launch.'
    }
    $release = Invoke-RestMethod -Uri 'https://api.github.com/repos/CarbonCommunity/Carbon/releases/tags/production_build'
    $assets = @($release.assets | Where-Object name -eq 'Carbon.Windows.Release.zip')
    if ($assets.Count -ne 1 -or $assets[0].browser_download_url -notlike 'https://github.com/CarbonCommunity/Carbon/releases/download/*') {
        throw 'Official Carbon Windows production archive could not be identified.'
    }
    $carbonZip = Join-Path $cache 'carbon.zip'
    Invoke-WebRequest -UseBasicParsing -Uri $assets[0].browser_download_url -OutFile $carbonZip
    Expand-Archive -LiteralPath $carbonZip -DestinationPath $server -Force
    foreach ($file in @('winhttp.dll', 'carbon\managed\Carbon.dll')) {
        if (-not (Test-Path -LiteralPath (Join-Path $server $file))) {
            throw "Carbon installation is incomplete: $file"
        }
    }
    foreach ($folder in @('carbon\plugins', 'carbon\configs', 'carbon\data', 'maps')) {
        New-Item -ItemType Directory -Path (Join-Path $server $folder) -Force | Out-Null
    }
    Copy-Item -LiteralPath (Join-Path $root 'LastCircleDev\LastCircle.cs') -Destination (Join-Path $server 'carbon\plugins\LastCircle.cs')
    Copy-Item -LiteralPath (Join-Path $root 'RoundMap\LastCircleArena.cs') -Destination (Join-Path $server 'carbon\plugins\LastCircleArena.cs')
    Copy-Item -LiteralPath (Join-Path $root 'config\LastCircle.json') -Destination (Join-Path $server 'carbon\configs\LastCircle.json')
    foreach ($version in @(2, 3, 4)) {
        Copy-Item -LiteralPath (Join-Path $root "RoundMap\WarzoneV$version\LastCircleWarzoneV$version.json") -Destination (Join-Path $server "carbon\data\LastCircleWarzoneV$version.json")
    }
    Copy-Item -LiteralPath (Join-Path $root 'RoundMap\LastCircleNativeTown.json') -Destination (Join-Path $server 'carbon\data\LastCircleNativeTown.json')
    foreach ($name in @('lastcircle-preview.map', 'lastcircle-town-v1.map')) {
        Copy-Item -LiteralPath (Join-Path $root "RoundMap\$name") -Destination (Join-Path $server "maps\$name")
    }
    Write-Output 'Rust and Carbon installed. No server was started and no firewall/router settings were changed.'
    Write-Output 'Run RoundPreviewServer\start-round-warzone-v4-online.bat and follow README.md.'
}
finally {
    $guard.Dispose()
}
