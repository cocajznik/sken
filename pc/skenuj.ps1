# Z fotek spočítá 3D model (COLMAP + OpenMVS).
#   skenuj.ps1                         hlídá složku OneDrive\3DSken\Nahrat
#   skenuj.ps1 -Vstup C:\cesta\fotky   zpracuje jednu složku s fotkami
param(
  [string]$Vstup,
  [string]$Nazev,
  [ValidateSet('tvar', 'rychla', 'vysoka', 'maximalni')][string]$Kvalita = 'tvar',
  [string]$Koren = "$env:USERPROFILE\3DSken",
  [string]$Schranka = "$(if ($env:OneDrive) { $env:OneDrive } else { $env:USERPROFILE })\3DSken\Nahrat",
  [switch]$Neotvirat,
  [switch]$Jednou,
  [string]$Id,
  [switch]$Aplikace   # hlásí průběh řádky "@krok|...", které čte 3DSken.exe
)
$ErrorActionPreference = 'Stop'
$ZdeJsem = Split-Path -Parent $MyInvocation.MyCommand.Path
Add-Type -AssemblyName System.IO.Compression.FileSystem
if ($Aplikace) { [Console]::OutputEncoding = New-Object Text.UTF8Encoding $false }
function Send-App([string]$zprava) { if ($Aplikace) { [Console]::Out.WriteLine('@' + $zprava); [Console]::Out.Flush() } }

