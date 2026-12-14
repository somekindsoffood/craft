# Run from the repository with the compatibility editor closed.
$ErrorActionPreference = 'Stop'
$main = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$project = Join-Path $main 'Builds\TerrainLayers\CheckProject'
$assets = Join-Path $project 'Assets'
$state = Join-Path $project 'AssetSync'
$backup = Join-Path $state ('Backup-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))

if (-not (Test-Path -LiteralPath "$project\ProjectSettings\ProjectVersion.txt") -or
    (Get-Content -LiteralPath "$project\ProjectSettings\ProjectVersion.txt" -First 1) -notmatch '2022\.3\.') {
    throw "Expected the isolated 2022.3 project at $project"
}
if (Test-Path -LiteralPath "$project\Temp\UnityLockfile") { throw 'Close CheckProject before installing.' }
foreach ($dir in @("$main\Builds", "$main\Builds\TerrainLayers", $project, $assets, "$main\Assets", $state)) {
    if ((Test-Path -LiteralPath $dir) -and ((Get-Item -LiteralPath $dir).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Unexpected directory link at $dir"
    }
}
$folders = @('Scripts', 'Editor')
foreach ($folder in $folders) {
    $source = Join-Path "$main\Assets" $folder
    $dest = Join-Path $assets $folder
    $item = Get-Item -LiteralPath $dest
    if ($item.LinkType) {
        if ($item.LinkType -ne 'Junction' -or $item.Target[0] -ne $source) { throw "Unexpected link: $dest" }
        continue
    }
    foreach ($file in Get-ChildItem -LiteralPath $dest -File -Recurse) {
        $relative = $file.FullName.Substring($dest.Length + 1)
        $other = Join-Path $source $relative
        if ($folder -eq 'Scripts' -and $relative -match '^(TerrainChecks|TerrainLayerChecks|WorldLayoutChecks)\.cs(\.meta)?$') { continue }
        if (!(Test-Path -LiteralPath $other) -or (Get-FileHash -LiteralPath $file.FullName).Hash -ne (Get-FileHash -LiteralPath $other).Hash) {
            throw "Resolve local changes first: $($file.FullName)"
        }
    }
}
New-Item -ItemType Directory -Force -Path $state, "$assets\Compatibility\Editor" | Out-Null
Copy-Item -LiteralPath "$PSScriptRoot\CraftAssetSync.cs" -Destination "$assets\Compatibility\Editor\CraftAssetSync.cs" -Force
foreach ($folder in $folders) {
    $source = Join-Path "$main\Assets" $folder
    $dest = Join-Path $assets $folder
    if ((Get-Item -LiteralPath $dest).LinkType) { continue }
    New-Item -ItemType Directory -Force -Path $backup | Out-Null
    $saved = Join-Path $backup $folder
    Move-Item -LiteralPath $dest -Destination $saved
    try { New-Item -ItemType Junction -Path $dest -Target $source | Out-Null }
    catch {
        if (!(Test-Path -LiteralPath $dest)) { Move-Item -LiteralPath $saved -Destination $dest }
        throw
    }
}
Set-Content -LiteralPath "$state\enabled" -Value 'Craft 2022 compatibility' -Encoding Ascii
Get-Item -LiteralPath "$assets\Scripts", "$assets\Editor" | Format-Table FullName, LinkType, Target
