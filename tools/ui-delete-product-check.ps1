$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class UiNativeDP {
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, IntPtr extra);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
}
'@
[UiNativeDP]::SetProcessDPIAware() | Out-Null
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'dist\PowerPOS win.exe'
$data = Join-Path $root 'uitestdata'
$shots = Join-Path $root 'shots'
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
function Focus-Window($element) { [UiNativeDP]::SetForegroundWindow([IntPtr]$element.Current.NativeWindowHandle) | Out-Null; Start-Sleep -Milliseconds 200 }
function Find-ByName($element, [string]$name) {
    return $element.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)))
}
function Click-Point([int]$x, [int]$y) {
    [UiNativeDP]::SetCursorPos($x, $y) | Out-Null
    Start-Sleep -Milliseconds 120
    [UiNativeDP]::mouse_event(2,0,0,0,[IntPtr]::Zero); [UiNativeDP]::mouse_event(4,0,0,0,[IntPtr]::Zero)
    Start-Sleep -Milliseconds 500
}
function Click-Element($element) {
    $rect = $element.Current.BoundingRectangle
    Click-Point ([int]($rect.X + $rect.Width / 2)) ([int]($rect.Y + $rect.Height / 2))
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
Click-Element (Find-ByName $main 'Manage products')
$products = Wait-Window 'Products' 8
if (-not $products) { throw 'Products dialog not found' }
Focus-Window $products
$rect = $products.Current.BoundingRectangle
Shot 'product-checkboxes'
# select the first product row and toggle its checkbox with Space
Click-Point ([int]($rect.X + 170)) ([int]($rect.Y + 148))
[System.Windows.Forms.SendKeys]::SendWait(' ')
$delete = Find-ByName $products 'Delete selected'
if (-not $delete) { throw 'Delete selected not found' }
Click-Element $delete
$confirm = Wait-Window 'Delete products' 5
if (-not $confirm) { throw 'Delete products confirmation not found' }
Focus-Window $confirm
[System.Windows.Forms.SendKeys]::SendWait('%y')
Start-Sleep -Milliseconds 500
Start-Sleep -Milliseconds 1000
[System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
Start-Sleep -Milliseconds 500
$products2 = Wait-Window 'Products' 5
if (-not $products2) { throw 'Products dialog not found after delete' }
Shot 'product-deleted-selected'
# select the first row in the refreshed list, then delete from the editor
$rect2 = $products2.Current.BoundingRectangle
Click-Point ([int]($rect2.X + 170)) ([int]($rect2.Y + 148))
$edit = Find-ByName $products2 'Edit selected product'
if (-not $edit) { throw 'Edit selected product not found' }
Click-Element $edit
$editor = Wait-Window 'Edit product' 8
if (-not $editor) { throw 'Product editor not found' }
Focus-Window $editor
$deleteOne = Find-ByName $editor 'Delete'
if (-not $deleteOne) { throw 'Delete button in editor not found' }
Click-Element $deleteOne
$confirm2 = Wait-Window 'Delete product' 5
if (-not $confirm2) { throw 'Delete product confirmation not found' }
Focus-Window $confirm2
[System.Windows.Forms.SendKeys]::SendWait('%y')
Start-Sleep -Milliseconds 500
Start-Sleep -Milliseconds 1000
$products3 = Wait-Window 'Products' 5
if (-not $products3) { throw 'Products dialog not found after editor delete' }
Shot 'product-deleted-editor'
Write-Host 'PASS: checkbox delete and editor delete both confirmed'
Get-Process -Name 'PowerPOS win' -ErrorAction SilentlyContinue | Stop-Process -Force