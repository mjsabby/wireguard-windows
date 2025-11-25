# PowerShell script to run the demo with Administrator privileges

# Check if running as Administrator
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)

if (-not $isAdmin) {
    Write-Host "This script requires Administrator privileges."
    Write-Host "Restarting with elevated privileges..."

    $scriptPath = $MyInvocation.MyCommand.Path
    Start-Process powershell.exe -Verb RunAs -ArgumentList "-NoExit", "-File", "`"$scriptPath`""
    exit
}

Write-Host "Running as Administrator ✓"
Write-Host ""

# Check for wireguard.dll
if (-not (Test-Path "wireguard.dll")) {
    Write-Host "WARNING: wireguard.dll not found in current directory!"
    Write-Host ""
    Write-Host "To get wireguard.dll:"
    Write-Host "  1. Install WireGuard for Windows from https://www.wireguard.com/install/"
    Write-Host "  2. Copy wireguard.dll from C:\Program Files\WireGuard\"
    Write-Host "  3. Or extract from wireguard-windows repository"
    Write-Host ""
    Read-Host "Press Enter to exit"
    exit 1
}

# Build the project
Write-Host "Building project..."
dotnet build

if ($LASTEXITCODE -ne 0) {
    Write-Host "Build failed!"
    Read-Host "Press Enter to exit"
    exit 1
}

Write-Host ""
Write-Host "Starting WireGuard Demo..."
Write-Host "========================================"
Write-Host ""

# Run the demo
dotnet run

Write-Host ""
Write-Host "========================================"
Write-Host "Demo completed."
Read-Host "Press Enter to exit"
