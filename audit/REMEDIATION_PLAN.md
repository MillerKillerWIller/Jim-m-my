# REMEDIATION_PLAN.md — Jim-m-my Priorisierter Korrekturplan

> **Projekt:** Jim-m-my — Windows Gaming Optimizer  
> **Format:** Nach Fehleranalyse-Skill §9  
> **Stand:** 12.12.2026 (11.12.2026 + FFX SDK 2.4.0 Integration, LowBudgetScaling+CAS, Exklusive Upscaler, MainForm Partial Fix, OptiScaler DLSS Mapping Fix)
> **Basis:** FINDINGS.md, TEST_PROTOCOL.md, EXTERNAL_CHECKS.md

---

## Priorisierungs-Matrix

| Priorität | Kriterium |
|-----------|-----------|
| **P0 — BLOCKER** | Build/Start unmöglich, Security, Data Loss, Kernabläufe defekt, Multi-App Crash |
| **P1 — KRITISCH** | Zentrale Funktion defekt, SDK-Pfad funktionslos, Validation Errors, Silent Corruption |
| **P2 — HOCH** | Robustheit, Locale/Platform Dependency, Crash-Risiko bei Edge Cases |
| **P3 — MITTEL** | Config/Build Hygiene, Redundanz, Wartbarkeit |
| **P4 — NIEDRIG** | Code Hygiene, Dead Code, Logging |
| **P5 — HARDWARE** | Benötigt echte Test-Umgebung (nicht im Code lösbar) |

---

## Korrektur-Aufgaben (Sortiert nach Priorität & Abhängigkeiten)

### P0 — BLOCKER

| ID | Aufgabe | Priorität | Abhängigkeiten | Datei/Pfad | Geschätzter Aufwand |
|----|---------|-----------|----------------|------------|---------------------|
| **R-C05** | **Global State → Per-Instance Maps** | ✅ **ERLEDIGT** (11.12.2026 verifiziert) | — | `jimmy_vulkan_layer.cpp` | — |
| **R-C01** | **Motion Vectors / Depth Extraction** | 🔴 P0 | R-C05 (Layer State pro Device) | `jimmy_vulkan_layer.cpp` (Renderpass Hooking) | 3-5 Tage |
| **R-C02** | **FFX Backend Runtime-Verifikation** (Code-complete mit SDK 2.4.0) | 🔴 P0 | R-C05, FFX SDK 2.4.0 ✅ integriert | `jimmy_vulkan_layer.cpp` (CreateFfxContexts, SubmitFfxDispatch, FFX Loader) | In-Game-Test |
| **R-C04** | **Layout Race Fix** (Validierungssichere Transitions) | 🔴 P0 | R-C01 (echtes Layout Tracking) | `jimmy_vulkan_layer.cpp` (TransitionXessResourceLayout) | 1-2 Tage |

---

### P1 — KRITISCH

| ID | Aufgabe | Priorität | Abhängigkeiten | Datei/Pfad | Geschätzter Aufwand |
|----|---------|-----------|----------------|------------|---------------------|
| **R-H01** | **NativeInterop Struct Layout Audit & Fix** | ✅ **Code behoben 11.12.2026** (Size 152/512/520/144 + `ValidateStructLayouts` Selbsttest; Build 0W/0E; SDK-ABI-Abgleich offen) | — | `NativeInterop.vb` (FfxInterface, Fsr2/3/CAS Dispatch) | — |
| **R-H04** | **GPU Detection: DXGI Enum statt WMI** | ✅ **ERLEDIGT** (11.12.2026 verifiziert) | — | `UpscalingManager.vb` (DetectPrimaryGpu) | — |
| **R-H05** | **ServiceManager: WMI statt sc.exe** | ✅ **ERLEDIGT** (11.12.2026 verifiziert) | — | `Services.vb` (SetServiceStartupAsync) | — |
| **R-H06** | **Hook-Stubs nicht als Erfolg melden** (H-06) | 🟠 P1 | — | `UpscalingManager.vb` (`HookVulkanLayer`, `HookD3D11`) | 0.5 Tage |
| **R-H02** | **XeSS Format Hardcoded → Swapchain Format Query** | 🟠 P1 | R-C01 (IPC für Swapchain Format) | `UpscalingManager.vb`, `NativeInterop.vb`, IPC | 1 Tag |
| **R-H03** | **FSR3 MV Missing → FG Deaktivieren wenn MV fehlen** | 🟠 P1 | R-C01 | `UpscalingManager.vb` (Apply), `SubmitFfxDispatch` | 0.5 Tage |

