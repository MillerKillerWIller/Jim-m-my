<#
.SYNOPSIS
    Installiert / entfernt die Jim-My Vulkan-Implicit-Layer + Hook-DLLs fuer den aktuellen Benutzer.
.DESCRIPTION
    Kopiert DLLs/SPIR-V nach %LOCALAPPDATA%\Jim-m-my\Native, schreibt das Layer-Manifest mit
    ABSOLUTEM DLL-Pfad (der Loader ruft LoadLibrary mit dem Pfad aus dem Manifest auf) und
    registriert es unter HKCU\SOFTWARE\Khronos\Vulkan\ImplicitLayers (kein Admin noetig).
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File deploy_hooks.ps1
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File deploy_hooks.ps1 -Unregister
#>
param(
    [switch]$Unregister,
    [switch]$Sign,
    [switch]$Trust,
    [string]$BuildConfig = 'Release',
    [string]$BuildBin = (Join-Path $PSScriptRoot "build\bin\$BuildConfig")
)

$ErrorActionPreference = 'Stop'
$target = Join-Path $env:LOCALAPPDATA 'Jim-m-my\Native'
$manifest = Join-Path $target 'jimmy_vulkan_layer.json'
$regKey = 'HKCU:\SOFTWARE\Khronos\Vulkan\ImplicitLayers'

if ($Unregister) {
    if (Test-Path $regKey) { Remove-ItemProperty -Path $regKey -Name $manifest -ErrorAction SilentlyContinue }
    Write-Host "Layer deregistriert: $manifest"
    exit 0
}

if (-not (Test-Path (Join-Path $BuildBin 'jimmy_vulkan_layer.dll'))) {
    throw "Build-Artefakte fehlen in '$BuildBin'. Zuerst build_native.ps1 ausfuehren."
}

New-Item -ItemType Directory -Force -Path $target | Out-Null
# Copy DLLs and other artifacts from config-specific build directory
Get-ChildItem (Join-Path $BuildBin '*') -File | Where-Object {
    $_.Extension -in '.dll'
} | Copy-Item -Destination $target -Force
# Copy SPIR-V shaders from common shaders directory
$shadersDir = Join-Path $PSScriptRoot 'build\bin\shaders'
if (Test-Path $shadersDir) {
    Get-ChildItem $shadersDir -Filter '*.spv' -File | Copy-Item -Destination $target -Force
}

# Copy XeSS Vulkan SDK DLL if available (required for XeSS Vulkan support)
$xessVkDll = "$env:XESS_VK_SDK_DIR\bin\xess_vk.dll"
if (-not (Test-Path $xessVkDll)) {
    $xessVkDll = "$env:XESS_SDK_DIR\bin\xess_vk.dll"
}
if (Test-Path $xessVkDll) {
    Copy-Item $xessVkDll -Destination $target -Force
    Write-Host "XeSS Vulkan SDK DLL kopiert: $xessVkDll"
} else {
    Write-Warning "XeSS Vulkan SDK DLL (xess_vk.dll) nicht gefunden in XESS_VK_SDK_DIR/bin oder XESS_SDK_DIR/bin - XeSS Vulkan-Unterstützung nur verfügbar, wenn xess_vk.dll manuell in $target platziert wird."
}

# Copy manifest JSON from common bin directory (same for Debug/Release)
$manifestSrc = Join-Path $PSScriptRoot 'build\bin\jimmy_vulkan_layer.json'
if (Test-Path $manifestSrc) {
    Copy-Item $manifestSrc -Destination $target -Force
}

