$ErrorActionPreference = "Stop"
$RootDir = Split-Path -Parent $PSScriptRoot
$OutDir = Join-Path $RootDir "store-assets\screenshots"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$ExePath = Join-Path $RootDir "dist\NeonPulse.exe"
if (-not (Test-Path $ExePath)) { throw "Missing $ExePath" }

Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms
Add-Type @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

public class NpCapHelper {
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }
    public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    public static List<IntPtr> FindPidWindows(uint pid, string titleContains) {
        var list = new List<IntPtr>();
        EnumWindows((h, l) => {
            if (!IsWindowVisible(h)) return true;
            uint p; GetWindowThreadProcessId(h, out p);
            if (p != pid) return true;
            RECT r; GetWindowRect(h, out r);
            if ((r.Right - r.Left) < 20 || (r.Bottom - r.Top) < 15) return true;
            var sb = new StringBuilder(256); GetWindowText(h, sb, 256);
            if (string.IsNullOrEmpty(titleContains) || sb.ToString().IndexOf(titleContains, StringComparison.OrdinalIgnoreCase) >= 0) list.Add(h);
            return true;
        }, IntPtr.Zero);
        return list;
    }
}
"@
[NpCapHelper]::SetProcessDPIAware() | Out-Null

function Save-FullScreen([string]$fileName) {
    $bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
    $bmp = New-Object System.Drawing.Bitmap $bounds.Width, $bounds.Height
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($bounds.Location, [System.Drawing.Point]::Empty, $bounds.Size)
    $outPath = Join-Path $OutDir $fileName
    $bmp.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
    Write-Host "Saved $outPath ($($bounds.Width)x$($bounds.Height))" -ForegroundColor Green
}

Start-Sleep -Seconds 2
$shell = New-Object -ComObject Shell.Application
$shell.MinimizeAll()
Start-Sleep -Milliseconds 800

$stages = @(
    @{ Stage = 0; File = "01-title-modes-themes.png" },
    @{ Stage = 1; File = "02-neon-highway-nearmiss.png" },
    @{ Stage = 2; File = "03-phase-dash-blitz.png" },
    @{ Stage = 3; File = "04-gameover-scorecard.png" }
)

foreach ($s in $stages) {
    Get-Process NeonPulse -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 250
    $proc = Start-Process -FilePath $ExePath -ArgumentList "--showcase", "$($s.Stage)" -PassThru
    Start-Sleep -Seconds 2
    $wins = [NpCapHelper]::FindPidWindows([uint32]$proc.Id, "NeonPulse by GrafiGrow")
    if ($wins.Count -gt 0) {
        $mHwnd = $wins[0]
        $mr = New-Object NpCapHelper+RECT
        [NpCapHelper]::GetWindowRect($mHwnd, [ref]$mr) | Out-Null
        $bounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
        $wa = [System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
        $mx = [int](($bounds.Width - ($mr.Right - $mr.Left)) / 2)
        $my = [int](($wa.Bottom - ($mr.Bottom - $mr.Top)) / 2)
        [NpCapHelper]::SetWindowPos($mHwnd, [IntPtr](-1), $mx, $my, 0, 0, 0x0001) | Out-Null
        Start-Sleep -Milliseconds 350
        Save-FullScreen $s.File
    }
    Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
}

Start-Sleep -Milliseconds 300
$shell.UndoMinimizeAll()
Write-Host "ALL NEONPULSE SCREENSHOTS CAPTURED in $OutDir" -ForegroundColor Cyan
