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
    if (-not $element) { return }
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
    Start-Sleep -Milliseconds 600
}
function Shot([string]$name) {
    $bmp = New-Object System.Drawing.Bitmap 1920,1080
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen(0,0,0,0,(New-Object System.Drawing.Size 1920,1080))
    $bmp.Save((Join-Path $shots ($name + '.png')),[System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
}

$app = $null
try {
    Get-Process -Name 'PowerPOS win' -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 400
    $si = New-Object System.Diagnostics.ProcessStartInfo
    $si.FileName = $exe
    $si.UseShellExecute = $false
    $si.WorkingDirectory = $root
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
    $rect = $main.Current.BoundingRectangle
    [UiNativePP]::SetCursorPos([int]($rect.X + 120), [int]($rect.Y + 356)) | Out-Null
    Start-Sleep -Milliseconds 150
    [UiNativePP]::mouse_event(2,0,0,0,[IntPtr]::Zero); [UiNativePP]::mouse_event(4,0,0,0,[IntPtr]::Zero)
    Start-Sleep -Milliseconds 700

    $settings = Wait-Window 'Shop settings' 8
    if (-not $settings) { throw 'settings not found' }
    Focus-Window $settings
    $promptButton = Find-ByName $settings 'PromptPay settings'
    if (-not $promptButton) { Shot 'pp-no-button'; throw 'PromptPay settings button not found' }
    Click-Element $promptButton
    $pp = Wait-Window 'PromptPay settings' 8
    if (-not $pp) { throw 'PromptPay dialog not found' }
    Focus-Window $pp
    $ppEdits = $pp.FindAll([System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Edit)))
    if ($ppEdits.Count -lt 2) { throw 'PromptPay edits not found' }
    $ppEdits[0].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('0812345678')
    $ppEdits[1].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('PowerPOS Shop')
    $save = Find-ByName $pp 'Save PromptPay'
    if (-not $save) { throw 'Save PromptPay not found' }
    Click-Element $save
    Start-Sleep -Milliseconds 700

    $upload = Find-ByName $settings 'Upload logo'
    if (-not $upload) { Shot 'logo-no-button'; throw 'Upload logo not found' }
    Click-Element $upload
    $fileDialog = Wait-Window 'Choose shop logo' 8
    if (-not $fileDialog) { throw 'logo file picker not found' }
    $fileEditCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty, '1148')
    $fileEdit = $fileDialog.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $fileEditCond)
    if (-not $fileEdit) { throw 'logo file name edit not found' }
    $logoPath = Join-Path $root 'tests\shop-logo.png'
    $fileEdit.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('"' + $logoPath + '"')
    $open = Find-ByName $fileDialog 'Open'
    if (-not $open) { throw 'logo Open button not found' }
    Click-Element $open
    Start-Sleep -Milliseconds 800
    Focus-Window $settings

    $saveSettings = Find-ByName $settings 'Save settings'
    if (-not $saveSettings) { throw 'Save settings not found' }
    Click-Element $saveSettings
    Start-Sleep -Milliseconds 700
    Focus-Window $main
    Start-Sleep -Milliseconds 500

    $search = $main.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Edit)))
    $search.SetFocus(); [System.Windows.Forms.SendKeys]::SendWait('0029{ENTER}')
    Start-Sleep -Milliseconds 500
    $printBill = Find-ByName $main 'Print bill'
    if (-not $printBill) { Shot 'presale-no-button'; throw 'Print bill button not found' }
    Shot 'presale-button'
    [System.Windows.Forms.SendKeys]::SendWait('{F8}')
    $checkout = Wait-Window 'Take payment' 8
    if (-not $checkout) { throw 'checkout not found' }
    Focus-Window $checkout
    $checkoutPrint = Find-ByName $checkout 'Print bill'
    if (-not $checkoutPrint) { Shot 'presale-no-checkout-button'; throw 'Print bill button not found in checkout' }
    Shot 'presale-checkout-button'
    $qr = Find-ByName $checkout 'QR / transfer'
    if (-not $qr) { throw 'QR method not found' }
    Click-Element $qr
    $qrWindow = Wait-Window 'PromptPay QR' 8
    if (-not $qrWindow) { Shot 'pp-no-qr'; throw 'PromptPay QR dialog not found' }
    Focus-Window $qrWindow
    Start-Sleep -Milliseconds 700
    Shot 'promptpay-qr-dialog'
    $error = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, 'PowerPOS win hit an unexpected problem.')))
    if ($error) { throw 'unexpected error dialog' }
    $closeQr = Find-ByName $qrWindow 'Close'
    if (-not $closeQr) { throw 'QR Close not found' }
    Click-Element $closeQr
    Focus-Window $checkout
    $complete = Find-ByName $checkout 'Complete sale'
    if (-not $complete) { throw 'Complete sale not found' }
    Click-Element $complete
    $receipt = Wait-Window 'Receipt' 10
    if (-not $receipt) { throw 'receipt not found' }
    Focus-Window $receipt
    Start-Sleep -Milliseconds 700
    Shot 'promptpay-receipt'
    Write-Host 'PASS: PromptPay configured, QR opened, QR sale completed and receipt opened'
}
finally {
    if ($app -and -not $app.HasExited) { $app.Kill() }
}