$ErrorActionPreference = "Stop"
$RootDir = Split-Path -Parent $PSScriptRoot
$OutDir = Join-Path $RootDir "store-assets\screenshots"
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$ExePath = Join-Path $RootDir "dist\NeonPulse.exe"
if (-not (Test-Path $ExePath)) { throw "Missing $ExePath. Run .\scripts\build.ps1 first." }

Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName System.Windows.Forms
[Reflection.Assembly]::LoadFrom($ExePath) | Out-Null
[NeonPulse.NativeMethods]::EnableHighDpi()

$tmpStats = Join-Path $env:TEMP "np_cap_stats.ini"
Remove-Item $tmpStats -Force -ErrorAction SilentlyContinue

$stages = @(
    @{ Stage = 0; File = "01-title-modes-themes.png" },
    @{ Stage = 1; File = "02-neon-highway-nearmiss.png" },
    @{ Stage = 2; File = "03-phase-dash-blitz.png" },
    @{ Stage = 3; File = "04-gameover-scorecard.png" }
)

foreach ($s in $stages) {
    $form = [NeonPulse.GameMainForm]::new($tmpStats)
    $form.FormBorderStyle = [System.Windows.Forms.FormBorderStyle]::None
    $form.StartPosition = [System.Windows.Forms.FormStartPosition]::Manual
    $form.Size = New-Object System.Drawing.Size(1920, 1080)
    $form.CreateControl()
    $form.FreezeForShowcase($s.Stage)
    $bmp = New-Object System.Drawing.Bitmap(1920, 1080)
    $form.DrawToBitmap($bmp, [System.Drawing.Rectangle]::new(0, 0, 1920, 1080))
    $out = Join-Path $OutDir $s.File
    $bmp.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    $form.Dispose()
    Write-Host "Saved full-screen $out (1920x1080)" -ForegroundColor Green
}

Remove-Item $tmpStats -Force -ErrorAction SilentlyContinue
Write-Host "ALL NEONPULSE FULL-SCREEN SCREENSHOTS CAPTURED in $OutDir" -ForegroundColor Cyan
