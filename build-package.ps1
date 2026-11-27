param(
    [string]$Version = "1.0.0",
    [string]$Configuration = "Release",
    [switch]$NoRestore,
    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"
Add-Type -AssemblyName System.IO.Compression.FileSystem
$RootDir = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $RootDir

Write-Host "==================================================================" -ForegroundColor Cyan
Write-Host " Building Spectra Disc Jockey Pro v$Version ($Configuration)" -ForegroundColor Cyan
Write-Host "==================================================================" -ForegroundColor Cyan

$PublishAppDir = Join-Path $RootDir "publish\app"
$DistDir = Join-Path $RootDir "dist"

if (Test-Path $PublishAppDir) { Remove-Item -Recurse -Force $PublishAppDir }
if (-not (Test-Path $DistDir)) { New-Item -ItemType Directory -Path $DistDir | Out-Null }

if (-not $SkipTests) {
    Write-Host "`n[1/4] Running automated xUnit test suite..." -ForegroundColor Yellow
    if ($NoRestore) {
        dotnet test ".\SpectraDiscJockeyPro.sln" -c $Configuration --no-restore --disable-build-servers -m:1 --nologo
    } else {
        dotnet test ".\SpectraDiscJockeyPro.sln" -c $Configuration --disable-build-servers -m:1 --nologo
    }
    if ($LASTEXITCODE -ne 0) { throw "dotnet test failed with exit code $LASTEXITCODE" }
} else {
    Write-Host "`n[1/4] Skipping xUnit vstest step (-SkipTests specified)." -ForegroundColor DarkGray
}

Write-Host "`n[2/4] Publishing self-contained win-x64 WPF application..." -ForegroundColor Yellow
if ($NoRestore) {
    dotnet publish ".\src\SpectraDiscJockeyPro.App\SpectraDiscJockeyPro.App.csproj" `
        -c $Configuration `
        -r win-x64 `
        --self-contained true `
        --no-restore `
        -p:PublishSingleFile=false `
        -p:DebugType=None `
        -p:DebugSymbols=false `
        --disable-build-servers -m:1 `
        -o $PublishAppDir `
        --nologo
} else {
    dotnet publish ".\src\SpectraDiscJockeyPro.App\SpectraDiscJockeyPro.App.csproj" `
        -c $Configuration `
        -r win-x64 `
        --self-contained true `
        -p:PublishSingleFile=false `
        -p:DebugType=None `
        -p:DebugSymbols=false `
        --disable-build-servers -m:1 `
        -o $PublishAppDir `
        --nologo
}
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

Copy-Item ".\README.md" $PublishAppDir -Force
Copy-Item ".\CHANGELOG.md" $PublishAppDir -Force
Copy-Item ".\LICENSE" $PublishAppDir -Force

$ZipName = "SpectraDiscJockeyPro-v$Version-Portable.zip"
$ZipPath = Join-Path $DistDir $ZipName
if (Test-Path $ZipPath) { Remove-Item -Force $ZipPath }

Write-Host "`n[3/4] Creating portable archive: $ZipName ..." -ForegroundColor Yellow
[System.IO.Compression.ZipFile]::CreateFromDirectory($PublishAppDir, $ZipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)

Write-Host "`n[4/4] Building Inno Setup installer (if ISCC.exe is installed)..." -ForegroundColor Yellow
$IsccCandidates = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
    "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
)
$IsccPath = $IsccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1

if ($IsccPath) {
    & $IsccPath "/DMyAppVersion=$Version" ".\installer\SpectraDiscJockeyPro.iss"
    if ($LASTEXITCODE -ne 0) { throw "ISCC.exe failed with exit code $LASTEXITCODE" }
} else {
    Write-Host "Inno Setup 6 (ISCC.exe) not found; portable ZIP created." -ForegroundColor DarkYellow
}

$ChecksumFile = Join-Path $DistDir "SHA256SUMS.txt"
$Lines = @()
Get-ChildItem $DistDir -File | Where-Object { $_.Name -ne "SHA256SUMS.txt" } | Sort-Object Name | ForEach-Object {
    $Hash = (Get-FileHash $_.FullName -Algorithm SHA256).Hash
    $Lines += "$Hash  $($_.Name)"
}
$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllLines($ChecksumFile, $Lines, $Utf8NoBom)

Write-Host "`nBuild & Packaging Complete! Artifacts in .\dist:" -ForegroundColor Green
Get-Content $ChecksumFile | ForEach-Object { Write-Host "  $_" -ForegroundColor Green }
