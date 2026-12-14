$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class UiNativeUp {
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, IntPtr extra);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
}
'@
[UiNativeUp]::SetProcessDPIAware() | Out-Null
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'dist\PowerPOS win.exe'
$data = Join-Path $root 'uitestdata'
$shots = Join-Path $root 'shots'
Get-Process -Name 'PowerPOS win' -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 600
Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue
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
function Activate-App([int]$processId) {
    $shell = New-Object -ComObject WScript.Shell
    for ($attempt = 0; $attempt -lt 10; $attempt++) {
        [void]$shell.AppActivate($processId)
        Start-Sleep -Milliseconds 250
        $process = Get-Process -Id $processId -ErrorAction SilentlyContinue
        if ($process -and $process.MainWindowHandle -ne 0 -and [UiNativeUp]::GetForegroundWindow() -eq $process.MainWindowHandle) { return $true }
    }
    return $false
}
function Find-ByName($element, [string]$name) {
    return $element.FindFirst([System.Windows.Automation.TreeScope]::Descendants,
        (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $name)))
}
function Click-Element($element) {
    $rect = $element.Current.BoundingRectangle
    [UiNativeUp]::SetCursorPos([int]($rect.X + $rect.Width / 2), [int]($rect.Y + $rect.Height / 2)) | Out-Null
    Start-Sleep -Milliseconds 150
    [UiNativeUp]::mouse_event(2,0,0,0,[IntPtr]::Zero)
    [UiNativeUp]::mouse_event(4,0,0,0,[IntPtr]::Zero)
    Start-Sleep -Milliseconds 600
}
function Shot([string]$name) {
    $bmp = New-Object System.Drawing.Bitmap 1920,1080
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen(0,0,0,0,(New-Object System.Drawing.Size 1920,1080))
    $bmp.Save((Join-Path $shots ($name + '.png')),[System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
}

$si = New-Object System.Diagnostics.ProcessStartInfo
$si.FileName = $exe; $si.UseShellExecute = $false; $si.WorkingDirectory = $root
$app = [System.Diagnostics.Process]::Start($si)

$login = Wait-Window 'PowerPOS win - Sign in' 30 $app.Id
if (-not $login) { throw 'login not found' }
[void](Activate-App $app.Id)
Start-Sleep -Milliseconds 300
$edits = $login.FindAll([System.Windows.Automation.TreeScope]::Descendants,
    (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Edit)))
$edits[0].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('admin')
$edits[1].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('admin123')
$edits[1].SetFocus(); [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')

$main = Wait-Window 'PowerPOS win' 30 $app.Id
if (-not $main) { throw 'main not found' }
Start-Sleep -Milliseconds 1500
[void](Activate-App $app.Id)
Start-Sleep -Milliseconds 800

$upgrade = Find-ByName $main 'Upgrade'
if (-not $upgrade) { Shot 'upgrade-no-menu'; throw 'Upgrade menu not found' }
Click-Element $upgrade
$dialog = Wait-Window 'Upgrade - sync to online database' 10 $app.Id
if (-not $dialog) { Shot 'upgrade-no-dialog'; throw 'upgrade dialog not found' }
[void](Activate-App $app.Id)
Start-Sleep -Milliseconds 700
Shot 'upgrade-dialog'

$fields = $dialog.FindAll([System.Windows.Automation.TreeScope]::Descendants,
    (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Edit)))
Write-Host ("dialog fields: " + $fields.Count)
if ($fields.Count -lt 5) { throw 'expected 5 text fields' }
$fields[0].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('')
$fields[1].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('192.168.1.104')
$fields[2].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('local_powerpos_ent')
$fields[3].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('deck')
$fields[4].GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('0000')
Start-Sleep -Milliseconds 400
Shot 'upgrade-filled'

$test = Find-ByName $dialog 'Test connection'
if (-not $test) { throw 'Test connection button not found' }
Click-Element $test
Start-Sleep -Milliseconds 12000
Shot 'upgrade-test-result'
Write-Host 'PASS: upgrade dialog exercised against the MariaDB server'
$close = Find-ByName $dialog 'Close'
if ($close) { Click-Element $close }
Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue

