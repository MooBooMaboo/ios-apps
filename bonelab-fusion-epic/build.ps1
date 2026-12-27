# Creates, tests and builds the fork, then installs it for PC. Run on Windows with the .NET SDK (6 or newer) and Git.
# BONELAB needs MelonLoader, and has to have been started with it at least once.
#
#   .\build.ps1 -BonelabDir "C:\Program Files (x86)\Steam\steamapps\common\BONELAB"

param(
    [Parameter(Mandatory)] [string] $BonelabDir,
    [string] $Source = (Join-Path $PSScriptRoot "BONELAB-Fusion"),
    [string] $ModsDir = (Join-Path $env:USERPROFILE "AppData\LocalLow\Stress Level Zero\BONELAB\Mods"),
    [switch] $SkipInstall
)

$ErrorActionPreference = "Stop"

function Invoke-Checked([string] $Command, [string[]] $Arguments) {
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Command $($Arguments -join ' ') failed with exit code $LASTEXITCODE" }
}

if (-not (Test-Path (Join-Path $BonelabDir "MelonLoader\Il2CppAssemblies\Assembly-CSharp.dll"))) {
    throw "No generated assemblies in $BonelabDir. Install MelonLoader and start the game once first."
}

$base = "b291837249ad2b7d98fe9b68fcdc44951072c032" # Upstream develop, 1.15.0. Keep in sync with setup.sh.

if (-not (Test-Path $Source)) {
    Invoke-Checked git @("init", "-q", $Source)
    Invoke-Checked git @("-C", $Source, "config", "core.autocrlf", "false")
    Invoke-Checked git @("-C", $Source, "config", "core.longpaths", "true")
    Invoke-Checked git @("-C", $Source, "remote", "add", "upstream", "https://github.com/Lakatrazz/BONELAB-Fusion.git")

    Write-Host "Downloading upstream Fusion (about 400 MB)..."
    Invoke-Checked git @("-C", $Source, "fetch", "-q", "--depth", "1", "upstream", $base)
    Invoke-Checked git @("-C", $Source, "checkout", "-q", "-b", "epic-crossplay", "FETCH_HEAD")

    $patches = Get-ChildItem (Join-Path $PSScriptRoot "patches") -Filter *.patch | Sort-Object Name | ForEach-Object FullName
    Invoke-Checked git (@("-C", $Source, "-c", "user.name=Fusion Epic", "-c", "user.email=fusion-epic@localhost", "am", "-q", "--keep-cr") + $patches)
}

$env:BONELAB_DIR = $BonelabDir

Invoke-Checked dotnet @("run", "--project", (Join-Path $Source "EpicSupport.Tests"))

# LabFusion.dll embeds EpicSupport.dll, but EpicSupport.dll also references LabFusion.dll.
# So the module is built first, and LabFusion has to be built again afterwards to pick it up.
Invoke-Checked dotnet @("build", (Join-Path $Source "EpicSupport\EpicSupport.csproj"), "-c", "Release")
Copy-Item (Join-Path $Source "EpicSupport\bin\Release\net6.0\EpicSupport.dll") (Join-Path $Source "LabFusion\SupportModules\EpicSupport.dll") -Force
Invoke-Checked dotnet @("build", (Join-Path $Source "LabFusion\LabFusion.csproj"), "-c", "Release", "--no-incremental")

$output = Join-Path $Source "LabFusion\bin\Release\net6.0\LabFusion.dll"
Write-Host "Built $output"

if ($SkipInstall) { return }

$installed = Join-Path $BonelabDir "Mods\LabFusion.dll"
if ((Test-Path $installed) -and -not (Test-Path "$installed.bak")) { Copy-Item $installed "$installed.bak" }
New-Item -ItemType Directory -Force (Split-Path $installed) | Out-Null
Copy-Item $output $installed -Force
Write-Host "Installed $installed"

# The EOS SDK is loaded from the content pallet
$pallet = Join-Path $ModsDir "Lakatrazz.FusionContent"
if (Test-Path $pallet) {
    $resources = Join-Path $pallet "_Fusion\FusionResources"
    New-Item -ItemType Directory -Force $resources | Out-Null
    Copy-Item (Join-Path $Source "LabFusion\FusionBundles\Assets\_Fusion\FusionResources\StandaloneWindows64\*") $resources -Recurse -Force -Exclude *.meta
    Write-Host "Installed the EOS SDK into $resources"
} else {
    Write-Warning "Fusion Content is not installed in $ModsDir. Install it, then run this script again."
}
