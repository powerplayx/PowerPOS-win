$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class UiNativePE {
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, IntPtr extra);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
}
'@
[UiNativePE]::SetProcessDPIAware() | Out-Null
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'dist\PowerPOS win.exe'
$data = Join-Path $root 'uitestdata'
$shots = Join-Path $root 'shots'
New-Item -ItemType Directory -Force -Path $shots | Out-Null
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
    [UiNativePE]::SetForegroundWindow([IntPtr]$element.Current.NativeWindowHandle) | Out-Null
    Start-Sleep -Milliseconds 250
}
function Find-ByName($element, [string]$name) {
    return $element.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)))
}
function Click-Element($element) {
    $rect = $element.Current.BoundingRectangle
    [UiNativePE]::SetCursorPos([int]($rect.X + $rect.Width / 2), [int]($rect.Y + $rect.Height / 2)) | Out-Null
    Start-Sleep -Milliseconds 120
    [UiNativePE]::mouse_event(2,0,0,0,[IntPtr]::Zero)
    [UiNativePE]::mouse_event(4,0,0,0,[IntPtr]::Zero)
    Start-Sleep -Milliseconds 600
}
function Shot([string]$name) {
    $bmp = New-Object System.Drawing.Bitmap 1920,1080
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen(0,0,0,0,(New-Object System.Drawing.Size 1920,1080))
    $bmp.Save((Join-Path $shots ($name + '.png')),[System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
}

Get-Process -Name 'PowerPOS win' -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 400
$si = New-Object System.Diagnostics.ProcessStartInfo
$si.FileName = $exe; $si.UseShellExecute = $false; $si.WorkingDirectory = $root
$app = [System.Diagnostics.Process]::Start($si)

$login = Wait-Window 'PowerPOS win - Sign in' 20
if (-not $login) { throw 'login not found' }
Focus-Window $login
$edits = $login.FindAll([System.Windows.Automation.TreeScope]::Descendants,
    (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Edit)))
$edits[0].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('admin')
$edits[1].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('admin123')
$edits[1].SetFocus(); [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')

$main = Wait-Window 'PowerPOS win' 20
if (-not $main) { throw 'main not found' }
Focus-Window $main
Start-Sleep -Milliseconds 800
$manage = Find-ByName $main 'Manage products'
if (-not $manage) { Shot 'product-no-manage'; throw 'Manage products button not found' }
Click-Element $manage
$products = Wait-Window 'Products' 8
if (-not $products) { throw 'Products dialog not found' }
Focus-Window $products
Shot 'product-manager'
$rect = $products.Current.BoundingRectangle
[UiNativePE]::SetCursorPos([int]($rect.X + 90), [int]($rect.Y + 160)) | Out-Null
Start-Sleep -Milliseconds 200
[UiNativePE]::mouse_event(2,0,0,0,[IntPtr]::Zero); [UiNativePE]::mouse_event(4,0,0,0,[IntPtr]::Zero)
Start-Sleep -Milliseconds 400
$edit = Find-ByName $products 'Edit selected product'
if (-not $edit) { throw 'Edit selected product button not found' }
Click-Element $edit
$editor = Wait-Window 'Edit product' 8
if (-not $editor) { throw 'Product editor not found' }
Focus-Window $editor
Shot 'product-editor'
$fields = $editor.FindAll([System.Windows.Automation.TreeScope]::Descendants,
    (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Edit)))
if ($fields.Count -lt 9) { throw "editor fields not found: $($fields.Count)" }
$fields[3].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('7')
$fields[5].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('99.00')
$save = Find-ByName $editor 'Save changes'
if (-not $save) { throw 'Save changes not found' }
Click-Element $save
Start-Sleep -Milliseconds 1000
$products2 = Wait-Window 'Products' 5
if (-not $products2) { throw 'Products dialog did not remain open' }
Shot 'product-manager-saved'
$close = Find-ByName $products2 'Close'
if ($close) { Click-Element $close }
Start-Sleep -Milliseconds 500
Focus-Window $main
Shot 'product-edited-register'
Write-Host 'PASS: product manager opened, product edited and saved'
Get-Process -Name 'PowerPOS win' -ErrorAction SilentlyContinue | Stop-Process -Force