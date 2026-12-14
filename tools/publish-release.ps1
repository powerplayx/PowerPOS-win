param(
    [string]$Version = '',
    [string]$Commit = 'HEAD',
    [string]$Notes = ''
)
$ErrorActionPreference = 'Continue'
$root = Split-Path -Parent $PSScriptRoot

if (-not $Version) {
    $state = Get-Content (Join-Path $root 'version.json') -Raw | ConvertFrom-Json
    $Version = "$($state.major).$($state.minor).$($state.build)"
}
$tag = "v$Version"
$msi = Join-Path $root ("PowerPOS-win-" + $Version + ".msi")
$zip = Join-Path $root ("PowerPOS-win-" + $Version + ".zip")
if (-not (Test-Path $msi)) { throw "missing installer: $msi (run build-msi.ps1 first)" }

$git = $null
foreach ($candidate in @((Join-Path $env:ProgramFiles 'Git\cmd\git.exe'), (Join-Path ${env:ProgramFiles(x86)} 'Git\cmd\git.exe'), 'C:\Program Files\Git\cmd\git.exe')) {
    if ($candidate -and (Test-Path $candidate)) { $git = $candidate; break }
}
if (-not $git) { throw 'git.exe not found' }

function Run-Git([string[]]$arguments) {
    $output = & $script:git @arguments 2>&1
    return [pscustomobject]@{ Exit = $LASTEXITCODE; Output = ($output | Out-String).Trim() }
}

# --------------------------------------------------------------- tag --------
$tagExists = (Run-Git @('-C', $root, 'rev-parse', '-q', '--verify', "refs/tags/$tag")).Exit -eq 0
if (-not $tagExists) {
    $sha = (Run-Git @('-C', $root, 'rev-parse', $Commit)).Output
    if (-not $sha) { throw "cannot resolve commit $Commit" }
    $created = Run-Git @('-C', $root, 'tag', $tag, $sha)
    if ($created.Exit -ne 0) { throw "could not create tag $tag : $($created.Output)" }
    Write-Host "created tag $tag at $sha"
}
$remote = Run-Git @('-C', $root, 'ls-remote', '--tags', 'origin', "refs/tags/$tag")
if (-not $remote.Output) {
    $pushed = Run-Git @('-C', $root, 'push', 'origin', $tag)
    if ($pushed.Exit -ne 0) { throw "could not push tag $tag : $($pushed.Output)" }
    Write-Host "pushed tag $tag"
}

# ---------------------------------------------------------- credential ------
$credential = ("protocol=https`nhost=github.com`n`n" | & $git -C $root credential fill) 2>&1
$token = ($credential | Where-Object { $_ -like 'password=*' }) -replace '^password=', ''
if (-not $token) { throw 'no GitHub credential found for github.com' }

$api = 'https://api.github.com/repos/powerplayx/PowerPOS-win/releases'
$tmp = Join-Path $root 'build\release'
New-Item -ItemType Directory -Force -Path $tmp | Out-Null
$auth = @('-sS', '-H', "Authorization: token $token", '-H', 'Accept: application/vnd.github+json', '-H', 'User-Agent: PowerPOS-release')
function Read-Json([string]$path) {
    if (-not (Test-Path $path)) { return $null }
    try { return (Get-Content $path -Raw | ConvertFrom-Json) } catch { return $null }
}

# ------------------------------------------------------------- release ------
$releaseFile = Join-Path $tmp 'release.json'
Remove-Item $releaseFile -Force -ErrorAction SilentlyContinue
& curl.exe @auth "$api/tags/$tag" -o $releaseFile 2>$null
$release = Read-Json $releaseFile
if (-not $release -or -not $release.id) {
    if (-not $Notes) { $Notes = "PowerPOS win $Version`n`nWindows 10/11 64-bit." }
    $payload = @{ tag_name = $tag; name = "PowerPOS win $Version"; body = $Notes; draft = $false; prerelease = $false; make_latest = 'true' }
    $bodyFile = Join-Path $tmp ($tag + '.json')
    [System.IO.File]::WriteAllText($bodyFile, ($payload | ConvertTo-Json -Depth 4), (New-Object System.Text.UTF8Encoding($false)))
    $createdFile = Join-Path $tmp 'created.json'
    Remove-Item $createdFile -Force -ErrorAction SilentlyContinue
    & curl.exe @auth -X POST -H 'Content-Type: application/json' --data-binary "@$bodyFile" $api -o $createdFile 2>$null
    $release = Read-Json $createdFile
    if (-not $release -or -not $release.id) { throw "release creation failed: $(Get-Content $createdFile -Raw -ErrorAction SilentlyContinue)" }
    Write-Host "created release $($release.tag_name) (id $($release.id))"
} else {
    Write-Host "release $tag already exists (id $($release.id))"
}

# -------------------------------------------------------------- assets ------
$present = @()
if ($release.assets) { $present = @($release.assets | ForEach-Object { $_.name }) }
foreach ($asset in @($msi, $zip)) {
    if (-not (Test-Path $asset)) { continue }
    $name = Split-Path $asset -Leaf
    if ($present -contains $name) {
        Write-Host "  asset $name already uploaded"
        continue
    }
    $assetFile = Join-Path $tmp 'asset.json'
    Remove-Item $assetFile -Force -ErrorAction SilentlyContinue
    $url = "https://uploads.github.com/repos/powerplayx/PowerPOS-win/releases/" + $release.id + "/assets?name=" + [uri]::EscapeDataString($name)
    & curl.exe -sS -X POST -H ("Authorization: token " + $token) -H 'User-Agent: PowerPOS-release' -H 'Content-Type: application/octet-stream' --data-binary "@$asset" $url -o $assetFile 2>$null
    $info = Read-Json $assetFile
    if (-not $info -or -not $info.id) { throw "upload failed for $name : $(Get-Content $assetFile -Raw -ErrorAction SilentlyContinue)" }
    Write-Host ("  uploaded {0} ({1:N0} bytes)" -f $info.name, $info.size)
}

Write-Host ("published https://github.com/powerplayx/PowerPOS-win/releases/tag/{0}" -f $tag)
exit 0
