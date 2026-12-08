# Builds the app and the installer / Compila la app y el instalador
# Requires / Requiere: .NET 9 SDK (Windows)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$opts = '-c','Release','-r','win-x64','--self-contained','true','-p:PublishSingleFile=true','-p:IncludeNativeLibrariesForSelfExtract=true','-p:EnableCompressionInSingleFile=true','-o','publish'

Push-Location "$root\app";       dotnet publish @opts; Pop-Location   # app\publish\ControlDeHoras.exe
Push-Location "$root\installer"; dotnet publish @opts; Pop-Location   # installer\publish\Instalar-Control-de-Horas.exe

Write-Host ""
Write-Host "Ready / Listo:"
Write-Host "  $root\app\publish\ControlDeHoras.exe  (portable)"
Write-Host "  $root\installer\publish\Instalar-Control-de-Horas.exe  (setup wizard / asistente)"
