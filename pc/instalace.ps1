# Stáhne COLMAP a OpenMVS do složky uživatele. Nic neinstaluje do systému.
param([string]$Koren = "$env:USERPROFILE\3DSken")
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = 'Tls12'

$balicky = @(
  @{ Jmeno = 'colmap'; Exe = 'colmap.exe'; Soubor = 'colmap-x64-windows-cuda.zip'
     Url = 'https://github.com/colmap/colmap/releases/download/4.2.1/colmap-x64-windows-cuda.zip'
     Sha = 'e9c5cbd84c2ea986d2e970a2473fc2d2e6b34a2cdcf5d3df2765c319a63af881' },
  @{ Jmeno = 'openmvs'; Exe = 'DensifyPointCloud.exe'; Soubor = 'OpenMVS_Windows_x64_CUDA.7z'
     Url = 'https://github.com/cdcseacave/openMVS/releases/download/v2.4.0/OpenMVS_Windows_x64_CUDA.7z'
     Sha = '6aac6b14ef478e501d2514cd1d74ed20e659b53b3bc2835d45a473ddfb921621' },
  # Verze 2.4.0 má kód jen pro grafiky RTX 40. Na ostatních počítá hustý mrak bodů 2.3.0.
  @{ Jmeno = 'openmvs230'; Exe = 'DensifyPointCloud.exe'; Soubor = 'OpenMVS_Windows_x64.7z'
     Url = 'https://github.com/cdcseacave/openMVS/releases/download/v2.3.0/OpenMVS_Windows_x64.7z'
     Sha = 'e1b7ae31ad078160059005b1bfed10280c14e99ee2579f5f806ccaff05c784ca' }
)

$nastroje = Join-Path $Koren 'nastroje'
New-Item -ItemType Directory -Force $nastroje | Out-Null

foreach ($b in $balicky) {
  $cil = Join-Path $nastroje $b.Jmeno
  if ((Test-Path $cil) -and (Get-ChildItem $cil -Recurse -Filter $b.Exe | Select-Object -First 1)) {
    Write-Host "$($b.Jmeno): už je připraveno"; continue
  }
  $arch = Join-Path $nastroje $b.Soubor
  Write-Host "$($b.Jmeno): stahuji $($b.Soubor) ..."
  & curl.exe -L --fail --silent --show-error -o $arch $b.Url
  if ($LASTEXITCODE -ne 0) { throw "Stažení $($b.Soubor) selhalo." }
  $sha = (Get-FileHash $arch -Algorithm SHA256).Hash.ToLower()
  if ($sha -ne $b.Sha) { Remove-Item $arch; throw "Kontrolní součet $($b.Soubor) nesouhlasí, soubor jsem smazal." }
  New-Item -ItemType Directory -Force $cil | Out-Null
  & "$env:SystemRoot\System32\tar.exe" -xf $arch -C $cil
  if ($LASTEXITCODE -ne 0) { throw "Rozbalení $($b.Soubor) selhalo." }
  Remove-Item $arch
  if (-not (Get-ChildItem $cil -Recurse -Filter $b.Exe | Select-Object -First 1)) { throw "V balíčku chybí $($b.Exe)." }
  Write-Host "$($b.Jmeno): hotovo"
}
