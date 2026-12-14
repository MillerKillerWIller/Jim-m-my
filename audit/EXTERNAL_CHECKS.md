# EXTERNAL_CHECKS.md — Jim-m-my Externe Technische Gegenprüfung

> **Projekt:** Jim-m-my — Windows Gaming Optimizer  
> **Format:** Nach Fehleranalyse-Skill §11.D  
> **Stand:** 12.12.2026 (11.12.2026 + FFX SDK 2.4.0 Integration, LowBudgetScaling+CAS, Exklusive Upscaler, OptiScaler DLSS Mapping Fix)  

---

## 1. Geprüfte APIs, SDKs und Technologien

| Technologie | Verwendete Version im Projekt | Offizielle Quelle | Status | Kompatibilität |
|-------------|------------------------------|-------------------|--------|----------------|
| **Vulkan API** | 1.4.363.1 | [Vulkan Spec 1.4](https://registry.khronos.org/vulkan/specs/1.4/html/vkspec.html) | ✅ Verifiziert | `find_package(Vulkan REQUIRED)`; Manifest-Version wird aus `Vulkan_VERSION` erzeugt (M-01 ✅ behoben) |
| **Vulkan Loader Layer Spec** | Implicit Layer v2 | [Vulkan Loader Layer Spec](https://github.com/KhronosGroup/Vulkan-Loader/blob/main/docs/OverlayLayer.md) | ✅ Verifiziert | `vkNegotiateLoaderLayerInterfaceVersion` v2 korrekt implementiert |
| **MinHook** | 1.3.4 (vendored) | [MinHook GitHub](https://github.com/TsudaKageyu/minhook) | ✅ Verifiziert | v1.3.4 kompatibel mit x64, `MH_CreateHookApiEx` genutzt |
| **nlohmann/json** | Vendored (single header) | [nlohmann/json](https://github.com/nlohmann/json) | ✅ Verifiziert | CMake `third_party/` Pfad, JSON Parsing für Config/Manifest |
| **FidelityFX SDK (FFX)** | 2.4.0 (integriert unter `G:\KI Projekte\Local Projekt\Jim-m-my\FidelityFX-SDK-2.4.0`) | [FidelityFX SDK](https://github.com/GPUOpen-Effects/FidelityFX-SDK) | ✅ **Integriert** | Headers (`ffx_api.h`, `ffx_upscale.h`, `vk/ffx_api_vk.h`) geprüft. **Unified API** (`ffxCreateContext`/`ffxDispatch`/`ffxDestroyContext`/`ffxConfigure`/`ffxQuery`) implementiert in Native Layer. Prebuilt DLLs (`amd_fidelityfx_loader_vk.dll`, `amd_fidelityfx_upscaler_vk.dll`) werden per CMake kopiert. Legacy 14-Callback Backend entfernt. C-02 Code-complete, Runtime unverifiziert. |
| **XeSS SDK (Vulkan)** | Optional 1.3+ (env `XESS_VK_SDK_DIR`) | [Intel XeSS SDK](https://github.com/intel/xess) | ⚠️ **Teilweise** | Headers (`xess_vk.h`, `xess.h`) geprüft. VK API (`xessVKCreateContext`, `xessVKInit`, `xessVKExecute`, `xessVKBuildPipelines`) implementiert. **MV/Depth fehlen** (C-01). Generic API Fallback vorhanden. |
| **XeSS SDK (D3D11)** | Optional (env `XESS_SDK_DIR`) | [Intel XeSS SDK](https://github.com/intel/xess) | ✅ Verifiziert | CMake kopiert `libxess_dx11.dll` zu Output. D3D11 Hook nutzt XeSS über MinHook. |
| **glslangValidator** | Vulkan SDK bundled | [glslang](https://github.com/KhronosGroup/glslang) | ✅ Verifiziert | Shader Compilation (`.comp` → `.spv`) funktioniert. SPIR-V Validation (`spirv-val`) **nicht integriert** (L-01). |
| **Windows SDK / WMI** | System | [Win32_Service](https://learn.microsoft.com/en-us/windows/win32/cimwin32prov/win32-service) | ✅ Verifiziert | `sc.exe`-Abhängigkeit entfernt; `SetServiceStartupAsync` nutzt WMI `Win32_Service.ChangeStartMode` (H-05 ✅ behoben) |
| **DXGI Adapter Enum** | Implementiert (`DetectPrimaryGpu`) | [IDXGIFactory1](https://learn.microsoft.com/en-us/windows/win32/api/dxgi/nn-dxgi-idxgifactory1) | ✅ Verifiziert | `CreateDXGIFactory1` → `EnumAdapters1` → `DXGI_ADAPTER_DESC1`; WMI nur noch Fallback (H-04 ✅ behoben) |
| **.NET 9 / ServiceController** | net9.0-windows | [ServiceController.StartType](https://learn.microsoft.com/en-us/dotnet/api/system.serviceprocess.servicecontroller.starttype) | ✅ Verifiziert | **.NET 9 unterstützt `ServiceController.StartType` Setter!** → `sc.exe` Ablösung möglich (H-05 Fix). |

---

## 2. Versionsbezogene Kompatibilitätsprüfungen

### 2.1 Vulkan Layer Manifest `api_version`

| Projekt-Wert | Erwartet (SDK 1.4.363.1) | Quelle | Abweichung |
|--------------|--------------------------|--------|------------|
| `"1.4.0"` (hardcoded in `layer_manifest.json.in`) | `"1.3.0"` oder `"1.4.x"` passend zu SDK | [Vulkan Layer Spec](https://github.com/KhronosGroup/Vulkan-Loader/blob/main/docs/OverlayLayer.md#layer-manifest) | **Ja (M-01)** — Loader toleriert aktuell, aber technisch inkorrekt. Sollte aus `VK_API_VERSION_1_3` / `VK_API_VERSION_1_4` abgeleitet werden. |

### 2.2 XeSS SDK Vulkan API Signaturen

| Funktion | Projekt-Signatur (NativeInterop / jimmy_vulkan_layer.cpp) | SDK Header (`xess_vk.h` 1.3+) | Match |
|----------|----------------------------------------------------------|-------------------------------|-------|
| `xessVKCreateContext` | `xess_vk_context_create_params_t*` (width, height, targetWidth, targetHeight, flags, quality, device, physicalDevice, queue) | `xess_vk_context_create_params_t` mit `device`, `physicalDevice`, `queue` | ✅ |
| `xessVKInit` | `xess_vk_init_params_t*` (commandQueue) | `xess_vk_init_params_t` mit `commandQueue` | ✅ |
| `xessVKExecute` | `xess_vk_execute_params_t*` (color, motionVectors, depth, output, exposureScale, jitterOffsetX/Y, mvScaleX/Y, preExposure, resetHistory, responsivePixelMask, commandList) | `xess_vk_execute_params_t` identisch | ✅ |
| `xessVKBuildPipelines` | `xess_vk_build_pipeline_params_t*` (commandQueue) | `xess_vk_build_pipeline_params_t` mit `commandQueue` | ✅ |
| `xess_vk_image_view_info_t` | `imageView`, `image`, `subresourceRange`, `width`, `height`, `format`, `currentLayout` | SDK Struct identisch | ✅ |

**Einschränkung:** `motionVectors` und `depth` Felder werden mit `VK_NULL_HANDLE` befüllt (C-01) — SDK Doku: "Motion vectors are required for temporal stability."

### 2.3 FidelityFX SDK Backend Callbacks

| Callback | SDK Erwartung (`ffx_interface.h`) | Projekt-Implementierung (`jimmy_vulkan_layer.cpp`) | Status |
|----------|-----------------------------------|---------------------------------------------------|--------|
| `fpGetDeviceCapabilities` | Query device caps | `ffxGetDeviceCapabilities` — Stub (hardcoded SM 6.0, wave32) | ⚠️ Stub |
| `fpCreateResource` | Alloc Vulkan Image/Memory/View | `ffxCreateResource` — Implementiert (VkImage/Create/View/Memory) | ✅ |
| `fpDestroyResource` | Free Resources | `ffxDestroyResource` — Implementiert (Map Lookup, Cleanup) | ✅ |
| `fpRegisterResource` | Wrap External Resource | `ffxRegisterResource` — Implementiert (Swapchain Images) | ✅ |
| `fpUnregisterResource` | Unwrap | `ffxUnregisterResource` — Implementiert | ✅ |
| `fpCreateCommandList` | Alloc CmdBuffer | `ffxCreateCommandList` — Implementiert (Pool + Fence) | ✅ |
| `fpDestroyCommandList` | Free CmdBuffer | `ffxDestroyCommandList` — Implementiert | ✅ |
| `fpCommandListBegin` | `vkBeginCommandBuffer` | `ffxCommandListBegin` — Implementiert | ✅ |
| `fpCommandListEnd` | `vkEndCommandBuffer` | `ffxCommandListEnd` — Implementiert | ✅ |
| `fpQueueCommandList` | `vkQueueSubmit` + Wait | `ffxQueueCommandList` — Implementiert (Submit + WaitIdle) | ✅ |
| `fpWaitForFence` | `vkWaitForFences` | `ffxWaitForFence` — Implementiert | ✅ |
| `fpSignalFence` | `vkResetFences` | `ffxSignalFence` — Implementiert | ✅ |
| `fpMapResource` | `vkMapMemory` | `ffxMapResource` — **Nicht implementiert** (Return OK) | ❌ Fehlt |
| `fpUnmapResource` | `vkUnmapMemory` | `ffxUnmapResource` — **Nicht implementiert** (Return OK) | ❌ Fehlt |
| `fpGetResourceDescription` | Query Desc | `ffxGetResourceDescription` — Implementiert (Map Lookup) | ✅ |
| `fpGetResourceDeviceAddress` | Buffer Device Address | `ffxGetResourceDeviceAddress` — **Nicht implementiert** (Return 0) | ❌ Fehlt |

**Bewertung:** 12/14 Callbacks implementiert. `MapResource`/`UnmapResource` und `GetResourceDeviceAddress` fehlen — für FSR2/3 **kritisch** (CPU Readback, Buffer Device Address für Shaders).

### 2.4 XeSS DP4a Flag

| Projekt | SDK Definition (`xess.h`) | Match |
|---------|---------------------------|-------|
| `XessInitFlags.ForceDP4a = 1` (NativeInterop.vb Zeile 463) | `XESS_INIT_FLAG_FORCE_DP4A = 0x1` | ✅ |
| Usage in `UpscalingManager.CreateContexts` Zeile 172: `xessFlags = XessInitFlags.ForceDP4a` für Non-Intel GPU | SDK Doku: "Force DP4a path for non-XMX hardware" | ✅ |

### 2.5 FSR 3 Frame Gen Motion Vectors Requirement

| SDK Doku (FFX FSR3) | Projekt-Implementierung | Abweichung |
|---------------------|------------------------|------------|
| "Motion vectors are required for Frame Generation. Must be in pixels, R16G16_FLOAT, no camera jitter." | `dispatchDesc.motionVectors = {0}` (null resource) in `SubmitFfxDispatch` Zeilen 1287, 1323 | **Kritisch** — FSR3 FG ohne MV produziert Artefakte (H-03). Abhängig von C-01 (MV Extraction). |

---

### 2.6 DataContractJsonSerializer — DateTime.MinValue und UTC-Konvertierung

| Aspekt | Ergebnis | Quelle |
|--------|----------|--------|
| Fehlertext | „DateTime values that are greater than DateTime.MaxValue or smaller than DateTime.MinValue when converted to UTC cannot be serialized to JSON.“ | [CoreWCF Issue #1500](https://github.com/CoreWCF/CoreWCF/issues/1500), 27.11.2024 |
| Ursache | `DataContractJsonSerializer` behandelt `DateTimeKind.Unspecified`/`Local` als lokal und konvertiert nach UTC. `DateTime.MinValue` (Ticks 0) minus positiver CET-Offset (+1/+2 h) unterschreitet `MinValue`. | CoreWCF #1500 (Maintainer-Antwort); [Microsoft Learn: Stand-Alone JSON Serialization](https://learn.microsoft.com/en-us/dotnet/framework/wcf/feature-details/stand-alone-json-serialization) |
| Bestätigung | Gleiches Fehlerbild in [StackOverflow 4025851](https://stackoverflow.com/questions/4025851); `Unspecified` wird wie lokal behandelt. | StackOverflow |
| Projektbezug | `GameProfile.LastUsed` war `DateTime.MinValue`; `CreateProfile` setzte nur `CreatedAt`. Der Fehler brach jedes Speichern ab (Meldung „Create profile error“). | `Services.vb` (vor Fix), Projekt-Changelog 11.12.2026 |
| Korrektur | Umstieg auf Newtonsoft.Json (`JsonConvert.SerializeObject`/`DeserializeObject`) für `GameProfileManager`; `MinValue` bleibt als „Nie“-Sentinel erhalten. | Code 11.12.2026 |

**Weitere externe Bestätigung (Struct-Marshaling):** .NET verlangt bei `LayoutKind.Explicit`, dass `Size` mindestens bis zum letzten `FieldOffset` reicht; andernfalls `TypeLoadException` („Size of field ... exceeds size of structure“). Dies stützt die H-01-Wiedereröffnung.

---

## 3. Quellen-Übersicht

| # | Quelle | URL | Version/Datum | Zweck |
|---|--------|-----|---------------|-------|
| 1 | Vulkan Spec 1.4 | https://registry.khronos.org/vulkan/specs/1.4/html/vkspec.html | 1.4.363 | Vulkan API, Layer Spec |
| 2 | Vulkan Loader Layer Spec | https://github.com/KhronosGroup/Vulkan-Loader/blob/main/docs/OverlayLayer.md | 2024 | Implicit Layer Manifest, `vkNegotiateLoaderLayerInterfaceVersion` |
| 3 | MinHook GitHub | https://github.com/TsudaKageyu/minhook | v1.3.4 | Hooking Library |
| 4 | nlohmann/json | https://github.com/nlohmann/json | 3.11+ | JSON Parsing |
| 5 | FidelityFX SDK | https://github.com/GPUOpen-Effects/FidelityFX-SDK | 2.4.0 (2024) | FSR2/3, CAS Headers, Backend Callbacks |
| 6 | Intel XeSS SDK | https://github.com/intel/xess | 1.3+ (2024) | XeSS VK/D3D11 API, DP4a Flag |
| 7 | glslangValidator | https://github.com/KhronosGroup/glslang | 14.4+ | SPIR-V Compilation |
| 8 | Win32_Service WMI | https://learn.microsoft.com/en-us/windows/win32/cimwin32prov/win32-service | Windows 10/11 | Service Startup Change |
| 9 | IDXGIFactory1 | https://learn.microsoft.com/en-us/windows/win32/api/dxgi/nn-dxgi-idxgifactory1 | DXGI 1.6+ | GPU Enum (Alternative zu WMI) |
| 10 | .NET ServiceController | https://learn.microsoft.com/en-us/dotnet/api/system.serviceprocess.servicecontroller.starttype | .NET 9 | StartType Setter Support |
| 11 | XeSS SDK Headers | `xess_vk.h`, `xess.h` (SDK 1.3+) | 2024 | VK API Signaturen, DP4a Flag |
| 12 | FFX SDK Headers | `ffx_interface.h`, `ffx_fsr2.h`, `ffx_fsr3.h`, `ffx_cas.h` (SDK 2.4+) | 2024 | Backend Callbacks, Dispatch Descs |
| 13 | CoreWCF Issue #1500 | https://github.com/CoreWCF/CoreWCF/issues/1500 | 27.11.2024 | DataContractJsonSerializer DateTime.MinValue/UTC-Fehler |
| 14 | Microsoft Learn: Stand-Alone JSON Serialization | https://learn.microsoft.com/en-us/dotnet/framework/wcf/feature-details/stand-alone-json-serialization | .NET Framework | DateTime-Offset-Verhalten |
| 15 | StackOverflow 4025851 | https://stackoverflow.com/questions/4025851 | 2010 (aktualisiert) | `DateTimeKind.Unspecified` wird als lokal behandelt |

---

## 4. Festgestellte Kompatibilitätsprobleme

| Problem | Schweregrad | Details | Quelle |
|---------|-------------|---------|--------|
| **Vulkan Manifest api_version** | Mittel | ✅ Behoben (11.12.2026): aus `Vulkan_VERSION` via `configure_file` erzeugt | [1], [2] |
| **FFX Backend unvollständig** | Kritisch | Legacy 14-Callback Backend entfernt. **Unified API (ffxCreateContext/ffxDispatch/ffxDestroyContext) implementiert** mit SDK 2.4.0 Loader. Runtime-Verifikation offen. | [5] |
| **FSR3 Motion Vectors fehlen** | Kritisch | SDK fordert MV für FG — Projekt übergibt null → Artefakte | [5] |
| **XeSS MV/Depth fehlen** | Kritisch | SDK fordert MV + Depth — Projekt übergibt null → Early Return Fallback | [6] |
| **NativeInterop Struct Layout** | Hoch | `Size` der Explicit-Structs war kleiner als `FieldOffset`-Felder → `TypeLoadException` (H-01; Code-Fix + Selbsttest 11.12.2026, SDK-ABI-Abgleich offen) | .NET Doku |
| **GPU Detection via WMI** | Hoch | ✅ Behoben: DXGI-Enum primär, WMI nur Fallback (11.12.2026) | [8], [9] |
| **sc.exe Locale Dependency** | Hoch | ✅ Behoben: WMI `Win32_Service.ChangeStartMode`, kein `sc.exe` mehr (11.12.2026) | [10] |
| **Vulkan SDK Path Hardcoded** | Mittel | ✅ Behoben: `find_package(Vulkan REQUIRED)`, keine absoluten Pfade (11.12.2026) | CMake Best Practice |
| **Shader SPIR-V Validation** | Niedrig | `spirv-val` nicht integriert — defekte Shader möglich | [7] |

---

## 5. Nicht Abschließend Verifizierbare Annahmen

| Annahme | Grund | Benötigte Verifikation |
|---------|-------|------------------------|
| XeSS/FSR3 SDK-Pfad liefert in Games visuell korrekte Ergebnisse | Kein Vulkan-Game, keine RDNA 2/3 GPU, keine SDK DLLs für Test | In-Game Test mit SDK DLLs |
| FSR 3 Frame Gen Optical Flow auf RDNA 2/3 funktioniert | Keine RDNA 2/3 GPU (RX 6000/7000) | Hardware Test |
| ZeroHook ACL Blocking funktioniert unter echtem UAC | Kein Admin-Shell für Elevated Test | Admin PowerShell Test |
| D3D11 Hook Present-Interception funktioniert in Games | Kein D3D11 Game Test | Game Test (Skyrim SE, Witcher 3 DX11) |
| Multi-GPU / Hybrid Graphics (Optimus) Support | Keine Hardware | Laptop mit iGPU+dGPU Test |
| HDR / 10-bit Swapchain Format Handling | Kein HDR Display | HDR Monitor Test |
| Custom Shader Path (Integer/Bilinear/Lanczos/FSR1) Qualität | Nur synthetisch getestet | In-Game Visual Comparison |

---

*Erstellt: 08.12.2026 | Letzte Aktualisierung: 12.12.2026 | Auditor: Fehleranalyse Skill*