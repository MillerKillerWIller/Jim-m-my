<#
.SYNOPSIS
    ZeroHook core - overlay DLL blocking and hook detection for Jim-m-my.

.DESCRIPTION
    Adapted from GS-ZeroHook/ZeroHook (GPL-3.0). This is NOT a 1:1 copy of the
    upstream WPF application. It implements the pieces Jim-m-my uses:
      - ACL based blocking of known overlay DLLs (DENY ReadAndExecute for INTERACTIVE)
      - saved original ACL per file and exact restore
      - live hook detection for running processes
      - exclusion paths
    All other tuning (services, registry, power plan, timer, RGB) is handled by
    Jim-m-my.Core with its own change log and undo support.

.NOTES
    Embedded resource of Jim-m-my.ZeroHookLauncher. Requires PowerShell 7.
#>

[CmdletBinding()]
param(
    [switch]$AutoBlock,
    [switch]$ForceRescan,
    [switch]$AfterUpdate,
    [switch]$ShowAllApps,
    [switch]$DebugLog,
    [switch]$AddExclusion,
    [switch]$RemoveExclusion,
    [string]$ExclusionPath = "",
    [string]$Pids = "",
    [string]$DataDir = ""
)

$ErrorActionPreference = "Continue"

# ============================================================================
# PATHS AND STATE
# ============================================================================

$Script:ZeroHookVersion = "1.1.0"
$Script:IsElevated = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)

