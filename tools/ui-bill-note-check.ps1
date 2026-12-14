$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class UiNativeBN {
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, IntPtr extra);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
}
'@
[UiNativeBN]::SetProcessDPIAware() | Out-Null
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'dist\PowerPOS win.exe'
$data = Join-Path $root 'uitestdata'
$shots = Join-Path $root 'shots'
Get-Process -Name 'PowerPOS win' -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 600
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
    [UiNativeBN]::SetForegroundWindow([IntPtr]$element.Current.NativeWindowHandle) | Out-Null
    Start-Sleep -Milliseconds 300
}
function Activate-App([int]$processId) {
    $shell = New-Object -ComObject WScript.Shell
    for ($attempt = 0; $attempt -lt 12; $attempt++) {
        [void]$shell.AppActivate($processId)
        Start-Sleep -Milliseconds 250
        $process = Get-Process -Id $processId -ErrorAction SilentlyContinue
        if ($process -and $process.MainWindowHandle -ne 0 -and [UiNativeBN]::GetForegroundWindow() -eq $process.MainWindowHandle) {
            Start-Sleep -Milliseconds 300
            return $true
        }
    }
    return $false
}
function Find-Button($element, [string]$name) {
    $items = $element.FindAll([System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)))
    foreach ($candidate in $items) {
        $r = $candidate.Current.BoundingRectangle
        if ($r.Width -gt 60 -and $r.Height -gt 28) { return $candidate }
    }
    return $null
}
function Click-Rect([double]$x, [double]$y) {
    [UiNativeBN]::SetCursorPos([int]$x, [int]$y) | Out-Null
    Start-Sleep -Milliseconds 150
    [UiNativeBN]::mouse_event(2,0,0,0,[IntPtr]::Zero)
    [UiNativeBN]::mouse_event(4,0,0,0,[IntPtr]::Zero)
    Start-Sleep -Milliseconds 500
}
function Double-Click-Rect([double]$x, [double]$y) {
    [UiNativeBN]::SetCursorPos([int]$x, [int]$y) | Out-Null
    Start-Sleep -Milliseconds 150
    [UiNativeBN]::mouse_event(2,0,0,0,[IntPtr]::Zero)
    [UiNativeBN]::mouse_event(4,0,0,0,[IntPtr]::Zero)
    Start-Sleep -Milliseconds 90
    [UiNativeBN]::mouse_event(2,0,0,0,[IntPtr]::Zero)
    [UiNativeBN]::mouse_event(4,0,0,0,[IntPtr]::Zero)
    Start-Sleep -Milliseconds 600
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
function Add-Item($main, [int]$processId) {
    [void](Activate-App $processId)
    $card = Find-Card $main
    if (-not $card) { throw 'product card not found' }
    $r = $card.Current.BoundingRectangle
    Double-Click-Rect ($r.X + $r.Width / 2) ($r.Y + 70)
}
function Hold-Bill($main, [int]$processId, [string]$shot) {
    [void](Activate-App $processId)
    $hold = Find-Button $main 'Hold'
    if (-not $hold) { Shot 'bill-no-hold-button'; throw 'Hold button not found' }
    $hr = $hold.Current.BoundingRectangle
    Write-Host ("hold button: {0},{1} {2}x{3}" -f [int]$hr.X, [int]$hr.Y, [int]$hr.Width, [int]$hr.Height)
    Click-Element $hold
    Start-Sleep -Milliseconds 600
    $dialog = Wait-Window 'Hold this bill' 10 $processId
    if (-not $dialog) { Shot 'bill-no-hold-dialog'; throw 'hold dialog not found' }
    Focus-Window $dialog
    Start-Sleep -Milliseconds 700
    Shot $shot
    $accept = Find-Button $dialog 'Hold bill'
    if (-not $accept) { Shot 'bill-no-accept-button'; throw 'Hold bill button not found' }
    Click-Element $accept
    Start-Sleep -Milliseconds 900
}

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
Start-Sleep -Milliseconds 1500
[void](Activate-App $app.Id)
Start-Sleep -Milliseconds 2500

Add-Item $main $app.Id
Start-Sleep -Milliseconds 600
Shot 'bill-cart-note-1'
Hold-Bill $main $app.Id 'bill-hold-1'

Add-Item $main $app.Id
Start-Sleep -Milliseconds 600
Shot 'bill-cart-note-2'
Hold-Bill $main $app.Id 'bill-hold-2'

Focus-Window $main
Start-Sleep -Milliseconds 800
Shot 'bill-pending-rail'
Write-Host 'PASS: held two blank-note bills'
Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue


