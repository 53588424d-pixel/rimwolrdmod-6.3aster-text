# Windows, PowerShell 7 and .NET 10. Run from any working directory.
param(
    [string]$SteamApps = (Join-Path ${env:ProgramFiles(x86)} 'Steam\steamapps'),
    [string]$GameDir = (Join-Path $SteamApps 'common\RimWorld'),
    [string]$WorkshopDir = (Join-Path $SteamApps 'workshop\content\294100')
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

    $base = Join-Path $mods '3854506822/1.7/Defs/MissileDefs/MissileBody.xml'
    $bodies = [xml](Get-Content -LiteralPath $base -Raw)
    $op = ([xml](Get-Content '1.7/Patches/DF61.xml' -Raw)).Patch.Operation
    $defs = ([xml](Get-Content '1.7/Defs/GoldenDome.xml' -Raw)).Defs
    $payload = $defs.'IRBM.MissileWarheadDef'
    $targets = $bodies.SelectNodes($op.xpath)
    if ($targets.Count -ne 1 -or $targets[0].ParentNode.defName -ne 'IRBM_DF_61' -or
        $op.Class -ne 'PatchOperationAdd' -or $op.value.li -ne $payload.defName -or
        $payload.payloadComps.li.satelliteWorldObjectDef -ne $defs.WorldObjectDef.defName) {
        throw 'Invalid payload or patch target'
    }
    $null = $targets[0].AppendChild($bodies.ImportNode($op.value.FirstChild,$true))
    if ($bodies.SelectNodes($op.xpath).Count -ne 0) { throw 'Duplicate patch risk' }
    foreach ($key in @($payload.uiIconPath,$defs.WorldObjectDef.texture,$defs.WorldObjectDef.expandingIconTexture)) {
        if (!(Test-Path -LiteralPath "1.7/Textures/$key.png")) { throw "Missing icon $key" }
    }
    $en = ([xml](Get-Content '1.7/Languages/English/Keyed/GoldenDome.xml' -Raw)).LanguageData
    $zh = ([xml](Get-Content '1.7/Languages/ChineseSimplified/Keyed/GoldenDome.xml' -Raw)).LanguageData
    if (Compare-Object $en.ChildNodes.LocalName $zh.ChildNodes.LocalName) { throw 'Mismatched translations' }
    foreach ($key in $en.ChildNodes.LocalName) {
        if (([regex]::Matches($en.$key,'\{\d+\}').ForEach({ $_.Value }) -join ',') -ne
            ([regex]::Matches($zh.$key,'\{\d+\}').ForEach({ $_.Value }) -join ',')) { throw "Mismatched arguments $key" }
    }

    $version = ([xml](Get-Content About/About.xml -Raw)).ModMetaData.modVersion
    $null = New-Item -ItemType Directory -Force -Path artifacts
    $path = Join-Path $PWD "artifacts/IRBM_GoldenDome-$version.zip"
    $files = @('About/About.xml','LoadFolders.xml','1.7/Assemblies/GoldenDome.dll')
    $files += Get-ChildItem -Recurse -File -Path '1.7/Defs','1.7/Patches','1.7/Languages','1.7/Textures' |
        Where-Object { $_.Extension -in '.xml','.png' } |
        ForEach-Object { [IO.Path]::GetRelativePath($PWD.Path, $_.FullName).Replace('\','/') }
    $stage = Join-Path $PWD ("artifacts/" + [guid]::NewGuid().ToString() + ".zip")
    $zip = [IO.Compression.ZipFile]::Open($stage, 'Create')
    try {
        foreach ($file in $files) {
            if ($file.EndsWith('.xml')) { $null = [xml](Get-Content -Raw -LiteralPath $file) }
            $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Resolve-Path $file).Path, "IRBM_GoldenDome/$file")
        }
    } finally { $zip.Dispose() }
    [IO.File]::Move($stage,$path,$true)
    Write-Output "PASS $($files.Count) package files, $path"
} finally { Pop-Location }