if ([string]::IsNullOrWhiteSpace($DataDir)) {
    $DataDir = Join-Path ([Environment]::GetFolderPath("LocalApplicationData")) "Jim-m-my\ZeroHook"
} else {
    # The launcher and this script can run elevated. Never create files in an
    # arbitrary location supplied through settings or command line arguments.
    $fullDataDir = [IO.Path]::GetFullPath($DataDir).TrimEnd(
        [IO.Path]::DirectorySeparatorChar, [IO.Path]::AltDirectorySeparatorChar)
    $allowedDataDir = $false
    foreach ($folderName in @("LocalApplicationData", "ApplicationData", "CommonApplicationData")) {
        $root = [Environment]::GetFolderPath($folderName)
        if ([string]::IsNullOrWhiteSpace($root)) { continue }
        $rootFull = [IO.Path]::GetFullPath($root).TrimEnd(
            [IO.Path]::DirectorySeparatorChar, [IO.Path]::AltDirectorySeparatorChar)
        if ($fullDataDir.Equals($rootFull, [StringComparison]::OrdinalIgnoreCase) -or
            $fullDataDir.StartsWith($rootFull + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
            $allowedDataDir = $true
            break
        }
    }
    if (-not $allowedDataDir) {
        throw "DataDir must be under LocalAppData, AppData or ProgramData: $DataDir"
    }
    $DataDir = $fullDataDir
}
$Script:DataDir = $DataDir
New-Item -ItemType Directory -Force -Path $Script:DataDir | Out-Null

$Script:SettingsFile = Join-Path $Script:DataDir "settings.json"
$Script:BlockedFilesLog = Join-Path $Script:DataDir "blocked_files.json"
$Script:HookDetectionLog = Join-Path $Script:DataDir "hook_detection.json"

# ============================================================================
# OVERLAY TARGETS
# Only vendor specific overlay DLLs. No anti-cheat, no capture tools,
# no fan/pump/temperature software, no generic "overlay.dll"/"hook.dll".
# ============================================================================

$Script:OverlayDllCategories = @{
    # Steam
    "GameOverlayRenderer.dll"          = "Overlay"
    "GameOverlayRenderer64.dll"        = "Overlay"

    # Discord
    "DiscordHook.dll"                  = "Overlay"
    "DiscordHook32.dll"                = "Overlay"
    "DiscordHook64.dll"                = "Overlay"
    "DiscordOverlay.dll"               = "Overlay"

    # EA
    "IGO32.dll"                        = "Overlay"
    "IGO64.dll"                        = "Overlay"

    # Epic
    "EOSOVH-Win32-Shipping.dll"        = "Overlay"
    "EOSOVH-Win64-Shipping.dll"        = "Overlay"

    # Overwolf / GOG
    "OverlayInjector.dll"              = "Overlay"
    "GalaxyOverlay.dll"                = "Overlay"
    "GalaxyOverlay64.dll"              = "Overlay"
    "OWClient.dll"                     = "Overlay"
    "OWExplorer.dll"                   = "Overlay"
    "OWUtils.dll"                      = "Overlay"

    # NVIDIA / AMD overlays (not driver components)
    "nvspcap.dll"                      = "Overlay"
    "nvspcap64.dll"                    = "Overlay"
    "amddvr64.dll"                     = "Overlay"
    "amdihk32.dll"                     = "Overlay"
    "amdihk64.dll"                     = "Overlay"

    # Vulkan overlay layers only. Driver layers (AMD switchable graphics,
    # NVIDIA Optimus) are intentionally not touched.
    "SteamOverlayVulkanLayer.dll"      = "VulkanLayer"
    "SteamOverlayVulkanLayer64.dll"    = "VulkanLayer"
    "SteamFossilizeVulkanLayer.dll"    = "VulkanLayer"
    "SteamFossilizeVulkanLayer64.dll"  = "VulkanLayer"
    "VkLayer_Overlay.dll"              = "VulkanLayer"
    "VkLayer_VALVE_steam_overlay_32.dll" = "VulkanLayer"
    "VkLayer_VALVE_steam_overlay_64.dll" = "VulkanLayer"
    "VkLayer_OVR_metrics_gpu.dll"      = "VulkanLayer"
    "VkLayer_OVR_metrics_gpu_64.dll"   = "VulkanLayer"
}

$Script:OverlayPatterns = @(
    @{ Pattern = "overlay_mediator_*.dll";       Category = "Overlay" },
    @{ Pattern = "swhx_injection_helper_*.dll";  Category = "Overlay" },
    @{ Pattern = "ow-graphics-hook*.dll";        Category = "Overlay" },
    @{ Pattern = "proxyvulkan_*.dll";            Category = "Overlay" },
    @{ Pattern = "ow-graphics-vulkan*.dll";      Category = "VulkanLayer" },
    @{ Pattern = "ow-vulkan-overlay*.dll";       Category = "VulkanLayer" }
)

$Script:LauncherProcessNames = @(
    "steam", "steamwebhelper", "epicgameslauncher", "goggalaxy",
    "origin", "eaapp", "eadesktop", "ubisoftconnect", "upc",
    "battle.net", "riotclient", "riotclientservices", "discord",
    "discordptb", "discordcanary", "overwolf", "overwolfbrowser",
    "playnite", "heroic", "nvcontainer", "nvidia app", "radeonsoftware"
)

# ============================================================================
# LOGGING
# ============================================================================

function Write-Log {
    param([string]$Message, [string]$Level = "INFO")
    $line = "[{0}] [{1}] {2}" -f (Get-Date -Format "yyyy-MM-dd HH:mm:ss"), $Level, $Message
    Write-Host $line
    if ($DebugLog) { Write-Debug $line }
}

function Write-ErrorLog {
    param([string]$Message)
    Write-Log $Message "ERROR"
    Write-Error $Message
}

function Write-DebugLog {
    param([string]$Message)
    if ($DebugLog) { Write-Log $Message "DEBUG" }
}

# ============================================================================
# SETTINGS (JSON shape must match Jim_m_my.Core.ZeroHookSettings)
# ============================================================================

function New-DefaultSettings {
    return [ordered]@{
        ExcludedDLLs           = @()
        ExcludedPaths          = @()
        BlockedDLLs            = @{}
        ServiceOriginalTypes   = @{}
        RegistryOriginalValues = @{}
        AutoBlockEnabled       = $false
        LastRun                = $null
        UserContext            = $env:USERNAME
        Version                = $Script:ZeroHookVersion
    }
}

function ConvertTo-HashtableDeep {
    param($Value)

    if ($null -eq $Value) { return $null }
    if ($Value -is [System.Collections.IDictionary]) { return $Value }
    if ($Value -is [System.Management.Automation.PSCustomObject]) {
        $result = @{}
        foreach ($property in $Value.PSObject.Properties) {
            $result[$property.Name] = ConvertTo-HashtableDeep $property.Value
        }
        return $result
    }
    if ($Value -is [System.Collections.IEnumerable] -and $Value -isnot [string]) {
        return @($Value | ForEach-Object { ConvertTo-HashtableDeep $_ })
    }
    return $Value
}

function Load-Settings {
    $settings = New-DefaultSettings

    if (Test-Path -LiteralPath $Script:SettingsFile) {
        try {
            $raw = Get-Content -LiteralPath $Script:SettingsFile -Raw -Encoding UTF8
            $loaded = ConvertTo-HashtableDeep ($raw | ConvertFrom-Json)
            if ($loaded -is [System.Collections.IDictionary]) {
                foreach ($key in @($settings.Keys)) {
                    if ($loaded.Contains($key) -and $null -ne $loaded[$key]) {
                        $settings[$key] = $loaded[$key]
                    }
                }
            }
        } catch {
            Write-ErrorLog "Failed to load settings: $_"
        }
    }

    $settings.ExcludedDLLs = @($settings.ExcludedDLLs | Where-Object { $_ -is [string] -and -not [string]::IsNullOrWhiteSpace($_) })
    $settings.ExcludedPaths = @($settings.ExcludedPaths | Where-Object { $_ -is [string] -and -not [string]::IsNullOrWhiteSpace($_) })
    if ($settings.BlockedDLLs -isnot [System.Collections.IDictionary]) { $settings.BlockedDLLs = @{} }
    if ($settings.ServiceOriginalTypes -isnot [System.Collections.IDictionary]) { $settings.ServiceOriginalTypes = @{} }
    if ($settings.RegistryOriginalValues -isnot [System.Collections.IDictionary]) { $settings.RegistryOriginalValues = @{} }
    $settings.Version = $Script:ZeroHookVersion

    return $settings
}

function Save-Settings {
    param($Settings)
    try {
        New-Item -ItemType Directory -Force -Path $Script:DataDir | Out-Null
        $json = ConvertTo-Json -InputObject $Settings -Depth 10
        Set-Content -LiteralPath $Script:SettingsFile -Value $json -Encoding UTF8 -Force
    } catch {
        Write-ErrorLog "Failed to save settings: $_"
    }
}

function Write-BlockedFilesLog {
    param([int]$FailedCount = 0)

    $files = @()
    foreach ($entry in @($Script:Settings.BlockedDLLs.Values)) {
        if ($null -eq $entry) { continue }
        $files += [ordered]@{
            FilePath    = [string]$entry.FilePath
            BlockedAt   = [string]$entry.BlockedAt
            OriginalACL = [string]$entry.OriginalACL
            DLLName     = [string]$entry.DLLName
            Category    = [string]$entry.Category
        }
    }

    $log = [ordered]@{
        Timestamp    = (Get-Date).ToString("o")
        BlockedCount = $files.Count
        FailedCount  = $FailedCount
        Files        = @($files)
    }
    $json = ConvertTo-Json -InputObject $log -Depth 8
    Set-Content -LiteralPath $Script:BlockedFilesLog -Value $json -Encoding UTF8 -Force
}

# ============================================================================
# EXCLUSIONS
# ============================================================================

function Test-PathExcluded {
    param([string]$FilePath)

    foreach ($excluded in $Script:Settings.ExcludedDLLs) {
        if ([string]::Equals($FilePath, [string]$excluded, [StringComparison]::OrdinalIgnoreCase)) { return $true }
    }
    foreach ($excluded in $Script:Settings.ExcludedPaths) {
        $root = ([string]$excluded).TrimEnd("\")
        if ([string]::Equals($FilePath, $root, [StringComparison]::OrdinalIgnoreCase)) { return $true }
        if ($FilePath.StartsWith($root + "\", [StringComparison]::OrdinalIgnoreCase)) { return $true }
    }
    return $false
}

function Add-ExclusionPath {
    param([string]$Path)

    if ([string]::IsNullOrWhiteSpace($Path)) {
        Write-ErrorLog "Exclusion path is empty"
        return $false
    }
    if (-not (Test-Path -LiteralPath $Path)) {
        Write-ErrorLog "Exclusion path does not exist: $Path"
        return $false
    }

    $full = [IO.Path]::GetFullPath($Path)
    if ($Script:Settings.ExcludedPaths -contains $full) {
        Write-Log "Exclusion already present: $full"
        return $true
    }

    $Script:Settings.ExcludedPaths += $full
    Save-Settings $Script:Settings
    Write-Log "Exclusion added: $full"
    return $true
}

function Remove-ExclusionPath {
    param([string]$Path)

    if ([string]::IsNullOrWhiteSpace($Path)) {
        Write-ErrorLog "Exclusion path is empty"
        return $false
    }

    $full = [IO.Path]::GetFullPath($Path)
    $before = @($Script:Settings.ExcludedPaths).Count
    $Script:Settings.ExcludedPaths = @($Script:Settings.ExcludedPaths | Where-Object { -not [string]::Equals([string]$_, $full, [StringComparison]::OrdinalIgnoreCase) })
    Save-Settings $Script:Settings

    if (@($Script:Settings.ExcludedPaths).Count -lt $before) {
        Write-Log "Exclusion removed: $full"
        return $true
    }

    Write-Log "Exclusion not found: $full"
    return $false
}

# ============================================================================
# OVERLAY DISCOVERY
# ============================================================================

function Get-OverlayCategory {
    param([string]$FileName)

    if ($Script:OverlayDllCategories.ContainsKey($FileName)) {
        return $Script:OverlayDllCategories[$FileName]
    }
    foreach ($pattern in $Script:OverlayPatterns) {
        if ($FileName -like $pattern.Pattern) {
            return $pattern.Category
        }
    }
    return $null
}

function Add-ScanPath {
    param([string]$FilePath)

    if ([string]::IsNullOrWhiteSpace($FilePath)) { return }
    if ([IO.Path]::GetExtension($FilePath) -ne ".dll") { return }
    if (-not (Test-Path -LiteralPath $FilePath -PathType Leaf)) { return }
    if (Test-PathExcluded $FilePath) { return }
    if (-not (Get-OverlayCategory ([IO.Path]::GetFileName($FilePath)))) { return }

    [void]$Script:ScanFound.Add([IO.Path]::GetFullPath($FilePath))
}

function Find-InRunningProcesses {
    $names = @{}
    foreach ($name in $Script:LauncherProcessNames) { $names[$name.ToLowerInvariant()] = $true }

    foreach ($process in @(Get-Process -ErrorAction SilentlyContinue)) {
        if (-not $names.ContainsKey($process.ProcessName.ToLowerInvariant())) { continue }
        try {
            foreach ($module in @($process.Modules)) {
                $category = Get-OverlayCategory ([IO.Path]::GetFileName($module.FileName))
                if ($category) { Add-ScanPath $module.FileName }
            }
        } catch {
            Write-DebugLog "Cannot read modules of $($process.ProcessName) (PID $($process.Id)): $_"
        }
    }
}

function Get-KnownRoots {
    $roots = New-Object System.Collections.Generic.List[object]

    $steamPaths = @()
    foreach ($key in @("HKCU:\Software\Valve\Steam", "HKLM:\SOFTWARE\WOW6432Node\Valve\Steam")) {
        try {
            $value = (Get-ItemProperty -LiteralPath $key -ErrorAction Stop).SteamPath
            if (-not $value) { $value = (Get-ItemProperty -LiteralPath $key -ErrorAction Stop).InstallPath }
            if ($value) { $steamPaths += ([string]$value).Replace("/", "\") }
        } catch { }
    }
    $steamPaths += (Join-Path ${env:ProgramFiles(x86)} "Steam")
    $steamPaths += (Join-Path $env:ProgramFiles "Steam")
    foreach ($path in $steamPaths) {
        if ($path -and (Test-Path -LiteralPath $path)) { $roots.Add(@{ Path = $path; Depth = 1 }) }
    }

    $candidates = @(
        @{ Path = (Join-Path $env:LOCALAPPDATA "Discord"); Depth = 4 },
        @{ Path = (Join-Path $env:LOCALAPPDATA "DiscordPTB"); Depth = 4 },
        @{ Path = (Join-Path $env:LOCALAPPDATA "DiscordCanary"); Depth = 4 },
        @{ Path = (Join-Path $env:LOCALAPPDATA "Overwolf"); Depth = 4 },
        @{ Path = (Join-Path $env:LOCALAPPDATA "Programs\Overwolf"); Depth = 4 },
        @{ Path = (Join-Path $env:LOCALAPPDATA "GOG.com\Galaxy"); Depth = 4 },
        @{ Path = (Join-Path $env:PROGRAMFILES "Overwolf"); Depth = 3 },
        @{ Path = (Join-Path ${env:ProgramFiles(x86)} "Overwolf"); Depth = 3 },
        @{ Path = (Join-Path ${env:ProgramFiles(x86)} "GOG Galaxy"); Depth = 3 },
        @{ Path = (Join-Path ${env:ProgramFiles(x86)} "Epic Games\Launcher"); Depth = 5 },
        @{ Path = (Join-Path $env:PROGRAMFILES "Electronic Arts\EA Desktop"); Depth = 4 },
        @{ Path = (Join-Path ${env:ProgramFiles(x86)} "Origin"); Depth = 4 },
        @{ Path = (Join-Path $env:PROGRAMFILES "NVIDIA Corporation"); Depth = 4 },
        @{ Path = (Join-Path ${env:ProgramFiles(x86)} "NVIDIA Corporation"); Depth = 4 },
        @{ Path = (Join-Path $env:PROGRAMDATA "NVIDIA Corporation"); Depth = 4 },
        @{ Path = (Join-Path $env:PROGRAMFILES "AMD"); Depth = 4 },
        @{ Path = (Join-Path ${env:ProgramFiles(x86)} "AMD"); Depth = 4 },
        @{ Path = (Join-Path ${env:ProgramFiles(x86)} "Ubisoft\Ubisoft Game Launcher"); Depth = 4 }
    )
    foreach ($candidate in $candidates) {
        if ($candidate.Path -and (Test-Path -LiteralPath $candidate.Path)) { $roots.Add($candidate) }
    }

    return $roots
}

function Find-InRoots {
    param($Roots)

    foreach ($root in $Roots) {
        try {
            $files = Get-ChildItem -LiteralPath $root.Path -Recurse -Depth $root.Depth -File -Force -ErrorAction SilentlyContinue
            foreach ($file in @($files)) {
                if (Get-OverlayCategory $file.Name) { Add-ScanPath $file.FullName }
            }
        } catch {
            Write-DebugLog "Root scan failed for $($root.Path): $_"
        }
    }
}

function Find-WithRobocopy {
    param([string]$Root)

    if (-not (Test-Path -LiteralPath $Root)) { return }

    $excludedDirs = @(
        (Join-Path $env:PROGRAMFILES "WindowsApps"),
        (Join-Path ${env:ProgramFiles(x86)} "WindowsApps"),
        (Join-Path $env:PROGRAMDATA "Package Cache"),
        (Join-Path $env:LOCALAPPDATA "Packages"),
        (Join-Path $env:LOCALAPPDATA "Microsoft\WindowsApps"),
        (Join-Path $env:LOCALAPPDATA "Temp"),
        (Join-Path ${env:ProgramFiles(x86)} "MSI Afterburner"),
        (Join-Path ${env:ProgramFiles(x86)} "RivaTuner Statistics Server"),
        (Join-Path $env:PROGRAMFILES "NZXT CAM"),
        (Join-Path $env:PROGRAMFILES "Corsair"),
        (Join-Path $env:PROGRAMFILES "HWiNFO64")
    ) | Where-Object { Test-Path -LiteralPath $_ }

    $patterns = @($Script:OverlayDllCategories.Keys) + @($Script:OverlayPatterns | ForEach-Object { $_.Pattern })
    $arguments = @($Root, "NULL", "/L", "/S", "/FP", "/NJH", "/NJS", "/NDL", "/NC", "/NS", "/NP", "/XJ")
    if ($excludedDirs.Count -gt 0) {
        $arguments += "/XD"
        $arguments += $excludedDirs
    }
    $arguments += $patterns

    try {
        $robocopy = Join-Path $env:SYSTEMROOT "System32\robocopy.exe"
        $output = & $robocopy @arguments 2>$null
        if ($LASTEXITCODE -ge 8) {
            Write-ErrorLog "Deep scan reported an error for $Root (robocopy exit $LASTEXITCODE)"
        }
        foreach ($line in @($output)) {
            $candidate = ([string]$line).Trim()
            if ($candidate -match "^[A-Za-z]:\\.+\.dll$") {
                Add-ScanPath $candidate
            }
        }
    } catch {
        Write-ErrorLog "Deep scan failed for $Root : $_"
    }
}

function Find-OverlayTargets {
    param([switch]$Deep)

    $Script:ScanFound = [System.Collections.Generic.HashSet[string]]::new([System.StringComparer]::OrdinalIgnoreCase)
    Write-Log "Scanning for overlay DLLs..."

    # Previously blocked files are always re-checked first.
    foreach ($entry in @($Script:Settings.BlockedDLLs.Values)) {
        if ($null -ne $entry -and $entry.FilePath) { Add-ScanPath ([string]$entry.FilePath) }
    }

    Find-InRunningProcesses
    Find-InRoots -Roots (Get-KnownRoots)

    if ($Deep) {
        Write-Log "Deep scan enabled (Program Files, LocalAppData, AppData, ProgramData, DriverStore; WindowsApps/Package Cache excluded)"
        $deepRoots = @(
            $env:PROGRAMFILES,
            ${env:ProgramFiles(x86)},
            $env:LOCALAPPDATA,
            $env:APPDATA,
            $env:PROGRAMDATA,
            (Join-Path $env:SYSTEMROOT "System32\DriverStore")
        ) | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -Unique

        foreach ($root in $deepRoots) {
            Write-Log "Deep scanning: $root"
            Find-WithRobocopy -Root $root
        }
    }

    $result = @($Script:ScanFound) | Sort-Object
    Write-Log "Found $($result.Count) overlay DLL(s)"
    return $result
}

# ============================================================================
# ACL BLOCKING
# ============================================================================

function Get-InteractiveSid {
    return "S-1-5-4"
}

function Test-InteractiveRule {
    param($Rule)
    try {
        return ($Rule.IdentityReference.Translate([System.Security.Principal.SecurityIdentifier]).Value -eq (Get-InteractiveSid))
    } catch {
        return ($Rule.IdentityReference.Value -eq (Get-InteractiveSid))
    }
}

function Test-FileBlocked {
    param([string]$FilePath)

    try {
        $acl = Get-Acl -LiteralPath $FilePath -ErrorAction Stop
        foreach ($rule in @($acl.Access)) {
            if ($rule.AccessControlType -eq "Deny" -and (Test-InteractiveRule $rule) -and
                (($rule.FileSystemRights -band [System.Security.AccessControl.FileSystemRights]::ReadAndExecute) -ne 0)) {
                return $true
            }
        }
    } catch { }
    return $false
}

function Block-File {
    param([string]$FilePath)

    try {
        $acl = Get-Acl -LiteralPath $FilePath -ErrorAction Stop
        $sddl = $acl.GetSecurityDescriptorSddlForm([System.Security.AccessControl.AccessControlSections]::Access)

        $denyRule = New-Object System.Security.AccessControl.FileSystemAccessRule(
            (New-Object System.Security.Principal.SecurityIdentifier((Get-InteractiveSid))),
            [System.Security.AccessControl.FileSystemRights]::ReadAndExecute,
            [System.Security.AccessControl.AccessControlType]::Deny
        )
        $acl.AddAccessRule($denyRule)
        Set-Acl -LiteralPath $FilePath -AclObject $acl -ErrorAction Stop

        return $sddl
    } catch {
        Write-ErrorLog "Failed to block $FilePath : $_"
        return $null
    }
}

function Restore-File {
    param([string]$FilePath, [string]$OriginalAcl)

    try {
        if (-not (Test-Path -LiteralPath $FilePath)) {
            Write-ErrorLog "Cannot restore, file no longer exists: $FilePath"
            return $false
        }

        # settings.json is user-writable. Never apply an arbitrary SDDL from it.
        # Only remove the non-inherited INTERACTIVE deny rule that Block-File adds,
        # and only for files that are still recognised overlay DLLs.
        $fileName = [IO.Path]::GetFileName($FilePath)
        if (-not (Get-OverlayCategory $fileName)) {
            Write-ErrorLog "Refusing to change ACL of non-overlay file: $FilePath"
            return $false
        }

        $acl = Get-Acl -LiteralPath $FilePath -ErrorAction Stop
        $changed = $false
        foreach ($rule in @($acl.Access)) {
            if (-not $rule.IsInherited -and $rule.AccessControlType -eq "Deny" -and
                (Test-InteractiveRule $rule) -and
                (($rule.FileSystemRights -band [System.Security.AccessControl.FileSystemRights]::ReadAndExecute) -ne 0)) {
                if ($acl.RemoveAccessRule($rule)) { $changed = $true }
            }
        }
        if ($changed) { Set-Acl -LiteralPath $FilePath -AclObject $acl -ErrorAction Stop }
        return $true
    } catch {
        Write-ErrorLog "Failed to restore $FilePath : $_"
        return $false
    }
}

function Invoke-ApplyBlock {
    param([switch]$Deep)

    Write-Log "=== ZeroHook: applying ACL based DLL blocking ==="
    Write-Log "IsElevated: $($Script:IsElevated)"
    if (-not $Script:IsElevated) {
        $err = "Administrator privileges are required for ACL blocking."
        Write-Log $err "WARNING"  # Expected condition, not an error for the launcher
        return [ordered]@{ Blocked = 0; AlreadyBlocked = 0; Failed = 0; Error = $err }
    }

    $targets = @(Find-OverlayTargets -Deep:$Deep)
    $blocked = 0
    $already = 0
    $failed = 0

    foreach ($filePath in $targets) {
        $fileName = [IO.Path]::GetFileName($filePath)
        $category = Get-OverlayCategory $fileName
        if (-not $category) { continue }

        if (Test-FileBlocked -FilePath $filePath) {
            if (-not $Script:Settings.BlockedDLLs.ContainsKey($filePath)) {
                $Script:Settings.BlockedDLLs[$filePath] = [ordered]@{
                    FilePath    = $filePath
                    BlockedAt   = (Get-Date).ToString("o")
                    OriginalACL = ""
                    DLLName     = $fileName
                    Category    = $category
                }
                Save-Settings $Script:Settings
            }
            $already++
            Write-DebugLog "Already blocked: $filePath"
            continue
        }

        $sddl = Block-File -FilePath $filePath
        if ($null -ne $sddl) {
            $Script:Settings.BlockedDLLs[$filePath] = [ordered]@{
                FilePath    = $filePath
                BlockedAt   = (Get-Date).ToString("o")
                OriginalACL = $sddl
                DLLName     = $fileName
                Category    = $category
            }
            Save-Settings $Script:Settings
            $blocked++
            Write-Log "BLOCKED: $filePath"
        } else {
            $failed++
        }
    }

    $Script:Settings.AutoBlockEnabled = $true
    $Script:Settings.LastRun = (Get-Date).ToString("o")
    Save-Settings $Script:Settings
    Write-BlockedFilesLog -FailedCount $failed

    Write-Log "RESULT: Blocked=$blocked AlreadyBlocked=$already Failed=$failed"
    Write-Log "=== ZeroHook block complete: $blocked blocked, $already already blocked, $failed failed ==="
    return [ordered]@{ Blocked = $blocked; AlreadyBlocked = $already; Failed = $failed; Error = "" }
}

function Invoke-RestoreBlock {
    Write-Log "=== ZeroHook: restoring original ACLs ==="
    if (-not $Script:IsElevated) {
        $err = "Administrator privileges are required for ACL restore."
        Write-Log $err "WARNING"  # Expected condition, not an error for the launcher
        return [ordered]@{ Restored = 0; Failed = 0; Error = $err }
    }

    $restored = 0
    $failed = 0

    foreach ($key in @($Script:Settings.BlockedDLLs.Keys)) {
        $entry = $Script:Settings.BlockedDLLs[$key]
        $filePath = [string]$entry.FilePath
        if (Restore-File -FilePath $filePath -OriginalAcl ([string]$entry.OriginalACL)) {
            $Script:Settings.BlockedDLLs.Remove($key)
            Save-Settings $Script:Settings
            $restored++
            Write-Log "RESTORED: $filePath"
        } else {
            $failed++
        }
    }

    $Script:Settings.AutoBlockEnabled = $false
    Save-Settings $Script:Settings
    Write-BlockedFilesLog -FailedCount $failed

    Write-Log "RESULT: Restored=$restored Failed=$failed"
    Write-Log "=== ZeroHook restore complete: $restored restored, $failed failed ==="
    return [ordered]@{ Restored = $restored; Failed = $failed; Error = "" }
}

# ============================================================================
# HOOK DETECTION
# ============================================================================

function Invoke-HookScan {
    param([string]$PidList)

    Write-Log "=== ZeroHook: live DLL hook scan ==="

    $targetPids = @()
    if (-not [string]::IsNullOrWhiteSpace($PidList)) {
        foreach ($part in $PidList.Split(",")) {
            $number = 0
            if ([int]::TryParse($part.Trim(), [ref]$number) -and $number -gt 0) {
                $targetPids += $number
            }
        }
    }

    if ($targetPids.Count -eq 0) {
        $gameProcesses = Get-Process -ErrorAction SilentlyContinue | Where-Object {
            $_.MainWindowHandle -ne 0 -and
            $_.Id -ne $PID -and
            $_.ProcessName -notmatch "^(explorer|dwm|winlogon|csrss|smss|services|lsass|svchost|taskmgr|conhost|fontdrvhost|startmenuexperiencehost|textinputhost|shellexperiencehost|searchapp|searchindexer|teams|msedge|chrome|firefox|discord|steam|overwolf|playnite)$"
        }
        $targetPids = @($gameProcesses | ForEach-Object { $_.Id })
    }

    $results = @()
    foreach ($processId in $targetPids) {
        try {
            $process = Get-Process -Id $processId -ErrorAction Stop
            $hooks = @()

            foreach ($module in @($process.Modules)) {
                try {
                    $fileName = [IO.Path]::GetFileName($module.FileName)
                    $category = Get-OverlayCategory $fileName
                    if ($category) {
                        $hooks += [ordered]@{
                            ModuleName  = $fileName
                            FilePath    = $module.FileName
                            BaseAddress = $module.BaseAddress.ToString("X")
                            Size        = [long]$module.ModuleMemorySize
                            Category    = $category
                        }
                    }
                } catch { }
            }

            if ($hooks.Count -gt 0) {
                $results += [ordered]@{
                    ProcessId   = $processId
                    ProcessName = $process.ProcessName
                    Hooks       = @($hooks)
                    ScannedAt   = (Get-Date).ToString("o")
                }
                Write-Log "HOOKS FOUND: $($process.ProcessName) (PID $processId) - $($hooks.Count) hook(s)"
            } else {
                Write-DebugLog "Clean: $($process.ProcessName) (PID $processId)"
            }
        } catch {
            Write-DebugLog "Cannot inspect PID $processId : $_"
        }
    }

    $json = ConvertTo-Json -InputObject @($results) -Depth 8
    Set-Content -LiteralPath $Script:HookDetectionLog -Value $json -Encoding UTF8 -Force
    Write-Log "=== Hook scan complete: $($results.Count) process(es) with hooks ==="
}

# ============================================================================
# MAIN
# ============================================================================

$Script:Settings = Load-Settings

Write-Log "=== Jim-m-my ZeroHook v$($Script:ZeroHookVersion) ==="
Write-Log "Elevated: $($Script:IsElevated)"
Write-Log "User: $($env:USERDOMAIN)\$($env:USERNAME)"
Write-Log "DataDir: $($Script:DataDir)"

if ($AddExclusion) {
    [void](Add-ExclusionPath -Path $ExclusionPath)
}
elseif ($RemoveExclusion) {
    [void](Remove-ExclusionPath -Path $ExclusionPath)
}
elseif ($AutoBlock -or $ForceRescan) {
    $result = Invoke-ApplyBlock -Deep:$ForceRescan
    if ($result.Error) { return $result }
}
elseif ($AfterUpdate) {
    $result = Invoke-RestoreBlock
    if ($result.Error) { return $result }
}
elseif ($ShowAllApps -or -not [string]::IsNullOrWhiteSpace($Pids)) {
    Invoke-HookScan -PidList $Pids
    return @{ Scanned = $true; Error = "" }
}
else {
    Write-Log "No action requested."
    Write-Log "Options: --autoblock [--forcerescan] | --afterupdate | --showallapps [--pids 1,2] | --addexclusion --path <path> | --removeexclusion --path <path> | --debuglog"
    return @{ Error = "No action requested. Use --autoblock, --afterupdate, --showallapps, --addexclusion, or --removeexclusion." }
}
