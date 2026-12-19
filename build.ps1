$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

$csc = Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    $csc = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
}
if (-not (Test-Path $csc)) {
    throw "Cannot find .NET Framework 4.x csc.exe"
}

$outName = [string]::Concat([char]0x5F52, [char]0x65F6) + ".exe"
$outPath = Join-Path $root $outName
$sources = Get-ChildItem -Path (Join-Path $root "src") -Filter "*.cs" | Sort-Object Name | ForEach-Object { $_.FullName }

$args = @(
    "/nologo",
    "/noconfig",
    "/target:winexe",
    "/optimize+",
    "/debug-",
    "/platform:x86",
    "/codepage:65001",
    "/utf8output",
    "/win32manifest:src\app.manifest",
    "/win32icon:assets\app.ico",
    "/resource:assets\app.ico,GuiShi.app.ico",
    "/reference:System.dll",
    "/reference:System.Core.dll",
    "/reference:System.Drawing.dll",
    "/reference:System.Windows.Forms.dll",
    "/out:$outPath"
) + $sources

& $csc @args
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$info = Get-Item $outPath
Write-Output ("Built: " + $info.FullName + " (" + $info.Length + " bytes)")