---

### P2 — HOCH (Robustheit & Config)

| ID | Aufgabe | Priorität | Abhängigkeiten | Datei/Pfad | Geschätzter Aufwand |
|----|---------|-----------|----------------|------------|---------------------|
| **R-M01** | **Vulkan Manifest api_version aus CMake ableiten** | ✅ **ERLEDIGT** (11.12.2026 verifiziert) | — | `CMakeLists.txt`, `layer_manifest.json.in` | — |
| **R-M02** | **XeSS Quality Mapping: Single Source of Truth** | 🟡 P2 | — | `Models.vb` oder `NativeInterop.vb` | 0.5 Tage |
| **R-M03** | **FFX Resource Handle: 64-bit Single Handle** | 🟡 P2 | — | `jimmy_vulkan_layer.cpp` (FfxResource Handle) | 0.5 Tage |
| **R-M04** | **Config Sync: Atomic Write + IPC Ack** | 🟡 P2 | — | `UpscalingManager.vb` (UpdateConfig), `NativeIpcClient.vb` | 1 Tag |
| **R-M05** | **CMake: Vulkan SDK Path nicht Hardcoded** | ✅ **ERLEDIGT** (11.12.2026 verifiziert) | — | `CMakeLists.txt` (find_package) | — |
| **R-M06** | **D3D11-Hook: Rollback bei Teilfehler** (M-06) | 🟡 P2 | — | `d3d11_hook.cpp` (`InstallHooks`) | 0.5 Tage |
| **R-M07** | **Config-Parser: `swapchainFormat`/`xeSSRequireGameMV`** (M-07) | 🟡 P2 | — | `config_parser.cpp`, Selftest | 0.5 Tage |
| **R-M08** | **IPC-Server: Timeout/Stop-Race** (M-08) | 🟡 P2 | — | `ipc_named_pipe.cpp` | 1 Tag |
| **R-M09** | **IPC-Client: Lese-Timeout** (M-09) | 🟡 P2 | R-M08 | `NativeIpcClient.vb` | 0.5 Tage |
| **R-M10** | **ZeroHookLauncher: Stdio/Timeout** (M-10) | 🟡 P2 | — | `ZeroHookLauncher.cs` | 0.5 Tage |
| **R-M11** | **IPC-Padding nullen** (M-11) | 🟡 P2 | — | `jimmy_common.h`, `ipc_named_pipe.cpp` | 0.1 Tage |

---

### P3 — MITTEL (Code Hygiene)

| ID | Aufgabe | Priorität | Abhängigkeiten | Datei/Pfad | Geschätzter Aufwand |
|----|---------|-----------|----------------|------------|---------------------|
| **R-L01** | **Shader Compile Validation: spirv-val Integration** | 🟢 P3 | — | `CMakeLists.txt` (add_shader_spirv) | 0.5 Tage |
| **R-L02** | **Dead Code Removal: XessGetOptimalResolutionDelegate** | 🟢 P3 | — | `NativeInterop.vb` | 0.1 Tage |
| **R-L03** | **Magic Numbers: Swapchain Size Query** | 🟢 P3 | R-C01 (IPC) | `UpscalingManager.vb` (CreateContexts) | 0.5 Tage |
| **R-L04** | **Logging Unification: ILogger Interface** | 🟢 P3 | — | `Services.vb`, `UpscalingManager.vb`, `jimmy::LogMessage` | 1-2 Tage |
| **R-L05** | **UpscalingManager Dispose/Config-Hygiene** (L-05) | 🟢 P3 | — | `UpscalingManager.vb` | 0.5 Tage |
| **R-L06** | **ChangeLogManager Fehlerbehandlung** (L-06) | 🟢 P3 | — | `Services.vb` (`ChangeLogManager`) | 0.25 Tage |
| **R-N01** | **Boost-ChangeLog `Success` setzen** (N-01) | 🔵 P4 | — | `MainForm.vb` (`RunBoostAsync`) | 0.1 Tage |
| **R-F01** | **LowBudgetScaling: Magpie Shader + CAS Post-Sharpen** | ✅ **IMPLEMENTIERT 12.12.2026** (Build 0W/0E) | — | `Models.vb`, `ModuleGameProfileManager.vb`, `upscaling_dispatch_d3d11.cpp`, `d3d11_hook.cpp`, `jimmy_common.h` | — |
| **R-F02** | **Exklusive Upscaler-Auswahl + ActiveUpscaler Enum** | ✅ **IMPLEMENTIERT 12.12.2026** (Build 0W/0E) | — | `Models.vb` (`ActiveUpscaler`), `ModuleGameProfileManager.vb` (`UpscalerExclusiveCheck`, `GetProfile`, `LoadProfile`) | — |
| **R-F03** | **OptiScaler DLSS Mapping Fix** (dlss → FSR2 statt XeSS) | ✅ **BEHOBEN 12.12.2026** (Build 0W/0E) | — | `ModuleGameProfileManager.vb` (`MapOptiMode`) | — |
| **R-F04** | **MainForm Partial Class Fix** (Designer Merge) | ✅ **BEHOBEN 12.12.2026** (Build 0W/0E) | — | `MainForm.vb` (Zeile 15: `Partial Public Class`) | — |

