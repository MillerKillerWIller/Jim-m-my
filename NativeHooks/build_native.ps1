# Build script for NativeHooks
$vcvars = "C:\Program Files\Microsoft Visual Studio\2022\Community\VC\Auxiliary\Build\vcvars64.bat"
& cmd /c "`"$vcvars`""
$env:Path = [System.Environment]::GetEnvironmentVariable("Path", "Machine") + ";" + [System.Environment]::GetEnvironmentVariable("Path", "User")

cd "G:\KI Projekte\Local Projekt\Jim-m-my\NativeHooks"

# Clean previous build
if (Test-Path "build") {
    Remove-Item -Recurse -Force "build"
}
New-Item -ItemType Directory -Force -Path "build" | Out-Null
cd build

cmake -G "Visual Studio 17 2022" -A x64 -DCMAKE_BUILD_TYPE=Release ..
if ($LASTEXITCODE -ne 0) { exit 1 }

# Find msbuild
$msbuild = "${env:ProgramFiles}\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\msbuild.exe"
if (-not (Test-Path $msbuild)) {
    $msbuild = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\msbuild.exe"
}
if (-not (Test-Path $msbuild)) {
    Write-Error "msbuild not found"
    exit 1
}

& $msbuild JimMyNativeHooks.sln /p:Configuration=Release /p:Platform=x64
if ($LASTEXITCODE -ne 0) { exit 1 }

Write-Host "Build completed successfully!"