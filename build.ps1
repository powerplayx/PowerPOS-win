param(
    [switch]$SkipSeed,
    [switch]$Test,
    [switch]$SkipVersion
)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$dist = Join-Path $root 'dist'
$srcDir = Join-Path $root 'src'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "csc.exe not found at $csc" }
New-Item -ItemType Directory -Force -Path $dist | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $dist 'assets\fonts') | Out-Null

# ---------------------------------------------------------------- icon -----
$ico = Join-Path $dist 'powerpos.ico'
function New-PowerPosIcon([string]$path) {
    Add-Type -AssemblyName System.Drawing
    $sizes = @(16, 24, 32, 48, 64, 128, 256)
    $pngs = @()
    foreach ($s in $sizes) {
        $bmp = New-Object System.Drawing.Bitmap($s, $s)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $g.Clear([System.Drawing.Color]::Transparent)
        $rect = New-Object System.Drawing.Rectangle(0, 0, $s, $s)
        $radius = [single]($s * 0.29)
        $gp = New-Object System.Drawing.Drawing2D.GraphicsPath
        $d = $radius * 2
        $gp.AddArc(0, 0, $d, $d, 180, 90)
        $gp.AddArc($s - $d, 0, $d, $d, 270, 90)
        $gp.AddArc($s - $d, $s - $d, $d, $d, 0, 90)
        $gp.AddArc(0, $s - $d, $d, $d, 90, 90)
        $gp.CloseFigure()
        $c1 = [System.Drawing.Color]::FromArgb(255, 255, 122, 77)
        $c2 = [System.Drawing.Color]::FromArgb(255, 241, 74, 24)
        $brush = New-Object System.Drawing.Drawing2D.LinearGradientBrush($rect, $c1, $c2, 45.0)
        $g.FillPath($brush, $gp)
        # lightning bolt from brand mark viewBox 48
        $pts = @(
            (New-Object System.Drawing.PointF([single](26.8 * $s / 48), [single](9 * $s / 48))),
            (New-Object System.Drawing.PointF([single](14.5 * $s / 48), [single](27.1 * $s / 48))),
            (New-Object System.Drawing.PointF([single](22.6 * $s / 48), [single](27.1 * $s / 48))),
            (New-Object System.Drawing.PointF([single](21.0 * $s / 48), [single](39 * $s / 48))),
            (New-Object System.Drawing.PointF([single](33.4 * $s / 48), [single](20.8 * $s / 48))),
            (New-Object System.Drawing.PointF([single](25.2 * $s / 48), [single](20.8 * $s / 48)))
        )
        $white = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
        $g.FillPolygon($white, $pts)
        $g.Dispose()
        $ms = New-Object System.IO.MemoryStream
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $pngs += ,$ms.ToArray()
        $bmp.Dispose()
    }
    $fs = New-Object System.IO.FileStream($path, [System.IO.FileMode]::Create)
    $bw = New-Object System.IO.BinaryWriter($fs)
    $bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $s = $sizes[$i]
        $bw.Write([Byte]$(if ($s -ge 256) { 0 } else { $s }))
        $bw.Write([Byte]$(if ($s -ge 256) { 0 } else { $s }))
        $bw.Write([Byte]0); $bw.Write([Byte]0)
        $bw.Write([UInt16]1); $bw.Write([UInt16]32)
        $bw.Write([UInt32]$pngs[$i].Length)
        $bw.Write([UInt32]$offset)
        $offset += $pngs[$i].Length
    }
    foreach ($png in $pngs) { $bw.Write($png) }
    $bw.Flush(); $bw.Dispose(); $fs.Dispose()
}
if (-not (Test-Path $ico)) { New-PowerPosIcon $ico }

# -------------------------------------------------------------- manifest ----
$manifest = Join-Path $root 'app.manifest'
if (-not (Test-Path $manifest)) {
    @'
<?xml version="1.0" encoding="utf-8"?>
<assembly manifestVersion="1.0" xmlns="urn:schemas-microsoft-com:asm.v1">
  <assemblyIdentity version="1.0.0.0" name="PowerPOS.win"/>
  <trustInfo xmlns="urn:schemas-microsoft-com:asm.v3">
    <security>
      <requestedPrivileges><requestedExecutionLevel level="asInvoker" uiAccess="false"/></requestedPrivileges>
    </security>
  </trustInfo>
  <application xmlns="urn:schemas-microsoft-com:asm.v3">
    <windowsSettings>
      <dpiAware xmlns="http://schemas.microsoft.com/SMI/2005/WindowsSettings">true</dpiAware>
      <longPathAware xmlns="http://schemas.microsoft.com/SMI/2016/WindowsSettings">true</longPathAware>
      <activeCodePage xmlns="http://schemas.microsoft.com/SMI/2019/WindowsSettings">UTF-8</activeCodePage>
    </windowsSettings>
  </application>
  <compatibility xmlns="urn:schemas-microsoft-com:compatibility.v1">
    <application>
      <supportedOS Id="{8e0f7a12-bfb3-4fe8-b9a5-48fd50a15a9a}"/>
    </application>
  </compatibility>
</assembly>
'@ | Set-Content -Path $manifest -Encoding UTF8
}

