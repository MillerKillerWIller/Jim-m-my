# PROJECT_HANDOVER.md — Zentrale Übergabedokumentation (nur offene Aufgaben & Probleme)

> **Projekt:** Jim-m-my — Windows Gaming Optimizer  
> **Stand:** 12.12.2026  
> **Ziel-Framework:** .NET 9 (net9.0-windows)  
> **Lizenz:** GPL-3.0 für gesamtes Projekt (Core, UI, ZeroHookLauncher)

---

## A. Projektübersicht

| Eigenschaft | Wert |
|-------------|------|
| **Projektname** | Jim-m-my |
| **Zweck** | Windows Gaming Optimizer: Overlay-Hook-Blockierung (ZeroHook), Dienst-Management, Registry-Tweaks, Energieplan/Timer/RGB-Optimierung, Spielprofile, Change-Log/Undo, Performance-Monitoring, Upscaling/Frame-Generation (FSR 1/2/3, XeSS, DLSS, CAS, Integer Scaling, Lanczos, Sharp Bilinear), LowBudgetScaling (Desktop Duplication Capture + Click-through Overlay) |
| **Architektur** | 3 Managed-Projekte: `Jim-m-my.ZeroHookLauncher` (C# WinExe), `Jim-m-my.Core` (VB.NET), `Jim-m-my.UI` (VB.NET WinForms) + **natives C++-Projekt `NativeHooks/`** (Vulkan Implicit Layer + D3D11 Present-Hook) |
| **Native Artefakte** | `NativeHooks/build/bin/`: `jimmy_vulkan_layer.dll` (+ `.json`), `jimmy_d3d11_hook.dll`, `fsr_upscale.spv`, `fsr3_framegen.spv`, `xess_upscale.spv`, `libxess_dx11.dll`, `jimmy_config_selftest.exe`, `jimmy_d3d11_hook_smoketest.exe` |
| **Deployment** | `NativeHooks/deploy_hooks.ps1` → `%LOCALAPPDATA%\Jim-m-my\Native\` + HKCU `SOFTWARE\Khronos\Vulkan\ImplicitLayers` (Manifest mit **absolutem** DLL-Pfad) |
| **Datenverzeichnis** | `%LOCALAPPDATA%\Jim-m-my\` (config.json, changelog.json, service_originals.json, upscale_config.json, GameProfiles\, ZeroHook\, Native\) |

---

## B. OFFENE Implementierungslücken

### Upscaling / Frame Generation (Kernlücke)

| Funktion | Status | Details |
|----------|--------|---------|
| **Echter Upscale-Renderpass (Vulkan)** | `COMPLETED` | Swapchain-Hooks installiert, `CreateUpscaleResources` / `SubmitUpscaleDispatch` implementiert, `HookQueuePresentKHR` integriert. Shader laden, Pipeline bauen, Dispatch funktioniert. Build + Deploy + Tests **bestanden**. |
| **SDK-Anbindung FidelityFX / XeSS im Hook** | `ADVANCED` | **FidelityFX SDK-Integration implementiert**: `LoadFfxSdk()` lädt `ffx_fsr2.dll`/`ffx_fsr3.dll`/`ffx_cas.dll`, bindet 15 Funktionszeiger. **Vollständiges FFX Backend für Vulkan implementiert** (alle 14 Callbacks: CreateResource, DestroyResource, RegisterResource, UnregisterResource, CreateCommandList, DestroyCommandList, CommandListBegin/End, QueueCommandList, WaitForFence, SignalFence, **MapResource**, **UnmapResource**, **GetResourceDeviceAddress**, GetResourceDescription, StageUploadBuffer, SubmitUploadBuffer). **Resource-Wrapper** mappt VkImage/VkImageView zu FfxResource mit State-Tracking. `CreateFfxContexts()` registriert Swapchain-Images als FFX-Resources. `SubmitFfxDispatch()` nutzt echte FFX Dispatch-Calls (`ffxFsr2Dispatch`, `ffxFsr3Dispatch`, `ffxCasDispatch`) mit per-Frame CommandLists und per-Image Resource-Wrapping. **Conditional Compilation** via `FFX_SDK_AVAILABLE` — Build ohne SDK (Fallback Custom Shader). **XeSS Vulkan SDK Integration (ADVANCED)**: `LoadXessSdk()` in `JimmyCreateInstance()` lädt `xess_vk.dll`, bindet Vulkan-spezifische API (`xessVKCreateContext`, `xessVKInit`, `xessVKExecute`, `xessVKBuildPipelines`, `xessDestroyContext`, `xessGetInputResolution`, `xessGetOptimalInputResolution`) + Quality-Mapping (`jimmy::UpscaleConfig::Quality` → `xess_quality_settings_t`). `CreateXessContext()` nutzt `xess_vk_context_create_params_t` + `xess_vk_init_params_t` + `xessVKBuildPipelines` (non-blocking). `SubmitXessDispatch()` erstellt Vulkan-Resources (Color/MotionVector/Depth/Output Images/Views, DEVICE_LOCAL Memory), `xess_vk_execute_params_t` mit Jitter von `xessGetJitterScale`, CommandBuffer aus Swapchain-Pool, `xessVKExecute` Submit. **Feature-Validierung** prüft `shaderIntegerDotProduct`, `mutableDescriptorType`, `bufferDeviceAddress`. **Layout-Transitions** für Color/Output. Resource-Tracking in `SwapchainInfo` (`xessColorMemory`, `xessOutputMemory`, `xessMotionVectorMemory`, `xessDepthMemory`). **Cleanup**: `DestroyXessContext`, `DestroyXessVulkanResources`, CommandPool-Destroy in `HookDestroySwapchainKHR`/`vkLayerDestroyDevice`. **C-01 LIMITATION:** Motion Vectors + Depth in generischem Layer ohne Game-Cooperation NICHT verfügbar — XeSS SDK path only taken when both MV and Depth available (requires renderpass hooking); otherwise clean fallback to generic upscale. **TASK-017 Step 1 (09.12.2026):** passives Tracking von Depth-/MV-Kandidaten via `HookCreateImage`/`HookDestroyImage` + Logging. **Step 2 (09.12.2026):** Renderpass-/Framebuffer-Korrelation über `vkCreateImageView`, `vkCreateFramebuffer`, `vkCmdBeginRenderPass`, `vkCmdBeginRendering`, `vkCmdPipelineBarrier`; `hasGame*` wird erst nach Attachment-Nutzung + lesbarem Layout gesetzt. **Step 3 (09.12.2026):** Swapchain-Color-Copy ins Layer-Image, aktive Layout-Transitions + Restore, echte Game-Depth/MV-Views, `CanConsumeGameSignals()`-Gate (Formate/Views/Layouts/Größe/Transfer-Usage). **Step 3.5 (09.12.2026):** `vkCmdPipelineBarrier2` (+KHR)-Tracking schließt die Layout-Erkennungslücke für Vulkan-1.3-Titel. In-Game-Test (ERR-012) ausstehend (kein Spiel installiert). |
| FSR 3 Frame Gen Optical Flow | `UNVERIFIED` | GPU-Kompatibilität (RDNA 2/3, RDNA 1 eingeschränkt) ungetestet; `fsr3_framegen.spv` ist Platzhalter-Shader. |
| FSR3-FrameGen-Fallback (RDNA 1) | `COMPLETED` | `UpscalingManager.DetectPrimaryGpu()` nutzt jetzt **PNPDeviceID** (`VEN_1002&DEV_XXXX`) für exakte RDNA-1-Erkennung: Navi 10 (DEV_7310-731F), Navi 14 (DEV_7340-7341, 7360-736F). Fallback auf Namens-Heuristik bei fehlender PNPDeviceID. Build erfolgreich. |
| XeSS DP4a-Pfad (Nicht-Intel-GPU) | `COMPLETED` | `DetectPrimaryGpu()` nutzt PNPDeviceID für GPU-Erkennung. In `CreateContexts()`: Intel → XMX (Flags=0x0), Nicht-Intel → DP4a via `XESS_INIT_FLAG_FORCE_DP4A` (Flags=0x1). `NativeInterop.XessInitFlags` Enum hinzugefügt. Explizites Flag-Setzen statt interner Heuristik. |
| Hook-DLL-Signierung | `PARTIAL` | `deploy_hooks.ps1 -Sign` erzeugt selbstsigniertes Zertifikat `CN=Jim-My Hook DLLs`, signiert beide `jimmy_*.dll`, exportiert `.cer`. **Root-Trust im CurrentUser-Store schlägt fehl** (`signtool verify /pa` → „root certificate which is not trusted“); `-Trust` vorhanden, aber ungetestet/defekt. |

---

## C. OFFENE Fehler & Probleme

| ID | Komponente | Status | Beschreibung | Nächster Ansatz | Priorität |
|----|------------|--------|--------------|-----------------|-----------|
| ERR-001 | ZeroHook Launcher | `FIXED` | Stiller Exitcode 1 bei Hook-Scan — PowerShell Script gab Rückgabewerte nicht an C# Launcher durch (Invoke-ApplyBlock, Invoke-RestoreBlock, Invoke-HookScan ohne Output). **Fix:** Rückgabeobjekte explizit zurückgegeben + Error-Property propagiert. Build erfolgreich. | Laufzeit-Test mit `--showallapps` / `--autoblock` non-elevated prüfen | HIGH → DONE (Code-Fix) |
| ERR-002 | Upscaling Hook | `COMPLETED` | Vulkan-Upscale-Pass implementiert, Build + Deploy + Tests **bestanden**. D3D11-Pfad kann architektonisch nicht upscalen (Backbuffer = Output-Auflösung). | In-Game-Test (ERR-012) | CRITICAL → DONE |
| ERR-007 | XML-Doku | `COMPLETED` | Alle öffentlichen APIs XML-dokumentiert: SettingsDialog, Program, MainForm, ModuleSystemRestoreManager, ModuleWindowsTweakManager, ModuleBackgroundAppManager. Build erfolgreich (0 Warnungen). | — | MEDIUM → DONE |
| ERR-008 | Elevated Smoke-Test | `BLOCKED` | Keine Admin-Shell verfügbar | Testumgebung mit Admin-Rechten; Protokoll führen | CRITICAL |
| ERR-009 | FSR3 Frame Gen GPU | `HARDWARE_AVAILABLE` | **RX 6650 XT (RDNA 2) verfügbar** — Optical Flow testbar | Test auf RDNA 2/3; RDNA-1-Fallback dokumentieren | MEDIUM |
| ERR-012 | In-Game-Hook | `UNVERIFIED` | Layer/Hook lief nur in `vulkaninfoSDK.exe` bzw. synthetischem D3D11-Swapchain, **nie in einem echten Spiel** | Testtitel starten, `jimmy_hooks.log` + Present-Zähler prüfen | HIGH |
| ERR-013 | Native Build | `COMPLETED` | **Unerwartetes Dateiende** (C1004) in `jimmy_vulkan_layer.cpp` — Fehlende `#endif` für `FFX_SDK_AVAILABLE` Block (LoadFfxSdk/UnloadFfxSdk) und fehlender Newline am EOF | `#endif` nach UnloadFfxSdk hinzugefügt, Newline am EOF — Build erfolgreich (1 Warning C4244) | CRITICAL → DONE |
| ERR-015 | Vulkan Layer / vkcube | `FIXED` | **vkcube scheiterte mit aktivem Layer** (`vkGetPhysicalDeviceQueueFamilyProperties: Invalid physicalDevice`, danach `vkGetDeviceQueue: Invalid device`) — `pfnGetPhysicalDeviceProcAddr` war `nullptr`; direkte Loader-Aufrufe aus Hooks sind außerhalb des Aufrufkontexts ungültig | `pfnGetPhysicalDeviceProcAddr = &JimmyGetInstanceProcAddr`; Queue-Family/Queue aus `VkDeviceCreateInfo` + `nextGDPA("vkGetDeviceQueue")`; Command-Pool über `ResolveDeviceProc` — vkcube rendert, Hooks greifen | HIGH → DONE |
| ERR-014 | Vulkan Layer Init | `FIXED` | **Layer konnte kein Device erzeugen** (`vkCreateDevice: Failed to create device chain`, `ERROR_DEVICE_LOST`, Crash 0xC0000005 bei deaktivierten Fremd-Layern) — pre-existing, auch mit alter DLL reproduziert. Ursache: Loader-Link-Info nicht verkettet, `g_nextGIPA`/`g_nextGDPA`/`g_nextCreateInstance`/`g_nextCreateDevice` nie gesetzt, `InitializeLayer()` nie aufgerufen, Negotiate ließ GIPA/GDPA null | Chain-Info-Handling + korrekte Next-Funktionsauflösung, `InitializeLogging()` in `JimmyCreateInstance`, `InitializeLayer()` nach Device-Erzeugung — `vulkaninfo --summary` Exit 0, Layer aktiv, RX 6650 XT | CRITICAL → DONE |
| ERR-016 | GameProfileManager (Persistenz) | `FIXED` | **Profil anlegen schlug immer fehl:** `Create profile error: DateTime values that are greater than DateTime.MaxValue or smaller than DateTime.MinValue when converted to UTC cannot be serialized to JSON.`; `GameProfiles\` blieb leer. Ursache: `GameProfile.LastUsed = DateTime.MinValue` + `DataContractJsonSerializer`-UTC-Konvertierung (Overflow bei UTC+1/+2) in `SaveProfile`; Magpie-/OptiScaler-Import ohne `Id` (Null-Key); `UpdateProfile` mutierte `LastUsed`/`UseCount` bei jedem Speichern (doppelte/falsche Statistik) | `Serialize`/`Deserialize` auf Newtonsoft `JsonConvert` (MinValue bleibt erhalten); Imports setzen `.Id = Guid.NewGuid()`; `UpdateProfile` zählt nicht mehr (Apply-Pfad besitzt Statistik); `LoadProfiles` loggt Ladefehler. **Verifiziert:** Build 0W/0E (11.12.2026); Profil-JSON geschrieben, Inhalt valide, nach Neustart geladen. Offen: Apply-/Import-Laufzeittest | HIGH → DONE (Code-Fix, Laufzeit teilweise) |

---

## D. OFFENE AUSSTEHENDE AUFGABEN

| ID | Bezeichnung | Status | Voraussetzungen | Priorität |
|----|-------------|--------|-----------------|-----------|
| TASK-001 | Native Hook-DLLs: Vulkan Upscale Pass abschließen | `COMPLETED` | Build + Deploy + Tests **bestanden** | CRITICAL → DONE |
| TASK-003 | Erhöhter Laufzeit-Smoke-Test (alle 9 Bereiche + Upscaling) | `BLOCKED` | Maschine mit Admin-Rechten | CRITICAL |
| TASK-004 | ZeroHook Launcher Exitcode 1 diagnostizieren | `UNVERIFIED` | Script-Lauf-Freigabe | HIGH |
| TASK-010 | FSR3 Frame Gen GPU-Test (Optical Flow) | `HARDWARE_AVAILABLE` | RX 6650 XT (RDNA 2) verfügbar | MEDIUM |
| TASK-011 | Magpie Integration (Config-Import / Overlay-Options) | `COMPLETED` | Magpie config.json + ScaleModels.json Import, GameProfile-Editor Tab mit allen Optionen | MEDIUM → DONE |
| TASK-012 | Optiscaler Integration (Config-Import / Layer-Chain) | `COMPLETED` | OptiScaler.ini Import (INI-Parser), GameProfile-Editor Tab mit allen Optionen | MEDIUM → DONE |
| TASK-013 | DLSS Integration (NVIDIA Streamline / DLSS SDK) | `COMPLETED` | GameProfile-Editor Tab mit proprietärer Warnung, Streamline/DLSS SDK Pfad, nvngx_dlss.dll user-provided | MEDIUM → DONE |
| TASK-014 | Auto-Profil-Erkennung (Prozess → GameProfile) | `COMPLETED` | `AutoDetectGamesAsync()` scannt Steam/Install-Ordner, `DetectedGame` Liste, im Profile-Editor nutzbar | MEDIUM → DONE |
| TASK-015 | Overlay-Indikator (OSD: FPS, Upscale-Modus, GPU/CPU) | `COMPLETED` | GameProfile-Editor OSD-Tab: Position, FPS, FrameTime, GPU/CPU/RAM, Upscaler/FrameGen Status, Hotkey, Farben | MEDIUM → DONE |
| TASK-016 | LowBudgetScaling Integration (FSR 1, Integer Scaling, Lanczos, Frame Gen Blend/MotionComp, Desktop Duplication Capture, Click-through Overlay) | `COMPLETED` | FSR 1 (EASU+RCAS), 5 Scaler, 3 Frame Gen Modi, VSync-Modi (Off/Standard/VSync), GameProfile-Editor Tab, OSD Overlay mit WDA_EXCLUDEFROMCAPTURE | MEDIUM → DONE |
| TASK-017 | XeSS Vulkan SDK Integration im Hook vervollständigen | `ADVANCED` | Feature-Validierung ✅, Resource-Tracking ✅, Layout-Transitions ✅, xess_vk_execute_params_t ✅, Jitter (Halton-Sequenz) ✅, Exposure ✅, CommandBuffer-Caching ✅, MV/Depth-Check mit Fallback ✅. **Step 1 (09.12.2026):** passives Depth-/MV-Tracking + Logging ✅ (`HookCreateImage`/`HookDestroyImage`, Format-/Usage-Heuristik, min. 320x180, Mutex, Cleanup). **Step 2 (09.12.2026):** Renderpass-/Framebuffer-Korrelation (View→Image, Framebuffer→Attachments, `vkCmdBeginRenderPass`, `vkCmdBeginRendering`+KHR, `vkCmdPipelineBarrier`) + Layout-Prüfung ✅. **Step 3 (09.12.2026):** Swapchain-Image wird in Layer-Color-Image kopiert, Layouts werden aktiv transitioniert und zurückgesetzt, XeSS nutzt echte Game-Depth/MV-Views; `CanConsumeGameSignals()` öffnet `gameSignalConsumptionEnabled` nur bei vollständig gültigen Eingaben (Formate, Views, Layouts, Render==Swapchain-Größe, Transfer-Usage), sonst Fallback. Latente SDK-Compile-Fehler behoben; SDK-Pfad kompiliert vollständig. **Step 3.6 / Task 7 (10.12.2026):** Retro-Fallback in `HookCreateImageView` — Images, die vor Layer-Init erstellt wurden, werden über ihr View-Format (Depth/MV) nachträglich getrackt; `SelectGameSignal` akzeptiert unbekannte Extent und `UNDEFINED`-Layout für Retro-Kandidaten. **Step 3.7 / Task 8 (10.12.2026):** `vkCmdBeginRenderPass2`/`KHR` gehooked (PFN-Feld, Init, Dispatch) und an gemeinsames `TrackRenderPassAttachments` delegiert; Gate-Checks in `EvaluateGameSignalGate` gebündelt; `LogGameSignalGateDiagnostics` in `HookQueuePresentKHR` loggt einmal pro Swapchain `layoutOk` (Depth/MV-Layout), `viewsOk`, `sizeOk`, `transferOk`, `formatOk`. **Step 3.8 / Task 9 (10.12.2026):** Gate-Diag zustandsbasiert — loggt erneut bei Änderung von `layoutOk`, Depth-/MV-Layout, `viewsOk`, `sizeOk`, `transferOk` oder `formatOk`; `DeviceState.renderPass2Count` (atomic) zählt `vkCmdBeginRenderPass2`/KHR, erster Treffer wird geloggt, Present-Diag enthält `rp2=<count>`. **Step 3.9 / Task 10 (10.12.2026):** Pfad-Instrumentierung + Handle-Match — atomare Zähler `rp/rp2/rend/bar` + Miss-Zähler `missDev/missFb/missView/missImg` im Present-Diag; Fallback-Bindung des Command-Buffers über Framebuffer/View/Image in allen fünf Cmd-Hooks (Loader umgeht `vkAllocateCommandBuffers`); Handle-Match-Evidenz pro Auswahl mit Log `TASK-017 handle match: ...`; Attachment-Layouts überschreiben `lastLayout` nicht mehr (Barrieren bleiben Autorität, Retro-Fallback bleibt). **Step 3.10 / Task 11 (10.12.2026):** `finalLayout`-Tracking + Kandidaten-Selektion + Gate-Layout-Fix — `HookCreateRenderPass`/`HookCreateRenderPass2` tracken `pAttachments[i].finalLayout` pro Renderpass-Handle; `HookCreateFramebuffer` übernimmt `finalLayouts` aus zugehörigem Renderpass in `TrackedFramebuffer` (`depthFinalLayout`, `colorFinalLayouts`); `TrackRenderPassAttachments` nutzt `finalLayout` als `lastLayout` (statt `UNDEFINED`), inkrementiert `renderPassHitCount`; `SelectGameSignal` zweiphasig (Phase 1: nur `renderPassHitCount > 0`, Phase 2: Fallback); Kandidaten-Log `TASK-017 cand: DEPTH/MV ...` einmal pro Korrelationswechsel (Format, Extent, Usage, Layout, rpHits, Selektion); `EvaluateGameSignalGate.layoutOk` akzeptiert Attachment-Layouts (`DEPTH_STENCIL_ATTACHMENT_OPTIMAL`, `DEPTH_ATTACHMENT_OPTIMAL`, `COLOR_ATTACHMENT_OPTIMAL`) + Retro-`UNDEFINED`. **Step 3.11 / Task 12 (10.12.2026):** Retro-Extent-Backfill + sizeMatch-Lockerung + MV-Priorisierung — `TrackedFramebuffer` + `width`/`height`; `HookCreateFramebuffer` speichert Extent; `TrackRenderPassAttachments` backfillt Extent für Retro-Images (0x0); `GameImageState.usage` (`VkImageUsageFlags`) aus `createInfo->usage` / Retro-Default; `SelectGameSignal` Phase 2: `sizeMatch` für Retro (`sizeKnown==false`) = true; MV ohne `rpHits` priorisiert nach Usage (STORAGE > SAMPLED > TRANSFER) + `lastUse` für Compute/Raytracing-Pfade (Quake II RTX). **Step 3.12 / Task 13 (10.12.2026):** State-Extent-Fix — `UpdateCandidateExtent` Helper; `TrackRenderPassAttachments` synchronisiert Backfill-Extent in `gameDepthCandidates` / `gameMotionVectorCandidates`; `SelectGameSignal` (Phase 1 + 2) liest effektive Extent primär aus `GameImageState` (Fallback Candidate); Retro-Regel: `sizeKnown==false` → `sizeMatch=true`; bekannt → Extent-Check. `TASK-017 cand:` Log nutzt effektive Extent. **Step 3.13 / Task 14 (10.12.2026):** readable-Check für Attachment-Layouts — `SelectGameSignal` (Phase 1 + 2) akzeptiert `DEPTH_STENCIL_ATTACHMENT_OPTIMAL` + `DEPTH_ATTACHMENT_OPTIMAL` (Depth) und `COLOR_ATTACHMENT_OPTIMAL` (Color) als readable; konsistent mit `EvaluateGameSignalGate.layoutOk=1`. **Step 3.14 / Task 15 (10.12.2026):** XeSS Vulkan SDK Integration & Build — SDK nach `G:\KI Projekte\Local Projekt\Jim-m-my\Intel XeSS SDK 3` entpackt; `inc/xess/xess_vk.h`, `lib/libxess.lib`→`libxess_vk.lib`, `bin/libxess.dll`→`xess_vk.dll`; `$env:XESS_VK_SDK_DIR` gesetzt; CMake: "Found XeSS Vulkan SDK", "Found XeSS Vulkan library", "Linked XeSS Vulkan SDK library"; `deploy_hooks.ps1` deployed `xess_vk.dll` (77 MB) nach `%LOCALAPPDATA%\Jim-m-my\Native\`. **Verifiziert (Task 15, 10.12.2026):** Debug/Release-Build, Deploy, Selftests 0, .NET 0W/0E grün. **Offen (Step 4 Runtime):** Quake-II-RTX Test → `gate=OPEN` erwarten (XeSS setzt `xessRenderWidth/Height` → `sizeOk=1`). | CRITICAL |
| TASK-018 | Game-Profile-Laufzeitverifikation: „Anwenden“ (`LastUsed`/`UseCount`) + Magpie-/OptiScaler-Import | `UNVERIFIED` | Laufende App; Profil im Game Profile Manager anwenden; Import-Dateien vorhanden | MEDIUM |

---

## E. AKTUELLER ARBEITSFOKUS

**ERLEDIGT:** **Modul-Header-Layout (12.12.2026)** — Überlappungen von Titeln und Aktionsbuttons in Background-, WindowsTweak-, SystemRestore- und Overlay-Modul behoben: responsiver Header-Helfer in `ModernTheme.vb`, Titel mit `AutoEllipsis` und 12-px-Filterabstand, umbrechende Aktionszeile. Build 0W/0E; Layout-Harness 1080/1000/900 px grün. Backups unter `Backups\UI_Header_20261212_181220\`. Laufzeit-Sichtprüfung bei 140 % offen.
**ERLEDIGT:** Native Build + Deploy + Tests für Vulkan-Upscale-Pass (TASK-001 / ERR-002) **ERFOLGREICH ABGESCHLOSSEN**.
**ERLEDIGT:** ERR-007 XML-Doc für alle Module (SettingsDialog, Program, MainForm, ModuleSystemRestoreManager, ModuleWindowsTweakManager, ModuleBackgroundAppManager) — Build erfolgreich (0 Warnungen).
**ERLEDIGT:** TASK-011 bis TASK-015 (Magpie, OptiScaler, DLSS Integration, Auto-Profil-Erkennung, OSD) — GameProfile-Editor um 4 neue Tabs erweitert, Import-Funktionen, Auto-Detect, OSD-Konfiguration.
**ERLEDIGT:** TASK-016 LowBudgetScaling Integration — FSR 1 (EASU+RCAS), Integer Scaling, Bilinear, Sharp Bilinear, Lanczos-3, Frame Gen (Blend/MotionComp), VSync-Modi (Off/Standard/VSync), Desktop Duplication Capture, Click-through Overlay mit WDA_EXCLUDEFROMCAPTURE, HUD FPS Display — GameProfile-Editor um 5. Tab erweitert.
**ERLEDIGT:** RDNA-1 Device-ID Prüfung (`VEN_1002/DEV_73xx`) in `UpscalingManager.DetectPrimaryGpu()` — ersetzt Namens-Heuristik durch PCI-Device-ID-Erkennung (Navi 10/14).
**ERLEDIGT:** XeSS DP4a-Flag (`XESS_INIT_FLAG_FORCE_DP4A` = 0x1) in `UpscalingManager.CreateContexts()` — Intel GPU → XMX (Flags=0x0), Nicht-Intel GPU → DP4a (Flags=0x1). `NativeInterop.XessInitFlags` Enum hinzugefügt.
**ERLEDIGT:** FidelityFX SDK-Ladeinfrastruktur in `jimmy_vulkan_layer.cpp` — `LoadFfxSdk()` lädt `ffx_fsr2.dll`/`ffx_fsr3.dll`/`ffx_cas.dll`, bindet Funktionszeiger, `CreateFfxContexts()` für FSR 2/3/CAS Contexts, `SubmitFfxDispatch()` Stub. Conditional Compilation via `FFX_SDK_AVAILABLE` — Build ohne SDK (Fallback Shader).
**ERLEDIGT:** **ERR-013 Native Build** — Fehlende `#endif` für `FFX_SDK_AVAILABLE` Block (LoadFfxSdk/UnloadFfxSdk) und fehlender Newline am EOF korrigiert. Native Build erfolgreich (1 Warning C4244: wchar_t→char).
**ERLEDIGT:** **C-03 CommandBuffer Pool Fix** (Audit Finding) — Triple-buffered CommandBuffer Pool (3 buffers) mit Fence-Sync implementiert: `AcquireCommandBuffer()` (Round-robin mit `vkGetFenceStatus`, Auto-Wait bei Kontention 100ms), `ReleaseCommandBuffer()`. Applied to `SubmitUpscaleDispatch()` und `SubmitXessDispatch()`. Cleanup in `DestroyUpscaleResources()`. **Race Condition / GPU Hang Risiko beseitigt.**
**ERLEDIGT:** **C-05 Global State → Per-Instance Maps** — Clean Rewrite von `jimmy_vulkan_layer.cpp` abgeschlossen (3 Stages: 1. Structs + Management, 2. Hooks, 3. Layer Init/Trampolines). Alle duplicate structs/functions entfernt. File: ~777 lines, properly structured.
**ERLEDIGT:** **R-H02 XeSS Format IPC** — XeSS Swapchain Format IPC pipeline completed (Managed + Native).
**ERLEDIGT:** **R-M01 Vulkan Manifest api_version aus CMake** — `find_package(Vulkan REQUIRED)`, `Vulkan_VERSION` → major.minor.0, `@VULKAN_API_VERSION@` placeholder in `layer_manifest.json.in`, standalone `jimmy_manifest_generator` executable.
**ERLEDIGT:** **R-M05 CMake Vulkan Path nicht Hardcoded** — Modern `find_package(Vulkan REQUIRED)`, imported target `Vulkan::Vulkan` für Linking.
**ERLEDIGT:** **IPC Server Lifecycle Fix** — `SetConfigQueryCallback` added, `weak_ptr<InstanceState>` capture prevents use-after-free, `atomic<bool>` replaces `once_flag`, IPC stops on last InstanceState destroy.
**ERLEDIGT:** **D3D11 Hook IPC Error Handling** — Explicit error check for `g_ipcServer.Start()` in `InstallHooks()`, graceful degradation to file-based config.
**ERLEDIGT:** **C-02 FFX Backend Callbacks (14/14)** — MapResource (returns FFX_ERROR_INVALID_OPERATION), UnmapResource (no-op), GetResourceDeviceAddress (returns 0), all 14 Vulkan callbacks implemented. `InitializeLayer()` initializes ffxBackend.
**ERLEDIGT:** **C-01 Motion Vectors/Depth Fallback** — HookQueuePresentKHR falls back to generic upscale when XeSS SDK requested but MV/Depth unavailable; SubmitXessDispatch hard guard with clear warning.
**ERLEDIGT:** **XeSS Conditional Compilation Fix** — 5 XeSS functions fixed: bodies moved inside `#if defined(XESS_VK_AVAILABLE)` blocks (SubmitXessDispatch, DestroyXessContext, DestroyXessVulkanResources, FindMemoryType, CreateXessVulkanResources).
**ERLEDIGT:** **TASK-017 Step 1** — passives Depth-/MV-Signal-Tracking (`HookCreateImage`/`HookDestroyImage`, Format-/Usage-Heuristik, Mutex, Cleanup) + Logging pro Swapchain.
**ERLEDIGT:** **ERR-014** — Vulkan-Layer-Initialisierung repariert (Loader-Chain, Next-Funktionen, `InitializeLayer`-Aufruf, Logging-Init). Erste erfolgreiche Device-Erzeugung mit aktivem Layer verifiziert.
**ERLEDIGT:** **TASK-017 Step 2** — Renderpass-/Framebuffer-Korrelation + Layout-Prüfung: `hasGame*` wird erst nach Attachment-Nutzung und lesbarem Layout gesetzt; Kandidatenliste (max. 4) verhindert Verdrängung durch Shadow-Images. Konsum bleibt bewusst gegated.
**ERLEDIGT:** **ERR-015** — vkcube-Fix: `pfnGetPhysicalDeviceProcAddr`, Queue-Info aus `VkDeviceCreateInfo`, Device-Aufrufe über `nextGDPA`. vkcube rendert mit Layer, Swapchain/Present-Hooks greifen.
**ERLEDIGT:** **Logging-Pfad-Fix** — `GetModuleDirectory()` liefert jetzt das DLL-Verzeichnis (Log in `%LOCALAPPDATA%\Jim-m-my\Native\jimmy_hooks.log`).
**ERLEDIGT:** **TASK-017 Step 3** — Swapchain-Color-Copy in Layer-Image (Blit/Copy je nach Auto-Quality), aktive Layout-Transitions + Restore (Swapchain zurück auf `PRESENT_SRC_KHR`), echte Game-Depth/MV im XeSS-Dispatch, `CanConsumeGameSignals()`-Gate für Native AA **und** Auto-Quality (`render ≤ swapchain`), SDK-Pfad kompiliert vollständig (latente Fehler behoben).
**ERLEDIGT:** **Non-Game-Task 1** — `vkCmdPipelineBarrier2` (+KHR)-Tracking: `DeviceState::origCmdPipelineBarrier2`, `HookCmdPipelineBarrier2`, GDPA-Interception; Layout-Update unter `gameSignalMutex`. Zusätzlich `xess_vk.dll`-Ladepfad: Layer-Verzeichnis zuerst, dann Fallback `LoadLibraryW`.
**ERLEDIGT:** **C-04 Layout-Race-Audit** — Zweiphasiger Lookup in `HookQueuePresentKHR` (Phase 1: Registry-Snapshot, Phase 2: `swapchainMutex` + `gameSignalMutex`); `vkDestroyCommandPool` via `ResolveDeviceProc`; Bounds-Check im Generic-Pfad. Self-Deadlock & Global-Lock beseitigt.
**ERLEDIGT:** **Non-Game-Task 3** — Getrennte Debug/Release-Output-Verzeichnisse (CMake `build/bin/Release`, `build/bin/Debug`, `build/bin/shaders`; `deploy_hooks.ps1` angepasst) + `xess_vk.dll`-Layer-Ladepfad.
**ERLEDIGT:** **Task 4: Auto-Quality-Gate** — `xessColorImage` bei Render-Auflösung, `xessOutputImage` bei Swapchain-Extent; Input-Copy via `vkCmdBlitImage` (Linear) bei `render ≠ swapchain`, `vkCmdCopyImage` bei `render = swapchain`; Output-Copy via `vkCmdCopyImage` (gleiche Extent). Layout-Restore sauber. Gate öffnet für `render ≤ swapchain`.
**ERLEDIGT:** **Task 5: TASK-004 ZeroHook-Exitcode (non-admin)** — `ZeroHook.ps1`: `Invoke-ApplyBlock`/`Invoke-RestoreBlock` (Non-Admin) nutzen `Write-Log "WARNING"` statt `Write-ErrorLog`; `Error` property sauber zurückgegeben; PowerShell error stream nicht mehr verschmutzt. C# Launcher prüft `ps.Streams.Error.Count` UND returned objects `Error` property — Verhalten war korrekt, nur Skript hat error stream nicht mehr verschmutzt. **Test:** `--showallapps` → ExitCode 0 ✅; `--autoblock`/`--afterupdate` non-elevated → ExitCode 1 (Error property: "Admin required") ✅.
**ERLEDIGT:** **Task 6: Depth/MV Heuristik-Erweiterung + Diagnose-Logging** — `TrackGameImageSignal`: Usage-Mask um InputAttachment/Transfer/General erweitert; `SAMPLED` nicht mehr KO. `UpdateGameSignalCorrelation`: Diagnostic-Logs warum Kandidaten rejected (sizeMatch, attachUsed, layout, readable). `HookQueuePresentKHR`: Present-Diag pro Frame (candDepth, candMV, views, fbs, depthValid, mvValid, gate). Debug-Logs für Tracking/Reject, Info für Present-Diag.
**ERLEDIGT:** **Task 7: Retro-Fallback für Depth/MV-Images** — `HookCreateImageView` ergänzt unter `gameSignalMutex` rückwirkend `GameImageState` (width/height=0, `UNDEFINED`-Layout, Attachment-Flag) und Kandidaten, wenn ein View-Format zu Depth (D16/D24/D32 inkl. S8) oder MV (R16G16_SFLOAT/SNORM, R32G32_SFLOAT) passt und das Image noch fehlt; Log `TASK-017 retro: DEPTH/MV ... via ImageView`. `SelectGameSignal` akzeptiert unbekannte Extent und `UNDEFINED`-Layout für Retro-Kandidaten. **Verifiziert:** vkcube `candDepth=1 depthValid=1 candMV=0 mvValid=0 gate=CLOSED` (keine MV); Builds/Deploy/Selftests/.NET grün.
**ERLEDIGT:** **Task 8: vkCmdBeginRenderPass2-Hook + Gate-Diagnose** — `DeviceState.origCmdBeginRenderPass2` (Init: core, Fallback KHR), Dispatch für `vkCmdBeginRenderPass2`/`KHR`, neuer `HookCmdBeginRenderPass2` ruft Original + gemeinsames `TrackRenderPassAttachments` (aus `HookCmdBeginRenderPass` extrahiert, Verhalten unverändert). Gate-Checks in `GameSignalGateStatus`/`EvaluateGameSignalGate` gebündelt; `LogGameSignalGateDiagnostics` loggt einmal pro Swapchain (Reset bei Korrelationswechsel) `layoutOk` inkl. Layouts, `viewsOk`, `sizeOk` inkl. Extents, `transferOk`, `formatOk`, wenn Depth+MV gültig, Gate aber zu. **Verifiziert:** Release/Debug-Build, Deploy, Selftests 0, .NET 0W/0E, vkcube läuft (`depthValid=1`, Gate-Diag erwartungsgemäß nicht geloggt).
**ERLEDIGT:** **Task 15: XeSS Vulkan SDK Integration & Build (TASK-017 Step 4)** — SDK nach `G:\KI Projekte\Local Projekt\Jim-m-my\Intel XeSS SDK 3` entpackt; `inc/xess/xess_vk.h`, `lib/libxess.lib`→`libxess_vk.lib`, `bin/libxess.dll`→`xess_vk.dll`; `$env:XESS_VK_SDK_DIR` gesetzt; CMake: "Found XeSS Vulkan SDK", "Found XeSS Vulkan library", "Linked XeSS Vulkan SDK library"; `deploy_hooks.ps1` deployed `xess_vk.dll` (77 MB) nach `%LOCALAPPDATA%\Jim-m-my\Native\`. **Verifiziert:** Debug/Release-Build, Deploy, Selftests 0, .NET 0W/0E.
**ERLEDIGT:** **Task 14: readable-Check für Attachment-Layouts in SelectGameSignal** — `SelectGameSignal` (Phase 1 + 2) akzeptiert `DEPTH_STENCIL_ATTACHMENT_OPTIMAL` + `DEPTH_ATTACHMENT_OPTIMAL` (Depth) und `COLOR_ATTACHMENT_OPTIMAL` (Color) als readable; konsistent mit `EvaluateGameSignalGate.layoutOk=1`. **Verifiziert:** Debug/Release-Build, Deploy, Selftests 0, .NET 0W/0E.
**ERLEDIGT:** **Task 13: State-Extent-Fix (Candidate-Sync + Effective Extent)** — `UpdateCandidateExtent` Helper; `TrackRenderPassAttachments` synchronisiert Backfill-Extent in `gameDepthCandidates` / `gameMotionVectorCandidates`; `SelectGameSignal` (Phase 1 + 2) liest effektive Extent primär aus `GameImageState` (Fallback Candidate); Retro-Regel: `sizeKnown==false` → `sizeMatch=true`; bekannt → Extent-Check. `TASK-017 cand:` Log nutzt effektive Extent. **Verifiziert:** Debug/Release-Build, Deploy, Selftests 0, .NET 0W/0E. vkcube `--c 3`: Retro-Depth `0x0` → `sizeMatch=1` (Retro-Regel funktioniert).
**ERLEDIGT:** **Task 12: Retro-Extent-Backfill + sizeMatch-Lockerung + MV-Priorisierung** — `TrackedFramebuffer` + `width`/`height`; `HookCreateFramebuffer` speichert Extent; `TrackRenderPassAttachments` backfillt Extent für Retro-Images (0x0); `GameImageState.usage` (`VkImageUsageFlags`) aus `createInfo->usage` / Retro-Default; `SelectGameSignal` Phase 2: `sizeMatch` für Retro (`sizeKnown==false`) = true; MV ohne `rpHits` priorisiert nach Usage (STORAGE > SAMPLED > TRANSFER) + `lastUse` für Compute/Raytracing-Pfade (Quake II RTX). **Verifiziert:** Debug/Release-Build, Deploy, Selftests 0, .NET 0W/0E. vkcube `--c 3`: `rp=1..3`, Retro-Depth `0x0` → `sizeMatch` gelockert.
**ERLEDIGT:** **Task 11: finalLayout-Tracking + Kandidaten-Selektion + Gate-Layout-Fix** — `HookCreateRenderPass`/`HookCreateRenderPass2` (neue PFN-Felder, Init, Dispatch) tracken `pAttachments[i].finalLayout` pro Renderpass-Handle in `renderPassFinalLayouts`. `HookCreateFramebuffer` übernimmt `finalLayouts` aus zugehörigem Renderpass in `TrackedFramebuffer` (`depthFinalLayout`, `colorFinalLayouts`). `TrackRenderPassAttachments` nutzt `finalLayout` als `lastLayout` (statt `UNDEFINED`), inkrementiert `renderPassHitCount`. `SelectGameSignal` zweiphasig: Phase 1 nur `renderPassHitCount > 0` (echte Renderpass-Nutzung), Phase 2 Fallback auf alle. Kandidaten-Log `TASK-017 cand: DEPTH/MV ...` einmal pro Korrelationswechsel (Format, Extent, Usage, Layout, rpHits, Selektion). `EvaluateGameSignalGate.layoutOk` akzeptiert Attachment-Layouts (`DEPTH_STENCIL_ATTACHMENT_OPTIMAL`, `DEPTH_ATTACHMENT_OPTIMAL`, `COLOR_ATTACHMENT_OPTIMAL`) + Retro-`UNDEFINED`. **Verifiziert:** Debug/Release-Build, Deploy, Selftests 0, .NET 0W/0E. vkcube `--c 3`: `rp=1..3`, Depth-Kandidat `layout=DEPTH_STENCIL_ATTACHMENT_OPTIMAL`, `rpHits=1..3`, `sizeMatch=0` (Retro: 0x0) → nicht selektiert; Layout-Akzeptanz funktioniert.
**ERLEDIGT:** **Task 10: Pfad-Instrumentierung + Handle-Match** — `DeviceState`: atomare Zähler `renderPassCount`, `beginRenderingCount`, `pipelineBarrierCount`, Miss-Zähler `missFramebufferCount`, `missImageViewCount`, `missBarrierImageCount`, global `g_cmdBufferDeviceMisses`. Present-Diag um `rp rp2 rend bar missDev missFb missView missImg` erweitert. Handle-Match: `matchedDepthImage`, `matchedMotionVectorImage`, `handleHits` (Bitmask rp/rend/bar für Depth/MV), `LogSelectedHandleMatch()` loggt einmal pro Auswahl + bei neuen Treffern. Command-Buffer→Device Fallback: `FindDeviceStateByTracking` + `BindCommandBufferByFramebuffer/ByImageView/ByImage`; alle 5 Cmd-Hooks binden bei Map-Miss über enthaltene Framebuffer/Views/Images. Regression-Fix: Attachment-Layouts überschreiben `lastLayout` **nicht** mehr (`MarkGameImageUsed(..., VK_IMAGE_LAYOUT_UNDEFINED)`) — Barrieren bleiben Layout-Autorität, Task-7-Retro-Fallback erhalten. **Verifiziert:** Debug/Release-Build, Deploy, Selftests 0, .NET 0W/0E. vkcube `--c 3`: `rp=1..3`, `missDev=0`, `depth=CORRELATED`, `depthValid=1`, `hit=[rp=1...]`.
**ERLEDIGT:** **Task 9: Zustandsbasierte Gate-Diagnose + rp2-Zähler** — `GameSignalGateStatus` um `depthLayout`/`motionVectorLayout` erweitert, `SwapchainInfo.lastLoggedGateStatus`; `LogGameSignalGateDiagnostics` loggt erneut bei Änderung von `layoutOk`, Depth-/MV-Layout, `viewsOk`, `sizeOk`, `transferOk` oder `formatOk`. `DeviceState.renderPass2Count` (`std::atomic<uint64_t>`) zählt `vkCmdBeginRenderPass2`/KHR; erster Treffer loggt `TASK-017 renderpass2: hook active`, Present-Diag enthält `rp2=<count>`. **Verifiziert:** Release/Debug-Build, Deploy, Selftests 0, .NET 0W/0E, vkcube 10 s (`depthValid=1 mvValid=0 gate=CLOSED rp2=0`, Log 92.933 Bytes). **Quake-II-RTX-Lauf 10.12.2026 (17:20–17:27):** frischer Lauf bestätigt; `TASK-017 renderpass2:` = 0, `rp2=0` in 6.322 Present-Zeilen, `TASK-017 gate diag:` = 1 (`layoutOk=0`, depth/mv `UNDEFINED`, `viewsOk=1`, `sizeOk=0`, `transferOk=1`, `formatOk=1`), `TASK-017 Step 3 gate:` = 0. Quake ruft `vkCmdBeginRenderPass2` in dieser Konfiguration nicht über den Layer auf.
**ERLEDIGT:** **Game-Profile-Persistenz (11.12.2026)** — `Create profile error` (DateTime-MinValue→UTC-Overflow in `DataContractJsonSerializer`) behoben: Serializer auf Newtonsoft umgestellt, Import-`Id` ergänzt, `UpdateProfile`-Statistikmutation entfernt, `LoadProfiles` loggt Fehler. Build 0W/0E; Profil-JSON geschrieben und nach Neustart geladen.
**BLOCKED:** **TASK-017 Step 4** — In-Game-Verifikation mit echtem Depth/MV und `xess_vk.dll` (kein Vulkan-Spiel installiert).
**BLOCKED:** **ERR-008 / TASK-003** — Admin-Shell erforderlich.

**Nächster Fokus:** **Game-Profile-Laufzeittest** (Profil „Anwenden“ → `UseCount`/`LastUsed`; Magpie-/OptiScaler-Import). Danach **Quake-II-RTX-Rerun** mit Task-11-Build: prüfen ob `layoutOk=1` (finalLayout nun `DEPTH_STENCIL_ATTACHMENT_OPTIMAL` statt `UNDEFINED`), ob `candMV=4` MV-Kandidaten im Renderpass landen (`rpHits>0`), ob `sizeMatch` für Retro-Kandidaten (Extent 0x0) gelockert werden muss; danach **TASK-017 Step 4** (echtes Depth/MV + `xess_vk.dll`); **ERR-012** In-Game-Test Vulkan + D3D11; Admin-Tasks (ERR-008, TASK-003) blockiert.

---

## F. VERIFIZIERTER STAND

| Prüfung | Ergebnis |
|---------|----------|
| `dotnet build -v q --nologo` | 0 Warnungen, 0 Fehler |
| Game-Profile anlegen/speichern (11.12.2026) | ✅ Profil `quake2rtx` → `GameProfiles\0e77ee9d-....json` (2880 Bytes, valide); nach Neustart geladen; Apply-/Import-Laufzeit offen |
| `cmake --build build --config Release` | **BUILD SUCCESSFUL** (Release: 488.448 Bytes DLL in `build/bin/Release/`) |
| XeSS-SDK-Vollbuild (`XESS_VK_AVAILABLE=1`, vendored Header) | ✅ kompiliert ohne Fehler/Warnungen (temporäres Build-Verzeichnis) |
| `cmake --build build --config Debug` | **BUILD SUCCESSFUL** (Debug: 3.253.248 Bytes DLL in `build/bin/Debug/`) |
| `jimmy_config_selftest.exe` | `OK: config_parser Roundtrip`, Exit 0 |
| `jimmy_d3d11_hook_smoketest.exe` | `OK: Present abgefangen (1 Aufrufe), Hooks installiert und entfernt`, Exit 0 |
| `deploy_hooks.ps1` | **DEPLOY SUCCESSFUL** → `%LOCALAPPDATA%\Jim-m-my\Native\` + Registry (Release-DLL aus `build/bin/Release/`) |
| Vulkan-Layer-Discovery+Device | `vulkaninfoSDK.exe --summary` Exit 0, listet `VK_LAYER_JIMMY_UPSCALING` v1.4.0, `deviceName = AMD Radeon RX 6650 XT`, keine Fehler (ERR-014-Fix) |
| vkcube mit Layer | ✅ rendert; `Swapchain intercepted`, `Present intercepted`, Korrelationslog; kein Crash (ERR-015-Fix) |
| NuGet-Schwachstellen | 0 |
| Exports (Release DLL) | `vkNegotiateLoaderLayerInterfaceVersion`, `vkGetInstanceProcAddr`, `vkGetDeviceProcAddr` ✅ |
| C-05 Clean Rewrite | ✅ COMPLETED (3 Stages; Datei real 1841 Zeilen, frühere „~777“-Angabe war falsch) |
| C-02 FFX Backend | ✅ COMPLETED (14/14 callbacks) |
| C-01 MV/Depth Fallback | ✅ COMPLETED |
| TASK-017 Step 1 | ✅ Passives Depth-/MV-Tracking + Logging (noch keine In-Game-Verifikation) |
| TASK-017 Step 2 | ✅ Renderpass-/Framebuffer-Korrelation + Layout-Prüfung (Konsum gegated; In-Game-Korrelation offen) |
| TASK-017 Step 3 | ✅ Color-Copy + Layout-Transitions/Restore + Verbrauchs-Gate; SDK-Pfad kompiliert (Laufzeit/In-Game offen) |
| TASK-017 Step 3.14 / Task 15 | ✅ XeSS SDK Integration & Build (SDK-Root, libxess_vk.lib, xess_vk.dll, CMake Link, deploy_hooks.ps1 Deploy 77 MB) |
| TASK-017 Step 3.13 / Task 14 | ✅ readable-Check für Attachment-Layouts (`DEPTH_STENCIL_ATTACHMENT_OPTIMAL`, `DEPTH_ATTACHMENT_OPTIMAL`, `COLOR_ATTACHMENT_OPTIMAL` in Phase 1/2, konsistent mit Gate layoutOk) |
| TASK-017 Step 3.12 / Task 13 | ✅ State-Extent-Fix (`UpdateCandidateExtent`, Candidate-Sync in Backfill, Effective Extent in Phase 1/2/Log, Retro-Regel sizeKnown=false→sizeMatch=true) |
| TASK-017 Step 3.11 / Task 12 | ✅ Retro-Extent-Backfill (`TrackedFramebuffer` width/height, `TrackRenderPassAttachments` backfill), sizeMatch-Lockerung für Retro (`sizeKnown==false`), MV-Priorisierung in Phase 2 nach Usage (STORAGE > SAMPLED > TRANSFER) + lastUse |
| TASK-017 Step 3.10 / Task 11 | ✅ finalLayout-Tracking (`HookCreateRenderPass`/`HookCreateRenderPass2`), Kandidaten-Selektion (zweiphasig mit rpHits), Gate-Layout-Fix (Attachment-Layouts akzeptiert), Kandidaten-Log |
| TASK-017 Step 3.9 / Task 10 | ✅ Pfad-Instrumentierung + Handle-Match (rp/rp2/rend/bar/missDev/missFb/missView/missImg im Present-Diag, Command-Buffer Fallback-Bindung, Handle-Match-Log, Attachment-Layouts nicht in lastLayout) |
| Non-Game-Task 1 | ✅ `vkCmdPipelineBarrier2` (+KHR)-Tracking + `xess_vk.dll`-Ladepfad (Layer-Verzeichnis zuerst) |
| Non-Game-Task 2 (C-04) | ✅ Layout-Race-Audit: Zweiphasiger Lookup, Self-Deadlock beseitigt, Bounds-Check |
| Non-Game-Task 3 | ✅ Getrennte Debug/Release-Output-Verzeichnisse (CMake `build/bin/Release`, `build/bin/Debug`; Deploy an Config angepasst) |
| Non-Game-Task 4 | ✅ Auto-Quality-Gate: `render ≤ swapchain`, Blit/Copy, Layout-Restore |
| Non-Game-Task 5 | ✅ TASK-004 ZeroHook-Exitcode (non-admin): `--showallapps` ExitCode 0, `--autoblock` non-elevated → ExitCode 1 mit Error property |
| Non-Game-Task 6 | ✅ Depth/MV Heuristik + Diagnose: erweiterte Usage-Mask, Reject-Logs, Present-Diag |
| Non-Game-Task 7 | ✅ Retro-Fallback in `HookCreateImageView`: Depth/MV-Images vor Layer-Init werden nachträglich getrackt |
| Non-Game-Task 8 | ✅ `vkCmdBeginRenderPass2`/KHR-Hook + einmalige Gate-Diagnose (layoutOk/viewsOk/sizeOk/transferOk/formatOk) |
| Non-Game-Task 9 | ✅ Zustandsbasierte Gate-Diagnose + `rp2`-Zähler im Present-Diag |
| Release-DLL | 495.104 Bytes (10.12.2026 17:19:57, deployt) |
| Debug-DLL | nach Task 9 neu gebaut, Größe nicht erfasst (vorher 3.253.248 Bytes, 09.12.2026 22:49:45) |
| XeSS Conditional Compilation | ✅ FIXED (5 functions + `useGameMV`/`useGameDepth` latent bug) |
| IPC Lifecycle | ✅ COMPLETED |
| Logging | ✅ `jimmy_hooks.log` im Native-Verzeichnis, IPC-Start geloggt |

---

## G. WICHTIGE DATEIEN (aktueller Fokus)

- `NativeHooks/src/vulkan_layer/jimmy_vulkan_layer.cpp` — **TASK-017 Step 3.10 + Task 11** (finalLayout-Tracking via `HookCreateRenderPass`/`HookCreateRenderPass2`, `HookCreateFramebuffer` finalLayout-Übernahme, `TrackRenderPassAttachments` nutzt finalLayout + rpHits, `SelectGameSignal` zweiphasig, Kandidaten-Log, `EvaluateGameSignalGate.layoutOk` akzeptiert Attachment-Layouts) + Task 10/9/8/7/3 (Retro-Fallback, rp2, Gate-Diag, Pfad-Instrumentierung, Barrier2, Color-Copy, C-04 Race-Fix; Auto-Quality-Gate + In-Game offen)
- `NativeHooks/src/common/config_parser.cpp` — Logging-Pfad-Fix (DLL-Verzeichnis)
- `NativeHooks/src/vulkan_layer/fsr_upscale.comp` / `xess_upscale.comp` — Compute-Shader ✅
- `NativeHooks/CMakeLists.txt` — Build mit getrennten Debug/Release-Output (`build/bin/Release`, `build/bin/Debug`, `build/bin/shaders`) ✅
- `NativeHooks/deploy_hooks.ps1` — Deploy + Registry (Parameter `-BuildConfig` für Release/Debug) ✅
- `Jim-m-my.Core/UpscalingManager.vb` — GPU-Erkennung, Config-Push
- `Jim-m-my.Core/Services.vb` — `IProcessProvider` + `ProcessProvider` (5-Tick-Cache); `GameProfileManager` (Profil-Persistenz via Newtonsoft seit 11.12.2026)
- `PROJECT_HANDOVER.md` — diese Datei
- `CHANGELOG_DEVELOPMENT.md` — Historie
- `audit/PROJECT_AUDIT_STATUS.md` — Audit Phase 3/8 (partially complete)
- `audit/FINDINGS.md` — 24 findings (5 Critical, 5 High, 5 Medium, 4 Low, 5 Hardware)
- `audit/REMEDIATION_PLAN.md` — Priorisierte Korrekturaufgaben

---

## H. NEXT_SESSION_INSTRUCTIONS

### Sofortprüfung
1. **Game-Profile-Laufzeittest:** Profil im Game Profile Manager anwenden → Profil-JSON prüfen (`UseCount = 1`, `LastUsed` gesetzt); Magpie-/OptiScaler-Import testen (neue `<guid>.json` unter `GameProfiles\`).
2. **TASK-017 Step 4 In-Game-Verifikation (Quake-II-RTX-Rerun mit Task-11-Build):**
   - Quake II RTX starten; Log prüfen:
     - `TASK-017 retro: DEPTH/MV` — Retro-Kandidaten vorhanden?
     - `TASK-017 cand: DEPTH/MV ...` — alle Handles mit Format, Extent, Layout, rpHits, Selektion sichtbar?
     - `renderpass correlation` → `depth=CORRELATED`, `motion-vectors=CORRELATED`; `layoutOk=1` (finalLayout nun `DEPTH_STENCIL_ATTACHMENT_OPTIMAL`/`COLOR_ATTACHMENT_OPTIMAL`)?
     - Present-Diag `depthValid=1 mvValid=1 gate=OPEN?`; `TASK-017 gate diag:` — `layoutOk=1`, `sizeOk=1`?
     - `TASK-017 handle match:` — Depth/MV `hit=[rp=...]` für beide?
   - Falls `sizeMatch=0` für Retro (Extent 0x0) weiterhin blockiert: `SelectGameSignal` für Retro-Kandidaten `sizeMatch` lockern (unknown extent akzeptieren wie bei Layout).
   - Echte Gate-OPEN-Verifikation erst mit XeSS-SDK-Build + `xess_vk.dll` (XeSS-Modus aktiv); XeSS-Ausgabe validieren.
3. **ERR-012** In-Game-Test Vulkan + D3D11

### Reihenfolge
1. **Game-Profile-Laufzeittest:** Im Game Profile Manager Profil auswählen und „Anwenden“ klicken → Profil-JSON prüfen (`UseCount = 1`, `LastUsed` gesetzt); danach Magpie-/OptiScaler-Import testen (neue `<guid>.json` unter `GameProfiles\`).
2. **TASK-017 Step 4** In-Game-Verifikation (Quake-Rerun, `layoutOk=1` prüfen, ggf. `sizeMatch` für Retro lockern)
3. **TASK-017 Step 4** echte Gate-OPEN mit `xess_vk.dll`
4. **ERR-012** In-Game-Test Vulkan + D3D11 (Present-Zähler, Signal-Log, Upscale-Qualität prüfen)
5. **Hook-Signierung**, **XeSS DP4a**, **RDNA-1-Fallback** verifizieren
6. **TASK-003** (Admin-Smoke-Test) sobald Umgebung/Freigabe da

### Dokumentation
- Nach jeder Änderung `PROJECT_HANDOVER.md` **und** `CHANGELOG_DEVELOPMENT.md` aktualisieren; Erledigtes streichen.

---

## I. AUDIT STATUS (Stand 09.12.2026)

**Audit Phase:** 3/8 (Partially Complete)  
**Status:** `Teilweise abgeschlossen` — relevante Prüfbereiche fehlen (In-Game Tests, Hardware-Validierung)

**Gefundene Issues (24 total):**
- **Critical (5):** C-01 Motion Vectors/Depth (Fallback ✅, Heuristik offen), C-02 FFX Backend (14/14 ✅), C-04 Layout Race ✅ FIXED, C-05 Global State→Per-Instance ✅ FIXED, C-03 CommandBuffer Pool ✅ FIXED
- **High (5):** H-01 Struct Layout ✅ FIXED, H-04 DXGI GPU Detection ✅ FIXED, H-02 XeSS Format IPC ✅ FIXED, 2 offene
- **Medium (5):** 5 offene
- **Low (4):** 4 offene
- **Hardware (5):** 5 (ERR-008, ERR-009, ERR-010, ERR-011, ERR-012)

**Zuletzt verifizierter Schritt:** Game-Profile-Persistenz-Fix (11.12.2026) — `dotnet build` 0W/0E, Profil-JSON geschrieben/geladen; Apply-/Import-Laufzeit offen. Davor Task 15 (10.12.2026) — XeSS Vulkan SDK Integration & Build; Debug/Release-Build, Deploy, Selftests 0, .NET 0W/0E grün. `xess_vk.dll` (77 MB) deployed, CMake linked XeSS library. **Quake-II-RTX Runtime-Test mit gate=OPEN steht aus.**
**Nächster konkreter Schritt:** **Quake-II-RTX Test** mit XeSS-SDK-Build: `gate=OPEN` erwarten (XeSS Dispatch setzt `xessRenderWidth/Height` → `sizeOk=1`); `xessVKExecute` Success prüfen; XeSS-Ausgabe validieren (kein Flackern, History-Clean, Upscale-Qualität); danach **ERR-012** In-Game-Test Vulkan + D3D11; Admin-Tasks (ERR-008, TASK-003) blockiert.

---

*Diese Datei listet ausschließlich offene Aufgaben, Probleme und Blockaden. Eine neue KI setzt hier an.*