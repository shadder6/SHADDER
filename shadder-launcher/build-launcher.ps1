# Build portable Shadder.exe from shadder-launcher\Program.cs using built-in Windows .NET Framework 4.x csc.exe
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc  = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$wpf  = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF'
if (-not (Test-Path $csc)) { throw "csc.exe not found at $csc" }

$outExe = Join-Path (Split-Path -Parent $here) 'Shadder.exe'
$ico    = Join-Path $here 'assets\shadder.ico'
$hero   = Join-Path $here 'assets\hero.jpg'
$svi    = Join-Path $here 'assets\svi_icon.png'

$args = @(
    '/nologo',
    '/codepage:65001',
    '/target:winexe',
    '/platform:x64',
    '/optimize+',
    "/out:$outExe",
    "/win32icon:$ico",
    "/resource:$hero,hero.jpg",
    "/resource:$svi,svi_icon.png",
    "/resource:$ico,shadder.ico",
    '/r:System.dll',
    '/r:System.Core.dll',
    '/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll',
    '/r:System.IO.Compression.dll',
    '/r:System.IO.Compression.FileSystem.dll',
    '/r:System.Xaml.dll',
    "/r:$wpf\PresentationCore.dll",
    "/r:$wpf\PresentationFramework.dll",
    "/r:$wpf\WindowsBase.dll",
    (Join-Path $here 'Program.cs')
)

& $csc @args
if ($LASTEXITCODE -ne 0) { throw "csc.exe failed with exit code $LASTEXITCODE" }
Write-Host "Built $outExe ($([math]::Round((Get-Item $outExe).Length / 1KB, 1)) KB)" -ForegroundColor Green
