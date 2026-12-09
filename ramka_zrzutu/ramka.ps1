# Ramka zrzutu: uruchamia ramke (kompiluje ramka.cs wbudowanym kompilatorem .NET, bez instalacji).
# Uzycie: ramka.bat (normalnie) albo: powershell -STA -ExecutionPolicy Bypass -File ramka.ps1 -Test
param([switch]$Test)
$ErrorActionPreference = 'Stop'
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
try {
    Add-Type -AssemblyName System.Windows.Forms, System.Drawing
    $src = [System.IO.File]::ReadAllText((Join-Path $dir 'ramka.cs'), [System.Text.Encoding]::UTF8)
    Add-Type -TypeDefinition $src -ReferencedAssemblies System.Windows.Forms, System.Drawing -Language CSharp
    $code = [RamkaZrzutu.App]::Run($dir, [bool]$Test)
    exit $code
} catch {
    $msg = $_.Exception.ToString()
    if ($Test) { Write-Host "BLAD: $msg"; exit 2 }
    [System.Windows.Forms.MessageBox]::Show($msg, 'Ramka zrzutu - blad') | Out-Null
    exit 2
}
