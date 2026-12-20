#requires -Version 7.0
[CmdletBinding()]
param([switch]$WithPlugin, [switch]$CheckOnly)
$ErrorActionPreference = 'Stop'
$finder = Join-Path $PSScriptRoot 'Plugin/tools/find-game.ps1'
$found = (& $finder -First | Select-Object -First 1) -split '\|'
if ($found[0] -ne 'Steam' -or $found[2] -ne '4.1.1.97') {
    throw "Expected Steam SE2 4.1.1.97. Found $found. Check compatibility before changing versions."
}
$game = $found[1]
$root = Split-Path $game -Parent
# Keep -WithPlugin for launchers that pass it to every project. Ship Info always uses the plugin.
$plugin = "$PSScriptRoot/Plugin/bin/Debug/HaxBuildHelper.dll"
foreach ($path in "$game/SpaceEngineers2.exe","$root/GameData/Vanilla/Vanilla.vrgproj","$root/VRage/GameData/Engine/Engine.vrgproj",
    "$PSScriptRoot/Plugin/bin/Debug/0Harmony.dll","$PSScriptRoot/Plugin/bin/Debug/HaxBuildHelper.Core.dll",$plugin) {
    if (!(Test-Path -LiteralPath $path -PathType Leaf) -or !(Get-Item -LiteralPath $path).Length) {
        throw "Missing $path. Run ./Test.ps1 -Plugin before launch."
    }
}
$options = @("-plugins:$plugin")
if ($CheckOnly) {
    Write-Output 'Local files verified for HaxBuildHelper'
    Write-Output "-globalProjectDirs:$root\GameData;$root\VRage\GameData"
    Write-Output $options
    return
}
if (Get-Process -Name SpaceEngineers2 -ErrorAction SilentlyContinue) { throw 'Close SE2 before launching.' }
$arguments = $options | ForEach-Object { '"' + $_ + '"' }
Start-Process -FilePath "$game/SpaceEngineers2.exe" -WorkingDirectory $game -ArgumentList $arguments
