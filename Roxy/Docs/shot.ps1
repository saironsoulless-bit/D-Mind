param(
    [string]$Out = "C:\SAIRON\Roxy\Docs\screens\shot.png",
    [string]$Proc = "RoxyAnimPlayer",
    [int]$W = 1500,
    [int]$H = 940
)
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$sig = @"
using System;
using System.Runtime.InteropServices;
public class WShot {
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int ht, uint f);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
"@
Add-Type -TypeDefinition $sig -ErrorAction SilentlyContinue

$p = Get-Process $Proc -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -ne "" } | Select-Object -First 1
if (-not $p) { Write-Error "нет окна $Proc"; exit 1 }
$h = $p.MainWindowHandle
[WShot]::SetWindowPos($h, [IntPtr](-1), 15, 5, $W, $H, 0x40) | Out-Null
[WShot]::SetForegroundWindow($h) | Out-Null
Start-Sleep -Milliseconds 2500

$r = New-Object WShot+RECT
[WShot]::GetWindowRect($h, [ref]$r) | Out-Null
$w = $r.Right - $r.Left; $ht = $r.Bottom - $r.Top
$bmp = New-Object System.Drawing.Bitmap($w, $ht)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.CopyFromScreen($r.Left, $r.Top, 0, 0, (New-Object System.Drawing.Size($w, $ht)))
$bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()
"saved $Out ($w x $ht)"
