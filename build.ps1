$ErrorActionPreference = "Stop"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$src = Join-Path $PSScriptRoot "MicVolumeLock.cs"
$out = Join-Path $PSScriptRoot "MicVolumeLock.exe"

if (-not (Test-Path $csc)) {
    Write-Error "Compiler .NET Framework (csc.exe) tidak ditemukan di $csc"
    exit 1
}

& $csc `
    /target:winexe `
    /optimize+ `
    /out:$out `
    /reference:System.Windows.Forms.dll `
    /reference:System.Drawing.dll `
    $src

if ($LASTEXITCODE -eq 0) {
    Write-Host "Berhasil build: $out" -ForegroundColor Green
} else {
    exit $LASTEXITCODE
}
