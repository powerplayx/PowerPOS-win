$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class UiNativeSC {
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, IntPtr extra);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
}
'@
[UiNativeSC]::SetProcessDPIAware() | Out-Null
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'dist\PowerPOS win.exe'
$data = Join-Path $root 'uitestdata'
$shots = Join-Path $root 'shots'
New-Item -ItemType Directory -Force -Path $shots | Out-Null
$env:POWERPOS_DATA_DIR = $data

function Wait-Window([string]$name, [int]$seconds, [int]$processId) {
    $deadline = (Get-Date).AddSeconds($seconds)
    $cond = New-Object System.Windows.Automation.AndCondition(
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)),
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Window)),
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $processId)))
    while ((Get-Date) -lt $deadline) {
        $found = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
        if ($found) { return $found }
        Start-Sleep -Milliseconds 250
    }
    return $null
}
function Focus-Window($element) {
    [UiNativeSC]::SetForegroundWindow([IntPtr]$element.Current.NativeWindowHandle) | Out-Null
    Start-Sleep -Milliseconds 300
}
function Find-ByName($element, [string]$name) {
    return $element.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)))
}
function Click-Rect([double]$x, [double]$y) {
    [UiNativeSC]::SetCursorPos([int]$x, [int]$y) | Out-Null
    Start-Sleep -Milliseconds 150
    [UiNativeSC]::mouse_event(2,0,0,0,[IntPtr]::Zero)
    [UiNativeSC]::mouse_event(4,0,0,0,[IntPtr]::Zero)
    Start-Sleep -Milliseconds 900
}
function Click-Element($element) {
    $rect = $element.Current.BoundingRectangle
    Click-Rect ($rect.X + $rect.Width / 2) ($rect.Y + $rect.Height / 2)
}
function Shot([string]$name) {
    $bmp = New-Object System.Drawing.Bitmap 1920,1080
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen(0,0,0,0,(New-Object System.Drawing.Size 1920,1080))
    $bmp.Save((Join-Path $shots ($name + '.png')),[System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
}
function Find-Card($main) {
    $all = $main.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($element in $all) {
        $r = $element.Current.BoundingRectangle
        if ($r.Width -ge 180 -and $r.Width -le 400 -and $r.Height -ge 230 -and $r.Height -le 460 -and $r.Y -gt 250 -and ($r.Y + $r.Height) -lt 1040) {
            return $element
        }
    }
    return $null
}
function Open-Scan($main, [int]$processId) {
    for ($attempt = 1; $attempt -le 3; $attempt++) {
        Focus-Window $main
        Start-Sleep -Milliseconds 400
        $card = Find-Card $main
        if (-not $card) { throw 'product card not found' }
        $rect = $card.Current.BoundingRectangle
        Click-Rect ($rect.X + $rect.Width / 2) ($rect.Y + $rect.Height - 30)
        $dialog = Wait-Window 'Scan product code' 4 $processId
        if ($dialog) { return $dialog }
    }
    return $null
}

Get-Process -Name 'PowerPOS win' -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 600
if (Get-Process -Name 'PowerPOS win' -ErrorAction SilentlyContinue) { throw 'an old PowerPOS instance is still running' }

$si = New-Object System.Diagnostics.ProcessStartInfo
$si.FileName = $exe; $si.UseShellExecute = $false; $si.WorkingDirectory = $root
$app = [System.Diagnostics.Process]::Start($si)

$login = Wait-Window 'PowerPOS win - Sign in' 30 $app.Id
if (-not $login) { throw 'login not found' }
Focus-Window $login
$edits = $login.FindAll([System.Windows.Automation.TreeScope]::Descendants,
    (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Edit)))
$edits[0].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('admin')
$edits[1].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('admin123')
$edits[1].SetFocus(); [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')

$main = Wait-Window 'PowerPOS win' 30 $app.Id
if (-not $main) { throw 'main not found' }
Focus-Window $main
Start-Sleep -Milliseconds 2500
Shot 'scan-register'

$scan = Open-Scan $main $app.Id
if (-not $scan) { Shot 'scan-not-open'; throw 'scan dialog not found' }
Focus-Window $scan
Start-Sleep -Milliseconds 700
Shot 'scan-barcode'

$barcodeChip = Find-ByName $scan 'Show Code 128 barcode'
$qrChip = Find-ByName $scan 'Show QR code'
if (-not $barcodeChip -or -not $qrChip) { Shot 'scan-no-chips'; throw 'scan mode chips not found' }
Click-Element $qrChip
Start-Sleep -Milliseconds 700
Shot 'scan-qr'

$done = Find-ByName $scan 'Done'
if (-not $done) { throw 'Done button not found' }
Click-Element $done
Start-Sleep -Milliseconds 700

$preference = Join-Path $data 'scan-code.txt'
if (-not (Test-Path $preference)) { throw 'scan preference was not saved' }
$saved = (Get-Content $preference -Raw).Trim()
if ($saved -ne 'qr') { throw "scan preference was not saved as qr: $saved" }
Write-Host "saved scan preference: $saved"

$scan2 = Open-Scan $main $app.Id
if (-not $scan2) { Shot 'scan-not-reopened'; throw 'scan dialog did not reopen' }
Focus-Window $scan2
Start-Sleep -Milliseconds 700
Shot 'scan-qr-persisted'

$barcodeChip = Find-ByName $scan2 'Show Code 128 barcode'
Click-Element $barcodeChip
Start-Sleep -Milliseconds 600
Shot 'scan-barcode-again'

$done2 = Find-ByName $scan2 'Done'
if ($done2) { Click-Element $done2 }
Start-Sleep -Milliseconds 400
Write-Host 'PASS: scan view switches between Code 128 and QR and remembers the choice'
Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