if ($Sign) {
    # Selbstsigniertes Code-Signing-Zertifikat im Benutzer-Store (kein Admin noetig).
    # Vertrauen muss der Nutzer separat herstellen: Zertifikat in "Vertrauenswuerdige
    # Herausgeber" importieren, sonst bleibt SmartScreen/AV beim Hinweis.
    $subject = 'CN=Jim-My Hook DLLs'
    $cert = Get-ChildItem Cert:\CurrentUser\My | Where-Object { $_.Subject -eq $subject } | Select-Object -First 1
    if (-not $cert) {
        $cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject $subject `
            -KeyUsage DigitalSignature -CertStoreLocation Cert:\CurrentUser\My
    }

    $signtool = Get-ChildItem (Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin') -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match '\\x64\\' } | Select-Object -First 1
    if (-not $signtool) { throw 'signtool.exe nicht gefunden (Windows SDK).' }

    Get-ChildItem $target -Filter '*.dll' | Where-Object { $_.Name -like 'jimmy_*' } | ForEach-Object {
        & $signtool.FullName sign /sha1 $cert.Thumbprint /fd SHA256 /q $_.FullName
        if ($LASTEXITCODE -ne 0) { throw "Signieren fehlgeschlagen: $($_.Name)" }
    }
    $certPath = Join-Path $target 'jimmy_code_signing.cer'
    Export-Certificate -Cert $cert -FilePath $certPath -Force | Out-Null
    Write-Host "Signiert mit $subject (Zertifikat: $certPath)"

    if ($Trust) {
        $x509 = [System.Security.Cryptography.X509Certificates.X509Certificate2]::new($certPath)
        $thumbprint = $x509.Thumbprint
        $isElevated = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)

        function Add-CertToStoreIfMissing {
            param($StoreName, $StoreLocation)
            $store = [System.Security.Cryptography.X509Certificates.X509Store]::new($StoreName, $StoreLocation)
            $store.Open('ReadWrite')
            $existing = $store.Certificates | Where-Object { $_.Thumbprint -eq $thumbprint }
            if ($existing.Count -eq 0) {
                $store.Add($x509)
                Write-Host "Zertifikat zu $StoreName hinzugefuegt ($StoreLocation)"
            } else {
                Write-Host "Zertifikat bereits in $StoreName vorhanden ($StoreLocation) - uebersprungen"
            }
            $store.Close()
        }

        if ($isElevated) {
            # Elevated: add to MACHINE stores (persistent, system-wide)
            # TrustedPublisher is usually sufficient for signtool verify /pa with local certs
            Add-CertToStoreIfMissing 'TrustedPublisher' 'LocalMachine'
            Add-CertToStoreIfMissing 'Root' 'LocalMachine'
        } else {
            # Non-elevated: add to CurrentUser\TrustedPublisher only
            # Root store in CurrentUser often fails without elevation on modern Windows
            Add-CertToStoreIfMissing 'TrustedPublisher' 'CurrentUser'
            
            Write-Warning "Root-Store (Trusted Root CAs) erfordert Admin-Rechte fuer signtool verify /pa."
            Write-Host "Fuer volle Verifikation: deploy_hooks.ps1 -Sign -Trust als Administrator ausfuehren."
            Write-Host "Oder manuell: certutil -addstore Root $certPath (als Admin)"
        }
        
        # Verification: check if signtool verify works
        Write-Host "Verifikation der Signatur..."
        Get-ChildItem $target -Filter '*.dll' | Where-Object { $_.Name -like 'jimmy_*' } | ForEach-Object {
            & $signtool.FullName verify /pa $_.FullName
            if ($LASTEXITCODE -eq 0) {
                Write-Host "  OK: $($_.Name)"
            } else {
                Write-Warning "  Verify fehlgeschlagen: $($_.Name) (Exit: $LASTEXITCODE)"
            }
        }
    }
}

# Manifest mit absolutem Pfad (JSON-sicher: Backslashes escaped)
$dllPath = (Join-Path $target 'jimmy_vulkan_layer.dll') -replace '\\', '\\'
$manifestJson = @"
{
  "file_format_version": "1.1.2",
  "layer": {
    "name": "VK_LAYER_JIMMY_UPSCALING",
    "type": "GLOBAL",
    "library_path": "$dllPath",
    "api_version": "1.4.0",
    "implementation_version": "1",
    "description": "Jim-My Upscaling Layer - FSR/XeSS Integration",
    "disable_environment": {
      "JIMMY_UPSCALING_DISABLED": "1"
    }
  }
}
"@
# UTF-8 ohne BOM (PowerShell 7+: UTF8NoBOM, PS 5.1: workaround)
if ($PSVersionTable.PSVersion.Major -ge 7) {
    Set-Content -Path $manifest -Value $manifestJson -Encoding UTF8NoBOM
} else {
    # PS 5.1: write as ASCII/UTF8 without BOM via .NET
    [System.IO.File]::WriteAllText($manifest, $manifestJson, [System.Text.Encoding]::UTF8)
}

if (-not (Test-Path $regKey)) { New-Item -Path $regKey -Force | Out-Null }
New-ItemProperty -Path $regKey -Name $manifest -Value 0 -PropertyType DWord -Force | Out-Null

Write-Host "Installiert: $target"
Write-Host "Registriert: $manifest"
Write-Host "Deaktivieren: `$env:JIMMY_UPSCALING_DISABLED=1"
