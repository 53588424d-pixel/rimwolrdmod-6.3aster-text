# Windows, PowerShell 7 and .NET 10. Run from any working directory.
param(
    [string]$SteamApps = (Join-Path ${env:ProgramFiles(x86)} 'Steam\steamapps'),
    [string]$GameDir = (Join-Path $SteamApps 'common\RimWorld'),
    [string]$WorkshopDir = (Join-Path $SteamApps 'workshop\content\294100'),
    [ValidateSet('Test','FirstUpload','Update')][string]$Mode = 'Test'
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = 'false'
    $env:DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
    $env:DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = 'true'
    $env:DOTNET_CLI_HOME = Join-Path $PWD 'artifacts/dotnet-home'
    $game = (Resolve-Path -LiteralPath $GameDir).Path
    $mods = (Resolve-Path -LiteralPath $WorkshopDir).Path
    $props = @("-p:GameDir=$game", "-p:WorkshopDir=$mods")
    dotnet build Source/GoldenDome -c Release --no-incremental @props
    if ($LASTEXITCODE) { throw 'Build failed' }
    pwsh -NoProfile -File tools/Test-GroupIntegrity.ps1
    if ($LASTEXITCODE) { throw 'Integrity check failed' }
    dotnet build tools/VerifyHits -c Release @props
    if ($LASTEXITCODE) { throw 'Verifier build failed' }
    dotnet tools/VerifyHits/bin/Release/net10.0/VerifyHits.dll $game $mods
    if ($LASTEXITCODE) { throw 'IRBM compatibility check failed' }

    $en = ([xml](Get-Content '1.7/Languages/English/Keyed/GoldenDome.xml' -Raw)).LanguageData
    $zh = ([xml](Get-Content '1.7/Languages/ChineseSimplified/Keyed/GoldenDome.xml' -Raw)).LanguageData
    foreach ($language in @($en, $zh)) {
        $duplicate = $language.ChildNodes.LocalName | Group-Object | Where-Object Count -gt 1
        if ($duplicate) { throw "Duplicate translation keys $($duplicate.Name -join ', ')" }
    }
    if (Compare-Object $en.ChildNodes.LocalName $zh.ChildNodes.LocalName) { throw 'Mismatched translations' }
    foreach ($key in $en.ChildNodes.LocalName) {
        if (([regex]::Matches($en.$key,'\{\d+\}').ForEach({ $_.Value }) -join ',') -ne
            ([regex]::Matches($zh.$key,'\{\d+\}').ForEach({ $_.Value }) -join ',')) { throw "Mismatched arguments $key" }
    }

    . "$PSScriptRoot/WorkshopPackage.ps1"
    New-RimPackage -Root $PWD.Path -Game $game -Mode $Mode
} finally { Pop-Location }
