param([string]$Root = (Split-Path $PSScriptRoot -Parent))
$ErrorActionPreference = 'Stop'
$Root = (Resolve-Path -LiteralPath $Root).Path
$manifest = Get-Content -LiteralPath (Join-Path $Root 'package.json') -Raw | ConvertFrom-Json
if ($manifest.name -ne 'com.vibecode.easy-character-animation') { throw 'Unexpected package identifier' }
if ($manifest.version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid version' }
foreach ($required in @('README.md','Documentation~/Overview.md','Documentation~/Manual.md','LICENSE','CHANGELOG.md','THIRD_PARTY_NOTICES.md','Editor/EasyCharacterAnimation.Editor.asmdef','Runtime/EasyCharacterAnimation.Runtime.asmdef')) {
    if (!(Test-Path -LiteralPath (Join-Path $Root $required))) { throw "Missing $required" }
}
$files = @(Get-ChildItem -LiteralPath $Root -Recurse -File -Force | Where-Object { $_.FullName -notmatch '[\\/]\.git[\\/]' })
foreach ($file in $files) {
    if ($file.Length -gt 5MB) { throw "Unexpected large file: $($file.Name)" }
    $relative = [IO.Path]::GetRelativePath($Root, $file.FullName).Replace('\','/')
    $documentationImage = $relative.StartsWith('Documentation~/images/') -and $file.Extension -in @('.png','.jpg','.svg')
    if (!$documentationImage -and $file.Extension -in @('.fbx','.blend','.anim','.unity','.prefab','.dll','.exe','.png','.jpg','.wav','.mp3','.pfx','.key')) { throw "Excluded content: $($file.Name)" }
    if ($file.Name -match '^\.env($|\.)') { throw 'Environment file in release' }
}
foreach ($dir in @('Runtime','Editor')) {
    foreach ($file in Get-ChildItem -LiteralPath (Join-Path $Root $dir) -Recurse -File | Where-Object Extension -ne '.meta') {
        if (!(Test-Path -LiteralPath ($file.FullName + '.meta'))) { throw "Missing .meta: $($file.Name)" }
        if ($file.Extension -in @('.cs','.json','.uss','.shader')) {
            $text = Get-Content -LiteralPath $file.FullName -Raw
            if ($text -match '(?i)[A-Z]:[\\/](Users|Program Files)[\\/]|gh[pousr]_[A-Za-z0-9]{25,}|github_pat_[A-Za-z0-9_]{25,}|-----BEGIN .*PRIVATE KEY-----') { throw "Potential local path or credential: $($file.Name)" }
        }
    }
}
$guids = @{}
foreach ($meta in $files | Where-Object Extension -eq '.meta') {
    $match = [regex]::Match((Get-Content -LiteralPath $meta.FullName -Raw), '(?m)^guid: ([a-f0-9]{32})$')
    if ($match.Success) { $guid=$match.Groups[1].Value; if ($guids.ContainsKey($guid)) { throw "Duplicate GUID: $($meta.Name)" }; $guids[$guid]=$true }
}
foreach ($json in $files | Where-Object { $_.Extension -in @('.json','.asmdef') }) { $null=Get-Content -LiteralPath $json.FullName -Raw | ConvertFrom-Json }
Write-Output "PASS: $($manifest.name) $($manifest.version); $($files.Count) files; documentation images allowed; no bundled game assets, duplicate GUIDs, detected local paths or common credential patterns. This is a source check, not a Unity compilation or full secret audit."
