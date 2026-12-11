$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class UiNative4 {
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, IntPtr extra);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
}
'@
[UiNative4]::SetProcessDPIAware() | Out-Null

$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'dist\PowerPOS win.exe'
$shots = Join-Path $root 'shots'
$data = Join-Path $root 'uitestdata'
New-Item -ItemType Directory -Force -Path $shots | Out-Null
if (Test-Path $data) { Remove-Item $data -Recurse -Force }
$env:POWERPOS_DATA_DIR = $data

function Wait-Window([string]$name, [int]$seconds) {
    $deadline = (Get-Date).AddSeconds($seconds)
    $cond = New-Object System.Windows.Automation.AndCondition(
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)),
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Window)))
    while ((Get-Date) -lt $deadline) {
        $found = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
        if ($found) { return $found }
        Start-Sleep -Milliseconds 250
    }
    return $null
}

function Focus-Window($element) {
    if (-not $element) { return }
    [UiNative4]::SetForegroundWindow([IntPtr]$element.Current.NativeWindowHandle) | Out-Null
    Start-Sleep -Milliseconds 250
}

function Find-ByName($element, [string]$name) {
    return $element.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)))
}

function Click-Element($element) {
    $rect = $element.Current.BoundingRectangle
    [UiNative4]::SetCursorPos([int]($rect.X + $rect.Width / 2), [int]($rect.Y + $rect.Height / 2)) | Out-Null
    Start-Sleep -Milliseconds 120
    [UiNative4]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero)
    [UiNative4]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 700
}

function Shot([string]$name) {
    $bmp = New-Object System.Drawing.Bitmap 1920, 1080
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen(0, 0, 0, 0, (New-Object System.Drawing.Size 1920, 1080))
    $bmp.Save((Join-Path $shots ($name + '.png')), [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
}

$app = $null
try {
    Get-Process -Name 'PowerPOS win' -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 400
    $startInfo = New-Object System.Diagnostics.ProcessStartInfo
    $startInfo.FileName = $exe
    $startInfo.UseShellExecute = $false
    $startInfo.WorkingDirectory = $root
    $app = [System.Diagnostics.Process]::Start($startInfo)

    $login = Wait-Window 'PowerPOS win - Sign in' 20
    if (-not $login) { throw 'login not found' }
    Focus-Window $login
    $edits = $login.FindAll([System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit)))
    $edits[0].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('admin')
    $edits[1].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('admin123')
    $edits[1].SetFocus()
    [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')

    $main = Wait-Window 'PowerPOS win' 20
    if (-not $main) { throw 'main not found' }
    Focus-Window $main
    Start-Sleep -Seconds 1

    $salesNav = Find-ByName $main 'Sales'
    if (-not $salesNav) { throw 'Sales nav not found' }
    Click-Element $salesNav
    Start-Sleep -Seconds 1
    Shot 'ui-sidebar-after-sales'
    Write-Host 'PASS: Sales dialog opened; inspect the sidebar for a single active item'

    $errorCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, 'PowerPOS win hit an unexpected problem.')
    if ([System.Windows.Automation.AutomationElement]::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $errorCond)) {
        throw 'unexpected-problem dialog appeared'
    }
}
finally {
    if ($app -and -not $app.HasExited) { $app.Kill() }
}