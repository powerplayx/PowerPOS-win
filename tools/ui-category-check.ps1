$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class UiNativeCG {
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, IntPtr extra);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
}
'@
[UiNativeCG]::SetProcessDPIAware() | Out-Null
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
function Focus-Window($element) { [UiNativeCG]::SetForegroundWindow([IntPtr]$element.Current.NativeWindowHandle) | Out-Null; Start-Sleep -Milliseconds 250 }
function Find-ByName($element, [string]$name) {
    return $element.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)))
}
function Click-Element($element) {
    $rect = $element.Current.BoundingRectangle
    [UiNativeCG]::SetCursorPos([int]($rect.X + $rect.Width / 2), [int]($rect.Y + $rect.Height / 2)) | Out-Null
    Start-Sleep -Milliseconds 120
    [UiNativeCG]::mouse_event(2,0,0,0,[IntPtr]::Zero); [UiNativeCG]::mouse_event(4,0,0,0,[IntPtr]::Zero)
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
Start-Sleep -Milliseconds 700
$categories = Find-ByName $main 'Categories'
if (-not $categories) { Shot 'category-no-menu'; throw 'Categories menu not found' }
Click-Element $categories
$manager = Wait-Window 'Product categories' 8
if (-not $manager) { throw 'Category manager not found' }
Focus-Window $manager
Shot 'categories-list'
$add = Find-ByName $manager 'Add category'
if (-not $add) { throw 'Add category button not found' }
Click-Element $add
$editor = Wait-Window 'New category' 8
if (-not $editor) { throw 'Category editor not found' }
Focus-Window $editor
$nameEdit = $editor.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
    (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Edit)))
$nameEdit.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('Test Category')
Shot 'category-editor'
$save = Find-ByName $editor 'Save category'
if (-not $save) { throw 'Save category not found' }
Click-Element $save
Start-Sleep -Milliseconds 800
$manager2 = Wait-Window 'Product categories' 5
if (-not $manager2) { throw 'Category manager did not remain open' }
Shot 'categories-saved'
Write-Host 'PASS: Categories menu opened and category added'
Get-Process -Name 'PowerPOS win' -ErrorAction SilentlyContinue | Stop-Process -Force