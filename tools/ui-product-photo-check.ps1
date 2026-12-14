$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class UiNativePP {
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, IntPtr extra);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
}
'@
[UiNativePP]::SetProcessDPIAware() | Out-Null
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
    [UiNativePP]::SetForegroundWindow([IntPtr]$element.Current.NativeWindowHandle) | Out-Null
    Start-Sleep -Milliseconds 250
}
function Find-ByName($element, [string]$name) {
    return $element.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)))
}
function Click-Element($element) {
    $rect = $element.Current.BoundingRectangle
    [UiNativePP]::SetCursorPos([int]($rect.X + $rect.Width / 2), [int]($rect.Y + $rect.Height / 2)) | Out-Null
    Start-Sleep -Milliseconds 120
    [UiNativePP]::mouse_event(2,0,0,0,[IntPtr]::Zero)
    [UiNativePP]::mouse_event(4,0,0,0,[IntPtr]::Zero)
    Start-Sleep -Milliseconds 700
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

$login = Wait-Window 'PowerPOS win - Sign in' 30
if (-not $login) { throw 'login not found' }
Focus-Window $login
$edits = $login.FindAll([System.Windows.Automation.TreeScope]::Descendants,
    (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Edit)))
$edits[0].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('admin')
$edits[1].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('admin123')
$edits[1].SetFocus(); [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')

$main = Wait-Window 'PowerPOS win' 30
if (-not $main) { throw 'main not found' }
Focus-Window $main
Start-Sleep -Milliseconds 1000
$manage = Find-ByName $main 'Manage products'
if (-not $manage) { Shot 'photo-no-manage'; throw 'Manage products button not found' }
Click-Element $manage
$products = Wait-Window 'Products' 10
if (-not $products) { throw 'Products dialog not found' }
Focus-Window $products
Start-Sleep -Milliseconds 500
$rect = $products.Current.BoundingRectangle
[UiNativePP]::SetCursorPos([int]($rect.X + 120), [int]($rect.Y + 200)) | Out-Null
Start-Sleep -Milliseconds 200
[UiNativePP]::mouse_event(2,0,0,0,[IntPtr]::Zero); [UiNativePP]::mouse_event(4,0,0,0,[IntPtr]::Zero)
Start-Sleep -Milliseconds 500
$edit = Find-ByName $products 'Edit selected product'
if (-not $edit) { throw 'Edit selected product button not found' }
Click-Element $edit
$editor = Wait-Window 'Edit product' 15
if (-not $editor) { Shot 'photo-no-editor'; throw 'Product editor not found' }
Focus-Window $editor
Start-Sleep -Milliseconds 700
Shot 'photo-editor-before'

$replace = Find-ByName $editor 'Replace photo'
if (-not $replace) { $replace = Find-ByName $editor 'Upload photo' }
if (-not $replace) { Shot 'photo-no-button'; throw 'photo upload button not found' }
Click-Element $replace

$fileDialog = Wait-Window 'Choose product photo' 10
if (-not $fileDialog) { Shot 'photo-no-file-dialog'; throw 'file dialog not found' }
Focus-Window $fileDialog
Start-Sleep -Milliseconds 800
$idCond = New-Object System.Windows.Automation.AndCondition(
    (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, '1148')),
    (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Edit)))
