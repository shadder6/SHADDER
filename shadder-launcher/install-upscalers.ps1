# SHADDER v9.0 — Official Upscaler & Frame Generation Library Installer
# Downloads SHA-256-verified NVIDIA DLSS, AMD FidelityFX FSR 3.1.6, and
# NVIDIA Streamline 2.14.16 directly from NVIDIA's and AMD's official GitHub
# repositories into engine-v4\dlss, engine-v4\fsr, and engine-v4\streamline.

$ErrorActionPreference = 'Stop'
$bin = Join-Path $PSScriptRoot 'engine-v4'
if (-not (Test-Path -LiteralPath $bin)) { $bin = $PSScriptRoot }

[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
$ProgressPreference = 'SilentlyContinue'

$sets = @(
    @{
        name  = 'dlss'
        what  = 'NVIDIA DLSS 310.9.16 (upscaling on RTX GPUs)'
        from  = 'github.com/NVIDIA/DLSS'
        size  = '~56 MB'
        base  = 'https://github.com/NVIDIA/DLSS/raw/9981c6350dc58c0ce21f024fd65e31e851c31689/lib/Windows_x86_64/rel'
        files = [ordered]@{
            'nvngx_dlss.dll' = 'd00b5b0ab29c3ca101b70c3a5ecb3a01b7ef33766a3383a28a18623083e6123e'
        }
    },
    @{
        name  = 'fsr'
        what  = 'AMD FidelityFX 2.4.0 (FSR 3.1.6 upscaling & HUD-less Frame Generation on any GPU)'
        from  = 'github.com/GPUOpen-LibrariesAndSDKs/FidelityFX-SDK'
        size  = '~84 MB'
        base  = 'https://github.com/GPUOpen-LibrariesAndSDKs/FidelityFX-SDK/raw/7539ae8b6568ad29ed78a753404351daf3b5cca7/Kits/FidelityFX/signedbin'
        files = [ordered]@{
            'amd_fidelityfx_loader_dx12.dll'          = 'e2191d3c0828be45eb8affd4e3ec0378f2293adc345b772a7170edcf3b021ecb'
            'amd_fidelityfx_upscaler_dx12.dll'        = 'aad4fccccb29084a655f9a4f9f613bd22c8c03fb4a0f8840148cc6543b4ccace'
            'amd_fidelityfx_framegeneration_dx12.dll' = 'e6843252f58b0341a0d80f6a20bc0d840643ee95bc48c22cac08745344577bb6'
        }
    },
    @{
        name    = 'streamline'
        what    = 'NVIDIA Streamline 2.14.16 (DLSS Frame Gen — RTX 40/50 native, OR RTX 20/30 with MFG Unlocker!)'
        from    = 'github.com/NVIDIA-RTX/Streamline'
        size    = '~276 MB download (10 MB kept)'
        archive = 'https://github.com/NVIDIA-RTX/Streamline/releases/download/v2.14.16/streamline-sdk-v2.14.16.zip'
        sha256  = '32041e51db0cab709a271b72a352281b690c2abbd669a827809401a5dd23956b'
        inside  = 'bin/x64/'
        files   = [ordered]@{
            'sl.interposer.dll' = ''
            'sl.common.dll'     = ''
            'sl.dlss_g.dll'     = ''
            'sl.reflex.dll'     = ''
            'sl.pcl.dll'        = ''
            'nvngx_dlssg.dll'   = ''
        }
    }
)

Write-Host '=== SHADDER v9.0 — Official Upscaler & Frame Generation Installer ===' -ForegroundColor Cyan

foreach ($s in $sets) {
    $dir = Join-Path $bin $s.name
    $missing = @($s.files.Keys | Where-Object { -not (Test-Path -LiteralPath (Join-Path $dir $_)) })
    Write-Host ''
    if ($missing.Count -eq 0) {
        Write-Host "[OK] $($s.what) already installed in $dir" -ForegroundColor Green
        continue
    }
    Write-Host "$($s.what)" -ForegroundColor Yellow
    $ans = Read-Host "Download from $($s.from) ($($s.size))? [Y/n]"
    if ($ans -match '^\s*n') {
        Write-Host '  Skipped.' -ForegroundColor DarkGray
        continue
    }
    New-Item -ItemType Directory -Force $dir | Out-Null
    try {
        if ($s.archive) {
            $part = Join-Path $dir 'archive.part'
            Write-Host '  Downloading archive...'
            Invoke-WebRequest -Uri $s.archive -OutFile $part -UseBasicParsing
            $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $part).Hash
            if ($hash -ne $s.sha256) {
                Remove-Item -LiteralPath $part -Force
                throw "SHA-256 mismatch: $hash"
            }
            Add-Type -AssemblyName System.IO.Compression.FileSystem
            $zip = [IO.Compression.ZipFile]::OpenRead($part)
            try {
                foreach ($f in $missing) {
                    $entry = $zip.Entries | Where-Object { $_.FullName -eq "$($s.inside)$f" } | Select-Object -First 1
                    if (-not $entry) { throw "Archive missing $($s.inside)$f" }
                    [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, (Join-Path $dir $f), $true)
                }
            } finally {
                $zip.Dispose()
            }
            Remove-Item -LiteralPath $part -Force
        } else {
            foreach ($f in $missing) {
                $part = Join-Path $dir "$f.part"
                Write-Host "  Downloading $f..."
                Invoke-WebRequest -Uri "$($s.base)/$f" -OutFile $part -UseBasicParsing
                $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $part).Hash
                if ($hash -ne $s.files[$f]) {
                    Remove-Item -LiteralPath $part -Force
                    throw "SHA-256 mismatch for ${f}: $hash"
                }
                Move-Item -LiteralPath $part -Destination (Join-Path $dir $f) -Force
            }
        }
        Write-Host "  [OK] Installed $($s.name) into $dir" -ForegroundColor Green
    } catch {
        Write-Host "  [ERROR] Failed to install $($s.name): $_" -ForegroundColor Red
    }
}

Write-Host ''
Write-Host 'All done! You can now launch Shadder.exe.' -ForegroundColor Cyan
