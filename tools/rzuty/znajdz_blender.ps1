# Wypisuje pełną ścieżkę do najnowszego blender.exe (dla zrob_rzutnie.bat). Blender nie musi być w PATH.
$kandydaci = @()
$miejsca = @(
  "$env:ProgramFiles\Blender Foundation",
  "${env:ProgramFiles(x86)}\Steam\steamapps\common\Blender",
  "$env:ProgramFiles\Steam\steamapps\common\Blender",
  "$env:LOCALAPPDATA\Programs\Blender Foundation"
)
foreach ($m in $miejsca) {
  if ($m -and (Test-Path $m)) { $kandydaci += Get-ChildItem $m -Recurse -Filter blender.exe -ErrorAction SilentlyContinue }
}
if (-not $kandydaci) {
  # skojarzenie plików .blend z instalatora
  try {
    $cmd = (Get-ItemProperty 'Registry::HKEY_CLASSES_ROOT\blendfile\shell\open\command' -ErrorAction Stop).'(default)'
    if ($cmd -match '"([^"]+\.exe)"') { $kandydaci += Get-Item $Matches[1] }
  } catch {}
}
if (-not $kandydaci) {
  $w = Get-Command blender.exe -ErrorAction SilentlyContinue
  if ($w) { $kandydaci += Get-Item $w.Source }
}
if ($kandydaci) {
  ($kandydaci | Sort-Object { $_.VersionInfo.FileVersionRaw } -Descending | Select-Object -First 1).FullName
}