$field = $fileDialog.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $idCond)
if (-not $field) { Shot 'photo-no-file-field'; throw 'file name field not found' }
$source = Join-Path $root 'seed\drinks\885100100010_Fresh Lime Soda_46_glass_39.00_45.00_49.00.jpg'
if (-not (Test-Path $source)) { $source = (Get-ChildItem (Join-Path $root 'seed') -Recurse -Filter *.jpg | Select-Object -First 1).FullName }
Write-Host "using photo $source"
$field.SetFocus()
Start-Sleep -Milliseconds 200
[System.Windows.Forms.SendKeys]::SendWait('^a')
Start-Sleep -Milliseconds 200
[System.Windows.Forms.SendKeys]::SendWait($source)
Start-Sleep -Milliseconds 400
[System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
Start-Sleep -Milliseconds 1500
$editor = Wait-Window 'Edit product' 10
if (-not $editor) { Shot 'photo-editor-lost'; throw 'editor lost after file dialog' }
Focus-Window $editor
Start-Sleep -Milliseconds 700
Shot 'photo-editor-after-upload'

$save = Find-ByName $editor 'Save changes'
if (-not $save) { throw 'Save changes not found' }
$editCond2 = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Edit)
$descField = $editor.FindAll([System.Windows.Automation.TreeScope]::Descendants, $editCond2)[0]
$desc = $descField.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value
Write-Host "edited product: $desc"
Click-Element $save
Start-Sleep -Milliseconds 1500
$products2 = Wait-Window 'Products' 8
if (-not $products2) { Shot 'photo-save-failed'; throw 'Products dialog did not remain open after save' }
Focus-Window $products2
Start-Sleep -Milliseconds 500
$nameCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $desc)
$target = $products2.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $nameCond)
if (-not $target) {
    $items = $products2.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($item in $items) {
        if ($item.Current.Name -like ($desc + '*')) { $target = $item; break }
    }
}
if (-not $target) { Shot 'photo-row-missing'; throw "product row not found: $desc" }
Click-Element $target
Start-Sleep -Milliseconds 400
$edit2 = Find-ByName $products2 'Edit selected product'
Click-Element $edit2
$editor2 = Wait-Window 'Edit product' 15
if (-not $editor2) { throw 'editor did not reopen' }
Focus-Window $editor2
Start-Sleep -Milliseconds 700
Shot 'photo-editor-saved'

$cancel = Find-ByName $editor2 'Cancel'
$remove = Find-ByName $editor2 'Remove photo'
if ($remove) {
    Click-Element $remove
    $confirm = Wait-Window 'Remove photo' 8
    if (-not $confirm) { Shot 'photo-no-confirm'; throw 'remove confirmation not found' }
    Focus-Window $confirm
    $yes = Find-ByName $confirm 'Yes'
    if ($yes) { Click-Element $yes } else { [System.Windows.Forms.SendKeys]::SendWait('y') }
    Start-Sleep -Milliseconds 700
    $editor2 = Wait-Window 'Edit product' 10
    if (-not $editor2) { throw 'editor lost after removing photo' }
    Focus-Window $editor2
    Start-Sleep -Milliseconds 500
    Shot 'photo-editor-removed-pending'
    $save2 = Find-ByName $editor2 'Save changes'
    Click-Element $save2
    Start-Sleep -Milliseconds 1500
    $products3 = Wait-Window 'Products' 8
    if (-not $products3) { Shot 'photo-remove-save-failed'; throw 'Products dialog closed after removing photo' }
    Focus-Window $products3
    Start-Sleep -Milliseconds 400
    $target2 = $products3.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $nameCond)
    if (-not $target2) {
        $items = $products3.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
        foreach ($item in $items) { if ($item.Current.Name -like ($desc + '*')) { $target2 = $item; break } }
    }
    if ($target2) { Click-Element $target2 }
    Start-Sleep -Milliseconds 300
    $edit3 = Find-ByName $products3 'Edit selected product'
    if ($edit3) { Click-Element $edit3 }
    $editor3 = Wait-Window 'Edit product' 12
    if (-not $editor3) { throw 'editor did not reopen after photo removal' }
    Focus-Window $editor3
    Start-Sleep -Milliseconds 600
    Shot 'photo-editor-removed'
    $cancel = Find-ByName $editor3 'Cancel'
    if ($cancel) { Click-Element $cancel }
    Start-Sleep -Milliseconds 400
    [System.Windows.Forms.SendKeys]::SendWait('{RIGHT}{ENTER}')
    Start-Sleep -Milliseconds 600
    $products3 = Wait-Window 'Products' 5
    $close = Find-ByName $products3 'Close'
    if ($close) { Click-Element $close }
    Start-Sleep -Milliseconds 500
    Write-Host 'PASS: product photo upload, replace and remove exercised'
    Get-Process -Name 'PowerPOS win' -ErrorAction SilentlyContinue | Stop-Process -Force
    return
}
if ($cancel) { Click-Element $cancel }
Start-Sleep -Milliseconds 400
[System.Windows.Forms.SendKeys]::SendWait('{RIGHT}{ENTER}')
Start-Sleep -Milliseconds 700
$close = Find-ByName $products2 'Close'
if ($close) { Click-Element $close }
Start-Sleep -Milliseconds 500
Write-Host 'PASS: product photo upload and replace exercised'
Get-Process -Name 'PowerPOS win' -ErrorAction SilentlyContinue | Stop-Process -Force