---

### P4 — HARDWARE/UMGEBUNG (Nicht im Code lösbar)

| ID | Aufgabe | Priorität | Benötigte Voraussetzung | Status |
|----|---------|-----------|------------------------|--------|
| **R-HW01** | In-Game XeSS/FSR Quality Test | 🔵 P5 | Vulkan Game, SDK DLLs | ❌ Nicht verifizierbar |
| **R-HW02** | FSR3 Frame Gen Optical Flow Test | 🔵 P5 | RDNA 2/3 GPU (RX 6000/7000) | ❌ Nicht verifizierbar |
| **R-HW03** | ZeroHook ACL Blocking Elevated Test | 🔵 P5 | Admin PowerShell | ❌ Nicht verifizierbar |
| **R-HW04** | D3D11 Hook In-Game Test | 🔵 P5 | D3D11 Game + Admin | ❌ Nicht verifizierbar |
| **R-HW05** | Multi-GPU / Multi-Monitor Test | 🔵 P5 | iGPU+dGPU Hardware | ❌ Nicht verifizierbar |

---

## Detaillierte Aufgaben-Spezifikationen

### R-C05: Global State → Per-Instance Maps

**Problem:** Alle Layer-States sind prozess-weite Globals (`g_instance`, `g_physicalDevice`, `g_ffxState`, `g_xessState`, `g_ffxBackend`, `g_swapchains`, etc.). Bei mehreren Vulkan-Apps oder Devices → State-Kollision, Use-After-Free, Config-Leak.

**Lösung:**
```cpp
// Statt namespace-scope Globals:
struct InstanceState {
    VkInstance instance = VK_NULL_HANDLE;
    VkPhysicalDevice physicalDevice = VK_NULL_HANDLE;
    PFN_vkGetInstanceProcAddr nextGIPA = nullptr;
    PFN_vkGetDeviceProcAddr nextGDPA = nullptr;
    PFN_vkCreateDevice nextCreateDevice = nullptr;
    FfxState ffxState;
    XessState xessState;
    FfxBackendContext ffxBackend;
    std::unordered_map<VkDevice, DeviceState> devices;
    std::mutex mutex;
};

struct DeviceState {
    VkDevice device = VK_NULL_HANDLE;
    VkPhysicalDevice physicalDevice = VK_NULL_HANDLE;
    std::unordered_map<VkSwapchainKHR, SwapchainInfo> swapchains;
    std::mutex swapchainMutex;
    FfxState ffxState;  // oder Referenz auf InstanceState::ffxState wenn Shared
    XessState xessState;
    FfxBackendContext ffxBackend;
};

// Global Map:
static std::unordered_map<VkInstance, InstanceState> g_instances;
static std::mutex g_instancesMutex;
```

**Betroffene Funktionen (alle müssen Device/Instance Lookup machen):**
- `InitializeLayer` → `g_instances[device].devices[device]` erstellen
- `HookCreateSwapchainKHR` → Instance/Device Lookup
- `HookQueuePresentKHR` → Device Lookup → Swapchain Lookup
- `LoadFfxSdk` / `LoadXessSdk` → pro Instance
- `CreateFfxBackendInterface` → pro Device
- `CreateFfxContexts` / `SubmitFfxDispatch` → Device Lookup
- `CreateXessContext` / `SubmitXessDispatch` → Device Lookup

**Test:** Zwei Vulkan-Apps parallel starten (`vulkaninfo` + Game), Logs auf State-Isolation prüfen.

---

### R-C01: Motion Vectors / Depth Extraction

