# Takes full-screen Store screenshots of every notch tab: store\out\screenshots\*.png
# Run it, switch to a clean desktop within the countdown, and don't touch the mouse until it says "Done".
#
#   powershell -ExecutionPolicy Bypass -File store\Take-Screenshots.ps1

param([int]$Countdown = 8)
$ErrorActionPreference = 'Stop'
$outDir = Join-Path $PSScriptRoot 'out\screenshots'
New-Item -ItemType Directory -Force $outDir | Out-Null

Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class Input {
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
    [DllImport("user32.dll")] public static extern uint GetDpiForSystem();
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    public static void Click(int x, int y) { SetCursorPos(x, y); System.Threading.Thread.Sleep(80); mouse_event(2, 0, 0, 0, UIntPtr.Zero); mouse_event(4, 0, 0, 0, UIntPtr.Zero); }
}
"@
[Input]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null   # physical pixels
Add-Type -AssemblyName System.Windows.Forms, System.Drawing

$screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
$scale  = [Input]::GetDpiForSystem() / 96.0
$cx     = $screen.X + [int]($screen.Width / 2)
$tabY   = $screen.Y + [int](26 * $scale)
# Tab icon offsets from the centre of the screen, in 100 % pixels
$tabs = [ordered]@{ music = -126; controls = -84; files = -42; system = 0; calendar = 42; weather = 84; notifications = 126 }

function Save-Screen([string]$name) {
    $bmp = New-Object System.Drawing.Bitmap $screen.Width, $screen.Height
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($screen.Location, [System.Drawing.Point]::Empty, $screen.Size)
    $g.Dispose()
    $file = Join-Path $outDir "$name.png"
    $bmp.Save($file, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    Write-Host "  saved $file"
}

for ($i = $Countdown; $i -gt 0; $i--) { Write-Host "Switch to the clean desktop now... $i"; Start-Sleep 1 }

# Open the notch by resting the mouse on the pill
[Input]::SetCursorPos($cx, $screen.Y + [int](12 * $scale)) | Out-Null
Start-Sleep -Milliseconds 1800

$n = 1
foreach ($shot in 'music', 'controls', 'system', 'weather', 'calendar') {
    [Input]::Click($cx + [int]($tabs[$shot] * $scale), $tabY)
    Start-Sleep -Milliseconds 1200
    Save-Screen "$n-$shot"
    $n++
}

# A notification banner dropping out of the collapsed notch
[Input]::SetCursorPos($cx, $screen.Y + [int]($screen.Height / 2)) | Out-Null
Start-Sleep -Milliseconds 1500
[Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime] | Out-Null
[Windows.Data.Xml.Dom.XmlDocument, Windows.Data.Xml.Dom.XmlDocument, ContentType = WindowsRuntime] | Out-Null
$xml = New-Object Windows.Data.Xml.Dom.XmlDocument
$xml.LoadXml('<toast><visual><binding template="ToastGeneric"><text>Coffee break</text><text>Time to stretch your legs for 5 minutes.</text></binding></visual></toast>')
$appId = '{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\WindowsPowerShell\v1.0\powershell.exe'
[Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier($appId).Show([Windows.UI.Notifications.ToastNotification]::new($xml))
Start-Sleep -Milliseconds 2500
Save-Screen "$n-notification"

Write-Host ""
Write-Host "Done: $outDir" -ForegroundColor Green