Add-Type -TypeDefinition @'
using System; using System.IO;
public class FotoInfo {
  public int Sirka, Vyska, F35, Orientace = 1;
  // Přečte rozměry a ohnisko z JPEG a otočení v EXIF nastaví na 1, aby COLMAP i OpenMVS četly stejné pixely.
  public static FotoInfo Priprav(string cesta) {
    byte[] b = File.ReadAllBytes(cesta); var f = new FotoInfo(); bool zmena = false;
    if (b.Length < 4 || b[0] != 0xFF || b[1] != 0xD8) return null;
    int p = 2;
    while (p + 9 < b.Length) {
      if (b[p] != 0xFF) { p++; continue; }
      int m = b[p + 1];
      if (m == 0xFF) { p++; continue; }
      if (m == 0xD8 || m == 0x01 || (m >= 0xD0 && m <= 0xD7)) { p += 2; continue; }
      int len = (b[p + 2] << 8) | b[p + 3];
      if (m == 0xE1 && len > 16 && b[p + 4] == 'E' && b[p + 5] == 'x' && b[p + 6] == 'i' && b[p + 7] == 'f') {
        try { zmena |= f.Exif(b, p + 10); } catch (IndexOutOfRangeException) { }
      }
      if (m >= 0xC0 && m <= 0xCF && m != 0xC4 && m != 0xC8 && m != 0xCC) {
        f.Vyska = (b[p + 5] << 8) | b[p + 6]; f.Sirka = (b[p + 7] << 8) | b[p + 8]; break;
      }
      if (m == 0xDA) break;
      p += 2 + len;
    }
    if (zmena) File.WriteAllBytes(cesta, b);
    return f.Sirka > 0 ? f : null;
  }
  bool le;
  int U16(byte[] b, int o) { return le ? b[o] | (b[o + 1] << 8) : (b[o] << 8) | b[o + 1]; }
  int U32(byte[] b, int o) { return le ? U16(b, o) | (U16(b, o + 2) << 16) : (U16(b, o) << 16) | U16(b, o + 2); }
  bool Exif(byte[] b, int t) {
    le = b[t] == 'I'; bool z = false; int ifd = t + U32(b, t + 4), sub = 0;
    for (int i = 0, n = U16(b, ifd); i < n; i++) {
      int e = ifd + 2 + i * 12, tag = U16(b, e);
      if (tag == 0x0112) {
        Orientace = U16(b, e + 8);
        if (Orientace != 1) { b[e + 8] = (byte)(le ? 1 : 0); b[e + 9] = (byte)(le ? 0 : 1); z = true; }
      }
      if (tag == 0x8769) sub = t + U32(b, e + 8);
    }
    if (sub > 0) for (int i = 0, n = U16(b, sub); i < n; i++) {
      int e = sub + 2 + i * 12; if (U16(b, e) == 0xA405) F35 = U16(b, e + 8);
    }
    return z;
  }
}
public class Glb {
  // Převede PLY s UV po trojúhelnících (výstup COLMAPu) na GLB s vloženou texturou. mat = matice uzlu po sloupcích.
  public static int Zapis(string ply, byte[] jpg, string cil, double[] mat) {
    byte[] b = File.ReadAllBytes(ply); int p = 0, nv = 0, nf = 0;
    while (true) { int e = Array.IndexOf(b, (byte)10, p); string r = System.Text.Encoding.ASCII.GetString(b, p, e - p).Trim(); p = e + 1;
      if (r.StartsWith("element vertex")) nv = int.Parse(r.Substring(15)); else if (r.StartsWith("element face")) nf = int.Parse(r.Substring(13)); else if (r == "end_header") break; }
    int vp = p; p += nv * 12;
    var idx = new uint[nf * 3]; var pos = new System.Collections.Generic.List<float>(nv * 4); var uv = new System.Collections.Generic.List<float>(nv * 3);
    var znam = new System.Collections.Generic.Dictionary<Tuple<int, float, float>, uint>(nv * 2);
    float[] mn = { 1e30f, 1e30f, 1e30f }, mx = { -1e30f, -1e30f, -1e30f };
    for (int i = 0; i < nf; i++) {
      if (b[p] != 3) throw new Exception("Síť obsahuje jiné plochy než trojúhelníky.");
      int vi = p + 1, ti = p + 14; if (b[p + 13] != 6) throw new Exception("V síti chybí souřadnice textury."); p = ti + 24;
      for (int k = 0; k < 3; k++) {
        int v = BitConverter.ToInt32(b, vi + k * 4); float s = BitConverter.ToSingle(b, ti + k * 8), w = 1 - BitConverter.ToSingle(b, ti + k * 8 + 4);
        var klic = Tuple.Create(v, s, w); uint n;
        if (!znam.TryGetValue(klic, out n)) {
          n = (uint)(uv.Count / 2); znam[klic] = n; uv.Add(s); uv.Add(w);
          for (int a = 0; a < 3; a++) { float x = BitConverter.ToSingle(b, vp + v * 12 + a * 4); pos.Add(x); if (x < mn[a]) mn[a] = x; if (x > mx[a]) mx[a] = x; }
        }
        idx[i * 3 + k] = n;
      }
    }
    int lp = pos.Count * 4, lu = uv.Count * 4, li = idx.Length * 4, lj = jpg.Length, pad = (4 - lj % 4) % 4, total = lp + lu + li + lj + pad;
    Func<double, string> F = x => x.ToString("R", System.Globalization.CultureInfo.InvariantCulture);
    Func<float[], string> A = x => "[" + F(x[0]) + "," + F(x[1]) + "," + F(x[2]) + "]";
    string js = "{\"asset\":{\"version\":\"2.0\",\"generator\":\"3DSken\"},\"extensionsUsed\":[\"KHR_materials_unlit\"],\"scene\":0,\"scenes\":[{\"nodes\":[0]}],\"nodes\":[{\"mesh\":0,\"matrix\":[" + string.Join(",", Array.ConvertAll(mat, x => F(x))) + "]}],"
      + "\"meshes\":[{\"primitives\":[{\"attributes\":{\"POSITION\":0,\"TEXCOORD_0\":1},\"indices\":2,\"material\":0}]}],"
      + "\"materials\":[{\"doubleSided\":true,\"extensions\":{\"KHR_materials_unlit\":{}},\"pbrMetallicRoughness\":{\"baseColorTexture\":{\"index\":0},\"metallicFactor\":0}}],"
      + "\"textures\":[{\"source\":0,\"sampler\":0}],\"samplers\":[{\"magFilter\":9729,\"minFilter\":9987,\"wrapS\":33071,\"wrapT\":33071}],\"images\":[{\"mimeType\":\"image/jpeg\",\"bufferView\":3}],"
      + "\"accessors\":[{\"bufferView\":0,\"componentType\":5126,\"count\":" + pos.Count / 3 + ",\"type\":\"VEC3\",\"min\":" + A(mn) + ",\"max\":" + A(mx) + "},{\"bufferView\":1,\"componentType\":5126,\"count\":" + uv.Count / 2 + ",\"type\":\"VEC2\"},{\"bufferView\":2,\"componentType\":5125,\"count\":" + idx.Length + ",\"type\":\"SCALAR\"}],"
      + "\"bufferViews\":[{\"buffer\":0,\"byteOffset\":0,\"byteLength\":" + lp + "},{\"buffer\":0,\"byteOffset\":" + lp + ",\"byteLength\":" + lu + "},{\"buffer\":0,\"byteOffset\":" + (lp + lu) + ",\"byteLength\":" + li + "},{\"buffer\":0,\"byteOffset\":" + (lp + lu + li) + ",\"byteLength\":" + lj + "}],\"buffers\":[{\"byteLength\":" + total + "}]}";
    while (js.Length % 4 != 0) js += " ";
    using (var o = new BinaryWriter(File.Create(cil))) {
      o.Write(0x46546C67u); o.Write(2u); o.Write((uint)(28 + js.Length + total)); o.Write((uint)js.Length); o.Write(0x4E4F534Au); o.Write(System.Text.Encoding.ASCII.GetBytes(js));
      o.Write((uint)total); o.Write(0x004E4942u);
      var t = new byte[lp]; Buffer.BlockCopy(pos.ToArray(), 0, t, 0, lp); o.Write(t); t = new byte[lu]; Buffer.BlockCopy(uv.ToArray(), 0, t, 0, lu); o.Write(t);
      t = new byte[li]; Buffer.BlockCopy(idx, 0, t, 0, li); o.Write(t); o.Write(jpg); o.Write(new byte[pad]);
    }
    return nf;
  }
}
'@

Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition ([IO.File]::ReadAllText("$ZdeJsem\tvar.cs")) -ReferencedAssemblies System.Drawing, System.Core

