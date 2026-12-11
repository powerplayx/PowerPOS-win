param(
    [switch]$SkipHold,
    [switch]$KeepOpen
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class UiNative {
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, IntPtr extra);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
}
'@
[UiNative]::SetProcessDPIAware() | Out-Null

$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'dist\PowerPOS win.exe'
$shots = Join-Path $root 'shots'
$data = Join-Path $root 'uitestdata'
$logPath = Join-Path $root 'smoke.log'
New-Item -ItemType Directory -Force -Path $shots | Out-Null
if (Test-Path $data) { Remove-Item $data -Recurse -Force }
if (Test-Path $logPath) { Remove-Item $logPath -Force }
$env:POWERPOS_DATA_DIR = $data

function Log([string]$message) {
    Write-Host $message
    Add-Content -Path $logPath -Value ((Get-Date).ToString('HH:mm:ss') + '  ' + $message)
}

function Wait-Window([string]$name, [int]$seconds) {
    $deadline = (Get-Date).AddSeconds($seconds)
    $nameCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)
    $typeCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Window)
    $cond = New-Object System.Windows.Automation.AndCondition($nameCond, $typeCond)
    while ((Get-Date) -lt $deadline) {
        $found = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
        if ($found) { return $found }
        Start-Sleep -Milliseconds 300
    }
    return $null
}

function Focus-Window($element) {
    if (-not $element) { return }
    $handle = [IntPtr]$element.Current.NativeWindowHandle
    [UiNative]::SetForegroundWindow($handle) | Out-Null
    Start-Sleep -Milliseconds 250
}

function Get-Descendants($element, $controlType) {
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, $controlType)
    return $element.FindAll([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

function Shot([string]$name) {
    $bmp = New-Object System.Drawing.Bitmap 1920, 1080
    $graphics = [System.Drawing.Graphics]::FromImage($bmp)
    $graphics.CopyFromScreen(0, 0, 0, 0, (New-Object System.Drawing.Size 1920, 1080))
    $bmp.Save((Join-Path $shots ($name + '.png')), [System.Drawing.Imaging.ImageFormat]::Png)
    $graphics.Dispose()
    $bmp.Dispose()
    Log ("shot: " + $name)
}

function Click-Element($element) {
    $rect = $element.Current.BoundingRectangle
    if ($rect.Width -le 0) { throw "Element has no bounds" }
    $x = [int]($rect.X + $rect.Width / 2)
    $y = [int]($rect.Y + $rect.Height / 2)
    [UiNative]::SetCursorPos($x, $y) | Out-Null
    Start-Sleep -Milliseconds 120
    [UiNative]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero)
    [UiNative]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 400
}

function Set-EditValue($element, [string]$value) {
    $pattern = $element.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern)
    $pattern.SetValue($value)
}

function Find-ByName($element, [string]$elementName) {
    $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $elementName)
    return $element.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