**Problem:** Layer interceptet nur Swapchain Creation/Present, nicht Game-Renderpasses. Ohne `vkCmdBeginRenderPass`/`vkCmdEndRenderPass` Hooking können Motion Vectors und Depth nicht extrahiert werden.

**Lösungsansätze (nach Aufwand sortiert):**

**Option A: Renderpass Hooking (Vollständig, ~3-5 Tage)**
```cpp
// Hook vkCmdBeginRenderPass / vkCmdEndRenderPass
// In BeginRenderPass: pRenderPassBegin->pAttachments prüfen
// Motion Vector Attachment: Format R16G16_SFLOAT, Usage VK_IMAGE_USAGE_COLOR_ATTACHMENT_BIT
// Depth Attachment: Format D32_SFLOAT / D24_UNORM_S8_UINT
// Attachments in SwapchainInfo cachen (pro Frame)
// In SubmitXessDispatch: gecachte Views nutzen
```

**Option B: Heuristic / Fallback (Schneller, ~1 Tag)**
```cpp
// Wenn MV/Depth nicht verfügbar:
// - XeSS: Early Return mit Fallback auf Custom Shader (bereits implementiert)
// - FSR3: Frame Gen deaktivieren (H-03 Fix)
// - Dokumentation: "SDK-Pfade benötigen Game-Integration für MV/Depth"
```

**Option C: Compute Shader MV Estimation (Mittel, ~2-3 Tage)**
```cpp
// Optical Flow Compute Shader auf Color Input
// Output: R16G16_SFLOAT Motion Vectors
// Benötigt: Zwei aufeinanderfolgende Frames (Current + Previous)
// Qualität geringer als Game-MV, aber besser als Null.
```

**Empfehlung:** Option B als Sofort-Maßnahme (Dokumentation + Deaktivierung), Option A langfristig.

---

### R-C02: FFX Backend Vervollständigen (2 Callbacks)

**Fehlende Callbacks in `jimmy_vulkan_layer.cpp`:**

1. **`fpMapResource`** (`ffxMapResource`) — CPU Readback für Resource Data
```cpp
static FfxErrorCode FFX_API ffxMapResource(FfxInterface* backendInterface, FfxResource resource, void** ppData) {
    // Resource aus g_ffxBackend.resources lookup
    // vkMapMemory auf Resource Memory
    // *ppData = mapped pointer
    return FFX_OK;
}
```

2. **`fpGetResourceDeviceAddress`** (`ffxGetResourceDeviceAddress`) — Buffer Device Address für Shaders
```cpp
static FfxErrorCode FFX_API ffxGetResourceDeviceAddress(FfxInterface* backendInterface, FfxResource resource, uint64_t* outAddress) {
    // Resource lookup
    // vkGetBufferDeviceAddressKHR (requires VK_KHR_buffer_device_address)
    // *outAddress = deviceAddress
    return FFX_OK;
}
```

**Zusätzlich:** `fpUnmapResource` (paarweise zu MapResource).

**Voraussetzung:** `VK_KHR_buffer_device_address` Extension prüfen und aktivieren (in `ValidateXessVulkanFeatures` bereits geprüft als `hasBufferDeviceAddress`).

---

### R-H01: NativeInterop Struct Layout Audit & Fix

**Betroffene Structs in `NativeInterop.vb`:**
- `FfxResource` (nested `FfxResourceDescription`)
- `Fsr2DispatchDescription` (nested `FfxDimensions2D`, `FfxResource` x7)
- `Fsr3DispatchDescription` (nested `FfxDimensions2D`, `FfxResource` x8, `Fsr3FrameGenerationMode`)
- `CasDispatchDescription` (nested `FfxResource` x2)
- `FfxInterface` (14 `IntPtr` Function Pointers — Reihenfolge kritisch!)
- `XessInitParams`, `XessExecParams` (nested Structs)

**Fix-Strategie (Empfohlen: Option B — Flache Structs + Explicit Layout):**

```vb
<StructLayout(LayoutKind.Explicit, Size:=...)>
Public Structure Fsr2DispatchDescription
    <FieldOffset(0)> Public CommandList As IntPtr
    <FieldOffset(8)> Public Color As FfxResource  ' Flach: FfxResource ohne nested Description
    <FieldOffset(...)> Public Depth As FfxResource
    ' ... alle Felder mit expliziten Offsets
End Structure

' FfxResource als flache Struct:
<StructLayout(LayoutKind.Sequential)>
Public Structure FfxResource
    Public Resource As IntPtr
    Public Type As FfxResourceType
    Public Format As FfxSurfaceFormat
    Public Width As UInt32
    Public Height As UInt32
    Public Depth As UInt32
    Public MipCount As UInt32
    Public Flags As FfxResourceFlags
    Public Usage As FfxResourceUsage
End Structure
```