# ---------------------------------------------------------------- build -----
$versionInfo = & (Join-Path $root '..\tools\next-version.ps1') -StateFile (Join-Path $root 'version.json') -NoIncrement:($SkipVersion -or $Test)
$version = $versionInfo.Version
$versionFile = Join-Path $dist 'VersionInfo.cs'
@"
using System.Reflection;
[assembly: AssemblyVersion("$version.0")]
[assembly: AssemblyFileVersion("$version.0")]
[assembly: AssemblyInformationalVersion("$version")]
"@ | Set-Content -Path $versionFile -Encoding UTF8
Write-Host "Version $version"
$outExe = Join-Path $dist 'PowerPOS win.exe'
$sources = Get-ChildItem -Path $srcDir -Filter *.cs | Sort-Object Name | ForEach-Object { $_.FullName }
$sources += $versionFile
if ($sources.Count -eq 0) { throw 'No source files found.' }
$refs = @(
    '/reference:System.dll',
    '/reference:System.Core.dll',
    '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll',
    '/reference:System.Web.Extensions.dll',
    '/reference:System.Security.dll',
    '/reference:System.IO.Compression.dll',
    '/reference:System.IO.Compression.FileSystem.dll'
)
foreach ($libDll in Get-ChildItem (Join-Path $root 'lib') -Filter *.dll) { $refs += ('/reference:' + $libDll.FullName) }
$netstandard = 'C:\Windows\Microsoft.NET\assembly\GAC_MSIL\netstandard\v4.0_2.0.0.0__cc7b13ffcd2ddd51\netstandard.dll'
if (Test-Path $netstandard) { $refs += ('/reference:' + $netstandard) }
$cscArgs = @(
    '/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/debug-',
    ('/out:' + $outExe), ('/win32icon:' + $ico), ('/win32manifest:' + $manifest)
) + $refs
Write-Host "Compiling $($sources.Count) source files..."
$compileOutput = & $csc @cscArgs @sources 2>&1
if ($LASTEXITCODE -ne 0) {
    $compileOutput | ForEach-Object { Write-Host $_ }
    throw 'Compilation failed.'
}
Write-Host "Built $outExe"
foreach ($libDll in Get-ChildItem (Join-Path $root 'lib') -Filter *.dll) {
    Copy-Item $libDll.FullName (Join-Path $dist $libDll.Name) -Force
}
$appConfig = Join-Path $root 'app.config'
if (Test-Path $appConfig) { Copy-Item $appConfig (Join-Path $dist 'PowerPOS win.exe.config') -Force }

# ---------------------------------------------------------------- assets ----
$fontSrc = Join-Path $root 'assets\fonts'
if (-not (Test-Path $fontSrc)) { $fontSrc = Join-Path (Split-Path $root -Parent) 'assets\fonts' }
foreach ($font in @('Sarabun-Regular.ttf', 'Sarabun-Bold.ttf')) {
    $from = Join-Path $fontSrc $font
    if (Test-Path $from) { Copy-Item $from (Join-Path $dist 'assets\fonts') -Force }
}

# ---------------------------------------------------------------- seed ------
if (-not $SkipSeed) {
    $seedDst = Join-Path $dist 'seed'
    if (Test-Path $seedDst) { Remove-Item $seedDst -Recurse -Force }
    $seedSrc = Join-Path $root 'seed'
if (-not (Test-Path $seedSrc)) { $seedSrc = Join-Path (Split-Path $root -Parent) 'store\spice-route' }
    if (Test-Path $seedSrc) {
        New-Item -ItemType Directory -Force -Path $seedDst | Out-Null
        Get-ChildItem $seedSrc -Directory | ForEach-Object {
            $dest = Join-Path $seedDst $_.Name
            New-Item -ItemType Directory -Force -Path $dest | Out-Null
            Get-ChildItem $_.FullName -Filter *.jpg | Copy-Item -Destination $dest -Force
        }
        Write-Host "Seed copied from $seedSrc"
    }
}

# ---------------------------------------------------------------- tests -----
if ($Test) {
    $testDir = Join-Path $root 'tests'
    $testExe = Join-Path $testDir 'SelfTest.exe'
    $dataFiles = @('Db.cs','Models.cs','Json.cs','ImageParser.cs','Totals.cs','Repo.cs','AppEnv.cs','Bootstrap.cs','ImageStore.cs','ScanDisplay.cs','WebImageUploader.cs','SyncConfigFile.cs','StoreZipExporter.cs')
    $testSources = @()
    foreach ($f in $dataFiles) { $p = Join-Path $srcDir $f; if (Test-Path $p) { $testSources += $p } }
    $testSources += (Join-Path $testDir 'SelfTest.cs')
    & $csc /nologo /target:exe /platform:x64 /out:$testExe @refs @testSources
    if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
    Write-Host "Built $testExe"
}
