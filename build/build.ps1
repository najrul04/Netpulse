<#
.SYNOPSIS
    Builds a NetSpeedMeter installer for one release channel.

.EXAMPLE
    .\build\build.ps1                      # production installer
    .\build\build.ps1 -Channel Staging     # staging installer
    .\build\build.ps1 -SkipInstaller       # only the self-contained exe

.NOTES
    Output goes to artifacts\<channel>\. The version comes from src\NetSpeedMeter\NetSpeedMeter.csproj.
    The installer needs Inno Setup 6:  winget install JRSoftware.InnoSetup
#>
[CmdletBinding()]
param(
    [ValidateSet('Production', 'Staging')]
    [string] $Channel = 'Production',

    [switch] $SkipInstaller
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$projectFile = Join-Path $repositoryRoot 'src\NetSpeedMeter\NetSpeedMeter.csproj'
$installerScript = Join-Path $repositoryRoot 'installer\NetSpeedMeter.iss'
$channelFolder = Join-Path $repositoryRoot ("artifacts\" + $Channel.ToLowerInvariant())
$appFolder = Join-Path $channelFolder 'app'
$runtimeIdentifier = 'win-x64'

function Invoke-Checked {
    param([string] $Description, [scriptblock] $Command)
    Write-Host "==> $Description" -ForegroundColor Cyan
    & $Command
    if ($LASTEXITCODE -ne 0) {
        throw "$Description failed with exit code $LASTEXITCODE."
    }
}

function Find-InnoSetupCompiler {
    $candidates = @(
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
    )
    foreach ($candidate in $candidates) {
        if ($candidate -and (Test-Path $candidate)) { return $candidate }
    }
    $onPath = Get-Command 'ISCC.exe' -ErrorAction SilentlyContinue
    if ($onPath) { return $onPath.Source }
    return $null
}

$version = (& dotnet msbuild $projectFile -nologo -getProperty:Version "-p:Channel=$Channel").Trim()
if ($LASTEXITCODE -ne 0 -or -not $version) {
    throw "Could not read the version from $projectFile."
}
Write-Host "NetSpeedMeter $Channel $version" -ForegroundColor Green

if (Test-Path $channelFolder) {
    Remove-Item -Recurse -Force $channelFolder
}

# Both channels share one obj folder but differ in assembly name and compile constants,
# so the previous release build for this runtime is removed before publishing.
$projectFolder = Split-Path -Parent $projectFile
foreach ($buildFolder in @('obj', 'bin')) {
    $releaseFolder = Join-Path $projectFolder "$buildFolder\Release\net10.0-windows\$runtimeIdentifier"
    if (Test-Path $releaseFolder) {
        Write-Host "==> Removing $releaseFolder" -ForegroundColor Cyan
        Remove-Item -Recurse -Force $releaseFolder
    }
}

# Self-contained, so the PC that installs it does not need .NET installed.
# Not compressed inside the exe: that would unpack every assembly into memory (measured: 243 MB vs ~120 MB).
# The installer compresses the file instead.
Invoke-Checked 'Publishing the app' {
    dotnet publish $projectFile -c Release -r $runtimeIdentifier --self-contained true `
        -p:PublishSingleFile=true -p:DebugType=none `
        "-p:Channel=$Channel" -o $appFolder --nologo
}

if ($SkipInstaller) {
    Write-Host "Done. App: $appFolder" -ForegroundColor Green
    return
}

$compiler = Find-InnoSetupCompiler
if (-not $compiler) {
    throw "Inno Setup 6 was not found. Install it with:  winget install JRSoftware.InnoSetup"
}

Invoke-Checked 'Building the installer' {
    & $compiler /Qp "/DChannel=$Channel" "/DAppVersion=$version" "/DSourceDir=$appFolder" "/DOutputDir=$channelFolder" $installerScript
}

$setupFile = Get-ChildItem $channelFolder -Filter '*Setup*.exe' | Select-Object -First 1
Write-Host "Done. Installer: $($setupFile.FullName)" -ForegroundColor Green