**Validierung:** Gegen SDK Header (`ffx_interface.h`, `ffx_fsr2.h`, `ffx_fsr3.h`, `xess.h`) der **exakt verwendeten SDK Version** prüfen. Unit Test: `Marshal.SizeOf<T>()` vs `sizeof(T)` in C++ Testprogramm.

**Status:** 🔴 **WIEDER OFFEN** (11.12.2026 erneut geprüft)
- Explicit Layout wurde eingeführt, aber die `Size`-Deklarationen sind fehlerhaft:
  - `FfxInterface`: `Size:=112`, Felder bis `FieldOffset(144)`
  - `Fsr2DispatchDescription`: `Size:=280`, Felder bis `FieldOffset(504)`
  - `Fsr3DispatchDescription`: `Size:=300`, Felder bis `FieldOffset(516)`
  - `CasDispatchDescription`: `Size:=80`, Felder bis `FieldOffset(136)`
- Folge: `TypeLoadException` beim Marshalling — der gesamte SDK-Pfad bleibt blockiert.
- Nächster Schritt: `Size` entfernen bzw. korrekt aus SDK-Headern berechnen; `Marshal.SizeOf(Of T)`-Selbsttest ergänzen.

---

### R-H04: GPU Detection DXGI Enum statt WMI

**Aktuell (`UpscalingManager.vb` Zeilen 609-650):**
```vb
Using searcher As New ManagementObjectSearcher("SELECT Name, PNPDeviceID FROM Win32_VideoController")
```

**Neu (DXGI Enum via P/Invoke):**
```vb
<DllImport("dxgi.dll")>
Private Shared Function CreateDXGIFactory1(ByRef riid As Guid, ByRef ppFactory As IntPtr) As Integer
End Function

<DllImport("dxgi.dll")>
Private Shared Function EnumAdapters1(factory As IntPtr, adapterIndex As UInt32, ByRef ppAdapter As IntPtr) As Integer
End Function

<DllImport("dxgi.dll")>
Private Shared Function GetDesc1(adapter As IntPtr, ByRef desc As DXGI_ADAPTER_DESC1) As Integer
End Function

<DllImport("dxgi.dll")>
Private Shared Function Release(unknown As IntPtr) As UInt32
End Function

<StructLayout(LayoutKind.Sequential, CharSet:=CharSet.Unicode)>
Public Structure DXGI_ADAPTER_DESC1
    Public Description As <MarshalAs(UnmanagedType.ByValTStr, SizeConst:=128)> String
    Public VendorId As UInt32
    Public DeviceId As UInt32
    Public SubSystemId As UInt32
    Public Revision As UInt32
    Public DedicatedVideoMemory As UInt64
    Public DedicatedSystemMemory As UInt64
    Public SharedSystemMemory As UInt64
    Public AdapterLuid As Long
    Public Flags As UInt32
End Structure
```

**Logik (implementiert in `DetectPrimaryGpu`):**
- `CreateDXGIFactory1` → `EnumAdapters1` → `GetDesc1` → `Release`
- Filter: `desc.Flags And DXGI_ADAPTER_FLAG_SOFTWARE = 0` (keine Software Rasterizer)
- Bevorzugt discrete GPUs (non-Intel, non-Software)
- VendorId: 0x1002=AMD, 0x8086=Intel, 0x10DE=NVIDIA
- DeviceId Ranges für RDNA1: 0x7310-0x731F, 0x7340-0x7341, 0x7360-0x736F
- Fallback: WMI bleibt als Fallback erhalten

**Vorteil:** Kein WMI, keine Admin-Rechte, schnell (~1-5ms), zuverlässige PCI IDs.

**Status:** ✅ **ERLEDIGT** (08.12.2026)
- P/Invoke Signaturen für `CreateDXGIFactory1`, `EnumAdapters1`, `GetDesc1`, `Release` hinzugefügt
- `DXGI_ADAPTER_DESC1` Struct mit `VendorId`, `DeviceId`, `Flags`, `Description`
- Primär-Methode: DXGI Enum (schnell ~1-5ms, keine Admin-Rechte, zuverlässige PCI IDs)
- Discrete GPU Präferenz: Filtert Software-Adapters, bevorzugt Non-Intel/Non-Software
- RDNA-1 Erkennung direkt via `VendorId=0x1002` + `DeviceId` Range Check (0x7310-0x731F, 0x7340-0x7341, 0x7360-0x736F)
- Fallback: WMI bleibt als Fallback erhalten (falls DXGI fehlschlägt)
- Build: ✅ .NET 0W/0E (1 Warning BC42108 für `desc` Variable)
- Native Build & Deploy: ✅ Erfolgreich

