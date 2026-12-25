param(
    [Parameter(Mandatory = $true)]
    [string]$MsixDir,

    [Parameter(Mandatory = $true)]
    [string]$OutputDir,

    [Parameter(Mandatory = $true)]
    [string]$BundleFileName,

    [Parameter(Mandatory = $true)]
    [string]$UploadFileName,

    [string]$CertBase64 = "",
    [string]$CertPassword = ""
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function Find-WindowsSdkTool {
    param([Parameter(Mandatory = $true)][string]$ToolName)

    $cmd = Get-Command $ToolName -ErrorAction SilentlyContinue
    if ($cmd) {
        return $cmd.Source
    }

    $searchRoots = @()
    if ($env:WindowsSdkDir) {
        $searchRoots += (Join-Path $env:WindowsSdkDir "bin")
    }
    $defaultKitBin = Join-Path ${env:ProgramFiles(x86)} "Windows Kits\10\bin"
    if (Test-Path $defaultKitBin) {
        $searchRoots += $defaultKitBin
    }
    $vswhere = Join-Path ${env:ProgramFiles(x86)} "Microsoft Visual Studio\Installer\vswhere.exe"
    if (Test-Path $vswhere) {
        $vsPath = & $vswhere -latest -products * -property installationPath 2>$null
        if ($vsPath) {
            $bundled = Join-Path $vsPath "SDK"
            if (Test-Path $bundled) {
                $searchRoots += $bundled
            }
        }
    }

    foreach ($root in $searchRoots | Select-Object -Unique) {
        if (-not (Test-Path $root)) { continue }
        $candidates = Get-ChildItem -Path $root -Filter $ToolName -Recurse -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -match '\\x64\\' } |
            Sort-Object FullName -Descending
        if ($candidates) {
            return $candidates[0].FullName
        }
    }

    throw "Could not locate '$ToolName' in PATH, WindowsSdkDir, vswhere, or Windows Kits\10\bin."
}

$msixFiles = @(Get-ChildItem -Path $MsixDir -Filter "*.msix" -File)
if ($msixFiles.Count -lt 1) {
    throw "No .msix files found in $MsixDir"
}

New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
$resolvedOutputDir = (Resolve-Path $OutputDir).Path
$bundlePath = Join-Path $resolvedOutputDir $BundleFileName
$uploadPath = Join-Path $resolvedOutputDir $UploadFileName

$stagingDir = Join-Path ([System.IO.Path]::GetTempPath()) ("tk-bundle-stage-" + [Guid]::NewGuid().ToString("N"))
$tempPfxPath = $null

try {
    New-Item -ItemType Directory -Force -Path $stagingDir | Out-Null
    foreach ($file in $msixFiles) {
        Copy-Item -Path $file.FullName -Destination $stagingDir -Force
    }

    $makeAppx = Find-WindowsSdkTool -ToolName "makeappx.exe"
    Write-Host "Bundling $($msixFiles.Count) MSIX package(s) using $makeAppx -> $bundlePath"
    & $makeAppx bundle /d $stagingDir /p $bundlePath /o
    if ($LASTEXITCODE -ne 0) {
        throw "makeappx.exe bundle failed with exit code $LASTEXITCODE."
    }

    # Optional signing from CI secret (Store submission does not need it; Microsoft re-signs).
    $effectiveCertBase64 = if (-not [string]::IsNullOrWhiteSpace($CertBase64)) { $CertBase64 } else { $env:MSIX_CERT_BASE64 }
    $effectiveCertPassword = if (-not [string]::IsNullOrWhiteSpace($CertPassword)) { $CertPassword } else { $env:MSIX_CERT_PASSWORD }

    if (-not [string]::IsNullOrWhiteSpace($effectiveCertBase64)) {
        $signtool = Find-WindowsSdkTool -ToolName "signtool.exe"
        $tempPfxPath = Join-Path ([System.IO.Path]::GetTempPath()) ("tk-cert-" + [Guid]::NewGuid().ToString("N") + ".pfx")
        [System.IO.File]::WriteAllBytes($tempPfxPath, [Convert]::FromBase64String($effectiveCertBase64))

        $signArgs = @("sign", "/fd", "SHA256", "/f", $tempPfxPath)
        if (-not [string]::IsNullOrWhiteSpace($effectiveCertPassword)) {
            $signArgs += @("/p", $effectiveCertPassword)
        }
        $signArgs += $bundlePath

        Write-Host "Signing MSIX bundle using $signtool"
        & $signtool @signArgs
        if ($LASTEXITCODE -ne 0) {
            throw "signtool.exe failed with exit code $LASTEXITCODE."
        }
    }
    else {
        Write-Warning "No signing certificate provided (MSIX_CERT_BASE64 is empty). Generated UNSIGNED MSIX bundle: $bundlePath"
    }

    # Create .msixupload (ZIP containing the .msixbundle, as Partner Center expects)
    if (Test-Path $uploadPath) {
        Remove-Item -Path $uploadPath -Force
    }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [System.IO.Compression.ZipFile]::Open($uploadPath, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
            $zip,
            $bundlePath,
            [System.IO.Path]::GetFileName($bundlePath),
            [System.IO.Compression.CompressionLevel]::Optimal)
    }
    finally {
        $zip.Dispose()
    }

    Write-Host "Created MSIXBUNDLE: $bundlePath"
    Write-Host "Created MSIXUPLOAD: $uploadPath"
}
finally {
    if ($tempPfxPath -and (Test-Path $tempPfxPath)) {
        Remove-Item -Path $tempPfxPath -Force -ErrorAction SilentlyContinue
    }
    if (Test-Path $stagingDir) {
        Remove-Item -Path $stagingDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}
