Imports System.Collections.Generic
Imports System.Runtime.Serialization
Imports System.ServiceProcess
Imports Microsoft.Win32

Namespace Jim_m_my.Core

    ''' <summary>Gaming process target with metadata.</summary>
    <DataContract>
    Public Class ProcessTarget
        ''' <summary>Internal name (e.g., "GameBar").</summary>
        <DataMember> Public Property Name As String
        ''' <summary>Display name for UI (e.g., "Xbox Game Bar").</summary>
        <DataMember> Public Property DisplayName As String
        ''' <summary>Category: Overlay, Background, Telemetry, RGB, AntiCheat.</summary>
        <DataMember> Public Property Category As String
        ''' <summary>Human-readable description.</summary>
        <DataMember> Public Property Description As String
        ''' <summary>Whether this target is enabled by default.</summary>
        <DataMember> Public Property IsDefaultEnabled As Boolean
        ''' <summary>Whether blocking requires administrator privileges.</summary>
        <DataMember> Public Property RequiresAdmin As Boolean
        ''' <summary>Risk level of blocking this process.</summary>
        <DataMember> Public Property RiskLevel As RiskLevel
        ''' <summary>Executable names to match (multiple possible).</summary>
        <DataMember> Public Property ExecutableNames As List(Of String)
    End Class

    ''' <summary>Risk assessment for blocking a process.</summary>
    Public Enum RiskLevel
        ''' <summary>Safe to block (e.g., SteamWebHelper, Discord overlay).</summary>
        Low = 0
        ''' <summary>May affect functionality (e.g., MSI Afterburner).</summary>
        Medium = 1
        ''' <summary>Likely to break features (e.g., GPU driver services).</summary>
        High = 2
        ''' <summary>System stability risk (e.g., csrss, winlogon) - NEVER BLOCK.</summary>
        Critical = 3
    End Enum

    ''' <summary>Windows service target.</summary>
    <DataContract>
    Public Class ServiceTarget
        ''' <summary>Service name (e.g., "SysMain").</summary>
        <DataMember> Public Property Name As String
        ''' <summary>Display name (e.g., "Superfetch / SysMain").</summary>
        <DataMember> Public Property DisplayName As String
        ''' <summary>Target startup mode for gaming.</summary>
        <DataMember> Public Property TargetStartup As ServiceStartMode
        ''' <summary>Original startup mode (for restore).</summary>
        <DataMember> Public Property OriginalStartup As ServiceStartMode
        ''' <summary>Description of the service.</summary>
        <DataMember> Public Property Description As String
        ''' <summary>Category: Performance, Telemetry, Xbox, Network, Storage.</summary>
        <DataMember> Public Property Category As String
        ''' <summary>Risk level of changing this service.</summary>
        <DataMember> Public Property RiskLevel As RiskLevel
        ''' <summary>Whether change requires reboot.</summary>
        <DataMember> Public Property RequiresReboot As Boolean
    End Class

    ''' <summary>Registry tweak definition (WinUtil/Sophia/Atlas declarative style).</summary>
    <DataContract>
    Public Class RegistryTweak
        ''' <summary>Registry path (e.g., "HKLM\Software\Microsoft\Windows\CurrentVersion\Run").</summary>
        <DataMember> Public Property Path As String
        ''' <summary>Value name.</summary>
        <DataMember> Public Property Name As String
        ''' <summary>Value to set.</summary>
        <DataMember> Public Property Value As Object
        ''' <summary>Registry value kind.</summary>
        <DataMember> Public Property Type As RegistryValueKind
        ''' <summary>Original value before tweak (for revert).</summary>
        <DataMember> Public Property OriginalValue As Object
        ''' <summary>Category: Network, Graphics, Performance, Telemetry, UI, Gaming.</summary>
        <DataMember> Public Property Category As String
        ''' <summary>Description of the tweak.</summary>
        <DataMember> Public Property Description As String
        ''' <summary>Whether admin is required.</summary>
        <DataMember> Public Property RequiresAdmin As Boolean
        ''' <summary>Whether reboot is required.</summary>
        <DataMember> Public Property RequiresReboot As Boolean
        ''' <summary>Source: WinUtil, Sophia, Atlas, Custom.</summary>
        <DataMember> Public Property Source As String
    End Class

    ''' <summary>Power plan definition.</summary>
    <DataContract>
    Public Class PowerPlan
        ''' <summary>Power plan GUID.</summary>
        <DataMember> Public Property Guid As String
        ''' <summary>Display name.</summary>
        <DataMember> Public Property Name As String
        ''' <summary>Description.</summary>
        <DataMember> Public Property Description As String
        ''' <summary>Whether this is the system default.</summary>
        <DataMember> Public Property IsDefault As Boolean
    End Class

    ''' <summary>ZeroHook blocked file entry.</summary>
    <DataContract>
    Public Class BlockedFileEntry
        ''' <summary>Full file path.</summary>
        <DataMember> Public Property FilePath As String
        ''' <summary>When the block was applied.</summary>
        <DataMember> Public Property BlockedAt As DateTime
        ''' <summary>Original ACL (serialized).</summary>
        <DataMember> Public Property OriginalACL As String
        ''' <summary>DLL name.</summary>
        <DataMember> Public Property DLLName As String
        ''' <summary>Category: Overlay, VulkanLayer, AntiCheat.</summary>
        <DataMember> Public Property Category As String
    End Class

    ''' <summary>Hook detection result.</summary>
    <DataContract>
    Public Class HookDetectionResult
        ''' <summary>Process ID.</summary>
        <DataMember> Public Property ProcessId As Integer
        ''' <summary>Process name.</summary>
        <DataMember> Public Property ProcessName As String
        ''' <summary>List of detected hooks.</summary>
        <DataMember> Public Property Hooks As List(Of HookInfo)
        ''' <summary>When the scan was performed.</summary>
        <DataMember> Public Property ScannedAt As DateTime
    End Class

    ''' <summary>Individual hook information.</summary>
    <DataContract>
    Public Class HookInfo
        ''' <summary>Module name.</summary>
        <DataMember> Public Property ModuleName As String
        ''' <summary>Full file path.</summary>
        <DataMember> Public Property FilePath As String
        ''' <summary>Base address as string.</summary>
        <DataMember> Public Property BaseAddress As String
        ''' <summary>Module size in bytes.</summary>
        <DataMember> Public Property Size As Long
        ''' <summary>Category: Overlay, VulkanLayer, AntiCheat.</summary>
        <DataMember> Public Property Category As String
    End Class

    ''' <summary>Game profile for per-game optimization.</summary>
    <DataContract>
    Public Class GameProfile
        ''' <summary>Unique profile ID.</summary>
        <DataMember> Public Property Id As String
        ''' <summary>Profile display name.</summary>
        <DataMember> Public Property Name As String
        ''' <summary>Executable names to match.</summary>
        <DataMember> Public Property ExecutableNames As List(Of String)
        ''' <summary>Window class names to match.</summary>
        <DataMember> Public Property WindowClassNames As List(Of String)
        ''' <summary>Additional process targets to block.</summary>
        <DataMember> Public Property ProcessTargets As List(Of String)
        ''' <summary>Apply general settings (power plan, priority, affinity, ZeroHook, timer, RGB).</summary>
        <DataMember> Public Property ApplyGeneralSettings As Boolean = True
        ''' <summary>Apply service startup overrides.</summary>
        <DataMember> Public Property ApplyServiceOverrides As Boolean = True
        ''' <summary>Apply registry overrides.</summary>
        <DataMember> Public Property ApplyRegistryOverrides As Boolean = True
        ''' <summary>Service startup overrides.</summary>
        <DataMember> Public Property ServiceOverrides As Dictionary(Of String, ServiceStartMode)
        ''' <summary>Registry value overrides.</summary>
        <DataMember> Public Property RegistryOverrides As Dictionary(Of String, Object)
        ''' <summary>Power plan GUID.</summary>
        <DataMember> Public Property PowerPlanGuid As String
        ''' <summary>Enable ZeroHook for this profile.</summary>
        <DataMember> Public Property EnableZeroHook As Boolean
        ''' <summary>Enable 1ms timer resolution.</summary>
        <DataMember> Public Property EnableTimerResolution As Boolean
        ''' <summary>Stop RGB software.</summary>
        <DataMember> Public Property RGBEnabled As Boolean
        ''' <summary>Process priority class.</summary>
        <DataMember> Public Property PriorityClass As ProcessPriorityClass
        ''' <summary>CPU affinity mask (core mask).</summary>
        <DataMember> Public Property CPUAffinity As Integer()
        ''' <summary>Upscaling configuration.</summary>
        <DataMember> Public Property Upscaling As UpscaleConfig
        ''' <summary>When the profile was created.</summary>
        <DataMember> Public Property CreatedAt As DateTime
        ''' <summary>When the profile was last used.</summary>
        <DataMember> Public Property LastUsed As DateTime
        ''' <summary>How many times the profile was applied.</summary>
        <DataMember> Public Property UseCount As Integer

        Public Sub New()
            ExecutableNames = New List(Of String)()
            WindowClassNames = New List(Of String)()
            ProcessTargets = New List(Of String)()
            ServiceOverrides = New Dictionary(Of String, ServiceStartMode)(StringComparer.OrdinalIgnoreCase)
            RegistryOverrides = New Dictionary(Of String, Object)(StringComparer.OrdinalIgnoreCase)
            Upscaling = New UpscaleConfig()
            PriorityClass = ProcessPriorityClass.Normal
        End Sub
    End Class

    ''' <summary>System restore point / change log entry.</summary>
    <DataContract>
    Public Class ChangeLogEntry
        ''' <summary>Unique entry ID.</summary>
        <DataMember> Public Property Id As String
        ''' <summary>Timestamp of the change.</summary>
        <DataMember> Public Property Timestamp As DateTime
        ''' <summary>Module name: ZeroHook, Services, Registry, PowerPlan, Timer, RGB.</summary>
        <DataMember> Public Property ModuleName As String
        ''' <summary>Action performed.</summary>
        <DataMember> Public Property Action As ChangeAction
        ''' <summary>Target of the change.</summary>
        <DataMember> Public Property Target As String
        ''' <summary>Previous state.</summary>
        <DataMember> Public Property PreviousState As String
        ''' <summary>New state.</summary>
        <DataMember> Public Property NewState As String
        ''' <summary>Whether the change succeeded.</summary>
        <DataMember> Public Property Success As Boolean
        ''' <summary>Additional details.</summary>
        <DataMember> Public Property Detail As String
        ''' <summary>Whether this change can be undone.</summary>
        <DataMember> Public Property CanUndo As Boolean
        ''' <summary>Undo status description.</summary>
        <DataMember> Public Property UndoStatus As String
        ''' <summary>Serialized data for undo operation.</summary>
        <DataMember> Public Property UndoData As String
    End Class

    ''' <summary>Change action type for logging.</summary>
    Public Enum ChangeAction
        Blocked
        Unblocked
        ServiceStopped
        ServiceStarted
        ServiceStartupChanged
        RegistryChanged
        PowerPlanChanged
        TimerResolutionChanged
        RGBStopped
        RGBRestored
        ProcessKilled
        ExclusionAdded
        ExclusionRemoved
        ProcessPriorityChanged
        ProcessAffinityChanged
        UpscalingApplied
    End Enum

    ''' <summary>Performance metrics snapshot.</summary>
    <DataContract>
    Public Class PerformanceSnapshot
        ''' <summary>Snapshot timestamp.</summary>
        <DataMember> Public Property Timestamp As DateTime
        ''' <summary>CPU usage percentage.</summary>
        <DataMember> Public Property CPUUsage As Single
        ''' <summary>RAM usage in MB.</summary>
        <DataMember> Public Property RAMUsageMB As Long
        ''' <summary>RAM usage percentage.</summary>
        <DataMember> Public Property RAMUsagePercent As Single
        ''' <summary>GPU usage percentage.</summary>
        <DataMember> Public Property GPUUsage As Single
        ''' <summary>Whether GPU metrics are available.</summary>
        <DataMember> Public Property GPUAvailable As Boolean
        ''' <summary>GPU memory in MB.</summary>
        <DataMember> Public Property GPUMemoryMB As Long
        ''' <summary>Disk read rate in MB/s.</summary>
        <DataMember> Public Property DiskReadMBps As Single
        ''' <summary>Disk write rate in MB/s.</summary>
        <DataMember> Public Property DiskWriteMBps As Single
        ''' <summary>Network sent rate in MB/s.</summary>
        <DataMember> Public Property NetworkSentMBps As Single
        ''' <summary>Network received rate in MB/s.</summary>
        <DataMember> Public Property NetworkReceivedMBps As Single
        ''' <summary>Active process count.</summary>
        <DataMember> Public Property ActiveProcessCount As Integer
        ''' <summary>Timer resolution in ms.</summary>
        <DataMember> Public Property TimerResolutionMs As Single
        ''' <summary>Active power plan GUID.</summary>
        <DataMember> Public Property PowerPlanGuid As String
        ''' <summary>Detected game process name.</summary>
        <DataMember> Public Property GameProcessName As String
    End Class

    ''' <summary>ZeroHook settings (persisted JSON).</summary>
    <DataContract>
    Public Class ZeroHookSettings
        ''' <summary>Excluded DLL names.</summary>
        <DataMember> Public Property ExcludedDLLs As New List(Of String)
        ''' <summary>Excluded directory paths.</summary>
        <DataMember> Public Property ExcludedPaths As New List(Of String)
        ''' <summary>Blocked DLL entries.</summary>
        <DataMember> Public Property BlockedDLLs As New Dictionary(Of String, BlockedFileEntry)
        ''' <summary>Original service startup types.</summary>
        <DataMember> Public Property ServiceOriginalTypes As New Dictionary(Of String, String)
        ''' <summary>Original registry values.</summary>
        <DataMember> Public Property RegistryOriginalValues As New Dictionary(Of String, Object)
        ''' <summary>Whether auto-block is enabled.</summary>
        <DataMember> Public Property AutoBlockEnabled As Boolean
        ''' <summary>Last run timestamp.</summary>
        <DataMember> Public Property LastRun As DateTime?
        ''' <summary>User context identifier.</summary>
        <DataMember> Public Property UserContext As String
        ''' <summary>Settings version.</summary>
        <DataMember> Public Property Version As String
    End Class

    ''' <summary>Application settings.</summary>
    <DataContract>
    Public Class AppSettings
        ''' <summary>Data directory path.</summary>
        <DataMember> Public Property DataDir As String
        ''' <summary>Whether auto-admin is enabled.</summary>
        <DataMember> Public Property AutoAdminEnabled As Boolean
        ''' <summary>Whether to start minimized.</summary>
        <DataMember> Public Property StartMinimized As Boolean
        ''' <summary>Whether to minimize to tray.</summary>
        <DataMember> Public Property MinimizeToTray As Boolean
        ''' <summary>Whether to show welcome screen.</summary>
        <DataMember> Public Property ShowWelcome As Boolean
        ''' <summary>Theme: Dark, Light, System.</summary>
        <DataMember> Public Property Theme As String
        ''' <summary>Language: de, en.</summary>
        <DataMember> Public Property Language As String
        ''' <summary>Whether to auto-boost on game launch.</summary>
        <DataMember> Public Property AutoBoostOnGameLaunch As Boolean
        ''' <summary>Whether guard mode is enabled.</summary>
        <DataMember> Public Property GuardModeEnabled As Boolean
        ''' <summary>Guard interval in milliseconds.</summary>
        <DataMember> Public Property GuardIntervalMs As Integer
        ''' <summary>Whether ZeroHook is enabled.</summary>
        <DataMember> Public Property ZeroHookEnabled As Boolean
        ''' <summary>Whether telemetry blocking is enabled.</summary>
        <DataMember> Public Property TelemetryBlockEnabled As Boolean
        ''' <summary>Whether performance monitoring is enabled.</summary>
        <DataMember> Public Property PerformanceMonitorEnabled As Boolean
        ''' <summary>Log level.</summary>
        <DataMember> Public Property LogLevel As LogLevel
    End Class

    ''' <summary>Log verbosity level.</summary>
    Public Enum LogLevel
        ''' <summary>Debug level (verbose).</summary>
        Debug = 0
        ''' <summary>Info level (default).</summary>
        Info = 1
        ''' <summary>Warning level.</summary>
        Warning = 2
        ''' <summary>Error level.</summary>
        [Error] = 3
    End Enum

    ''' <summary>Upscaling mode.</summary>
    Public Enum UpscaleMode
        ''' <summary>No upscaling.</summary>
        Off = 0
        ''' <summary>Integer scaling (nearest neighbor).</summary>
        IntegerScaling = 1
        ''' <summary>AMD FSR 1 (EASU + RCAS).</summary>
        FSR1 = 2
        ''' <summary>AMD FSR 2.</summary>
        FSR2 = 3
        ''' <summary>AMD FSR 3.</summary>
        FSR3 = 4
        ''' <summary>Intel XeSS.</summary>
        XeSS = 5
        ''' <summary>Bilinear upscaling.</summary>
        Bilinear = 6
        ''' <summary>Sharp Bilinear upscaling.</summary>
        SharpBilinear = 7
        ''' <summary>Lanczos-3 upscaling.</summary>
        Lanczos3 = 8
    End Enum

    ''' <summary>Frame generation mode.</summary>
    Public Enum FrameGenMode
        ''' <summary>No frame generation.</summary>
        Off = 0
        ''' <summary>AMD FSR 3 Frame Generation.</summary>
        FSR3 = 1
        ''' <summary>Simple blend frame generation (LowBudgetScaling).</summary>
        Blend = 2
        ''' <summary>Motion compensated frame generation (block matching, LowBudgetScaling).</summary>
        MotionComp = 3
    End Enum

    ''' <summary>Active upscaler provider - ensures mutual exclusion.</summary>
    Public Enum ActiveUpscaler
        None = 0
        NativeVulkanLayer = 1  ' FSR2/FSR3/XeSS via Vulkan layer (FFX/XeSS SDK)
        Magpie = 2             ' Magpie external app
        OptiScaler = 3         ' OptiScaler external app
        DLSS = 4               ' DLSS/Streamline
        LowBudgetScaling = 5   ' LowBudgetScaling overlay
    End Enum

    ''' <summary>Vertical sync mode (from LowBudgetScaling).</summary>
    Public Enum SyncMode
        ''' <summary>No VSync, tearing allowed (lowest latency).</summary>
        Off = 0
        ''' <summary>Present(0) without tearing, DWM determines timing.</summary>
        Standard = 1
        ''' <summary>Present(1) - traditional VSync.</summary>
        VSync = 2
    End Enum

    ''' <summary>Upscaling quality preset.</summary>
    Public Enum UpscaleQuality
        ''' <summary>Ultra quality (highest quality, lowest performance).</summary>
        UltraQuality = 0
        ''' <summary>Quality.</summary>
        Quality = 1
        ''' <summary>Balanced.</summary>
        Balanced = 2
        ''' <summary>Performance.</summary>
        Performance = 3
        ''' <summary>Ultra performance (lowest quality, highest performance).</summary>
        UltraPerformance = 4
    End Enum

    ''' <summary>Upscaling configuration per game/profile.</summary>
    <DataContract>
    Public Class UpscaleConfig
        ''' <summary>Upscaling mode.</summary>
        <DataMember> Public Property Mode As UpscaleMode = UpscaleMode.Off
        ''' <summary>Frame generation mode.</summary>
        <DataMember> Public Property FrameGen As FrameGenMode = FrameGenMode.Off
        ''' <summary>Quality preset.</summary>
        <DataMember> Public Property Quality As UpscaleQuality = UpscaleQuality.Balanced
        ''' <summary>CAS sharpness (0.0 = off, 0.1-1.0).</summary>
        <DataMember> Public Property Sharpness As Single = 0.0F
        ''' <summary>Enable HDR.</summary>
        <DataMember> Public Property EnableHDR As Boolean = False
        ''' <summary>Custom resolution scale (0.5-2.0).</summary>
        <DataMember> Public Property CustomResolutionScale As Single = 1.0F

        ''' <summary>Vulkan swapchain format (VkFormat) for XeSS - set by native layer via IPC.</summary>
        <DataMember> Public Property SwapchainFormat As UInt32 = 0

        ''' <summary>Require game-provided motion vectors for XeSS (fail if unavailable).</summary>
        <DataMember> Public Property XeSSRequireGameMV As Boolean = False

        ''' <summary>Active upscaler provider - ensures only one is active.</summary>
        <DataMember> Public Property ActiveUpscaler As ActiveUpscaler = ActiveUpscaler.None

        ''' <summary>Magpie configuration (GPL-3.0 compatible).</summary>
        <DataMember> Public Property Magpie As New MagpieConfig()
        ''' <summary>OptiScaler configuration (GPL-3.0 compatible).</summary>
        <DataMember> Public Property OptiScaler As New OptiScalerConfig()
        ''' <summary>DLSS/Streamline configuration (proprietary - user must provide SDK).</summary>
        <DataMember> Public Property DLSS As New DLSSConfig()
        ''' <summary>On-Screen Display (OSD) configuration.</summary>
        <DataMember> Public Property OSD As New OSDConfig()
        ''' <summary>LowBudgetScaling configuration (Desktop Duplication + Overlay).</summary>
        <DataMember> Public Property LowBudgetScaling As New LowBudgetScalingConfig()
    End Class

    ''' <summary>Magpie upscaler configuration (GPL-3.0 compatible - reads ScaleModels.json and config.json).</summary>
    <DataContract>
    Public Class MagpieConfig
        ''' <summary>Enable Magpie for this profile.</summary>
        <DataMember> Public Property Enabled As Boolean = False
        ''' <summary>Path to Magpie executable or folder (user-provided).</summary>
        <DataMember> Public Property MagpiePath As String = ""
        ''' <summary>Selected upscale model/scale mode (from ScaleModels.json).</summary>
        <DataMember> Public Property ScaleModel As String = ""
        ''' <summary>Upscale quality preset.</summary>
        <DataMember> Public Property Quality As String = "Quality"
        ''' <summary>Enable frame generation (FSR 3).</summary>
        <DataMember> Public Property EnableFrameGen As Boolean = False
        ''' <summary>Frame generation quality.</summary>
        <DataMember> Public Property FrameGenQuality As String = "Balanced"
        ''' <summary>Enable HDR output.</summary>
        <DataMember> Public Property EnableHDR As Boolean = False
        ''' <summary>Sharpness for FSR RCAS (0.0-1.0).</summary>
        <DataMember> Public Property Sharpness As Single = 0.0F
        ''' <summary>Auto-detect game window.</summary>
        <DataMember> Public Property AutoDetectWindow As Boolean = True
        ''' <summary>Custom window class name.</summary>
        <DataMember> Public Property WindowClassName As String = ""
        ''' <summary>Custom window title filter.</summary>
        <DataMember> Public Property WindowTitle As String = ""
        ''' <summary>Scale factor override (1.0 = native).</summary>
        <DataMember> Public Property ScaleFactor As Single = 1.0F
        ''' <summary>Additional Magpie CLI arguments.</summary>
        <DataMember> Public Property AdditionalArgs As String = ""
    End Class

    ''' <summary>OptiScaler configuration (GPL-3.0 compatible - reads OptiScaler.ini).</summary>
    <DataContract>
    Public Class OptiScalerConfig
        ''' <summary>Enable OptiScaler for this profile.</summary>
        <DataMember> Public Property Enabled As Boolean = False
        ''' <summary>Path to OptiScaler folder (user-provided).</summary>
        <DataMember> Public Property OptiScalerPath As String = ""
        ''' <summary>Selected upscaler: FSR2, FSR3, XeSS, DLSS.</summary>
        <DataMember> Public Property Upscaler As String = "FSR2"
        ''' <summary>Frame generation mode: Off, FSR3, DLSS3.</summary>
        <DataMember> Public Property FrameGen As String = "Off"
        ''' <summary>Quality preset: Quality, Balanced, Performance, UltraPerformance.</summary>
        <DataMember> Public Property Quality As String = "Quality"
        ''' <summary>Enable HDR.</summary>
        <DataMember> Public Property EnableHDR As Boolean = False
        ''' <summary>Sharpness (0-1).</summary>
        <DataMember> Public Property Sharpness As Single = 0.0F
        ''' <summary>Enable CAS sharpening.</summary>
        <DataMember> Public Property EnableCAS As Boolean = True
        ''' <summary>Custom resolution scale.</summary>
        <DataMember> Public Property ResolutionScale As Single = 1.0F
        ''' <summary>Enable latency reduction (Reflex/AMD Anti-Lag).</summary>
        <DataMember> Public Property EnableLowLatency As Boolean = True
        ''' <summary>Additional OptiScaler INI overrides (key=value pairs).</summary>
        <DataMember> Public Property IniOverrides As New Dictionary(Of String, String)(StringComparer.OrdinalIgnoreCase)
    End Class

    ''' <summary>DLSS/Streamline configuration (proprietary - requires NDA/SDK, user must provide nvngx_dlss.dll).</summary>
    <DataContract>
    Public Class DLSSConfig
        ''' <summary>Enable DLSS for this profile.</summary>
        <DataMember> Public Property Enabled As Boolean = False
        ''' <summary>Path to Streamline/DLSS SDK folder (user-provided).</summary>
        <DataMember> Public Property StreamlinePath As String = ""
        ''' <summary>DLSS mode: Off, DLSS2, DLSS3, DLAA.</summary>
        <DataMember> Public Property Mode As String = "DLSS3"
        ''' <summary>Frame generation: Off, DLSS3_FrameGen.</summary>
        <DataMember> Public Property FrameGen As String = "Off"
        ''' <summary>Quality preset: UltraPerformance, Performance, Balanced, Quality, UltraQuality, DLAA.</summary>
        <DataMember> Public Property Quality As String = "Quality"
        ''' <summary>Enable HDR.</summary>
        <DataMember> Public Property EnableHDR As Boolean = False
        ''' <summary>Sharpness (0-1).</summary>
        <DataMember> Public Property Sharpness As Single = 0.0F
        ''' <summary>Enable NVIDIA Reflex low latency.</summary>
        <DataMember> Public Property EnableReflex As Boolean = True
        ''' <summary>Custom resolution scale factor.</summary>
        <DataMember> Public Property ResolutionScale As Single = 1.0F
        ''' <summary>Path to user-provided nvngx_dlss.dll (required at runtime).</summary>
        <DataMember> Public Property NVNGXPath As String = ""
        ''' <summary>Enable Streamline overlay/indicators.</summary>
        <DataMember> Public Property EnableOverlay As Boolean = False
        ''' <summary>Warning: DLSS SDK is proprietary/NDA. User must provide binaries.</summary>
        <DataMember> Public Property AcceptedProprietaryWarning As Boolean = False
    End Class

    ''' <summary>On-Screen Display (OSD) configuration for in-game overlay.</summary>
    <DataContract>
    Public Class OSDConfig
        ''' <summary>Enable OSD for this profile.</summary>
        <DataMember> Public Property Enabled As Boolean = True
        ''' <summary>OSD position: TopLeft, TopRight, BottomLeft, BottomRight, TopCenter, BottomCenter.</summary>
        <DataMember> Public Property Position As String = "TopLeft"
        ''' <summary>Show FPS counter.</summary>
        <DataMember> Public Property ShowFPS As Boolean = True
        ''' <summary>Show frame time (ms).</summary>
        <DataMember> Public Property ShowFrameTime As Boolean = True
        ''' <summary>Show GPU usage %.</summary>
        <DataMember> Public Property ShowGPUUsage As Boolean = True
        ''' <summary>Show GPU temperature (°C).</summary>
        <DataMember> Public Property ShowGPUTemp As Boolean = True
        ''' <summary>Show GPU memory usage (MB).</summary>
        <DataMember> Public Property ShowGPUMemory As Boolean = True
        ''' <summary>Show CPU usage %.</summary>
        <DataMember> Public Property ShowCPUUsage As Boolean = True
        ''' <summary>Show RAM usage (MB).</summary>
        <DataMember> Public Property ShowRAMUsage As Boolean = False
        ''' <summary>Show power plan name.</summary>
        <DataMember> Public Property ShowPowerPlan As Boolean = False
        ''' <summary>Show timer resolution (ms).</summary>
        <DataMember> Public Property ShowTimerResolution As Boolean = False
        ''' <summary>Show active upscaler name.</summary>
        <DataMember> Public Property ShowUpscaler As Boolean = True
        ''' <summary>Show frame generation status.</summary>
        <DataMember> Public Property ShowFrameGen As Boolean = True
        ''' <summary>Font size for OSD text.</summary>
        <DataMember> Public Property FontSize As Integer = 14
        ''' <summary>Text color (ARGB hex, e.g., "FF00FF00" = green).</summary>
        <DataMember> Public Property TextColor As String = "FF00FF00"
        ''' <summary>Background color (ARGB hex, e.g., "80000000" = semi-transparent black).</summary>
        <DataMember> Public Property BackgroundColor As String = "80000000"
        ''' <summary>OSD update interval (ms).</summary>
        <DataMember> Public Property UpdateIntervalMs As Integer = 500
        ''' <summary>Fade out when game loses focus.</summary>
        <DataMember> Public Property FadeOnFocusLoss As Boolean = True
        ''' <summary>Custom hotkey to toggle OSD (e.g., "F12").</summary>
        <DataMember> Public Property ToggleHotkey As String = "F12"
    End Class

    ''' <summary>LowBudgetScaling specific configuration (Desktop Duplication Capture + Overlay).</summary>
    <DataContract>
    Public Class LowBudgetScalingConfig
        ''' <summary>Enable LowBudgetScaling capture/overlay mode.</summary>
        <DataMember> Public Property Enabled As Boolean = False
        ''' <summary>Scaler type: FSR1, Integer, Bilinear, SharpBilinear, Lanczos, FSRCNNX, Anime4K, RAVU, xBRZ, CAS.</summary>
        <DataMember> Public Property ScalerType As String = "FSR1"
        ''' <summary>Sharpness for RCAS/CAS (0-100, 0=off).</summary>
        <DataMember> Public Property Sharpness As Integer = 60
        ''' <summary>Scale mode: AspectFit, Stretch, IntegerScale.</summary>
        <DataMember> Public Property ScaleMode As String = "AspectFit"
        ''' <summary>Frame generation: Off, Blend, MotionComp.</summary>
        <DataMember> Public Property FrameGen As String = "Off"
        ''' <summary>Frame gen multiplier (2-4).</summary>
        <DataMember> Public Property Multiplier As Integer = 2
        ''' <summary>Flow scale percent for motion comp (25, 50, 75, 100).</summary>
        <DataMember> Public Property FlowScalePercent As Integer = 50
        ''' <summary>VSync mode: Off, Standard, VSync.</summary>
        <DataMember> Public Property Sync As String = "Off"
        ''' <summary>Show FPS in HUD.</summary>
        <DataMember> Public Property ShowFps As Boolean = True
        ''' <summary>Enable CAS post-sharpen after upscaling.</summary>
        <DataMember> Public Property EnableCAS As Boolean = True
        ''' <summary>CAS sharpness (0-1).</summary>
        <DataMember> Public Property CASSharpness As Single = 0.4F
        ''' <summary>Capture source window handle (set at runtime).</summary>
        <DataMember> Public Property SourceWindowHandle As IntPtr = IntPtr.Zero
        ''' <summary>Target monitor handle (set at runtime).</summary>
        <DataMember> Public Property TargetMonitorHandle As IntPtr = IntPtr.Zero
    End Class

    ''' <summary>Upscaling runtime state.</summary>
    <DataContract>
    Public Class UpscaleState
        ''' <summary>Whether upscaling is active.</summary>
        <DataMember> Public Property IsActive As Boolean = False
        ''' <summary>Active upscaling mode.</summary>
        <DataMember> Public Property ActiveMode As UpscaleMode = UpscaleMode.Off
        ''' <summary>Active frame generation mode.</summary>
        <DataMember> Public Property ActiveFrameGen As FrameGenMode = FrameGenMode.Off
        ''' <summary>Game process ID.</summary>
        <DataMember> Public Property GameProcessId As Integer = 0
        ''' <summary>Game process name.</summary>
        <DataMember> Public Property GameProcessName As String = ""
        ''' <summary>Whether swapchain is hooked.</summary>
        <DataMember> Public Property SwapchainHooked As Boolean = False
        ''' <summary>Error message if any.</summary>
        <DataMember> Public Property ErrorMessage As String = ""
    End Class

End Namespace
