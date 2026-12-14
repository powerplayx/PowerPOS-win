param(
    [switch]$SkipAppBuild
)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
Set-Location $root

if (-not $SkipAppBuild) {
    & (Join-Path $root 'build.ps1')
}
$versionInfo = & (Join-Path $root '..\tools\next-version.ps1') -StateFile (Join-Path $root 'version.json') -NoIncrement
$version = $versionInfo.Version
Write-Host "Packaging version $version"
$dist = Join-Path $root 'dist'
$appExe = Join-Path $dist 'PowerPOS win.exe'
if (-not (Test-Path $appExe)) { throw 'dist\PowerPOS win.exe not found.' }

# Ship the PHP upload endpoint and report with the app (and in the portable ZIP).
$phpServerSource = Join-Path $root 'php-server'
$phpServerDist = Join-Path $dist 'php-server'
if (Test-Path $phpServerSource) {
    if (Test-Path $phpServerDist) { Remove-Item $phpServerDist -Recurse -Force }
    Copy-Item $phpServerSource $phpServerDist -Recurse -Force
    Write-Host 'php-server copied to dist'
}

$wix = Join-Path $root 'build\wix'
if (-not (Test-Path (Join-Path $wix 'candle.exe'))) {
    $zip = Join-Path $root 'build\wix314-binaries.zip'
    if (-not (Test-Path $zip)) {
        New-Item -ItemType Directory -Force -Path (Join-Path $root 'build') | Out-Null
        Write-Host 'Downloading WiX toolset...'
        & curl.exe -L --fail --silent --show-error --max-time 180 -o $zip 'https://github.com/wixtoolset/wix3/releases/download/wix3141rtm/wix314-binaries.zip'
        if ($LASTEXITCODE -ne 0) { throw 'WiX download failed.' }
    }
    Expand-Archive -Path $zip -DestinationPath $wix -Force
}

$icon = Join-Path $dist 'powerpos.ico'
if (-not (Test-Path $icon)) {
    Write-Host 'Regenerating icon through build.ps1...'
    & (Join-Path $root 'build.ps1') -SkipSeed
}
if (-not (Test-Path $icon)) { throw 'powerpos.ico was not generated.' }

function XmlEscape([string]$value) {
    return [System.Security.SecurityElement]::Escape($value)
}

$sb = New-Object System.Text.StringBuilder
function Add([string]$line) { [void]$sb.AppendLine($line) }

$productCode = '{' + [guid]::NewGuid().ToString().ToUpperInvariant() + '}'
$upgradeCode = '{C4D5E6F7-1A2B-4C3D-8E9F-0A1B2C3D4E5F}'

Add '<?xml version="1.0" encoding="UTF-8"?>'
Add '<Wix xmlns="http://schemas.microsoft.com/wix/2006/wi">'
Add ('  <Product Id="' + $productCode + '" Name="PowerPOS win" Language="1033" Codepage="874" Version="' + $version + '" Manufacturer="PowerPOS" UpgradeCode="' + $upgradeCode + '">')
Add '    <Package InstallerVersion="500" Compressed="yes" InstallScope="perMachine" Platform="x64" SummaryCodepage="874" />'
Add '    <MajorUpgrade AllowSameVersionUpgrades="yes" DowngradeErrorMessage="A newer version of PowerPOS win is already installed." />'
Add '    <MediaTemplate EmbedCab="yes" />'
Add ('    <Icon Id="AppIcon" SourceFile="' + (XmlEscape $icon) + '" />')
Add '    <Property Id="ARPPRODUCTICON" Value="AppIcon" />'
Add '    <Property Id="ARPNOREPAIR" Value="1" />'
Add '    <UIRef Id="WixUI_Minimal" />'
Add '    <Directory Id="TARGETDIR" Name="SourceDir">'
Add '      <Directory Id="ProgramFiles64Folder">'
Add '        <Directory Id="INSTALLDIR" Name="PowerPOS">'

$componentRefs = New-Object System.Collections.ArrayList
$fileIndex = 0
function Next-FileId { $script:fileIndex++; return ('File{0:D4}' -f $script:fileIndex) }
function Next-ComponentId { return ('Comp{0:D4}' -f $script:fileIndex) }