function Find-Tool([string]$slozka, [string]$exe) {
  $f = Get-ChildItem (Join-Path $Koren "nastroje\$slozka") -Recurse -Filter $exe -ErrorAction SilentlyContinue | Select-Object -First 1
  if (-not $f) { throw "Chybí $exe. Nejdřív spusť instalaci (Spustit.cmd ji udělá sám)." }
  $f.FullName
}

function Invoke-Step([string]$popis, [string]$exe, [string[]]$argumenty, [string]$log) {
  Send-App "krok|$popis"
  if (-not $Aplikace) { Write-Host ("  {0,-34}" -f $popis) -NoNewline }
  $sw = [Diagnostics.Stopwatch]::StartNew()
  $radek = '"' + $exe + '" ' + (($argumenty | ForEach-Object { if ($_ -match '\s') { '"' + $_ + '"' } else { $_ } }) -join ' ')
  Add-Content -LiteralPath $log -Value "`r`n### $popis`r`n$radek" -Encoding UTF8
  & "$env:SystemRoot\System32\cmd.exe" /d /c "`"$radek >> `"$log`" 2>&1`""
  $kod = $LASTEXITCODE
  $script:Casy[$popis] = [math]::Round($sw.Elapsed.TotalSeconds)
  Send-App "konec|$kod|$($script:Casy[$popis])"
  if ($Aplikace) { return $kod }
  if ($kod -eq 0) { Write-Host ("hotovo za {0:mm\:ss}" -f $sw.Elapsed) } else { Write-Host "chyba $kod" }
  return $kod
}
function Assert-Step([string]$popis, [string]$exe, [string[]]$argumenty, [string]$log) {
  $k = Invoke-Step $popis $exe $argumenty $log
  if ($k -ne 0) { throw "Krok '$popis' selhal (kód $k). Podrobnosti: $log" }
}

function Get-FaceCount([string]$ply) {
  $s = [IO.File]::OpenRead($ply); $b = New-Object byte[] 2048; $n = $s.Read($b, 0, 2048); $s.Close()
  if ([Text.Encoding]::ASCII.GetString($b, 0, $n) -match 'element face (\d+)') { [int]$Matches[1] } else { 0 }
}

function ConvertTo-SafeName([string]$s) {
  $n = $s.Normalize([Text.NormalizationForm]::FormD) -replace '\p{Mn}', '' -replace '[^A-Za-z0-9_-]+', '-'
  $n = $n.Trim('-'); if (-not $n) { $n = 'sken' }
  if ($n.Length -gt 40) { $n = $n.Substring(0, 40) }
  $n
}

function Get-CameraData([string]$txt) {
  $inv = [Globalization.CultureInfo]::InvariantCulture
  $kam = @{}
  foreach ($r in [IO.File]::ReadLines("$txt\cameras.txt")) {
    if ($r -match '^#' -or -not $r.Trim()) { continue }
    $p = $r.Split(' '); $kam[$p[0]] = @([int]$p[2], [int]$p[3], [double]::Parse($p[4], $inv), [double]::Parse($p[5], $inv), [double]::Parse($p[6], $inv), [double]::Parse($p[7], $inv))
  }
  $ven = @(); $hlavicka = $true
  foreach ($r in [IO.File]::ReadLines("$txt\images.txt")) {
    if ($r.StartsWith('#')) { continue }
    if ($hlavicka) {
      $p = $r.Split(' ', 10)
      $ven += @{ q = @(1..4 | ForEach-Object { [double]::Parse($p[$_], $inv) }); t = @(5..7 | ForEach-Object { [double]::Parse($p[$_], $inv) }); k = $kam[$p[8]]; jmeno = ($p[9] -split '[\\/]')[-1] }
    }
    $hlavicka = -not $hlavicka
  }
  , $ven
}