$app = $null
$mainRectY = 0
try {
    Log "smoke test starting"
    Get-Process -Name 'PowerPOS win' -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 400
    $startInfo = New-Object System.Diagnostics.ProcessStartInfo
    $startInfo.FileName = $exe
    $startInfo.UseShellExecute = $false
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    $startInfo.WorkingDirectory = $root
    $app = [System.Diagnostics.Process]::Start($startInfo)
    Log ("app started pid=" + $app.Id)

    $login = Wait-Window 'PowerPOS win - Sign in' 20
    if (-not $login) { Shot 'ui-00-nologin'; throw "Login window not found" }
    Focus-Window $login
    $edits = Get-Descendants $login ([System.Windows.Automation.ControlType]::Edit)
    Log ("login edits: " + $edits.Count)
    if ($edits.Count -lt 2) { throw "Expected two login fields" }
    Set-EditValue $edits[0] 'admin'
    Set-EditValue $edits[1] 'admin123'
    $edits[1].SetFocus()
    Start-Sleep -Milliseconds 300
    [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')

    $main = Wait-Window 'PowerPOS win' 20
    if (-not $main) { Shot 'ui-01-nomain'; throw "Main window not found" }
    Focus-Window $main
    $mainRectY = $main.Current.BoundingRectangle.Y
    Start-Sleep -Milliseconds 900
    Shot 'ui-01-register'

    $edits = Get-Descendants $main ([System.Windows.Automation.ControlType]::Edit)
    Log ("main edits after login: " + $edits.Count)
    $search = $null
    foreach ($edit in $edits) {
        $rect = $edit.Current.BoundingRectangle
        if ($rect.Y -gt 100 -and $rect.Y -lt 420 -and $rect.Width -gt 300) { $search = $edit; break }
    }
    if (-not $search) { $search = $edits[0] }
    $search.SetFocus()
    Start-Sleep -Milliseconds 300
    [System.Windows.Forms.SendKeys]::SendWait('0029{ENTER}')
    Start-Sleep -Milliseconds 500
    [System.Windows.Forms.SendKeys]::SendWait('0030{ENTER}')
    Start-Sleep -Milliseconds 500
    [System.Windows.Forms.SendKeys]::SendWait('0031{ENTER}')
    Start-Sleep -Milliseconds 900
    Shot 'ui-02-cart'

    if (-not $SkipHold) {
        [System.Windows.Forms.SendKeys]::SendWait('{F4}')
        $hold = Wait-Window 'Hold this bill' 10
        if (-not $hold) { Shot 'ui-03-nohold'; throw "Hold dialog not found" }
        Focus-Window $hold
        Shot 'ui-03-hold-dialog'
        $holdEdits = Get-Descendants $hold ([System.Windows.Automation.ControlType]::Edit)
        Log ("hold edits: " + $holdEdits.Count)
        Set-EditValue $holdEdits[0] 'Table 5 - Somchai'
        $holdEdits[0].SetFocus()
        Start-Sleep -Milliseconds 300
        [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
        Start-Sleep -Seconds 2
        Focus-Window $main
        Shot 'ui-04-held-rail'

        [System.Windows.Forms.SendKeys]::SendWait('{F9}')
        $pending = Wait-Window 'Pending bills' 10
        if (-not $pending) { Shot 'ui-05-nopending'; throw "Pending dialog not found" }
        Focus-Window $pending
        Shot 'ui-05-pending-dialog'
        $resume = Find-ByName $pending 'Resume'
        if ($resume) { Click-Element $resume } else { Log "Resume button not found via UIA" }
        Start-Sleep -Seconds 2
        Focus-Window $main
        Shot 'ui-06-resumed'
        $cartEdits = Get-Descendants $main ([System.Windows.Automation.ControlType]::Edit)
        foreach ($edit in $cartEdits) {
            $rect = $edit.Current.BoundingRectangle
            if ($rect.Y -gt ($mainRectY + 600)) {
                Set-EditValue $edit '10.00'
                Log "discount set on edit at y=$($rect.Y)"
                break
            }
        }
        Start-Sleep -Milliseconds 700
        Shot 'ui-06b-discount'
    }

    [System.Windows.Forms.SendKeys]::SendWait('{F8}')
    $checkout = Wait-Window 'Take payment' 10
    if (-not $checkout) { Shot 'ui-07-nocheckout'; throw "Checkout dialog not found" }
    Focus-Window $checkout
    Shot 'ui-07-checkout'
    [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')

    $receipt = Wait-Window 'Receipt' 12
    if ($receipt) {
        Focus-Window $receipt
        Start-Sleep -Milliseconds 700
        Shot 'ui-08-receipt'
        [System.Windows.Forms.SendKeys]::SendWait('{ESC}')
    } else {
        Shot 'ui-08-noreceipt'
        Log "Receipt window not found"
    }
    Start-Sleep -Seconds 2
    Focus-Window $main
    Shot 'ui-09-after-sale'

    $mainRect = $main.Current.BoundingRectangle
    function Click-Nav([double]$offsetY) {
        [UiNative]::SetCursorPos([int]($mainRect.X + 120), [int]($mainRect.Y + $offsetY)) | Out-Null
        Start-Sleep -Milliseconds 150
        [UiNative]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero)
        [UiNative]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero)
        Start-Sleep -Milliseconds 600
    }

    Click-Nav 212
    $import = Wait-Window 'Import product photos' 8
    if ($import) {
        Focus-Window $import
        Shot 'ui-10-import'
        $addFiles = Find-ByName $import 'Add JPG files'
        if ($addFiles) {
            Click-Element $addFiles
            $fileDialog = Wait-Window 'Choose product photos' 8
            if ($fileDialog) {
                $fileEditCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, '1148')
                $fileEdit = $fileDialog.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $fileEditCond)
                if ($fileEdit) {
                    $sample = Join-Path (Split-Path $root -Parent) 'store\spice-route\drinks\885100100009_Thai Iced Tea_42_glass_45.00_50.00_55.00.jpg'
                    Set-EditValue $fileEdit ('"' + $sample + '"')
                    Start-Sleep -Milliseconds 400
                    $openButton = Find-ByName $fileDialog 'Open'
                    if ($openButton) { Click-Element $openButton }
                } else { Log "file name edit not found" }
            } else { Log "file picker not found" }
            Start-Sleep -Seconds 1
            Focus-Window $import
            Shot 'ui-11-import-files'
            $importButton = Find-ByName $import 'Import'
            if ($importButton) {
                Click-Element $importButton
                Start-Sleep -Seconds 2
                Focus-Window $import
                Shot 'ui-12-import-done'
            }
        } else { Log "Add JPG files button not found" }
        $closeImport = Find-ByName $import 'Close'
        if ($closeImport) { Click-Element $closeImport } else { [System.Windows.Forms.SendKeys]::SendWait('{ESC}') }
        Start-Sleep -Seconds 1
        if (Wait-Window 'Import product photos' 1) { Log "import dialog still open"; Shot 'ui-12b-import-stuck' }
    } else { Log "Import dialog not found"; Shot 'ui-10-noimport' }
    Start-Sleep -Milliseconds 700

    Focus-Window $main
    Start-Sleep -Milliseconds 500
    Click-Nav 260
    $sales = Wait-Window 'Sales' 8
    if ($sales) {
        Focus-Window $sales
        Shot 'ui-13-sales'
        $closeSales = Find-ByName $sales 'Close'
        if ($closeSales) { Click-Element $closeSales } else { [System.Windows.Forms.SendKeys]::SendWait('{ESC}') }
    } else { Log "Sales dialog not found"; Shot 'ui-13-nosales' }
    Start-Sleep -Milliseconds 900

    Focus-Window $main
    Start-Sleep -Milliseconds 500
    Click-Nav 356
    $settings = Wait-Window 'Shop settings' 8
    if ($settings) {
        Focus-Window $settings
        Shot 'ui-14-settings'
        $cancelSettings = Find-ByName $settings 'Cancel'
        if ($cancelSettings) { Click-Element $cancelSettings } else { [System.Windows.Forms.SendKeys]::SendWait('{ESC}') }
    } else { Log "Settings dialog not found"; Shot 'ui-14-nosettings' }
    Start-Sleep -Milliseconds 700

    Log "UI smoke test finished"
}
catch {
    Log ("SMOKE ERROR: " + $_.Exception.Message)
    Shot 'ui-99-error'
}
finally {
    if (-not $KeepOpen) {
        Start-Sleep -Milliseconds 500
        Get-Process -Name 'PowerPOS win' -ErrorAction SilentlyContinue | Stop-Process -Force
    }
}
