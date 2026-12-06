<#
.SYNOPSIS
  MakoKaraGenerator-MkfxDevKit 单文件 CLI（mkfx.exe）一键安装脚本（Windows x64）。

.EXAMPLE
  .\scripts\install.ps1
  .\scripts\install.ps1 -Version v0.1.0 -Mirror "https://ghfast.top/"
#>
[CmdletBinding()]
param(
    [string]$Repo = "Zydr114/MakoKaraGenerator-MkfxDevKit",
    [string]$Version = "latest",
    [string]$Mirror = "",
    [string]$InstallDir = "$env:LOCALAPPDATA\Programs\mkfx-cli"
)

$ErrorActionPreference = "Stop"

if (-not [Environment]::Is64BitOperatingSystem -or $env:PROCESSOR_ARCHITECTURE -ne "AMD64") {
    throw "当前仅提供 win-x64 (AMD64) 预编译包，检测到架构：$($env:PROCESSOR_ARCHITECTURE)"
}

$Asset = "mkfx-win-x64.zip"
if ($Version -eq "latest") {
    $BaseUrl = "${Mirror}https://github.com/${Repo}/releases/latest/download"
} else {
    $BaseUrl = "${Mirror}https://github.com/${Repo}/releases/download/${Version}"
}

$TempDir = Join-Path ([System.IO.Path]::GetTempPath()) ("mkfx-install-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $TempDir -Force | Out-Null

try {
    $ZipPath = Join-Path $TempDir $Asset
    Write-Host "正在下载 ${BaseUrl}/${Asset} ..."
    Invoke-WebRequest -Uri "${BaseUrl}/${Asset}" -OutFile $ZipPath -UseBasicParsing

    $SumsPath = Join-Path $TempDir "SHA256SUMS.txt"
    try {
        Invoke-WebRequest -Uri "${BaseUrl}/SHA256SUMS.txt" -OutFile $SumsPath -UseBasicParsing
        $ExpectedLine = Get-Content $SumsPath | Where-Object { $_ -match "\s$([regex]::Escape($Asset))$" } | Select-Object -First 1
        if ($ExpectedLine) {
            $Expected = ($ExpectedLine -split '\s+')[0].ToLowerInvariant()
            $Actual = (Get-FileHash -Path $ZipPath -Algorithm SHA256).Hash.ToLowerInvariant()
            if ($Expected -ne $Actual) {
                throw "SHA-256 校验失败！期望 $Expected，实际 $Actual"
            }
            Write-Host "SHA-256 校验通过：$($Actual.Substring(0, 16))..."
        }
    } catch {
        Write-Warning "跳过 SHA256SUMS.txt 校验：$($_.Exception.Message)"
    }

    $ExtractDir = Join-Path $TempDir "extract"
    Expand-Archive -Path $ZipPath -DestinationPath $ExtractDir -Force

    New-Item -ItemType Directory -Path $InstallDir -Force | Out-Null
    $ExeDest = Join-Path $InstallDir "mkfx.exe"
    Copy-Item -Path (Join-Path $ExtractDir "mkfx.exe") -Destination $ExeDest -Force

    $UserPath = [Environment]::GetEnvironmentVariable("Path", "User")
    if (-not ($UserPath -split ';' | Where-Object { $_.TrimEnd('\') -ieq $InstallDir.TrimEnd('\') })) {
        $NewPath = if ([string]::IsNullOrWhiteSpace($UserPath)) { $InstallDir } else { "$UserPath;$InstallDir" }
        [Environment]::SetEnvironmentVariable("Path", $NewPath, "User")
        Write-Host "已将 $InstallDir 添加到用户 PATH（重新打开终端后生效）。"
    }

    Write-Host "已安装 mkfx.exe 到：$ExeDest"
    & $ExeDest --version
}
finally {
    if (Test-Path $TempDir) {
        Remove-Item -Path $TempDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}