# Root files: the app executable and docs.
Add '          <Component Id="MainApp" Guid="{A3E7B5C1-6D2F-4A8B-9C0D-1E2F3A4B5C6D}">'
Add ('            <File Id="AppExe" Source="' + (XmlEscape $appExe) + '" KeyPath="yes">')
Add '              <Shortcut Id="DesktopShortcut" Directory="DesktopFolder" Name="PowerPOS win" WorkingDirectory="INSTALLDIR" Icon="AppIcon" Advertise="no" />'
Add '              <Shortcut Id="StartMenuShortcut" Directory="ProgramMenuDir" Name="PowerPOS win" WorkingDirectory="INSTALLDIR" Icon="AppIcon" Advertise="no" />'
Add '            </File>'
$rootFiles = Get-ChildItem $dist -File | Where-Object { $_.Name -ne 'PowerPOS win.exe' -and $_.Extension -ne '.ico' -and $_.Extension -ne '.msi' -and $_.Extension -ne '.cs' }
foreach ($f in $rootFiles) {
    $fid = Next-FileId
    Add ('            <File Id="' + $fid + '" Source="' + (XmlEscape $f.FullName) + '" />')
}
Add '            <RemoveFile Id="RemoveOldUninstaller" Name="Uninstall.exe" On="install" />'
Add '            <Shortcut Id="UninstallShortcut" Directory="ProgramMenuDir" Name="Uninstall PowerPOS win" Target="[SystemFolder]msiexec.exe" Arguments="/x [ProductCode]" Icon="AppIcon" />'
Add '          </Component>'
[void]$componentRefs.Add('MainApp')

# assets/fonts
$fonts = Get-ChildItem (Join-Path $dist 'assets\fonts') -File -ErrorAction SilentlyContinue
if ($fonts) {
    Add '          <Directory Id="AssetsDir" Name="assets">'
    Add '            <Directory Id="FontsDir" Name="fonts">'
    foreach ($f in $fonts) {
        $script:fileIndex++
        $fid = 'File{0:D4}' -f $script:fileIndex
        $cid = 'Comp{0:D4}' -f $script:fileIndex
        Add ('              <Component Id="' + $cid + '" Guid="*"><File Id="' + $fid + '" Source="' + (XmlEscape $f.FullName) + '" KeyPath="yes" /></Component>')
        [void]$componentRefs.Add($cid)
    }
    Add '            </Directory>'
    Add '          </Directory>'
}

# seed/<category>
$seed = Join-Path $dist 'seed'
$categories = Get-ChildItem $seed -Directory -ErrorAction SilentlyContinue
if ($categories) {
    Add '          <Directory Id="SeedDir" Name="seed">'
    $ci = 0
    foreach ($cat in $categories) {
        $dirId = 'SeedDir' + $ci
        Add ('            <Directory Id="' + $dirId + '" Name="' + (XmlEscape $cat.Name) + '">')
        foreach ($f in Get-ChildItem $cat.FullName -File) {
            $script:fileIndex++
            $fid = 'File{0:D4}' -f $script:fileIndex
            $cid = 'Comp{0:D4}' -f $script:fileIndex
            Add ('              <Component Id="' + $cid + '" Guid="*"><File Id="' + $fid + '" Source="' + (XmlEscape $f.FullName) + '" KeyPath="yes" /></Component>')
            [void]$componentRefs.Add($cid)
        }
        Add '            </Directory>'
        $ci++
    }
    Add '          </Directory>'
}

# php-server/<files> + php-server/store/<files>
if (Test-Path $phpServerDist) {
    Add '          <Directory Id="PhpServerDir" Name="php-server">'
    foreach ($f in Get-ChildItem $phpServerDist -File) {
        $script:fileIndex++
        $fid = 'File{0:D4}' -f $script:fileIndex
        $cid = 'Comp{0:D4}' -f $script:fileIndex
        Add ('            <Component Id="' + $cid + '" Guid="*"><File Id="' + $fid + '" Source="' + (XmlEscape $f.FullName) + '" KeyPath="yes" /></Component>')
        [void]$componentRefs.Add($cid)
    }
    $phpStoreDir = Join-Path $phpServerDist 'store'
    if (Test-Path $phpStoreDir) {
        Add '            <Directory Id="PhpStoreDir" Name="store">'
        foreach ($f in Get-ChildItem $phpStoreDir -File) {
            $script:fileIndex++
            $fid = 'File{0:D4}' -f $script:fileIndex
            $cid = 'Comp{0:D4}' -f $script:fileIndex
            Add ('              <Component Id="' + $cid + '" Guid="*"><File Id="' + $fid + '" Source="' + (XmlEscape $f.FullName) + '" KeyPath="yes" /></Component>')
            [void]$componentRefs.Add($cid)
        }
        Add '            </Directory>'
    }
    Add '          </Directory>'
}

