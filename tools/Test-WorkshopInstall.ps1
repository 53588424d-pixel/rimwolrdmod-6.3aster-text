# Check the actual folder selected by the game. No build, installation or Steam calls.
param(
    [ValidateSet('FirstUpload','Update')][string]$Mode = 'Update',
    [string]$GameDir = (Join-Path ${env:ProgramFiles(x86)} 'Steam\steamapps\common\RimWorld')
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot/WorkshopPackage.ps1"
$root = Split-Path $PSScriptRoot -Parent
$game = (Resolve-Path -LiteralPath $GameDir).Path
$files = @(Get-RimPackageFiles $root)
$id = Resolve-RimWorkshopId $root $game $Mode
$folder = Get-RimInstalledFolder $game
if (!$folder) { throw 'No local installation of bailong.irbm.goldendome under Mods.' }
Assert-RimFolder $root $folder $files $id
if ($id) { Write-Output "Check Workshop ownership for item $id before uploading." }
else { Write-Output 'First upload only. No Workshop ID present.' }
