# PowerShell 7. Shared by the builder and the read-only installation check.
function Get-RimPackageFiles([string]$Root) {
    $files = @(Get-Content -LiteralPath "$PSScriptRoot/WorkshopFiles.txt")
    foreach ($image in 'Preview.png','ModIcon.png') {
        $path = "About/$image"
        if (Test-Path -LiteralPath "$Root/$path" -PathType Leaf) {
            $bytes = [IO.File]::ReadAllBytes("$Root/$path")
            if ($bytes.Length -lt 33 -or [Convert]::ToHexString($bytes, 0, 8) -ne '89504E470D0A1A0A' -or
                [Text.Encoding]::ASCII.GetString($bytes, 12, 4) -cne 'IHDR') { throw "Invalid PNG header: $path" }
            if ($image -eq 'Preview.png' -and $bytes.Length -ge 1MB) { Write-Warning 'Recommend Preview.png below 1 MiB.' }
            $files += $path
        }
    }
    $known = @{}
    foreach ($file in $files) {
        if ($file -cnotmatch '^(About/(About\.xml|Preview\.png|ModIcon\.png)|LoadFolders\.xml|1\.7/Assemblies/GoldenDome\.dll|(?:1\.7|Terra)/(?:Defs|Patches|Languages|Textures)/[\w./-]+\.(xml|png))$' -or
            $file.Contains('..') -or $known.ContainsKey($file)) { throw "Unsafe or duplicate entry: $file" }
        $known[$file] = $true
        $item = Get-Item -LiteralPath "$Root/$file"
        if ($item.PSIsContainer -or $item.LinkType -or $item.Length -eq 0) { throw "Invalid release file: $file" }
        if ($file.EndsWith('.xml')) { $null = [xml](Get-Content -LiteralPath $item.FullName -Raw) }
    }
    foreach ($item in Get-ChildItem -LiteralPath "$Root/1.7","$Root/Terra" -File -Recurse) {
        $relative = [IO.Path]::GetRelativePath($Root, $item.FullName).Replace('\','/')
        if ($item.Extension -in '.xml','.png','.dll' -and !$known.ContainsKey($relative)) {
            throw "Unlisted runtime file: $relative. Review tools/WorkshopFiles.txt."
        }
    }
    return $files
}

function Get-RimVersion([string]$Root) {
    $meta = ([xml](Get-Content -LiteralPath "$Root/About/About.xml" -Raw)).ModMetaData
    if ($meta.packageId -cne 'bailong.irbm.goldendome' -or $meta.supportedVersions.li -cne '1.7' -or
        !$meta.name.Trim() -or !$meta.author.Trim() -or !$meta.description.Trim()) { throw 'Invalid Rim Dome metadata' }
    $version = $meta.modVersion
    $assembly = [Reflection.AssemblyName]::GetAssemblyName("$Root/1.7/Assemblies/GoldenDome.dll")
    if ($version -notmatch '^\d+\.\d+\.\d+$' -or $assembly.Name -cne 'GoldenDome' -or
        $assembly.Version.ToString() -cne "$version.0") { throw "About/DLL version mismatch: $version vs $assembly" }
    $deps = @{'brrainz.harmony'='2009463077'; 'kazepsi.irbm'='3854506822'}
    $required = @($meta.modDependencies.li)
    if ($required.Count -ne $deps.Count) { throw 'Unexpected mandatory dependencies' }
    foreach ($key in $deps.Keys) {
        $match = @($required | Where-Object packageId -CEQ $key)
        if ($match.Count -ne 1 -or $match[0].steamWorkshopUrl -cne "steam://url/CommunityFilePage/$($deps[$key])" -or
            $meta.loadAfter.li -notcontains $key) { throw "Check dependency and load order: $key" }
    }
    if ($meta.loadAfter.li -notcontains 'Ludeon.RimWorld') { throw 'Missing Core load order' }
    return $version
}

function Read-RimWorkshopId([string]$Path) {
    if (!(Test-Path -LiteralPath $Path)) { return }
    $value = [IO.File]::ReadAllText($Path).Trim()
    [uint64]$number = 0
    if ($value -cnotmatch '^[1-9][0-9]{0,19}$' -or ![uint64]::TryParse($value, [ref]$number) -or
        $value -in '2009463077','3854506822') { throw "Invalid PublishedFileId in $Path" }
    return $value
}

function Get-RimInstalledFolder([string]$Game) {
    $found = @()
    foreach ($dir in Get-ChildItem -LiteralPath "$Game/Mods" -Directory) {
        $about = Join-Path $dir.FullName 'About/About.xml'
        if (!(Test-Path -LiteralPath $about) -and $dir.Name -ne 'IRBM_GoldenDome') { continue }
        try { $meta = [xml](Get-Content -LiteralPath $about -Raw) }
        catch {
            if ($dir.Name -eq 'IRBM_GoldenDome') { throw }
            Write-Warning "Cannot check $about"
            continue
        }
        if ($meta.SelectSingleNode('/ModMetaData/packageId')?.InnerText -ne 'bailong.irbm.goldendome') {
            if ($dir.Name -eq 'IRBM_GoldenDome') { throw "Unexpected package in $about" }
            continue
        }
        $found += $dir.FullName
    }
    if ($found.Count -gt 1) { throw 'Multiple local copies of bailong.irbm.goldendome' }
    if ($found.Count) { return $found[0] }
}

function Resolve-RimWorkshopId([string]$Root, [string]$Game, [string]$Mode) {
    $paths = @("$Root/About/PublishedFileId.txt", "$Root/artifacts/Workshop/PublishedFileId.txt")
    $folder = Get-RimInstalledFolder $Game
    if ($folder) {
        $paths += "$folder/About/PublishedFileId.txt"
        $meta = [xml](Get-Content -LiteralPath "$folder/About/About.xml" -Raw)
        $installed = $meta.SelectSingleNode('/ModMetaData/modVersion')?.InnerText
        if ($installed -ne (Get-RimVersion $Root)) {
            Write-Warning "Local Mods copy is V$installed. Replace it with the verified folder before uploading."
        }
    }
    $ids = @($paths | ForEach-Object { Read-RimWorkshopId $_ } | Sort-Object -Unique -CaseSensitive)
    if ($ids.Count -gt 1) { throw "Conflicting PublishedFileId values: $($ids -join ', ')" }
    if ($Mode -eq 'FirstUpload' -and $ids.Count) { throw 'Existing PublishedFileId found. Use Update.' }
    if ($Mode -eq 'Update' -and !$ids.Count) { throw 'Missing PublishedFileId. Restore the original ID before updating.' }
    if ($ids.Count) { return $ids[0] }
}

function Assert-RimFolder([string]$Root, [string]$Folder, [string[]]$Files, [string]$Id) {
    $version = Get-RimVersion $Root
    $actual = Get-RimVersion $Folder
    if ($actual -ne $version) { throw "Installed V$actual, expected V$version" }
    $expected = @($Files)
    if ($Id) { $expected += 'About/PublishedFileId.txt' }
    $entries = @(Get-ChildItem -LiteralPath $Folder -Recurse -Force -File | ForEach-Object {
        [IO.Path]::GetRelativePath($Folder,$_.FullName).Replace('\','/')
    })
    $diff = @(Compare-Object $expected $entries -CaseSensitive)
    if ($diff.Count) { throw "Unexpected or missing files: $($diff.InputObject -join ', ')" }
    foreach ($file in $Files) {
        if ((Get-FileHash -LiteralPath "$Root/$file").Hash -ne (Get-FileHash -LiteralPath "$Folder/$file").Hash) {
            throw "Content mismatch: $file"
        }
    }
    if ($Id -and (Read-RimWorkshopId "$Folder/About/PublishedFileId.txt") -cne $Id) {
        throw 'PublishedFileId mismatch'
    }
    Write-Output "PASS V$version, $($expected.Count) files verified in $Folder"
}

function New-RimPackage([string]$Root, [string]$Game, [ValidateSet('Test','FirstUpload','Update')]$Mode) {
    $version = Get-RimVersion $Root
    $files = @(Get-RimPackageFiles $Root)
    $id = $null
    $output = "$Root/artifacts"
    $name = "IRBM_GoldenDome-$version"
    if ($Mode -ne 'Test') {
        $id = Resolve-RimWorkshopId $Root $Game $Mode
        if ($files -notcontains 'About/Preview.png') { Write-Warning 'No Workshop cover: About/Preview.png' }
        if ($files -notcontains 'About/ModIcon.png') { Write-Warning 'No optional About/ModIcon.png' }
        $output = "$Root/artifacts/Workshop"
        $name += "-$Mode"
    }
    $null = [IO.Directory]::CreateDirectory($output)
    $scratch = "$output/$([guid]::NewGuid()).zip"
    $path = "$output/$name.zip"
    $zip = [IO.Compression.ZipFile]::Open($scratch, 'Create')
    try {
        foreach ($file in $files) {
            $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, "$Root/$file", "IRBM_GoldenDome/$file")
        }
        if ($id) {
            $stream = $zip.CreateEntry('IRBM_GoldenDome/About/PublishedFileId.txt').Open()
            try { $stream.Write([Text.Encoding]::ASCII.GetBytes($id)) } finally { $stream.Dispose() }
        }
    } finally { $zip.Dispose() }

    if ($Mode -ne 'Test') {
        # Never reuse an upload directory. A previous one may already contain a Steam-issued ID.
        $dest = "$output/$name-$(Get-Date -Format yyyyMMdd-HHmmss-fff)"
        if (Test-Path -LiteralPath $dest) { throw "Output folder already exists: $dest" }
        [IO.Compression.ZipFile]::ExtractToDirectory($scratch, $dest)
        Assert-RimFolder $Root "$dest/IRBM_GoldenDome" $files $id
        if ($id) {
            $backup = "$output/PublishedFileId.txt"
            if (!(Test-Path -LiteralPath $backup)) {
                [IO.File]::Copy("$dest/IRBM_GoldenDome/About/PublishedFileId.txt", $backup, $false)
            }
            if ((Read-RimWorkshopId $backup) -cne $id) { throw 'Workshop ID backup conflict' }
            Write-Output "Update Workshop item $id. Verify ownership before uploading."
        }
        Write-Output 'Prepared locally only. Steam upload and installation are manual.'
    }
    [IO.File]::Move($scratch,$path,$true)
    Write-Output "PASS $($files.Count + [int][bool]$id) package files, $path"
}
