# PowerShell 7. Read-only checks. Paths refer to one Steam library unless overridden.
param(
    [string]$SteamApps = (Join-Path ${env:ProgramFiles(x86)} 'Steam\steamapps'),
    [string]$Game = (Join-Path $SteamApps 'common\RimWorld'),
    [string]$Workshop = (Join-Path $SteamApps 'workshop\content\294100')
)
$ErrorActionPreference = 'Stop'
$issues = [Collections.Generic.List[string]]::new()
function Test-ExpectedValue([string]$Label, [string]$Value, [string]$Expected) {
    Write-Output "$Label = $Value"
    if ($Value -cne $Expected) { $issues.Add("$Label expected $Expected") }
}
$irbm = Join-Path $Workshop '3854506822'
$harmony = Join-Path $Workshop '2009463077'
Test-ExpectedValue 'Game' (Get-Content -LiteralPath "$Game\Version.txt" -TotalCount 1) '1.7.5041 rev1065'
$config = Get-Content -LiteralPath "$Game\RimWorld.runtimeconfig.json" -Raw | ConvertFrom-Json
Test-ExpectedValue 'Runtime' $config.runtimeOptions.tfm 'net10.0'
foreach ($entry in @(@($irbm, 'kazepsi.irbm'), @($harmony, 'brrainz.harmony'))) {
    $about = [xml](Get-Content -LiteralPath (Join-Path $entry[0] 'About\About.xml') -Raw)
    Test-ExpectedValue 'Package' $about.ModMetaData.packageId $entry[1]
}
# Read metadata strings without executing the assemblies. Fingerprints detect silent updates.
foreach ($dll in @(
    @("$Game\Assembly-CSharp.dll", '.NETCoreApp,Version=v10.0', '031463BB992F'),
    @("$irbm\1.7\Assemblies\IRBM.dll", '.NETFramework,Version=v4.8', '2782A71F1051'),
    @("$irbm\1.7\Assemblies\IRBM17.dll", '.NETCoreApp,Version=v10.0', '6C81EF29F624'),
    @("$harmony\1.7\Assemblies\0Harmony.dll", '.NETCoreApp,Version=v10.0', '14F05294C3D3')
)) {
    $name = Split-Path -Leaf $dll[0]
    $bytes = [IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $dll[0]).Path)
    $tfm = [regex]::Match([Text.Encoding]::ASCII.GetString($bytes), '\.NET\w+,Version=v[0-9.]+').Value
    Test-ExpectedValue "$name TFM marker" $tfm $dll[1]
    Test-ExpectedValue "$name SHA256 prefix" (Get-FileHash -LiteralPath $dll[0] -Algorithm SHA256).Hash.Substring(0,12) $dll[2]
}
$sdks = @()
if (Get-Command dotnet -ErrorAction SilentlyContinue) {
    $sdks = @(dotnet --list-sdks | ForEach-Object { ($_ -split ' ')[0] })
}
Write-Output "SDKs = $($sdks -join ', ')"
if ($issues.Count) {
    $issues | ForEach-Object { Write-Warning $_ }
    throw 'Baseline changed. Recheck the affected APIs before building.'
}
Write-Output 'Baseline metadata matches. Build and in-game tests are separate.'
if (-not ($sdks -match '^10\.')) {
    Write-Warning 'No .NET 10 SDK listed. M1-1 pending.'
    exit 2
}
exit 0
