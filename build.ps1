# Builds CapellixQuiet with the C# compiler that ships with Windows (.NET Framework 4.x). No SDK needed.
#   .\build.ps1            -> bin\CapellixQuiet.exe
#   .\build.ps1 -Package   -> also dist\CapellixQuiet-Setup.exe and dist\CapellixQuiet-Setup.exe.sha256
param([switch]$Package)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
$refs = 'System.dll', 'System.Core.dll', 'System.Drawing.dll', 'System.Windows.Forms.dll', 'Microsoft.VisualBasic.dll' |
        ForEach-Object { '/reference:' + (Join-Path $fw $_) }
$sources = (Get-ChildItem -LiteralPath "$root\src" -Filter '*.cs').FullName
$bin = Join-Path $root 'bin'
$obj = Join-Path $root 'obj'
New-Item -ItemType Directory -Force $bin, $obj | Out-Null
$out = Join-Path $bin 'CapellixQuiet.exe'
$ico = Join-Path $root 'src\logo.ico'     # the logo (exe icon, and embedded as a resource for windows and tray)

$cscArgs = @('/nologo', '/codepage:65001', '/target:winexe', '/platform:anycpu', '/optimize+',
             "/win32manifest:$root\src\App.manifest", "/win32icon:$ico", "/resource:$ico,logo.ico", "/resource:$root\src\hub.ico,hub.ico", "/out:$out") + $refs
& $csc @cscArgs $sources
if ($LASTEXITCODE) { throw 'Kompilierung fehlgeschlagen.' }
$version = (Get-Item $out).VersionInfo.FileVersion
Write-Host "Gebaut: $out ($version)"

if ($Package) {
    $dist = Join-Path $root 'dist'
    New-Item -ItemType Directory -Force $dist | Out-Null
    $setup = Join-Path $dist 'CapellixQuiet-Setup.exe'
    Copy-Item $out $setup -Force
    $hash = (Get-FileHash $setup -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath "$setup.sha256" -Value "$hash  CapellixQuiet-Setup.exe" -Encoding ascii -NoNewline
    Write-Host "Paket: $setup"
    Write-Host "SHA256: $hash"
}
