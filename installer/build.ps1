# Creates the installer: installer/output/PdfFilesPlayer-<version>-Setup.exe
# Run it from any folder:
#   powershell -ExecutionPolicy Bypass -File installer/build.ps1
# Needs the .NET 10 SDK and Inno Setup 6.3 or newer.
# Keep this file plain ASCII: Windows PowerShell 5.1 reads it without a byte order mark.

$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$publish = Join-Path $PSScriptRoot 'publish'
$output = Join-Path $PSScriptRoot 'output'

function Invoke-Step([string] $name, [scriptblock] $command) {
    Write-Host "== $name" -ForegroundColor Cyan
    & $command
    if ($LASTEXITCODE -ne 0) {
        throw "$name failed (exit code $LASTEXITCODE)."
    }
}

# Find Inno Setup first, so a missing tool is reported at once.
# Windows knows the folder of every installed program; the usual folders are a fallback.
$innoFolders = @(
    @('HKLM:\SOFTWARE', 'HKLM:\SOFTWARE\WOW6432Node', 'HKCU:\SOFTWARE') |
        ForEach-Object { Get-Item -Path "$_\Microsoft\Windows\CurrentVersion\Uninstall\Inno Setup*" -ErrorAction SilentlyContinue } |
        ForEach-Object { $_.GetValue('InstallLocation') }

    @(${env:ProgramFiles(x86)}, $env:ProgramFiles, "$env:LOCALAPPDATA\Programs") |
        Where-Object { $_ -and (Test-Path -LiteralPath $_) } |
        ForEach-Object { Get-ChildItem -LiteralPath $_ -Directory -ErrorAction SilentlyContinue } |
        Where-Object { $_.Name -like 'Inno Setup*' } |
        ForEach-Object { $_.FullName }
)
$compiler = $innoFolders |
    Where-Object { $_ } |
    ForEach-Object { Join-Path $_ 'ISCC.exe' } |
    Where-Object { Test-Path -LiteralPath $_ } |
    Select-Object -First 1
if (-not $compiler) {
    # Installed in another way, but in the PATH.
    $compiler = Get-Command 'ISCC.exe' -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty Source
}
if (-not $compiler) {
    Write-Host 'Searched in:'
    $innoFolders | Where-Object { $_ } | ForEach-Object { Write-Host "  $_" }
    throw 'Inno Setup (ISCC.exe) was not found. Install it with: winget install --id JRSoftware.InnoSetup -e'
}
Write-Host "Inno Setup: $compiler"

[xml] $props = Get-Content -Path (Join-Path $root 'Directory.Build.props') -Raw
$version = "$($props.Project.PropertyGroup.Version)".Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') {
    throw "The version '$version' in Directory.Build.props must look like 1.0.0."
}
Write-Host "Pdf Files Player $version"

# Old files must not get into the installer.
if (Test-Path $publish) {
    Remove-Item -Path $publish -Recurse -Force
}

Push-Location $root
try {
    Invoke-Step 'Tests' { dotnet test RubyPdfPlayer.slnx --configuration Release }

    # Without .NET itself: the installer gets it from Microsoft if it is missing.
    Invoke-Step 'Publish' {
        dotnet publish src/RubyPdfPlayer.UI/RubyPdfPlayer.UI.csproj --configuration Release --runtime win-x64 --self-contained false -p:DebugType=none --output $publish
    }

    Invoke-Step 'Installer' {
        & $compiler /Qp "/DAppVersion=$version" (Join-Path $PSScriptRoot 'PdfFilesPlayer.iss')
    }
}
finally {
    Pop-Location
}

$setup = Join-Path $output "PdfFilesPlayer-$version-Setup.exe"
$file = Get-Item $setup
Write-Host ''
Write-Host "Created $($file.FullName) ($([math]::Round($file.Length / 1MB, 1)) MB)" -ForegroundColor Green
Write-Host "SHA-256: $((Get-FileHash $setup -Algorithm SHA256).Hash)"
