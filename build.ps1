# Builds the app and the installer.
# Requires: .NET 9 SDK (Windows)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$opts = '-c','Release','-r','win-x64','--self-contained','true','-p:PublishSingleFile=true','-p:IncludeNativeLibrariesForSelfExtract=true','-p:EnableCompressionInSingleFile=true','-o','publish'

Push-Location "$root\app";       dotnet publish @opts; Pop-Location   # app\publish\ControlDeHoras.exe
Push-Location "$root\installer"; dotnet publish @opts; Pop-Location   # installer\publish\Control-de-Horas-Setup.exe

Write-Host ""
Write-Host "Ready:"
Write-Host "  $root\app\publish\ControlDeHoras.exe  (portable app)"
Write-Host "  $root\installer\publish\Control-de-Horas-Setup.exe  (setup wizard)"
