# Přeloží 3DSken.exe překladačem, který je součástí Windows, a zkopíruje aplikaci do cílové složky.
#   sestavit.ps1 [-Cil slozka] [-Zastupce]
param([string]$Cil = "$env:USERPROFILE\3DSken\aplikace", [switch]$Zastupce)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force $Cil | Out-Null
$tmp = Join-Path $env:TEMP "3DSken-sestaveni-$PID"; New-Item -ItemType Directory -Force $tmp | Out-Null

# Ikona: krychle ze tří ploch.
function New-Icon([int]$n) {
  $b = New-Object Drawing.Bitmap $n, $n; $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'; $k = $n / 32.0
  $pl = @(@('#7FE0B2', 16, 2, 29, 9, 16, 16, 3, 9), @('#4CC38A', 3, 9, 16, 16, 16, 30, 3, 23), @('#2B8A5D', 29, 9, 16, 16, 16, 30, 29, 23))
  foreach ($p in $pl) { $body = for ($i = 1; $i -lt 9; $i += 2) { New-Object Drawing.PointF ($p[$i] * $k), ($p[$i + 1] * $k) }; $s = New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml($p[0])); $g.FillPolygon($s, [Drawing.PointF[]]$body); $s.Dispose() }
  $g.Dispose(); $m = New-Object IO.MemoryStream; $b.Save($m, [Drawing.Imaging.ImageFormat]::Png); $b.Dispose(); , $m.ToArray()
}
$vel = 16, 24, 32, 48, 256; $png = @{}; foreach ($n in $vel) { $png[$n] = New-Icon $n }
[IO.File]::WriteAllBytes("$tmp\ikona.png", $png[256])
$w = New-Object IO.BinaryWriter ([IO.File]::Create("$tmp\ikona.ico")); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$vel.Count); $pos = 6 + 16 * $vel.Count
foreach ($n in $vel) { $w.Write([byte]($n % 256)); $w.Write([byte]($n % 256)); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$png[$n].Length); $w.Write([uint32]$pos); $pos += $png[$n].Length }
foreach ($n in $vel) { $w.Write([byte[]]$png[$n]) }; $w.Close()

$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$ref = 'System.dll', 'System.Core.dll', 'System.Xaml.dll', 'System.Drawing.dll', 'System.Management.dll', 'System.Web.Extensions.dll', 'System.IO.Compression.dll', 'System.IO.Compression.FileSystem.dll', 'Microsoft.VisualBasic.dll', 'WPF\WindowsBase.dll', 'WPF\PresentationCore.dll', 'WPF\PresentationFramework.dll', 'WPF\UIAutomationTypes.dll', 'WPF\UIAutomationProvider.dll' | ForEach-Object { "/r:$net\$_" }
& "$net\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 "/out:$tmp\3DSken.exe" "/win32icon:$tmp\ikona.ico" "/resource:$PSScriptRoot\Okno.xaml,Okno.xaml" "/resource:$tmp\ikona.png,ikona.png" $ref "$PSScriptRoot\Okno.cs" "$PSScriptRoot\Sken.cs" "$PSScriptRoot\Model.cs" "$PSScriptRoot\Jazyk.cs" "$PSScriptRoot\Spojeni.cs" "$PSScriptRoot\Vyber.cs" "$PSScriptRoot\..\pc\tvar.cs"
if ($LASTEXITCODE -ne 0) { throw 'Překlad se nepovedl.' }
Copy-Item "$tmp\3DSken.exe" "$Cil\3DSken.exe" -Force
foreach ($f in 'skenuj.ps1', 'instalace.ps1', 'tvar.cs', 'prohlizec.html') { Copy-Item "$PSScriptRoot\..\pc\$f" "$Cil\$f" -Force }
Remove-Item $tmp -Recurse
if ($Zastupce) { $s = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path ([Environment]::GetFolderPath('Desktop')) '3D sken.lnk')); $s.TargetPath = "$Cil\3DSken.exe"; $s.WorkingDirectory = $Cil; $s.Description = '3D modely z fotek'; $s.Save() }
"Hotovo: $Cil\3DSken.exe"
