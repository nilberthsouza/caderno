# Gera o icone e compila o Caderno com o compilador que ja vem no Windows.
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"

Add-Type -AssemblyName System.Drawing
$bmp = New-Object System.Drawing.Bitmap 256, 256
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = 'AntiAlias'
$g.FillRectangle((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 138, 61))), 24, 8, 208, 240)
$pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), 14
$g.DrawLine($pen, 64, 8, 64, 248)
foreach ($y in 80, 128, 176) { $g.DrawLine($pen, 96, $y, 200, $y) }
$g.Dispose()
$png = New-Object System.IO.MemoryStream
$bmp.Save($png, [System.Drawing.Imaging.ImageFormat]::Png)
$bytes = $png.ToArray()
$w = New-Object System.IO.BinaryWriter ([System.IO.File]::Create("$here\caderno.ico"))
$w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]1)
$w.Write([byte]0); $w.Write([byte]0); $w.Write([byte]0); $w.Write([byte]0)
$w.Write([int16]1); $w.Write([int16]32); $w.Write([int]$bytes.Length); $w.Write([int]22)
$w.Write($bytes); $w.Close()

& "$fw\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 /out:"$here\Caderno.exe" /win32icon:"$here\caderno.ico" `
  /r:"$fw\WPF\PresentationCore.dll" /r:"$fw\WPF\PresentationFramework.dll" /r:"$fw\WPF\WindowsBase.dll" /r:"$fw\System.Xaml.dll" `
  /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:Microsoft.VisualBasic.dll "$here\Caderno.cs"
if ($LASTEXITCODE -ne 0) { throw "Falha na compilacao" }
Get-Item "$here\Caderno.exe" | ForEach-Object { "OK: $($_.Name) ($([math]::Round($_.Length / 1KB)) KB)" }
