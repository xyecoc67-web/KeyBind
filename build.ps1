$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

Write-Host "=== Сборка KeyBind Studio ===" -ForegroundColor Cyan

if (-not (Test-Path "$root\assets\app.ico")) {
    powershell -ExecutionPolicy Bypass -File "$root\assets\generate_icon.ps1"
}

$distDir = "$root\dist"
if (-not (Test-Path $distDir)) {
    New-Item -ItemType Directory -Path $distDir -Force | Out-Null
}

$fwDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$wpfDir = "$fwDir\WPF"
$csc = "$fwDir\csc.exe"

if (-not (Test-Path $csc)) {
    throw "Компилятор C# не найден по пути: $csc"
}

$sources = Get-ChildItem -Path "$root\src" -Filter "*.cs" -Recurse | Select-Object -ExpandProperty FullName

$refs = @(
    "/r:System.dll",
    "/r:System.Core.dll",
    "/r:System.Data.dll",
    "/r:System.Drawing.dll",
    "/r:System.Management.dll",
    "/r:System.Net.dll",
    "/r:System.Web.Extensions.dll",
    "/r:System.Windows.Forms.dll",
    "/r:System.Xaml.dll",
    "/r:System.Xml.dll",
    "/r:$wpfDir\WindowsBase.dll",
    "/r:$wpfDir\PresentationCore.dll",
    "/r:$wpfDir\PresentationFramework.dll"
)

$outExe = "$distDir\KeyBindStudio.exe"

$argsList = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/platform:x64",
    "/utf8output",
    "/win32icon:$root\assets\app.ico",
    "/win32manifest:$root\assets\app.manifest",
    "/out:$outExe"
) + $refs + $sources

& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "Ошибка компиляции KeyBindStudio.exe (код $LASTEXITCODE)"
}

$sizeKb = [Math]::Round((Get-Item $outExe).Length / 1KB, 1)
Write-Host "УСПЕШНО СОБРАН: $outExe ($sizeKb КБ)" -ForegroundColor Green

$iscc = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
if (-not (Test-Path $iscc)) { $iscc = "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" }
if (-not (Test-Path $iscc)) { $iscc = "C:\Program Files\Inno Setup 6\ISCC.exe" }

if ((Test-Path $iscc) -and (Test-Path "$root\installer\KeyBindStudio.iss")) {
    Write-Host "=== Сборка установщика Inno Setup ===" -ForegroundColor Cyan
    & $iscc "$root\installer\KeyBindStudio.iss"
    if ($LASTEXITCODE -ne 0) {
        throw "Ошибка сборки установщика Inno Setup (код $LASTEXITCODE)"
    }
    Write-Host "Установщик успешно собран!" -ForegroundColor Green
}
