# Compila el programa y el instalador con el compilador que trae Windows. Resultado: dist\Instalar Diario de Tarkov.exe
$ErrorActionPreference = 'Stop'
$r = $PSScriptRoot; $csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"; $o = "$r\build"; $a = "$o\app"
if (Test-Path $o) { Remove-Item $o -Recurse -Force }
New-Item -ItemType Directory -Force $a, "$r\dist" | Out-Null

# icono: simbolo del rublo en varios tamanos
Add-Type -AssemblyName System.Drawing
$pngs = foreach ($n in 16, 24, 32, 48, 64, 256) {
  $b = New-Object Drawing.Bitmap $n, $n; $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'; $g.ScaleTransform($n / 32, $n / 32)
  $p = New-Object Drawing.Drawing2D.GraphicsPath
  $p.AddArc(0, 0, 12, 12, 180, 90); $p.AddArc(20, 0, 12, 12, 270, 90); $p.AddArc(20, 20, 12, 12, 0, 90); $p.AddArc(0, 20, 12, 12, 90, 90); $p.CloseFigure()
  $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(91, 184, 214))), $p)
  $l = New-Object Drawing.Pen ([Drawing.Color]::FromArgb(7, 18, 22)), 3.6
  $q = New-Object Drawing.Drawing2D.GraphicsPath; $q.AddLine(12, 27, 12, 6); $q.AddLine(12, 6, 18.5, 6); $q.AddArc(12.75, 6, 11.5, 11.5, 270, 180); $q.AddLine(18.5, 17.5, 7, 17.5)
  $g.DrawPath($l, $q); $g.DrawLine($l, 7, 22.5, 19, 22.5); $g.Dispose()
  $m = New-Object IO.MemoryStream; $b.Save($m, 'Png'); , @($n, $m.ToArray())
}
$w = New-Object IO.BinaryWriter ([IO.File]::Create("$o\icono.ico")); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$pngs.Count); $pos = 6 + 16 * $pngs.Count
foreach ($x in $pngs) { $s = [byte]($x[0] % 256); $w.Write($s); $w.Write($s); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$x[1].Length); $w.Write([uint32]$pos); $pos += $x[1].Length }
foreach ($x in $pngs) { $w.Write([byte[]]$x[1]) }; $w.Close()

function Invoke-Csc { & $csc /nologo /utf8output /codepage:65001 /optimize+ /target:winexe /platform:x64 "/win32icon:$o\icono.ico" "/win32manifest:$r\src\app.manifest" @args; if ($LASTEXITCODE) { throw 'Error al compilar' } }
Invoke-Csc "/out:$a\DiarioTarkov.exe" "/r:$r\lib\Microsoft.Web.WebView2.Core.dll" "/r:$r\lib\Microsoft.Web.WebView2.WinForms.dll" "$r\src\Programa.cs"
Invoke-Csc "/out:$a\Desinstalar.exe" /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "$r\src\Instalador.cs"
Copy-Item "$r\lib\*" $a; Copy-Item "$r\src\app.config" "$a\DiarioTarkov.exe.config"; Copy-Item "$r\web" $a -Recurse
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($a, "$o\paquete.zip")
Invoke-Csc /define:PAQUETE "/out:$r\dist\Instalar Diario de Tarkov.exe" "/resource:$o\paquete.zip,paquete.zip" /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "$r\src\Instalador.cs"
Get-Item "$r\dist\*.exe" | ForEach-Object { '{0}  {1:N1} MB' -f $_.FullName, ($_.Length / 1MB) }
