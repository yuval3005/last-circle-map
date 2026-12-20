[CmdletBinding()]
param([switch]$ValidateOnly)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$server = Join-Path $root 'RoundPreviewServer'
$map = Join-Path $root 'RoundMap\WarzoneV3\lastcircle-warzone-v3.map'
$expectedHash = '3E4E0D89FEE1F938E01947EC40DB4BE8F41A15D8DAD0E44DC5BF25F350710753'

foreach ($file in @(
    'config\LastCircle.json',
    'LastCircleDev\LastCircle.cs',
    'RoundMap\LastCircleArena.cs',
    'RoundMap\WarzoneV3\LastCircleWarzoneV3.json',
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
    throw 'V3 map checksum mismatch; download or clone the complete repository again.'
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
$loot = Get-Content -LiteralPath (Join-Path $root 'RoundMap\WarzoneV3\LastCircleWarzoneV3.json') -Raw | ConvertFrom-Json
if ($loot.MapName -ne 'lastcircle-warzone-v3.map' -or $loot.WorldSize -ne 6000 -or $loot.Crates.Count -ne 48) {
    throw 'V3 loot metadata does not match the map.'
}
$null = Get-Command python -ErrorAction Stop
& python -c 'import sys; assert sys.version_info >= (3, 10), "Python 3.10 or newer is required"'
if ($LASTEXITCODE -ne 0) { throw 'Python validation failed.' }
Write-Output 'Project files, matching plugins, V3 map checksum, loot metadata, and Python verified.'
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
    foreach ($version in @(2, 3)) {
        Copy-Item -LiteralPath (Join-Path $root "RoundMap\WarzoneV$version\LastCircleWarzoneV$version.json") -Destination (Join-Path $server "carbon\data\LastCircleWarzoneV$version.json")
    }
    Copy-Item -LiteralPath (Join-Path $root 'RoundMap\LastCircleNativeTown.json') -Destination (Join-Path $server 'carbon\data\LastCircleNativeTown.json')
    foreach ($name in @('lastcircle-preview.map', 'lastcircle-town-v1.map')) {
        Copy-Item -LiteralPath (Join-Path $root "RoundMap\$name") -Destination (Join-Path $server "maps\$name")
    }
    Write-Output 'Rust and Carbon installed. No server was started and no firewall/router settings were changed.'
    Write-Output 'Run RoundPreviewServer\start-round-warzone-v3-online.bat and follow README.md.'
}
finally {
    $guard.Dispose()
}