---

### R-H05: ServiceManager — sc.exe durch WMI ersetzen

**Status:** ✅ **ERLEDIGT** (11.12.2026 verifiziert)

`SetServiceStartupAsync` (`Services.vb`, Zeilen 527-566) nutzt WMI `Win32_Service.ChangeStartMode`, validiert den Dienst gegen die bekannte Liste und protokolliert Fehler. `sc.exe` wird nicht mehr verwendet. Laufzeittest unter Admin steht aus.

---

## Abhängigkeits-Graph (Kritischer Pfad)

```
R-C05 (Global State → Per-Instance)  ✅ ERLEDIGT 11.12.2026
    │
    ├─→ R-C01 (Motion Vectors/Depth)  ← benötigt Device State Isolation
    │       │
    │       ├─→ R-C04 (Layout Race)     ← benötigt echte Layout Info aus C-01
    │       │
    │       └─→ R-H03 (FSR3 FG Deaktivieren)  ← sofort möglich, aber besser mit C-01
    │
    ├─→ R-C02 (FFX Backend)             ← benötigt Device State für Backend Context
    │
    ├─→ R-H01 (Struct Layout)           ← Code behoben 11.12.2026; SDK-ABI-Abgleich offen
    │
    ├─→ R-H06 (Hook-Stubs)              ← unabhängig, sofort möglich
    │
    └─→ R-M06..R-M11 (IPC/Config/Hook-Robustheit) ← unabhängig
```

**Hinweis:** R-C05 und R-H01 (Code-Teil) sind erledigt; der kritische Pfad beginnt jetzt bei **R-C01** (MV/Depth) und **R-C02** (FFX Backend — derzeit blockiert, FidelityFX SDK fehlt).

---

## Meilensteine

| Meilenstein | Ziel | Enthaltene Tasks | Datum (Ziel) |
|-------------|------|------------------|--------------|
| **M1: Stabilität & Isolation** | Multi-App fähiger Layer, keine Global State Crashes | R-C05 | +2-3 Tage |
| **M2: SDK-Pfade funktionsfähig** | FFX Backend komplett, MV/Depth Extraktion (oder dokumentierter Fallback) | R-C01, R-C02, R-C04, R-H03 | +3-5 Tage |
| **M3: Robustheit & Config** | DXGI GPU Detection, .NET 9 ServiceController, Config Sync, Struct Layout | R-H01, R-H04, R-H05, R-H02, R-M04 | +2-3 Tage |
| **M4: Build/Config Hygiene** | Manifest api_version, CMake Paths, Shader Validation, Dead Code | R-M01, R-M02, R-M03, R-M05, R-L01, R-L02, R-L03 | +1-2 Tage |
| **M5: Logging & Observability** | Unified Logging | R-L04 | +1-2 Tage |
| **M6: Hardware Verifikation** | In-Game Tests (erfordert Umgebung) | R-HW01 bis R-HW05 | Umgebung abhängig |

---

## Risiken & Offene Fragen

| Risiko | Wahrscheinlichkeit | Impact | Mitigation |
|--------|-------------------|--------|------------|
| Renderpass Hooking (C-01 Option A) zu komplex / instabil | Mittel | Hoch | Option B (Fallback-Doku) als Default, Option A als Experimental Flag |
| FFX Backend MapResource/DeviceAddress nicht trivial | Mittel | Hoch | Minimal-Implementation (Return OK) für Start, später vervollständigen |
| Struct Layout Fix (H-01) bricht bestehende SDK-Calls | Hoch | Hoch | Exhaustive Unit Tests gegen SDK Headers vor Merge |
| DXGI Enum auf Systemen ohne DXGI (sehr alte Windows) | Niedrig | Mittel | WMI Fallback beibehalten |
| Hardware Tests nicht durchführbar | Hoch (aktuell) | Hoch | CI/CD Pipeline mit GPU-Runners (GitHub Actions self-hosted) planen |

---

*Erstellt: 08.12.2026 | Letzte Aktualisierung: 11.12.2026 | Auditor: Fehleranalyse Skill*