Add '        </Directory>'
Add '      </Directory>'
Add '      <Directory Id="DesktopFolder" />'
Add '      <Directory Id="SystemFolder" />'
Add '      <Directory Id="ProgramMenuFolder">'
Add '        <Directory Id="ProgramMenuDir" Name="PowerPOS win" />'
Add '      </Directory>'
Add '    </Directory>'

Add '    <Feature Id="MainFeature" Title="PowerPOS win" Level="1">'
Add '      <ComponentGroupRef Id="ProductComponents" />'
Add '    </Feature>'
Add '    <ComponentGroup Id="ProductComponents">'
foreach ($ref in $componentRefs) { Add ('      <ComponentRef Id="' + $ref + '" />') }
Add '    </ComponentGroup>'

# Remove the old EXE installer's Apps & Features entry during the first MSI install.
Add '    <CustomAction Id="RemoveOldExeEntry" Directory="SystemFolder" ExeCommand="reg.exe delete &quot;HKLM\Software\Microsoft\Windows\CurrentVersion\Uninstall\PowerPOS win&quot; /f" Execute="deferred" Impersonate="no" Return="ignore" />'
Add '    <InstallExecuteSequence>'
Add '      <Custom Action="RemoveOldExeEntry" Before="InstallFinalize">NOT Installed</Custom>'
Add '    </InstallExecuteSequence>'

Add '  </Product>'
Add '</Wix>'

$work = Join-Path $root 'build\msi-wix'
if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory -Force -Path $work | Out-Null
$wxs = Join-Path $work 'PowerPOS.wxs'
[System.IO.File]::WriteAllText($wxs, $sb.ToString(), (New-Object System.Text.UTF8Encoding($false)))
$wxl = Join-Path $work 'ui874.wxl'
$wxlContent = '<?xml version="1.0" encoding="utf-8"?><WixLocalization Culture="en-us" Codepage="874" xmlns="http://schemas.microsoft.com/wix/2006/localization"></WixLocalization>'
[System.IO.File]::WriteAllText($wxl, $wxlContent, (New-Object System.Text.UTF8Encoding($false)))

$candle = Join-Path $wix 'candle.exe'
$light = Join-Path $wix 'light.exe'
$wixobj = Join-Path $work 'PowerPOS.wixobj'
$msi = Join-Path $root ("PowerPOS-win-" + $version + ".msi")
if (Test-Path $msi) { Remove-Item $msi -Force }

Write-Host "Compiling WiX source..."
$ErrorActionPreference = 'Continue'
& $candle -nologo -ext WixUIExtension -out $wixobj $wxs
$candleExit = $LASTEXITCODE
if ($candleExit -eq 0) {
    Write-Host "Linking MSI..."
    $lightExit = 1
    for ($attempt = 1; $attempt -le 2 -and $lightExit -ne 0; $attempt++) {
        & $light -nologo -sval -ext WixUIExtension -cultures:en-us -loc $wxl -out $msi $wixobj
        $lightExit = $LASTEXITCODE
        if ($lightExit -ne 0) { Start-Sleep -Seconds 1 }
    }
} else {
    $lightExit = $candleExit
}
$ErrorActionPreference = 'Stop'
if ($candleExit -ne 0) { throw 'candle failed.' }
if ($lightExit -ne 0) { throw 'light failed.' }
Get-Item $msi | Select-Object Name, Length, LastWriteTime

$zip = Join-Path $root ("PowerPOS-win-" + $version + ".zip")
$portableStage = Join-Path $work 'portable'
if (Test-Path $portableStage) { Remove-Item $portableStage -Recurse -Force }
New-Item -ItemType Directory -Force -Path $portableStage | Out-Null
Get-ChildItem $dist -Force | Where-Object { $_.Name -ne 'VersionInfo.cs' } |
    ForEach-Object { Copy-Item $_.FullName $portableStage -Recurse -Force }
Compress-Archive -Path (Join-Path $portableStage '*') -DestinationPath $zip -CompressionLevel Optimal
Get-Item $zip | Select-Object Name, Length, LastWriteTime
