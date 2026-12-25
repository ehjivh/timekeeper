param(
    [Parameter(Mandatory = $true)]
    [string]$PublishDir,

    [Parameter(Mandatory = $true)]
    [string]$OutputDir,

    [Parameter(Mandatory = $true)]
    [ValidateSet("x64", "arm64")]
    [string]$Architecture,

    [string]$Version = "",
    [string]$IdentityName = "",
    [string]$IdentityPublisher = "",
    [string]$PublisherDisplayName = "",
    [string]$MsixFileName = "",
    [string]$MsixUploadFileName = "",
    [string]$CertBase64 = "",
    [string]$CertPassword = "",
    [string]$PythonExe = "python",
    [switch]$SkipMsixUpload
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$RepoRoot = Resolve-Path (Join-Path $PSScriptRoot "..\..")
$ManifestTemplatePath = Join-Path $PSScriptRoot "AppxManifest.xml"
$IconScriptPath = Join-Path $RepoRoot "tools\generate_icons.py"
$PropsPath = Join-Path $RepoRoot "Directory.Build.props"

function Resolve-NormalizedMsixVersion {
    param([string]$InputVersion)

    $raw = $InputVersion.Trim()
    if ([string]::IsNullOrWhiteSpace($raw)) {
        [xml]$props = Get-Content -Path $PropsPath -Encoding UTF8
        $raw = ($props.Project.PropertyGroup.Version | Select-Object -First 1).Trim()
    }

    if ($raw -notmatch '^\d+\.\d+\.\d+(\.\d+)?$') {
        throw "Invalid version format '$raw'. Expected 3-part (X.Y.Z) or 4-part (X.Y.Z.W)."
    }

    $parts = $raw.Split('.')
    $nums = @()
    foreach ($p in $parts) {
        $n = [int]$p
        if ($n -lt 0 -or $n -gt 65535) {
            throw "Version segment '$p' is out of MSIX range (0..65535)."
        }
        $nums += $n
    }

    if ($nums.Count -eq 3) {
        $nums += 0
    }

    return @{
        Display = $raw
        Msix = "$($nums[0]).$($nums[1]).$($nums[2]).$($nums[3])"
    }
}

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

function Escape-XmlAttribute {
    param([string]$Value)
    return [System.Security.SecurityElement]::Escape($Value)
}

if (-not (Test-Path $PublishDir)) {
    throw "PublishDir does not exist: $PublishDir"
}

$ver = Resolve-NormalizedMsixVersion -InputVersion $Version
$displayVersion = $ver.Display
$msixVersion = $ver.Msix

# Identity values: parameter -> environment variable -> Store defaults
# Publisher / PublisherDisplayName are the developer account values (same as AstroFrame).
# Identity Name must match the app reserved in Partner Center; override via parameter/env if it differs.
$testDefaultName = "Tatsuki.TimeKeeper"
$testDefaultPublisher = "CN=6FF133DD-3322-4764-A9BC-3AC5510DAB0D"
$testDefaultDisplay = "Tatsuki"

if ([string]::IsNullOrWhiteSpace($IdentityName)) {
    $IdentityName = if ($env:MSIX_IDENTITY_NAME) { $env:MSIX_IDENTITY_NAME } else { $testDefaultName }
}
if ([string]::IsNullOrWhiteSpace($IdentityPublisher)) {
    $IdentityPublisher = if ($env:MSIX_IDENTITY_PUBLISHER) { $env:MSIX_IDENTITY_PUBLISHER } else { $testDefaultPublisher }
}
if ([string]::IsNullOrWhiteSpace($PublisherDisplayName)) {
    $PublisherDisplayName = if ($env:MSIX_PUBLISHER_DISPLAY_NAME) { $env:MSIX_PUBLISHER_DISPLAY_NAME } else { $testDefaultDisplay }
}

Write-Host "MSIX Identity: $IdentityName / $IdentityPublisher / $PublisherDisplayName"

if ([string]::IsNullOrWhiteSpace($MsixFileName)) {
    $MsixFileName = "TimeKeeper-$displayVersion-windows-$Architecture.msix"
}
if ([string]::IsNullOrWhiteSpace($MsixUploadFileName)) {
    $MsixUploadFileName = [System.IO.Path]::ChangeExtension($MsixFileName, ".msixupload")
}

New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
$resolvedOutputDir = (Resolve-Path $OutputDir).Path
$msixPath = Join-Path $resolvedOutputDir $MsixFileName
$msixUploadPath = Join-Path $resolvedOutputDir $MsixUploadFileName

$stagingDir = Join-Path ([System.IO.Path]::GetTempPath()) ("tk-msix-stage-" + [Guid]::NewGuid().ToString("N"))
$tempPfxPath = $null

try {
    New-Item -ItemType Directory -Force -Path $stagingDir | Out-Null
    Copy-Item -Path (Join-Path $PublishDir "*") -Destination $stagingDir -Recurse -Force

    # Generate MSIX visual assets
    $assetsDir = Join-Path $stagingDir "Assets"
    & $PythonExe $IconScriptPath --target windows --output $assetsDir
    if ($LASTEXITCODE -ne 0) {
        throw "Icon generation failed with exit code $LASTEXITCODE."
    }

    # Render AppxManifest.xml
    $manifest = Get-Content -Path $ManifestTemplatePath -Raw -Encoding UTF8
    $manifest = $manifest.Replace("{{IDENTITY_NAME}}", (Escape-XmlAttribute $IdentityName))
    $manifest = $manifest.Replace("{{IDENTITY_PUBLISHER}}", (Escape-XmlAttribute $IdentityPublisher))
    $manifest = $manifest.Replace("{{PUBLISHER_DISPLAY_NAME}}", (Escape-XmlAttribute $PublisherDisplayName))
    $manifest = $manifest.Replace("{{VERSION}}", (Escape-XmlAttribute $msixVersion))
    $manifest = $manifest.Replace("{{PROCESSOR_ARCHITECTURE}}", (Escape-XmlAttribute $Architecture))
    $manifestOutPath = Join-Path $stagingDir "AppxManifest.xml"
    [System.IO.File]::WriteAllText($manifestOutPath, $manifest, (New-Object System.Text.UTF8Encoding($false)))

    # Validate rendered manifest XML
    [void][xml](Get-Content -Path $manifestOutPath -Raw -Encoding UTF8)

    $makeAppx = Find-WindowsSdkTool -ToolName "makeappx.exe"
    Write-Host "Packing MSIX using $makeAppx -> $msixPath"
    & $makeAppx pack /d $stagingDir /p $msixPath /o
    if ($LASTEXITCODE -ne 0) {
        throw "makeappx.exe failed with exit code $LASTEXITCODE."
    }

    # Optional signing from CI secret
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
        $signArgs += $msixPath

        Write-Host "Signing MSIX using $signtool"
        & $signtool @signArgs
        if ($LASTEXITCODE -ne 0) {
            throw "signtool.exe failed with exit code $LASTEXITCODE."
        }
    }
    else {
        Write-Warning "No signing certificate provided (MSIX_CERT_BASE64 is empty). Generated UNSIGNED MSIX: $msixPath"
    }

    Write-Host "Created MSIX:       $msixPath"

    # Create .msixupload (ZIP containing the .msix) unless the bundle script handles it
    if ($SkipMsixUpload) {
        Write-Host "Skipping per-architecture .msixupload (bundle script creates the Store upload package)."
    }
    else {
        if (Test-Path $msixUploadPath) {
            Remove-Item -Path $msixUploadPath -Force
        }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [System.IO.Compression.ZipFile]::Open($msixUploadPath, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        [void][System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
            $zip,
            $msixPath,
            [System.IO.Path]::GetFileName($msixPath),
            [System.IO.Compression.CompressionLevel]::Optimal)
    }
    finally {
        $zip.Dispose()
    }

    Write-Host "Created MSIXUPLOAD: $msixUploadPath"
    }
}
finally {
    if ($tempPfxPath -and (Test-Path $tempPfxPath)) {
        Remove-Item -Path $tempPfxPath -Force -ErrorAction SilentlyContinue
    }
    if (Test-Path $stagingDir) {
        Remove-Item -Path $stagingDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}