# Spojí síť a texturu do jednoho GLB a postaví model na výšku (COLMAP natočení scény volí náhodně).
function Merge-Glb([string]$ply, [string]$png, [string]$do, $kamery, $nahoru) {
  Add-Type -AssemblyName System.Drawing
  $kodek = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
  $par = New-Object Drawing.Imaging.EncoderParameters 1
  $par.Param[0] = New-Object Drawing.Imaging.EncoderParameter ([Drawing.Imaging.Encoder]::Quality), ([long]95)
  $bmp = New-Object Drawing.Bitmap $png; $ms = New-Object IO.MemoryStream
  # Plochy, které žádná fotka nevidí, ukazují do levého dolního rohu textury. Šedá místo černé.
  foreach ($x in 0..3) { foreach ($y in 1..4) { $bmp.SetPixel($x, $bmp.Height - $y, [Drawing.Color]::FromArgb(128, 128, 128)) } }
  $bmp.Save($ms, $kodek, $par); $bmp.Dispose()
  $m = 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1
  # Nahoru = průměrný směr "nahoru" ze všech fotek.
  $u = 0.0, 0.0, 0.0
  foreach ($c in $kamery) { $w, $x, $y, $zz = $c.q; $u[0] -= 2 * ($x * $y + $w * $zz); $u[1] -= 1 - 2 * ($x * $x + $zz * $zz); $u[2] -= 2 * ($y * $zz - $w * $x) }
  if ($nahoru) { $u = $nahoru }
  $d = [math]::Sqrt($u[0] * $u[0] + $u[1] * $u[1] + $u[2] * $u[2])
  if ($d -gt 1e-6) {
    $u = $u | ForEach-Object { $_ / $d }
    $a = if ([math]::Abs($u[0]) -lt 0.9) { 1.0, 0.0, 0.0 } else { 0.0, 0.0, 1.0 }
    $s = ($a[0] * $u[0] + $a[1] * $u[1] + $a[2] * $u[2]); $r = 0..2 | ForEach-Object { $a[$_] - $s * $u[$_] }
    $d = [math]::Sqrt($r[0] * $r[0] + $r[1] * $r[1] + $r[2] * $r[2]); $r = $r | ForEach-Object { $_ / $d }
    $f = ($r[1] * $u[2] - $r[2] * $u[1]), ($r[2] * $u[0] - $r[0] * $u[2]), ($r[0] * $u[1] - $r[1] * $u[0])
    $m = $r[0], $u[0], $f[0], 0, $r[1], $u[1], $f[1], 0, $r[2], $u[2], $f[2], 0, 0, 0, 0, 1
  }
  [void][Glb]::Zapis($ply, $ms.ToArray(), $do, [double[]]$m)
}

