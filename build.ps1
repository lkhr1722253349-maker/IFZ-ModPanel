param([Parameter(Mandatory=$true)][string]$GameDir)
$ErrorActionPreference = 'Stop'
$dist = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$managed = Join-Path $GameDir 'Infection Free Zone_Data\Managed'
$core = Join-Path $GameDir 'BepInEx\core'
$refs = @('netstandard.dll','Ifz.dll','UnityEngine.dll','UnityEngine.CoreModule.dll') | ForEach-Object { "/r:$managed\$_" }
$refs += "/r:$core\BepInEx.dll","/r:$core\0Harmony.dll"
& $csc /nologo /target:library "/out:$dist\IFZSaveBridge.dll" @refs "$PSScriptRoot\SaveBridgeProtocol.cs" "$PSScriptRoot\SaveBridge.cs"
if ($LASTEXITCODE) { throw 'Save bridge build failed' }
& $csc /nologo /target:winexe "/win32manifest:$PSScriptRoot\app.manifest" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:System.Net.Http.dll /r:System.IO.Compression.dll "/resource:$dist\IFZSaveBridge.dll,IFZSaveBridge.dll" /r:Microsoft.VisualBasic.dll "/out:$dist\IFZModHub.exe" "$PSScriptRoot\ModPanel.cs" "$PSScriptRoot\Updater.cs" "$PSScriptRoot\InstallUpdate.cs" "$PSScriptRoot\Community.cs" "$PSScriptRoot\Settings.cs" "$PSScriptRoot\SaveBridgeProtocol.cs" "$PSScriptRoot\NativeSaves.cs" "$PSScriptRoot\MaterialControls.cs"
if ($LASTEXITCODE) { throw 'Launcher build failed' }
& $csc /nologo /target:library "/out:$dist\IFZBuildingLimits.dll" "/r:$managed\JutsuGamesConfig.dll" "/r:$managed\UnityEngine.UI.dll" @refs "$PSScriptRoot\BuildingLimits.cs"
if ($LASTEXITCODE) { throw 'Building mod build failed' }
& $csc /nologo /target:library "/out:$dist\IFZFlatTerrain.dll" @refs "$PSScriptRoot\FlatTerrain.cs"
if ($LASTEXITCODE) { throw 'Terrain mod build failed' }








