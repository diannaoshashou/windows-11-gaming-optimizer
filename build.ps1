param(
    [switch]$SkipSdkInstall
)

$ErrorActionPreference = "Stop"
$ProjectPath = Join-Path $PSScriptRoot "Windows11GamingOptimizer.csproj"

function Get-DotNetCommand {
    $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($cmd) {
        return $cmd.Source
    }

    $defaultPath = "C:\Program Files\dotnet\dotnet.exe"
    if (Test-Path $defaultPath) {
        return $defaultPath
    }

    return $null
}

function Test-DotNetSdk8 {
    $dotnet = Get-DotNetCommand
    if (-not $dotnet) {
        return $false
    }

    try {
        $info = & $dotnet --list-sdks 2>$null
        return ($LASTEXITCODE -eq 0 -and ($info -match '^8\.'))
    } catch {
        return $false
    }
}

if (-not (Test-DotNetSdk8)) {
    Write-Host ".NET SDK 8 was not found."
    if ($SkipSdkInstall) {
        throw "Install .NET SDK 8 and rerun this script."
    }

    $winget = Get-Command winget -ErrorAction SilentlyContinue
    if (-not $winget) {
        throw "winget was not found. Install .NET SDK 8 from Microsoft, then rerun this script."
    }

    $answer = Read-Host "Install Microsoft.DotNet.SDK.8 with winget now? Type Y to continue"
    if ($answer -ne "Y" -and $answer -ne "y") {
        throw "Build stopped because .NET SDK 8 is required."
    }

    winget install --id Microsoft.DotNet.SDK.8 --source winget --accept-source-agreements --accept-package-agreements
    if ($LASTEXITCODE -ne 0) {
        throw "winget failed to install .NET SDK 8."
    }
}

$dotnet = Get-DotNetCommand
if (-not $dotnet) {
    throw ".NET SDK 8 was installed, but dotnet.exe was not found. Open a new PowerShell window and rerun this script."
}

& $dotnet publish $ProjectPath -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true /p:EnableCompressionInSingleFile=true
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed."
}

$exe = Join-Path $PSScriptRoot "bin\Release\net8.0-windows\win-x64\publish\Windows11GamingOptimizer.exe"
Write-Host ""
Write-Host "Build complete:"
Write-Host $exe