function New-Model([string]$zdroj, [string]$jmeno, [string]$id) {
  $script:Casy = [ordered]@{}
  $celkem = [Diagnostics.Stopwatch]::StartNew()
  $colmap = Find-Tool 'colmap' 'colmap.exe'
  $mvs = Split-Path (Find-Tool 'openmvs' 'DensifyPointCloud.exe')
  $env:QT_PLUGIN_PATH = Join-Path (Split-Path (Split-Path $colmap)) 'plugins'

  # tvar: hrubší hloubky (na hladkých plochách míň chybují) a obrysy předmětu. Je jen pro předmět na stole.
  $druh = $Kvalita
  if ($druh -eq "tvar" -and (Test-Path -LiteralPath "$zdroj\sken.json") -and ([IO.File]::ReadAllText("$zdroj\sken.json") | ConvertFrom-Json).rezim -ne "obj") { $druh = "vysoka" }
  $predvolby = @{
    tvar      = @{ rys = 3200; body = 10000; foto = 3200 }
    rychla    = @{ rys = 2000; body = 6000;  foto = 2000; hustota = 1280; uroven = 1; zpresneni = 1; scales = 1; zjednodusit = '0' }
    vysoka    = @{ rys = 3200; body = 10000; foto = 3200; hustota = 2000; uroven = 0; zpresneni = 0; scales = 2; zjednodusit = '1' }
    maximalni = @{ rys = 4000; body = 16000; foto = 5000; hustota = 2600; uroven = 0; zpresneni = 0; scales = 2; zjednodusit = '1' }
  }
  $q = $predvolby[$druh]

  $prace = Join-Path $Koren "prace\$id"
  if (Test-Path $prace) { $prace += '_' + (Get-Date -Format 'yyyyMMdd-HHmmss') }
  New-Item -ItemType Directory -Force "$prace\fotky", "$prace\sparse", "$prace\txt" | Out-Null
  $log = "$prace\prubeh.log"

  # Fotky roztřídit podle rozměru a ohniska: každá skupina má vlastní kalibraci objektivu.
  $pocet = 0; $vadne = @()
  foreach ($f in Get-ChildItem -LiteralPath $zdroj -Recurse -File | Where-Object { $_.Extension -match '^\.jpe?g$' }) {
    $tmp = "$prace\fotky\_tmp.jpg"
    Copy-Item -LiteralPath $f.FullName $tmp -Force
    (Get-Item $tmp).IsReadOnly = $false
    $i = [FotoInfo]::Priprav($tmp)
    if (-not $i) { Remove-Item $tmp; $vadne += $f.Name; continue }
    $sk = "$prace\fotky\k$($i.Sirka)x$($i.Vyska)_f$($i.F35)"
    New-Item -ItemType Directory -Force $sk | Out-Null
    $zaklad = [regex]::Replace($f.BaseName, '[^A-Za-z0-9_-]', '_'); $cil = "$sk\$zaklad.jpg"; $n = 2
    while (Test-Path $cil) { $cil = "$sk\${zaklad}_$n.jpg"; $n++ }
    Move-Item $tmp $cil; $pocet++
  }
  Send-App "zacatek|$pocet|$druh|$log"
  Write-Host "`n$jmeno - $pocet fotek, kvalita: $druh"
  if ($vadne) { Write-Host "  Nečitelné fotky přeskočeny: $($vadne -join ', ')" }
  if ($pocet -lt 8) { throw "Málo fotek JPEG: $pocet. Potřeba je aspoň 8 (doporučeno 60 a víc). Fotky HEIC nahraj přes mobilní stránku, ta je převede." }

  $db = "$prace\databaze.db"
  Assert-Step 'Hledání bodů ve fotkách' $colmap @('feature_extractor', '--database_path', $db, '--image_path', "$prace\fotky", '--ImageReader.single_camera_per_folder', '1', '--ImageReader.default_focal_length_factor', '0.8', '--FeatureExtraction.max_image_size', $q.rys, '--SiftExtraction.max_num_features', $q.body) $log
  if ($pocet -le 400) {
    Assert-Step 'Porovnání fotek' $colmap @('exhaustive_matcher', '--database_path', $db) $log
  } else {
    Assert-Step 'Porovnání fotek' $colmap @('sequential_matcher', '--database_path', $db, '--SequentialMatching.overlap', '30') $log
  }
  $k = Invoke-Step 'Výpočet poloh fotoaparátu' $colmap @('mapper', '--database_path', $db, '--image_path', "$prace\fotky", '--output_path', "$prace\sparse", '--Mapper.min_model_size', '5') $log
  # Fotky se někdy rozpadnou na víc nespojených částí; vzít tu s nejvíc fotkami.
  $casti = @(Get-ChildItem "$prace\sparse" -Directory | Where-Object { Test-Path "$($_.FullName)\images.bin" } | ForEach-Object {
      $s = [IO.File]::OpenRead("$($_.FullName)\images.bin"); $r = New-Object IO.BinaryReader $s
      [pscustomobject]@{ Cesta = $_.FullName; Fotek = [int]$r.ReadUInt64() }; $r.Close() } | Sort-Object Fotek -Descending)
  if ($k -ne 0 -or -not $casti) { throw "Fotky se nepodařilo poskládat dohromady. Obvykle chybí překryv nebo má předmět málo detailů. Podrobnosti: $log" }
  Send-App "fotky|$($casti[0].Fotek)|$pocet"
  Write-Host "  -> použito $($casti[0].Fotek) z $pocet fotek"

  Assert-Step 'Narovnání fotek' $colmap @('image_undistorter', '--image_path', "$prace\fotky", '--input_path', $casti[0].Cesta, '--output_path', "$prace\hustota", '--output_type', 'COLMAP', '--max_image_size', $q.foto) $log
  Assert-Step 'Export poloh' $colmap @('model_converter', '--input_path', "$prace\hustota\sparse", '--output_path', "$prace\txt", '--output_type', 'TXT') $log
  $w = @('-w', $prace, '-v', '2')
  Assert-Step 'Příprava scény' "$mvs\InterfaceCOLMAP.exe" ($w + @('-i', "$prace\hustota", '-o', "$prace\scena.mvs", '--image-folder', "$prace\hustota\images")) $log

  # OpenMVS 2.4.0 pro Windows má kód jen pro grafiky RTX 40 (sm_89), jinde padá na "named symbol not found".
  # Hustý mrak proto na grafice počítá 2.3.0. Výřez kolem předmětu odhadne 2.4.0, starší verze to často neumí.
  $gpu = Get-ChildItem (Join-Path $Koren 'nastroje\openmvs230') -Recurse -Filter 'DensifyPointCloud.exe' -ErrorAction SilentlyContinue | Select-Object -First 1
  $scena = "$prace\scena.mvs"; $nahoru = $null; $sit = $null
  if ($gpu) {
    [void](Invoke-Step 'Výřez kolem předmětu' "$mvs\DensifyPointCloud.exe" ($w + @('-i', $scena, '--export-roi-file', "$prace\vyrez.txt", '--cuda-device', '-2')) $log)
    if (Test-Path "$prace\vyrez.txt") {
      $k = Invoke-Step 'Uložení výřezu' $gpu.FullName ($w + @('-i', $scena, '-o', "$prace\scena_vyrez.mvs", '--import-roi-file', "$prace\vyrez.txt")) $log
      if ($k -eq 0 -and (Test-Path "$prace\scena_vyrez.mvs")) { $scena = "$prace\scena_vyrez.mvs" }
    }
  }

  if ($druh -eq "tvar") {
    $a = @("--resolution-level", "0", "--max-resolution", "640", "--min-resolution", "320", "--number-views-fuse", "4", "--geometric-iters", "4", "--iters", "6")
    $k = 1
    if ($gpu) { $k = Invoke-Step "Hloubky na grafice" $gpu.FullName ($w + @("-i", $scena, "-o", "$prace\husta.mvs", "--estimate-roi", "0", "--crop-to-roi", "1", "--cuda-device", "-1") + $a) $log }
    if ($k -ne 0 -or -not (Test-Path "$prace\husta.ply")) { $k = Invoke-Step "Hloubky na procesoru" "$mvs\DensifyPointCloud.exe" ($w + @("-i", "$prace\scena.mvs", "-o", "$prace\husta.mvs", "--cuda-device", "-2") + $a) $log }
    if ($k -eq 0) { $k = Invoke-Step "Povrch modelu" "$mvs\ReconstructMesh.exe" ($w + @("-i", "$prace\husta.mvs", "-p", "$prace\husta.ply", "-o", "$prace\sit.ply", "--cuda-device", "-2")) $log }
    $r = "NE: hloubky se nepodařilo spočítat"
    if ($k -eq 0) {
      Send-App "krok|Přesný tvar z obrysů"
      if (-not $Aplikace) { Write-Host ("  {0,-34}" -f "Přesný tvar z obrysů") -NoNewline }; $sw = [Diagnostics.Stopwatch]::StartNew()
      try { $r = [Obrys]::Vse("$prace\txt", "$prace\hustota\images", "$prace\sit.ply", "$prace\husta.ply", "$prace\sit_tvar.ply") } catch { $r = "NE: $($_.Exception.Message)" }
      $script:Casy["Přesný tvar z obrysů"] = [math]::Round($sw.Elapsed.TotalSeconds)
      Send-App "konec|0|$($script:Casy["Přesný tvar z obrysů"])"
      if (-not $Aplikace) { Write-Host ("hotovo za {0:mm\:ss}" -f $sw.Elapsed) }
      Add-Content -LiteralPath $log -Value "`r`n### Tvar`r`n$r" -Encoding UTF8
    }
    if ($r -like "OK*") { $sit = "$prace\sit_tvar.ply"; $nahoru = [Tvar]::N }
    else {
      Write-Host "  -> přesný tvar tu nejde použít ($($r -replace '^NE: ')), počítám běžný model"
      $druh = "vysoka"; $q = $predvolby[$druh]; Send-App "zmena|$druh|$($r -replace '^NE: ')"
      Get-ChildItem $prace -File | Where-Object { $_.Name -match "^(depth.*\.dmap|husta\..*|sit\.ply)$" } | Remove-Item
    }
  }

  if (-not $sit) {
  $ok = $false
  if ($gpu) {
    $k = Invoke-Step "Hustý mrak na grafice ($($q.hustota) px)" $gpu.FullName ($w + @('-i', $scena, '-o', "$prace\husta.mvs", '--resolution-level', $q.uroven, '--max-resolution', $q.hustota, '--estimate-roi', '0', '--crop-to-roi', '1', '--cuda-device', '-1')) $log
    $ok = $k -eq 0 -and (Test-Path "$prace\husta.mvs") -and (Test-Path "$prace\husta.ply")
    if (-not $ok) {
      Write-Host '  -> na grafice to nešlo, počítám na procesoru'
      Get-ChildItem $prace -File | Where-Object { $_.Name -match '^(depth.*\.dmap|husta\..*)$' } | Remove-Item
    }
  }
  # Záloha na procesoru. Když dojde paměť, zkusit menší rozlišení.
  if (-not $ok) { foreach ($r in @($q.hustota, 1600, 1200) | Where-Object { $_ -le $q.hustota } | Select-Object -Unique) {
    $k = Invoke-Step "Hustý mrak bodů ($r px)" "$mvs\DensifyPointCloud.exe" ($w + @('-i', "$prace\scena.mvs", '-o', "$prace\husta.mvs", '--resolution-level', $q.uroven, '--max-resolution', $r, '--cuda-device', '-2')) $log
    if ($k -eq 0 -and (Test-Path "$prace\husta.mvs")) { $ok = $true; break }
    Get-ChildItem $prace -Filter 'depth*.dmap' | Remove-Item
  } }
  if (-not $ok) { throw "Výpočet hustého mraku bodů selhal. Podrobnosti: $log" }
  Assert-Step 'Povrch modelu' "$mvs\ReconstructMesh.exe" ($w + @('-i', "$prace\husta.mvs", '-p', "$prace\husta.ply", '-o', "$prace\sit.ply", '--cuda-device', '-2')) $log

  $sit = "$prace\sit.ply"
  # Zpřesnění se 1,7 milionu trojúhelníků zabere skoro celé 4 GB grafiky, větší síť předem zmenšit.
  $limit = 1700000
  if ($q.zjednodusit -eq '1' -and (Get-FaceCount $sit) -gt $limit * 1.05) {
    $k = Invoke-Step 'Zmenšení sítě' "$mvs\ReconstructMesh.exe" ($w + @('-i', "$prace\husta.mvs", '--mesh-file', $sit, '-o', "$prace\sit_mensi.ply", '--target-face-num', $limit, '--cuda-device', '-2')) $log
    if ($k -eq 0 -and (Test-Path "$prace\sit_mensi.ply")) { $sit = "$prace\sit_mensi.ply" }
  }
  # Bez zjednodušení sítě (decimate 1) zůstane asi desetkrát víc detailů. Když nestačí paměť grafiky, zkusit úsporně.
  $pokusy = @(, @("$($q.zpresneni)", $q.zjednodusit)); if ($q.zjednodusit -eq '1') { $pokusy += , @("$($q.zpresneni + 1)", '0') }
  foreach ($v in $pokusy) {
    $k = Invoke-Step "Zpřesnění detailů$(if ($v[1] -eq '0') { ' (úsporně)' })" "$mvs\RefineMesh.exe" ($w + @('-i', "$prace\husta.mvs", '-m', $sit, '-o', "$prace\sit_jemna.ply", '--resolution-level', $v[0], '--scales', $q.scales, '--max-face-area', '16', '--decimate', $v[1], '--cuda-device', '-1')) $log
    if ($k -eq 0 -and (Test-Path "$prace\sit_jemna.ply")) { break }
  }
  if ($k -eq 0 -and (Test-Path "$prace\sit_jemna.ply")) { $sit = "$prace\sit_jemna.ply" } else { Write-Host '  -> pokračuji bez zpřesnění' }
  }
  # TextureMesh z OpenMVS 2.4.0 nechává při vyrovnávání barev černé plochy, proto texturu dělá COLMAP.
  New-Item -ItemType Directory -Force "$prace\textura" | Out-Null
  foreach ($zmenseni in '1', '0.5') {
    Assert-Step 'Textura' $colmap @('mesh_texturer', '--workspace_path', "$prace\hustota", '--input_path', $sit, '--output_path', "$prace\textura", '--MeshTextureMapping.texture_scale_factor', $zmenseni) $log
    $h = New-Object byte[] 24; $s = [IO.File]::OpenRead("$prace\textura\texture.png"); [void]$s.Read($h, 0, 24); $s.Close()
    if ([math]::Max($h[18] * 256 + $h[19], $h[22] * 256 + $h[23]) -le 16384 -and $h[17] -eq 0 -and $h[21] -eq 0) { break }   # víc grafiky neumějí zobrazit
  }
  # Výsledek s prohlížečem, který funguje bez internetu i bez serveru.
  $hotovo = Join-Path $Koren "hotovo\$(Split-Path $prace -Leaf)"
  New-Item -ItemType Directory -Force $hotovo | Out-Null
  Copy-Item "$ZdeJsem\prohlizec.html" "$hotovo\prohlizec.html" -Force
  $kamery = Get-CameraData "$prace\txt"
  Merge-Glb "$prace\textura\mesh.ply" "$prace\textura\texture.png" "$hotovo\model.glb" $kamery $nahoru
  $pouzite = $kamery | ForEach-Object { $_.jmeno }
  $vsechny = Get-ChildItem "$prace\fotky" -Recurse -File | ForEach-Object Name
  $info = @{ nazev = $jmeno; fotek = $pocet; kvalita = $druh; minut = [math]::Round($celkem.Elapsed.TotalMinutes, 1); nepouzite = @($vsechny | Where-Object { $_ -notin $pouzite }); kamery = $kamery; casy = $script:Casy; zdroj = $zdroj; trojuhelniku = (Get-FaceCount "$prace\textura\mesh.ply"); log = $log }
  $utf = New-Object Text.UTF8Encoding $false
  $sw = New-Object IO.StreamWriter("$hotovo\data.js", $false, $utf)
  $sw.Write('window.SKEN=' + ($info | ConvertTo-Json -Depth 6 -Compress) + ";`nwindow.GLB=[];`n")
  $s = [IO.File]::OpenRead("$hotovo\model.glb"); $buf = New-Object byte[] (3 * 4MB)
  while (($n = $s.Read($buf, 0, $buf.Length)) -gt 0) { $sw.Write('GLB.push("' + [Convert]::ToBase64String($buf, 0, $n) + "`");`n") }
  $s.Close(); $sw.Close()

  # Mezivýsledky mají gigabajty a dají se kdykoli spočítat znovu z fotek.
  Get-ChildItem $prace -Filter 'depth*.dmap' | Remove-Item
  Send-App "vysledek|$hotovo"
  Write-Host ("Hotovo za {0:hh\:mm\:ss}: {1}" -f $celkem.Elapsed, "$hotovo\prohlizec.html")
  if (-not $Neotvirat) { Start-Process "$hotovo\prohlizec.html" }
}

function Test-Ready([string]$cesta) {
  try { $s = [IO.File]::Open($cesta, 'Open', 'Read', 'None'); $s.Close(); $true } catch { $false }
}

if ($Vstup) {
  $Vstup = (Resolve-Path -LiteralPath $Vstup).Path
  if (-not $Nazev) { $Nazev = Split-Path $Vstup -Leaf }
  if (-not $Id) { $Id = ConvertTo-SafeName $Nazev }
  if (-not $Aplikace) { New-Model $Vstup $Nazev $Id; return }
  try { New-Model $Vstup $Nazev $Id } catch { Send-App "chyba|$($_.Exception.Message -replace '\r?\n', ' ')"; exit 1 }
  return
}

New-Item -ItemType Directory -Force $Schranka, "$Koren\prace", "$Koren\prijate" | Out-Null
$stavSoubor = "$Koren\zpracovano.txt"
Write-Host "Hlídám složku $Schranka"
Write-Host "Ulož do ní ZIP ze stránky pro focení, nebo složku s fotkami JPEG. Konec: Ctrl+C"
$videno = @{}
while ($true) {
  $zname = @(if (Test-Path $stavSoubor) { Get-Content $stavSoubor -Encoding UTF8 })
  $ukoly = @()
  $zipy = foreach ($z in Get-ChildItem -LiteralPath $Schranka -File -Filter '*.zip') {
    if ($z.Name -match '^(?<n>.+)__(?<id>[a-z0-9]+)-r(?<r>\d+)__(?<c>\d+)z(?<z>\d+)(?: ?\(?\d+\)?)?\.zip$') {
      [pscustomobject]@{ Soubor = $z; Nazev = $Matches.n; Klic = "$($Matches.id)-r$($Matches.r)"; Cast = [int]$Matches.c; Z = [int]$Matches.z }
    }
  }
  foreach ($g in $zipy | Group-Object Klic) {
    if ($g.Name -in $zname) { continue }
    $casti = @($g.Group | Sort-Object Cast -Unique); $podpis = "$($casti.Count)/$($casti[0].Z)"
    if ($casti.Count -lt $casti[0].Z) {
      if ($videno[$g.Name] -ne $podpis) { Write-Host "$($casti[0].Nazev): zatím $podpis částí, čekám na zbytek"; $videno[$g.Name] = $podpis }
      continue
    }
    if (@($casti | Where-Object { -not (Test-Ready $_.Soubor.FullName) }).Count) { continue }
    $ukoly += [pscustomobject]@{ Klic = $g.Name; Nazev = $casti[0].Nazev; Zipy = $casti.Soubor.FullName; Slozka = $null }
  }
  foreach ($d in Get-ChildItem -LiteralPath $Schranka -Directory) {
    $fotky = @(Get-ChildItem -LiteralPath $d.FullName -Recurse -File | Where-Object { $_.Extension -match '^\.(jpe?g|heic)$' })
    $klic = "slozka:$($d.Name):$($fotky.Count)"
    if (-not $fotky -or $klic -in $zname) { continue }
    # Složka se může ještě synchronizovat: počkat, až se minutu nezmění.
    if (-not $videno[$klic]) { $videno[$klic] = Get-Date; Write-Host "$($d.Name): $($fotky.Count) fotek, čekám minutu, jestli nepřibudou další" }
    if ($Jednou -or ((Get-Date) - $videno[$klic]).TotalSeconds -ge 60) { $ukoly += [pscustomobject]@{ Klic = $klic; Nazev = $d.Name; Zipy = $null; Slozka = $d.FullName } }
  }
  foreach ($u in $ukoly) {
    try {
      $id = (ConvertTo-SafeName $u.Nazev)
      $zdroj = $u.Slozka
      if ($u.Zipy) {
        $id += "_$($u.Klic)"; $zdroj = "$Koren\prijate\$id"
        New-Item -ItemType Directory -Force $zdroj | Out-Null
        foreach ($c in $u.Zipy) {
          $a = [IO.Compression.ZipFile]::OpenRead($c)
          try { foreach ($e in $a.Entries) { if ($e.Name -match '^[\w.-]+\.(jpg|jpeg|json)$') { [IO.Compression.ZipFileExtensions]::ExtractToFile($e, "$zdroj\$($e.Name)", $true) } } } finally { $a.Dispose() }
        }
      }
      New-Model $zdroj $u.Nazev $id
    } catch { Write-Host "CHYBA u '$($u.Nazev)': $($_.Exception.Message)" -ForegroundColor Red }
    Add-Content -LiteralPath $stavSoubor -Value $u.Klic -Encoding UTF8
  }
  if ($Jednou) { break }
  Start-Sleep -Seconds 5
}
