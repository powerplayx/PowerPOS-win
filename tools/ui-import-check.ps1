$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class UiNative2 {
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, IntPtr extra);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
}
'@
[UiNative2]::SetProcessDPIAware() | Out-Null

$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'dist\PowerPOS win.exe'
$shots = Join-Path $root 'shots'
$data = Join-Path $root 'uitestdata'
New-Item -ItemType Directory -Force -Path $shots | Out-Null
if (Test-Path $data) { Remove-Item $data -Recurse -Force }
$env:POWERPOS_DATA_DIR = $data

function Wait-Window([string]$name, [int]$seconds) {
    $deadline = (Get-Date).AddSeconds($seconds)
    $nameCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)
    $typeCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Window)
    $cond = New-Object System.Windows.Automation.AndCondition($nameCond, $typeCond)
    while ((Get-Date) -lt $deadline) {
        $found = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
        if ($found) { return $found }
        Start-Sleep -Milliseconds 250
    }
    return $null
}

function Focus-Window($element) {
    if (-not $element) { return }
    [UiNative2]::SetForegroundWindow([IntPtr]$element.Current.NativeWindowHandle) | Out-Null
    Start-Sleep -Milliseconds 250
}

function Find-ByName($element, [string]$name) {
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)
    return $element.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

function Click-Element($element) {
    $rect = $element.Current.BoundingRectangle
    $x = [int]($rect.X + $rect.Width / 2)
    $y = [int]($rect.Y + $rect.Height / 2)
    [UiNative2]::SetCursorPos($x, $y) | Out-Null
    Start-Sleep -Milliseconds 120
    [UiNative2]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero)
    [UiNative2]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 500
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
    $edits = $login.FindAll([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit)))
    if ($edits.Count -lt 2) { throw 'login fields not found' }
    $edits[0].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('admin')
    $edits[1].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('admin123')
    $edits[1].SetFocus()
    [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')

    $main = Wait-Window 'PowerPOS win' 20
    if (-not $main) { throw 'main not found' }
    Focus-Window $main
    Start-Sleep -Seconds 1
    $mainRect = $main.Current.BoundingRectangle

    [UiNative2]::SetCursorPos([int]($mainRect.X + 120), [int]($mainRect.Y + 212)) | Out-Null
    Start-Sleep -Milliseconds 150
    [UiNative2]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero)
    [UiNative2]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 800

    $import = Wait-Window 'Import product photos' 8
    if (-not $import) { throw 'import dialog not found' }
    Focus-Window $import
    Start-Sleep -Milliseconds 500

    $category = Find-ByName $import 'Category'
    if (-not $category) { throw 'Category dropdown not found' }
    Click-Element $category
    Start-Sleep -Milliseconds 700
    Shot 'ui-import-menu-open'

    $menuItemCond = New-Object System.Windows.Automation.AndCondition(
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, 'Dish')),
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::MenuItem)))
    $menuItem = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $menuItemCond)
    if (-not $menuItem) {
        Shot 'ui-import-menu-missing'
        throw 'Dish menu item not found'
    }
    Click-Element $menuItem
    Start-Sleep -Seconds 1
    Shot 'ui-import-after-select'

    $errorCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, 'Cannot access a disposed object.')
    $errorText = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $errorCond)
    if ($errorText) {
        Shot 'ui-import-disposed-error'
        throw 'Disposed-object error still appears'
    }
    $unexpected = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, 'PowerPOS win hit an unexpected problem.')))
    if ($unexpected) {
        Shot 'ui-import-unexpected'
        throw 'Unexpected-problem dialog still appears'
    }
    Write-Host 'PASS: category selection completed without an error dialog'
}
finally {
    if ($app -and -not $app.HasExited) { $app.Kill() }
}