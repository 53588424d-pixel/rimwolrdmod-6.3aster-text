# Offline regression tests. Only the fixture under artifacts is writable.
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
. "$PSScriptRoot/WorkshopPackage.ps1"
$repo = Split-Path $PSScriptRoot -Parent
$fixture = "$repo/artifacts/WorkshopChecks/$([guid]::NewGuid())"
$root = "$fixture/source"
$game = "$fixture/game"
$local = "$game/Mods/IRBM_GoldenDome"
$null = [IO.Directory]::CreateDirectory("$game/Mods")
function Assert-Rejection([scriptblock]$Action, [string]$Reason) {
    try { $null = & $Action }
    catch {
        if ($_.Exception.Message -notlike "*$Reason*") { throw }
        Write-Output "PASS rejected $Reason"
        return
    }
    throw "Expected rejection: $Reason"
}
foreach ($file in Get-Content "$PSScriptRoot/WorkshopFiles.txt") {
    $null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName("$root/$file"))
    [IO.File]::Copy("$repo/$file", "$root/$file")
}
$version = Get-RimVersion $root
$workshop = "$root/artifacts/Workshop"
$base = "IRBM_GoldenDome-$version"
$sample = "$root/1.7/Textures/UI/Icons/GD_CombatGroup.png"
foreach ($name in 'ModIcon.png','Preview.png') { [IO.File]::Copy($sample, "$root/About/$name") }
$files = @(Get-RimPackageFiles $root)
if ($files -notcontains 'About/Preview.png' -or $files -notcontains 'About/ModIcon.png') { throw 'Missing art' }
New-RimPackage $root $game FirstUpload
[IO.Compression.ZipFile]::ExtractToDirectory("$workshop/$base-FirstUpload.zip", "$game/Mods")
Assert-RimFolder $root $local $files ''
Assert-Rejection { New-RimPackage $root $game Update } 'Missing PublishedFileId'

# Synthetic IDs never leave this fixture.
$localId = "$local/About/PublishedFileId.txt"
$testId = '9876543210123456789'
foreach ($invalid in '', '0', '-1', 'abc', '18446744073709551616', '3854506822') {
    [IO.File]::WriteAllText($localId, $invalid)
    Assert-Rejection { Resolve-RimWorkshopId $root $game Update } 'Invalid PublishedFileId'
}
[IO.File]::WriteAllText($localId, "$testId`n")
Assert-Rejection { New-RimPackage $root $game FirstUpload } 'Existing PublishedFileId'
New-RimPackage $root $game Update
if ((Read-RimWorkshopId "$workshop/PublishedFileId.txt") -cne $testId) { throw 'Missing ID backup' }
Assert-RimFolder $root $local $files $testId
$null = [IO.Directory]::CreateDirectory("$fixture/empty/Mods")
if ((Resolve-RimWorkshopId $root "$fixture/empty" Update) -cne $testId) { throw 'Lost backup' }
[IO.File]::WriteAllText("$root/About/PublishedFileId.txt", '1234567890123456789')
Assert-Rejection { New-RimPackage $root $game Update } 'Conflicting PublishedFileId'
if ((Read-RimWorkshopId $localId) -cne $testId) { throw 'Changed installed ID' }
New-RimPackage $root $game Test
[IO.Compression.ZipFile]::ExtractToDirectory("$root/artifacts/$base.zip", "$fixture/test")
Assert-RimFolder $root "$fixture/test/IRBM_GoldenDome" $files ''
$null = [IO.Directory]::CreateDirectory("$game/Mods/renamed/About")
[IO.File]::Copy("$local/About/About.xml", "$game/Mods/renamed/About/About.xml")
Assert-Rejection { Get-RimInstalledFolder $game } 'Multiple local copies'
[IO.File]::AppendAllText("$local/About/About.xml", ' ')
Assert-Rejection { Assert-RimFolder $root $local $files $testId } 'Content mismatch'
[IO.File]::WriteAllText("$local/extra.txt", 'unexpected')
Assert-Rejection { Assert-RimFolder $root $local $files $testId } 'Unexpected or missing files'
[IO.File]::WriteAllText("$root/1.7/Assemblies/foreign.dll", 'unexpected')
Assert-Rejection { Get-RimPackageFiles $root } 'Unlisted runtime file'
[IO.File]::WriteAllText("$root/About/About.xml", [IO.File]::ReadAllText("$root/About/About.xml").Replace('3854506822','123'))
Assert-Rejection { Get-RimVersion $root } 'Check dependency'
Write-Output 'PASS first upload, update, media, ID backup, conflict refusal, test isolation and folder checks'
