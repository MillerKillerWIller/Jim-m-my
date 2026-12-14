Imports System
Imports System.Reflection
Imports System.Runtime.InteropServices
Imports System.Text

Namespace Jim_m_my.Core

    ''' <summary>
    ''' P/Invoke wrappers for official upscaling SDKs:
    ''' AMD FidelityFX FSR 2/3 (MIT), Intel XeSS (Apache-2.0).
    ''' No proprietary code. GPL-3.0 compatible.
    ''' </summary>
    Public NotInheritable Class NativeInterop

        Private Sub New()
        End Sub

        ' ============================================================
        ' KERNEL32 - Library Loading
        ' ============================================================
        ''' <summary>Loads a dynamic-link library (DLL).</summary>
        <DllImport("kernel32.dll", CharSet:=CharSet.Unicode, SetLastError:=True, CallingConvention:=CallingConvention.Winapi)>
        Public Shared Function LoadLibrary(lpFileName As String) As IntPtr
        End Function

        ''' <summary>Frees a loaded dynamic-link library (DLL).</summary>
        <DllImport("kernel32.dll", SetLastError:=True, CallingConvention:=CallingConvention.Winapi)>
        Public Shared Function FreeLibrary(hModule As IntPtr) As Boolean
        End Function

        ''' <summary>Retrieves the address of an exported function or variable from a DLL.</summary>
        <DllImport("kernel32.dll", CharSet:=CharSet.Ansi, SetLastError:=True, CallingConvention:=CallingConvention.Winapi)>
        Public Shared Function GetProcAddress(hModule As IntPtr, lpProcName As String) As IntPtr
        End Function

        ' ============================================================
        ' FIDELITYFX (FFX) - Common Types
        ' ============================================================
        ''' <summary>2D dimensions (width, height).</summary>
        <StructLayout(LayoutKind.Sequential, Pack:=4)>
        Public Structure FfxDimensions2D
            ''' <summary>Width in pixels.</summary>
            Public Width As UInt32
            ''' <summary>Height in pixels.</summary>
            Public Height As UInt32
        End Structure

        ''' <summary>2D rectangle (left, top, right, bottom).</summary>
        <StructLayout(LayoutKind.Sequential, Pack:=4)>
        Public Structure FfxRect2D
            ''' <summary>Left coordinate.</summary>
            Public Left As Int32
            ''' <summary>Top coordinate.</summary>
            Public Top As Int32
            ''' <summary>Right coordinate.</summary>
            Public Right As Int32
            ''' <summary>Bottom coordinate.</summary>
            Public Bottom As Int32
        End Structure

        ' Error codes as constants to avoid enum issues
        ''' <summary>Operation succeeded.</summary>
        Public Const FfxOK As Int32 = 0
        ''' <summary>Invalid pointer.</summary>
        Public Const FfxErrInvalidPointer As Int32 = -1
        ''' <summary>Invalid alignment.</summary>
        Public Const FfxErrInvalidAlignment As Int32 = -2
        ''' <summary>Invalid size.</summary>
        Public Const FfxErrInvalidSize As Int32 = -3
        ''' <summary>Backend API error.</summary>
        Public Const FfxErrBackendAPIError As Int32 = -4
        ''' <summary>Incomplete interface.</summary>
        Public Const FfxErrIncompleteInterface As Int32 = -5
        ''' <summary>Incompatible device.</summary>
        Public Const FfxErrIncompatibleDevice As Int32 = -6
        ''' <summary>Out of memory.</summary>
        Public Const FfxErrOutOfMemory As Int32 = -7
        ''' <summary>Out of date (version mismatch).</summary>
        Public Const FfxErrOutOfDate As Int32 = -8
        ''' <summary>Invalid enum value.</summary>
        Public Const FfxErrInvalidEnum As Int32 = -9
        ''' <summary>Invalid argument.</summary>
        Public Const FfxErrInvalidArgument As Int32 = -10
        ''' <summary>Unsupported operation.</summary>
        Public Const FfxErrUnsupported As Int32 = -11

        ''' <summary>Resource type classification.</summary>
        Public Enum FfxResourceType
            Texture1D = 0
            Texture2D = 1
            Texture3D = 2
            TextureCube = 3
            Buffer = 4
        End Enum

        ''' <summary>Resource usage flags.</summary>
        Public Enum FfxResourceUsage
            ReadOnlyAccess = 0
            ReadWriteAccess = 1
            RenderTargetUsage = 2
            DepthTargetUsage = 3
            UAVUsage = 4
        End Enum

        ''' <summary>Surface pixel format.</summary>
        Public Enum FfxSurfaceFormat
            R8G8B8A8_UNORM = 0
            R16G16B16A16_FLOAT = 1
            R11G11B10_FLOAT = 2
            R10G10B10A2_UNORM = 3
            R8G8B8A8_SRGB = 4
            R16G16_FLOAT = 5
            R16_FLOAT = 6
            R32_FLOAT = 7
            R8_UNORM = 8
            D32_FLOAT = 9
            D24_UNORM_S8_UINT = 10
        End Enum

        ''' <summary>Resource creation flags.</summary>
        Public Enum FfxResourceFlags
            None = 0
            RenderTarget = 1
            UAV = 2
            AllowUnorderedAccess = 4
        End Enum

        ''' <summary>Resource description for creation (flattened for correct marshaling).</summary>
        <StructLayout(LayoutKind.Sequential, Pack:=4)>
        Public Structure FfxResourceDescription
            ''' <summary>Resource type.</summary>
            Public Type As FfxResourceType
            ''' <summary>Surface format.</summary>
            Public Format As FfxSurfaceFormat
            ''' <summary>Width in pixels.</summary>
            Public Width As UInt32
            ''' <summary>Height in pixels.</summary>
            Public Height As UInt32
            ''' <summary>Depth (for 3D textures).</summary>
            Public Depth As UInt32
            ''' <summary>Mip level count.</summary>
            Public MipCount As UInt32
            ''' <summary>Resource flags.</summary>
            Public Flags As FfxResourceFlags
            ''' <summary>Intended usage.</summary>
            Public Usage As FfxResourceUsage
        End Structure

        ''' <summary>Opaque resource handle (flattened - no nested struct for correct marshaling).</summary>
        <StructLayout(LayoutKind.Sequential, Pack:=4)>
        Public Structure FfxResource
            ''' <summary>Native resource pointer.</summary>
            Public Resource As IntPtr
            ''' <summary>Resource type.</summary>
            Public Type As FfxResourceType
            ''' <summary>Surface format.</summary>
            Public Format As FfxSurfaceFormat
            ''' <summary>Width in pixels.</summary>
            Public Width As UInt32
            ''' <summary>Height in pixels.</summary>
            Public Height As UInt32
            ''' <summary>Depth (for 3D textures).</summary>
            Public Depth As UInt32
            ''' <summary>Mip level count.</summary>
            Public MipCount As UInt32
            ''' <summary>Resource flags.</summary>
            Public Flags As FfxResourceFlags
            ''' <summary>Intended usage.</summary>
            Public Usage As FfxResourceUsage
        End Structure

        ' ============================================================
        ' FSR 2 (ffx_fsr2.dll) - FidelityFX Super Resolution 2
        ' ============================================================
        ''' <summary>FSR 2 quality mode.</summary>
        Public Enum Fsr2QualityMode
            Off = -1
            Quality = 0
            Balanced = 1
            Performance = 2
            UltraPerformance = 3
        End Enum

        ''' <summary>Dispatch description for FSR 2 upscaling (explicit layout for correct marshaling).</summary>
        <StructLayout(LayoutKind.Explicit, Pack:=4, Size:=512)>
        Public Structure Fsr2DispatchDescription
            ''' <summary>Command list pointer.</summary>
            <FieldOffset(0)> Public CommandList As IntPtr
            ''' <summary>Input color resource.</summary>
            <FieldOffset(8)> Public Color As FfxResource
            ''' <summary>Depth resource.</summary>
            <FieldOffset(72)> Public Depth As FfxResource
            ''' <summary>Motion vectors resource.</summary>
            <FieldOffset(136)> Public MotionVectors As FfxResource
            ''' <summary>Exposure resource.</summary>
            <FieldOffset(200)> Public Exposure As FfxResource
            ''' <summary>Reactive mask resource.</summary>
            <FieldOffset(264)> Public ReactiveMask As FfxResource
            ''' <summary>Transparency and composition resource.</summary>
            <FieldOffset(328)> Public TransparencyAndComposition As FfxResource
            ''' <summary>Output resource.</summary>
            <FieldOffset(392)> Public Output As FfxResource
            ''' <summary>Jitter offset.</summary>
            <FieldOffset(456)> Public JitterOffset As FfxDimensions2D
            ''' <summary>Motion vector scale.</summary>
            <FieldOffset(464)> Public MotionVectorScale As FfxDimensions2D
            ''' <summary>Render size.</summary>
            <FieldOffset(472)> Public RenderSize As FfxDimensions2D
            ''' <summary>Enable sharpening.</summary>
            <FieldOffset(480)> Public EnableSharpening As Boolean
            ''' <summary>Sharpness value.</summary>
            <FieldOffset(484)> Public Sharpness As Single
            ''' <summary>Frame time delta.</summary>
            <FieldOffset(488)> Public FrameTimeDelta As Single
            ''' <summary>Pre-exposure.</summary>
            <FieldOffset(492)> Public PreExposure As Single
            ''' <summary>Camera near plane.</summary>
            <FieldOffset(496)> Public CameraNear As Single
            ''' <summary>Camera far plane.</summary>
            <FieldOffset(500)> Public CameraFar As Single
            ''' <summary>Camera vertical FOV angle.</summary>
            <FieldOffset(504)> Public CameraFovAngleVertical As Single
        End Structure

        ''' <summary>FSR 2 constants.</summary>
        <StructLayout(LayoutKind.Sequential, Pack:=4)>
        Public Structure Fsr2Constants
            ''' <summary>Maximum render size.</summary>
            Public MaxRenderSize As FfxDimensions2D
            ''' <summary>Display size.</summary>
            Public DisplaySize As FfxDimensions2D
        End Structure

        ''' <summary>Gets FSR 2 interface version.</summary>
        <UnmanagedFunctionPointer(CallingConvention.Cdecl)>
        Public Delegate Function Fsr2GetInterfaceVersionDelegate() As UInt32

        ''' <summary>Creates FSR 2 context.</summary>
        <UnmanagedFunctionPointer(CallingConvention.Cdecl)>
        Public Delegate Function Fsr2CreateContextDelegate(
            ByRef context As IntPtr,
            ByRef callbacks As FfxInterface,
            ByRef createInfo As Fsr2ContextCreateInfo) As Int32

        ''' <summary>Destroys FSR 2 context.</summary>
        <UnmanagedFunctionPointer(CallingConvention.Cdecl)>
        Public Delegate Function Fsr2DestroyContextDelegate(context As IntPtr) As Int32

        ''' <summary>Dispatches FSR 2 upscaling.</summary>
        <UnmanagedFunctionPointer(CallingConvention.Cdecl)>
        Public Delegate Function Fsr2DispatchDelegate(context As IntPtr, ByRef dispatchDesc As Fsr2DispatchDescription) As Int32

        ''' <summary>FSR 2 context creation info.</summary>
        <StructLayout(LayoutKind.Sequential, Pack:=4)>
        Public Structure Fsr2ContextCreateInfo
            ''' <summary>Creation flags.</summary>
            Public Flags As UInt32
            ''' <summary>Maximum render width.</summary>
            Public MaxRenderWidth As UInt32
            ''' <summary>Maximum render height.</summary>
            Public MaxRenderHeight As UInt32
            ''' <summary>Display width.</summary>
            Public DisplayWidth As UInt32
            ''' <summary>Display height.</summary>
            Public DisplayHeight As UInt32
            ''' <summary>Device pointer.</summary>
            Public Device As IntPtr
            ''' <summary>Device type.</summary>
            Public DeviceType As UInt32
        End Structure

        ' ============================================================
        ' FSR 3 (ffx_fsr3.dll) - FidelityFX Super Resolution 3 + Frame Gen
        ' ============================================================
        ''' <summary>FSR 3 quality mode.</summary>
        Public Enum Fsr3QualityMode
            Off = -1
            Quality = 0
            Balanced = 1
            Performance = 2
            UltraPerformance = 3
            NativeAA = 4
        End Enum

        ''' <summary>FSR 3 frame generation mode.</summary>
        Public Enum Fsr3FrameGenerationMode
            Off = 0
            Enabled = 1
            AutoMode = 2
        End Enum

        ''' <summary>Dispatch description for FSR 3 upscaling + frame gen (explicit layout for correct marshaling).</summary>
        <StructLayout(LayoutKind.Explicit, Pack:=4, Size:=520)>
        Public Structure Fsr3DispatchDescription
            ''' <summary>Command list pointer.</summary>
            <FieldOffset(0)> Public CommandList As IntPtr
            ''' <summary>Input color resource.</summary>
            <FieldOffset(8)> Public Color As FfxResource
            ''' <summary>Depth resource.</summary>
            <FieldOffset(72)> Public Depth As FfxResource
            ''' <summary>Motion vectors resource.</summary>
            <FieldOffset(136)> Public MotionVectors As FfxResource
            ''' <summary>Exposure resource.</summary>
            <FieldOffset(200)> Public Exposure As FfxResource
            ''' <summary>Reactive mask resource.</summary>
            <FieldOffset(264)> Public ReactiveMask As FfxResource
            ''' <summary>Transparency and composition resource.</summary>
            <FieldOffset(328)> Public TransparencyAndComposition As FfxResource
            ''' <summary>Output resource.</summary>
            <FieldOffset(392)> Public Output As FfxResource
            ''' <summary>Jitter offset.</summary>
            <FieldOffset(456)> Public JitterOffset As FfxDimensions2D
            ''' <summary>Motion vector scale.</summary>
            <FieldOffset(464)> Public MotionVectorScale As FfxDimensions2D
            ''' <summary>Render size.</summary>
            <FieldOffset(472)> Public RenderSize As FfxDimensions2D
            ''' <summary>Enable sharpening.</summary>
            <FieldOffset(480)> Public EnableSharpening As Boolean
            ''' <summary>Sharpness value.</summary>
            <FieldOffset(484)> Public Sharpness As Single
            ''' <summary>Frame time delta.</summary>
            <FieldOffset(488)> Public FrameTimeDelta As Single
            ''' <summary>Pre-exposure.</summary>
            <FieldOffset(492)> Public PreExposure As Single
            ''' <summary>Camera near plane.</summary>
            <FieldOffset(496)> Public CameraNear As Single
            ''' <summary>Camera far plane.</summary>
            <FieldOffset(500)> Public CameraFar As Single
            ''' <summary>Camera vertical FOV angle.</summary>
            <FieldOffset(504)> Public CameraFovAngleVertical As Single
            ''' <summary>Frame generation mode.</summary>
            <FieldOffset(508)> Public FrameGenerationMode As Fsr3FrameGenerationMode
            ''' <summary>Present index.</summary>
            <FieldOffset(512)> Public PresentIndex As UInt32
        End Structure

        ''' <summary>FSR 3 context creation info.</summary>
        <StructLayout(LayoutKind.Sequential, Pack:=4)>
        Public Structure Fsr3ContextCreateInfo
            ''' <summary>Creation flags.</summary>
            Public Flags As UInt32
            ''' <summary>Maximum render width.</summary>
            Public MaxRenderWidth As UInt32
            ''' <summary>Maximum render height.</summary>
            Public MaxRenderHeight As UInt32
            ''' <summary>Display width.</summary>
            Public DisplayWidth As UInt32
            ''' <summary>Display height.</summary>
            Public DisplayHeight As UInt32
            ''' <summary>Device pointer.</summary>
            Public Device As IntPtr
            ''' <summary>Device type.</summary>
            Public DeviceType As UInt32
            ''' <summary>Frame generation mode.</summary>
            Public FrameGenerationMode As Fsr3FrameGenerationMode
        End Structure

        ''' <summary>Gets FSR 3 interface version.</summary>
        <UnmanagedFunctionPointer(CallingConvention.Cdecl)>
        Public Delegate Function Fsr3GetInterfaceVersionDelegate() As UInt32

        ''' <summary>Creates FSR 3 context.</summary>
        <UnmanagedFunctionPointer(CallingConvention.Cdecl)>
        Public Delegate Function Fsr3CreateContextDelegate(
            ByRef context As IntPtr,
            ByRef callbacks As FfxInterface,
            ByRef createInfo As Fsr3ContextCreateInfo) As Int32

        ''' <summary>Destroys FSR 3 context.</summary>
        <UnmanagedFunctionPointer(CallingConvention.Cdecl)>
        Public Delegate Function Fsr3DestroyContextDelegate(context As IntPtr) As Int32

        ''' <summary>Dispatches FSR 3 upscaling/frame gen.</summary>
        <UnmanagedFunctionPointer(CallingConvention.Cdecl)>
        Public Delegate Function Fsr3DispatchDelegate(context As IntPtr, ByRef dispatchDesc As Fsr3DispatchDescription) As Int32

        ''' <summary>Gets jitter phase count.</summary>
        <UnmanagedFunctionPointer(CallingConvention.Cdecl)>
        Public Delegate Function Fsr3GetJitterPhaseCountDelegate(context As IntPtr, ByRef count As UInt32) As Int32

        ''' <summary>Gets jitter phase offset.</summary>
        <UnmanagedFunctionPointer(CallingConvention.Cdecl)>
        Public Delegate Function Fsr3GetJitterPhaseDelegate(context As IntPtr, index As UInt32, ByRef outX As Single, ByRef outY As Single) As Int32

        ' ============================================================
        ' CAS (Contrast Adaptive Sharpening) - ffx_cas.dll
        ' ============================================================
        ''' <summary>Dispatch description for CAS sharpening (explicit layout for correct marshaling).</summary>
        <StructLayout(LayoutKind.Explicit, Pack:=4, Size:=144)>
        Public Structure CasDispatchDescription
            ''' <summary>Command list pointer.</summary>
            <FieldOffset(0)> Public CommandList As IntPtr
            ''' <summary>Input resource.</summary>
            <FieldOffset(8)> Public Input As FfxResource
            ''' <summary>Output resource.</summary>
            <FieldOffset(72)> Public Output As FfxResource
            ''' <summary>Sharpness value.</summary>
            <FieldOffset(136)> Public Sharpness As Single
        End Structure

        ''' <summary>Gets CAS interface version.</summary>
        <UnmanagedFunctionPointer(CallingConvention.Cdecl)>
        Public Delegate Function CasGetInterfaceVersionDelegate() As UInt32

        ''' <summary>Creates CAS context.</summary>
        <UnmanagedFunctionPointer(CallingConvention.Cdecl)>
        Public Delegate Function CasCreateContextDelegate(ByRef context As IntPtr, ByRef callbacks As FfxInterface) As Int32

        ''' <summary>Destroys CAS context.</summary>
        <UnmanagedFunctionPointer(CallingConvention.Cdecl)>
        Public Delegate Function CasDestroyContextDelegate(context As IntPtr) As Int32

        ''' <summary>Dispatches CAS sharpening.</summary>
        <UnmanagedFunctionPointer(CallingConvention.Cdecl)>
        Public Delegate Function CasDispatchDelegate(context As IntPtr, ByRef dispatchDesc As CasDispatchDescription) As Int32

        ' ============================================================
        ' FFX Interface (Common for all FidelityFX effects)
        ' ============================================================
        ''' <summary>Backend device type.</summary>
        Public Enum FfxDeviceType
            Unknown = 0
            D3D11 = 1
            D3D12 = 2
            Vulkan = 3
        End Enum

        ''' <summary>FFX backend interface function pointers (explicit layout - order must match SDK exactly).</summary>
        <StructLayout(LayoutKind.Explicit, Pack:=8, Size:=152)>
        Public Structure FfxInterface
            ''' <summary>Get SDK version function pointer.</summary>
            <FieldOffset(0)> Public FpGetSDKVersion As IntPtr
            ''' <summary>Create backend context function pointer.</summary>
            <FieldOffset(8)> Public FpCreateBackendContext As IntPtr
            ''' <summary>Destroy backend context function pointer.</summary>
            <FieldOffset(16)> Public FpDestroyBackendContext As IntPtr
            ''' <summary>Get device capabilities function pointer.</summary>
            <FieldOffset(24)> Public FpGetDeviceCapabilities As IntPtr
            ''' <summary>Create resource function pointer.</summary>
            <FieldOffset(32)> Public FpCreateResource As IntPtr
            ''' <summary>Destroy resource function pointer.</summary>
            <FieldOffset(40)> Public FpDestroyResource As IntPtr
            ''' <summary>Register resource function pointer.</summary>
            <FieldOffset(48)> Public FpRegisterResource As IntPtr
            ''' <summary>Unregister resource function pointer.</summary>
            <FieldOffset(56)> Public FpUnregisterResource As IntPtr
            ''' <summary>Get resource description function pointer.</summary>
            <FieldOffset(64)> Public FpGetResourceDescription As IntPtr
            ''' <summary>Get resource device address function pointer.</summary>
            <FieldOffset(72)> Public FpGetResourceDeviceAddress As IntPtr
            ''' <summary>Map resource function pointer.</summary>
            <FieldOffset(80)> Public FpMapResource As IntPtr
            ''' <summary>Unmap resource function pointer.</summary>
            <FieldOffset(88)> Public FpUnmapResource As IntPtr
            ''' <summary>Create command list function pointer.</summary>
            <FieldOffset(96)> Public FpCreateCommandList As IntPtr
            ''' <summary>Destroy command list function pointer.</summary>
            <FieldOffset(104)> Public FpDestroyCommandList As IntPtr
            ''' <summary>Command list begin function pointer.</summary>
            <FieldOffset(112)> Public FpCommandListBegin As IntPtr
            ''' <summary>Command list end function pointer.</summary>
            <FieldOffset(120)> Public FpCommandListEnd As IntPtr
            ''' <summary>Queue command list function pointer.</summary>
            <FieldOffset(128)> Public FpQueueCommandList As IntPtr
            ''' <summary>Wait for fence function pointer.</summary>
            <FieldOffset(136)> Public FpWaitForFence As IntPtr
            ''' <summary>Signal fence function pointer.</summary>
            <FieldOffset(144)> Public FpSignalFence As IntPtr
        End Structure

        ' ============================================================
        ' Intel XeSS (xess.dll) - Xe Super Sampling
        ' ============================================================
        ''' <summary>XeSS initialization flags.</summary>
        Public Enum XessInitFlags As UInt32
            None = 0
            ''' <summary>Force DP4a path (for non-Intel GPUs without XMX support).</summary>
            ForceDP4a = 1
        End Enum

        ''' <summary>XeSS quality mode.</summary>
        Public Enum XessQualityMode
            UltraQuality = 0
            Quality = 1
            Balanced = 2
            Performance = 3
            UltraPerformance = 4
            Automatic = 5
        End Enum

        ''' <summary>XeSS result codes.</summary>
        Public Enum XessResult
            Success = 0
            ErrInvalidArgs = -1
            ErrUnsupported = -2
            ErrOutOfMemory = -3
            ErrDeviceLost = -4
            ErrInvalidResource = -5
            ErrInvalidFormat = -6
            ErrNotInitialized = -7
        End Enum

        ''' <summary>XeSS initialization parameters (explicit layout for correct marshaling).</summary>
        <StructLayout(LayoutKind.Explicit, Pack:=4, Size:=32)>
        Public Structure XessInitParams
            ''' <summary>Output width.</summary>
            <FieldOffset(0)> Public Width As UInt32
            ''' <summary>Output height.</summary>
            <FieldOffset(4)> Public Height As UInt32
            ''' <summary>Output format (DXGI_FORMAT).</summary>
            <FieldOffset(8)> Public Format As UInt32
            ''' <summary>Quality mode.</summary>
            <FieldOffset(12)> Public Quality As XessQualityMode
            ''' <summary>Device pointer.</summary>
            <FieldOffset(16)> Public Device As IntPtr
            ''' <summary>Device type.</summary>
            <FieldOffset(24)> Public DeviceType As UInt32
            ''' <summary>Initialization flags.</summary>
            <FieldOffset(28)> Public Flags As UInt32
        End Structure

        ''' <summary>XeSS execution parameters (explicit layout for correct marshaling).</summary>
        <StructLayout(LayoutKind.Explicit, Pack:=4, Size:=80)>
        Public Structure XessExecParams
            ''' <summary>Command list pointer.</summary>
            <FieldOffset(0)> Public CommandList As IntPtr
            ''' <summary>Input color texture.</summary>
            <FieldOffset(8)> Public Color As IntPtr
            ''' <summary>Depth texture.</summary>
            <FieldOffset(16)> Public Depth As IntPtr
            ''' <summary>Motion vectors texture.</summary>
            <FieldOffset(24)> Public MotionVectors As IntPtr
            ''' <summary>Output texture.</summary>
            <FieldOffset(32)> Public Output As IntPtr
            ''' <summary>Exposure texture.</summary>
            <FieldOffset(40)> Public Exposure As IntPtr
            ''' <summary>Jitter offset X.</summary>
            <FieldOffset(48)> Public JitterOffsetX As Single
            ''' <summary>Jitter offset Y.</summary>
            <FieldOffset(52)> Public JitterOffsetY As Single
            ''' <summary>Motion vector scale X.</summary>
            <FieldOffset(56)> Public MvScaleX As Single
            ''' <summary>Motion vector scale Y.</summary>
            <FieldOffset(60)> Public MvScaleY As Single
            ''' <summary>Pre-exposure.</summary>
            <FieldOffset(64)> Public PreExposure As Single
            ''' <summary>Reset history flag.</summary>
            <FieldOffset(68)> Public ResetHistory As Boolean
            ''' <summary>Viewport X.</summary>
            <FieldOffset(72)> Public ViewportX As UInt32
            ''' <summary>Viewport Y.</summary>
            <FieldOffset(76)> Public ViewportY As UInt32
        End Structure

        ''' <summary>Creates XeSS context.</summary>
        <UnmanagedFunctionPointer(CallingConvention.Cdecl)>
        Public Delegate Function XessCreateContextDelegate(ByRef context As IntPtr, ByRef initParams As XessInitParams) As Int32

        ''' <summary>Destroys XeSS context.</summary>
        <UnmanagedFunctionPointer(CallingConvention.Cdecl)>
        Public Delegate Function XessDestroyContextDelegate(context As IntPtr) As Int32

        ''' <summary>Executes XeSS upscaling.</summary>
        <UnmanagedFunctionPointer(CallingConvention.Cdecl)>
        Public Delegate Function XessExecuteDelegate(context As IntPtr, ByRef execParams As XessExecParams) As Int32

        ''' <summary>Gets input resolution for quality mode.</summary>
        <UnmanagedFunctionPointer(CallingConvention.Cdecl)>
        Public Delegate Function XessGetInputResolutionDelegate(context As IntPtr, quality As XessQualityMode, outputWidth As UInt32, outputHeight As UInt32, ByRef inputWidth As UInt32, ByRef inputHeight As UInt32) As Int32



        ' ============================================================
        ' Helper: Get function pointer from loaded library
        ' ============================================================
        ''' <summary>Gets a function pointer from a loaded library and converts it to a delegate.</summary>
        Public Shared Function GetProc(Of T)(library As IntPtr, procName As String) As T
            If library = IntPtr.Zero Then Return Nothing
            Dim addr = GetProcAddress(library, procName)
            If addr = IntPtr.Zero Then Return Nothing
            Return Marshal.GetDelegateForFunctionPointer(Of T)(addr)
        End Function

        ' ============================================================
        ' Win32 - Overlay / Capture Exclusion (from LowBudgetScaling)
        ' ============================================================
        ''' <summary>Extended window styles for overlay/capture exclusion.</summary>
        Public Structure ExtendedWindowStyles
            Public Const WS_EX_TRANSPARENT As Integer = &H20
            Public Const WS_EX_TOOLWINDOW As Integer = &H80
            Public Const WS_EX_LAYERED As Integer = &H80000
            Public Const WS_EX_NOREDIRECTIONBITMAP As Integer = &H200000
            Public Const WS_EX_NOACTIVATE As Integer = &H8000000
        End Structure

        ''' <summary>Window Display Affinity flags.</summary>
        Public Structure WindowDisplayAffinity
            ''' <summary>Exclude window from Desktop Duplication / screen capture (Windows 10 2004+).</summary>
            Public Const WDA_EXCLUDEFROMCAPTURE As UInteger = &H11UI
        End Structure

        ''' <summary>Layered window attributes flags.</summary>
        Public Structure LayeredWindowAttributes
            Public Const LWA_ALPHA As UInteger = 2UI
        End Structure

        ''' <summary>SetWindowPos flags.</summary>
        Public Structure SetWindowPosFlags
            Public Const SWP_NOACTIVATE As UInteger = &H10UI
            Public Const SWP_SHOWWINDOW As UInteger = &H40UI
        End Structure

        ''' <summary>Hotkey modifiers.</summary>
        Public Structure HotkeyModifiers
            Public Const MOD_ALT As Integer = &H1
            Public Const MOD_CONTROL As Integer = &H2
            Public Const MOD_SHIFT As Integer = &H4
            Public Const MOD_WIN As Integer = &H8
            Public Const MOD_NOREPEAT As Integer = &H4000
        End Structure

        ''' <summary>Window messages.</summary>
        Public Structure WindowMessages
            Public Const WM_HOTKEY As Integer = &H312
            Public Const WM_MOUSEACTIVATE As Integer = &H21
            Public Const MA_NOACTIVATE As Integer = 3
        End Structure

        ''' <summary>Monitor flags.</summary>
        Public Structure MonitorFlags
            Public Const MONITOR_DEFAULTTONEAREST As UInteger = 2UI
        End Structure

        ''' <summary>DWM window attributes.</summary>
        Public Structure DwmWindowAttribute
            Public Const DWMWA_CLOAKED As Integer = 14
        End Structure

        ''' <summary>RECT structure for window coordinates.</summary>
        <StructLayout(LayoutKind.Sequential)>
        Public Structure RECT
            Public Left As Integer
            Public Top As Integer
            Public Right As Integer
            Public Bottom As Integer

            Public ReadOnly Property Width As Integer
                Get
                    Return Right - Left
                End Get
            End Property

            Public ReadOnly Property Height As Integer
                Get
                    Return Bottom - Top
                End Get
            End Property
        End Structure

        ''' <summary>POINT structure for coordinates.</summary>
        <StructLayout(LayoutKind.Sequential)>
        Public Structure POINT
            Public X As Integer
            Public Y As Integer
        End Structure

        ''' <summary>MONITORINFO structure for monitor information.</summary>
        <StructLayout(LayoutKind.Sequential)>
        Public Structure MONITORINFO
            Public cbSize As Integer
            Public rcMonitor As RECT
            Public rcWork As RECT
            Public dwFlags As Integer
        End Structure

        ''' <summary>Delegate for EnumWindows callback.</summary>
        Public Delegate Function EnumWindowsProc(hWnd As IntPtr, lParam As IntPtr) As Boolean

        ' Win32 P/Invokes for Overlay / Capture Exclusion
        ''' <summary>Registers a hotkey with the system.</summary>
        <DllImport("user32.dll")>
        Public Shared Function RegisterHotKey(hWnd As IntPtr, id As Integer, fsModifiers As UInteger, vk As UInteger) As Boolean
        End Function

        ''' <summary>Unregisters a hotkey.</summary>
        <DllImport("user32.dll")>
        Public Shared Function UnregisterHotKey(hWnd As IntPtr, id As Integer) As Boolean
        End Function

        ''' <summary>Sets the display affinity for a window (excludes from capture).</summary>
        <DllImport("user32.dll")>
        Public Shared Function SetWindowDisplayAffinity(hWnd As IntPtr, dwAffinity As UInteger) As Boolean
        End Function

        ''' <summary>Sets layered window attributes (alpha/color key).</summary>
        <DllImport("user32.dll")>
        Public Shared Function SetLayeredWindowAttributes(hWnd As IntPtr, crKey As UInteger, bAlpha As Byte, dwFlags As UInteger) As Boolean
        End Function

        ''' <summary>Sets window position and Z-order.</summary>
        <DllImport("user32.dll")>
        Public Shared Function SetWindowPos(hWnd As IntPtr, hWndInsertAfter As IntPtr, x As Integer, y As Integer, cx As Integer, cy As Integer, uFlags As UInteger) As Boolean
        End Function

        ''' <summary>Gets the monitor that intersects the specified window.</summary>
        <DllImport("user32.dll")>
        Public Shared Function MonitorFromWindow(hWnd As IntPtr, dwFlags As UInteger) As IntPtr
        End Function

        ''' <summary>Gets monitor information.</summary>
        <DllImport("user32.dll", CharSet:=CharSet.Unicode)>
        Public Shared Function GetMonitorInfo(hMonitor As IntPtr, ByRef lpmi As MONITORINFO) As Boolean
        End Function

        ''' <summary>Gets the client rectangle of a window.</summary>
        <DllImport("user32.dll")>
        Public Shared Function GetClientRect(hWnd As IntPtr, ByRef lpRect As RECT) As Boolean
        End Function

        ''' <summary>Converts client coordinates to screen coordinates.</summary>
        <DllImport("user32.dll")>
        Public Shared Function ClientToScreen(hWnd As IntPtr, ByRef lpPoint As POINT) As Boolean
        End Function

        ''' <summary>Gets the window thread and process ID.</summary>
        <DllImport("user32.dll")>
        Public Shared Function GetWindowThreadProcessId(hWnd As IntPtr, ByRef lpdwProcessId As UInteger) As UInteger
        End Function

        ''' <summary>Gets the foreground window.</summary>
        <DllImport("user32.dll")>
        Public Shared Function GetForegroundWindow() As IntPtr
        End Function

        ''' <summary>Sets the foreground window.</summary>
        <DllImport("user32.dll")>
        Public Shared Function SetForegroundWindow(hWnd As IntPtr) As Boolean
        End Function

        ''' <summary>Checks if a window handle is valid.</summary>
        <DllImport("user32.dll")>
        Public Shared Function IsWindow(hWnd As IntPtr) As Boolean
        End Function

        ''' <summary>Checks if a window is visible.</summary>
        <DllImport("user32.dll")>
        Public Shared Function IsWindowVisible(hWnd As IntPtr) As Boolean
        End Function

        ''' <summary>Checks if a window is minimized (iconic).</summary>
        <DllImport("user32.dll")>
        Public Shared Function IsIconic(hWnd As IntPtr) As Boolean
        End Function

        ''' <summary>Gets the monitor from a point.</summary>
        <DllImport("user32.dll")>
        Public Shared Function MonitorFromPoint(pt As POINT, dwFlags As UInteger) As IntPtr
        End Function

        ''' <summary>EnumWindows callback for window enumeration.</summary>
        <DllImport("user32.dll")>
        Public Shared Function EnumWindows(lpEnumFunc As EnumWindowsProc, lParam As IntPtr) As Boolean
        End Function

        ''' <summary>Gets the window class name.</summary>
        <DllImport("user32.dll", CharSet:=CharSet.Unicode)>
        Public Shared Function GetClassName(hWnd As IntPtr, lpClassName As StringBuilder, nMaxCount As Integer) As Integer
        End Function

        ''' <summary>Gets the window text.</summary>
        <DllImport("user32.dll", CharSet:=CharSet.Unicode)>
        Public Shared Function GetWindowText(hWnd As IntPtr, lpString As StringBuilder, nMaxCount As Integer) As Integer
        End Function

        ''' <summary>Gets the window text length.</summary>
        <DllImport("user32.dll")>
        Public Shared Function GetWindowTextLength(hWnd As IntPtr) As Integer
        End Function

        ''' <summary>Gets DWM window attribute (e.g., cloaked state).</summary>
        <DllImport("dwmapi.dll")>
        Public Shared Function DwmGetWindowAttribute(hWnd As IntPtr, dwAttribute As Integer, ByRef pvAttribute As Integer, cbAttribute As Integer) As Integer
        End Function

        ''' <summary>Sets the timer resolution (for 1ms timer).</summary>
        <DllImport("winmm.dll")>
        Public Shared Function timeBeginPeriod(uPeriod As UInteger) As UInteger
        End Function

        ''' <summary>Restores the timer resolution.</summary>
        <DllImport("winmm.dll")>
        Public Shared Function timeEndPeriod(uPeriod As UInteger) As UInteger
        End Function

        ' ============================================================
        ' Layout-Selbsttest (H-01): Size muss alle FieldOffsets abdecken
        ' ============================================================
        ''' <summary>
        ''' Prüft, dass die expliziten Struct-Größen alle Feld-Offsets abdecken.
        ''' Zu kleine Size-Werte lösen beim ersten Marshaling eine TypeLoadException aus.
        ''' </summary>
        Public Shared Sub ValidateStructLayouts()
            AssertExplicitLayout(GetType(Fsr2DispatchDescription))
            AssertExplicitLayout(GetType(Fsr3DispatchDescription))
            AssertExplicitLayout(GetType(CasDispatchDescription))
            AssertExplicitLayout(GetType(FfxInterface))
        End Sub

        Private Shared Sub AssertExplicitLayout(t As Type)
            Dim declaredSize = Marshal.SizeOf(t)
            For Each field In t.GetFields(BindingFlags.Instance Or BindingFlags.Public Or BindingFlags.NonPublic)
                Dim fieldType = If(field.FieldType.IsEnum, [Enum].GetUnderlyingType(field.FieldType), field.FieldType)
                Dim fieldEnd = Marshal.OffsetOf(t, field.Name).ToInt64() + Marshal.SizeOf(fieldType)
                If fieldEnd > declaredSize Then
                    Throw New InvalidOperationException(
                        $"{t.Name}: Size {declaredSize} < Feldende {fieldEnd} ({field.Name}) - TypeLoadException-Gefahr.")
                End If
            Next
        End Sub

    End Class

End Namespace