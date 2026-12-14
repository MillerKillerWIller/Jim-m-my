# NOTES.md — Quick Reference for Jim-m-my Development

> **Quick links to resume work quickly**

---

## 🎯 Current Sprint: Game-Profile-Persistenz ✅ DONE (11.12.2026) — Next: Apply-/Import-Laufzeittest, dann Quake-II-RTX gate=OPEN / ERR-012 / Admin-Tasks (blocked)

## ✅ Game-Profile Speichern/Laden (11.12.2026)

**Problem:** `Create profile error: DateTime values that are greater than DateTime.MaxValue or smaller than DateTime.MinValue when converted to UTC cannot be serialized to JSON.` — `GameProfiles\` blieb leer.

**Ursache:** `GameProfile.LastUsed = DateTime.MinValue` + `DataContractJsonSerializer`-UTC-Konvertierung → Overflow bei UTC+1/+2 in `SaveProfile`; Magpie-/OptiScaler-Import ohne `Id`; `UpdateProfile` zählte `UseCount` bei jedem Speichern (doppelt beim Apply, falsch beim Editieren).

**Fix (`Jim-m-my.Core/Services.vb`, `GameProfileManager`):**
- `Serialize`/`Deserialize` (~1767-1775) → Newtonsoft `JsonConvert` (`DateTime.MinValue` bleibt erhalten, kein UTC-Overflow).
- `UpdateProfile` (1336-1346) mutiert `LastUsed`/`UseCount` nicht mehr — Apply-Pfad (`ModuleGameProfileManager.vb` ~452-455) besitzt die Statistik.
- Imports (`~1405`, `~1488`) setzen `.Id = Guid.NewGuid().ToString()`.
- `LoadProfiles` (1745-1755) loggt Ladefehler statt stillem Catch.

**Verifiziert:** `dotnet build` 0W/0E (11.12.2026); Profil `quake2rtx` → `%LOCALAPPDATA%\Jim-m-my\GameProfiles\0e77ee9d-....json` (2880 Bytes, CreatedAt `+01:00`, LastUsed `0001-01-01T00:00:00`), nach Neustart geladen.

**Offen:** „Anwenden“ im Game Profile Manager (LastUsed/UseCount) und Magpie-/OptiScaler-Import zur Laufzeit prüfen. Globaler BOOST aktualisiert Profilstatistiken bewusst nicht. Beobachtung: globale Boost-Log-Einträge zeigen `Success=false`, weil `RunBoostAsync` `.Success` nicht setzt (Logging-Semantik, nicht behoben).

## ✅ IPC Config Push aus Game-Profile-Apply (11.12.2026)

**Problem:** Quake-Lauf 10.12. ohne `TrySendConfig`/IPC-Push → `gate=CLOSED`. Drei Ursachen: `BtnApplyProfile_Click` ohne `ApplyAsync`; `HookVulkanLayer` Stub ohne IPC-Push; `gameProcess.Id` nach `Using`-Dispose (Exception still gefangen).

**Fix:**
- `ModuleGameProfileManager.vb`: `_upscaleMgr`-Feld, `ApplyAsync(profile.Upscaling, gamePid)` im Apply-Pfad, PID vor `Using` gecaptured.
- `UpscalingManager.vb` (`Apply`): `NativeIpcClient.TrySendConfig` + Log.
- `Models.vb`: `ChangeAction.UpscalingApplied`.

**Verifiziert:** `dotnet build` 0W/0E; App neu gestartet (PID 2996).

**Offen:** Quake-II-RTX spielen → Profil anwenden (Exe `quake2rtx`) → Log: `IPC: Config updated ... mode=5`, `xessVKExecute`, `sizeOk=1`, `gate=OPEN`.

## ✅ Task 15: XeSS Vulkan SDK Integration & Build (TASK-017 Step 4) (10.12.2026)

**Problem:** Alle Blocker beseitigt (`depthValid=1 mvValid=1` stabil, `layoutOk=1`, `rpHits>0`, `sizeMatch=1`), fehlte nur `xess_vk.dll` + SDK-Link für echte `xessVKExecute` und `gate=OPEN`.

**Fix:**
- Intel XeSS SDK 3 nach `G:\KI Projekte\Local Projekt\Jim-m-my\Intel XeSS SDK 3` entpackt.
- SDK: `inc/xess/xess_vk.h`, `lib/libxess.lib` → `libxess_vk.lib`, `bin/libxess.dll` → `xess_vk.dll`.
- `$env:XESS_VK_SDK_DIR` gesetzt; CMake: "Found XeSS Vulkan SDK", "Found XeSS Vulkan library", "Linked XeSS Vulkan SDK library".
- `deploy_hooks.ps1` deployed `xess_vk.dll` (77 MB) nach `%LOCALAPPDATA%\Jim-m-my\Native\`.

**Verifiziert:** Debug/Release Build, Deploy, Selftests 0, .NET 0W/0E.

**Offen:** Quake-II-RTX Test → `gate=OPEN` erwarten (sobald XeSS `xessRenderWidth/Height` setzt → `sizeOk=1`).

## ✅ Task 14: readable-Check für Attachment-Layouts in SelectGameSignal (10.12.2026)

**Problem:** Quake nach Task 13: `layoutOk=1` (Gate akzeptiert Attachment-Layouts), `mvValid=1` stabil, aber `depthValid=0` nach Korrelations-Update. Depth-Layout wechselt `UNDEFINED` → `DEPTH_STENCIL_ATTACHMENT_OPTIMAL` (finalLayout korrekt), aber `SelectGameSignal` akzeptiert Attachment-Layouts nicht als readable → Depth fällt auf null.

**Fix:** `SelectGameSignal` (Phase 1 + 2): `readable`-Check für Depth um `DEPTH_STENCIL_ATTACHMENT_OPTIMAL` + `DEPTH_ATTACHMENT_OPTIMAL` erweitert; für Color (non-Depth) um `COLOR_ATTACHMENT_OPTIMAL` erweitert. Konsistent mit Gate (`layoutOk=1` akzeptiert diese Layouts bereits).

**Verifiziert:** Debug/Release-Build, Deploy, Selftests 0, .NET 0W/0E.

**Offen:** Quake-Rerun; `depthValid=1 mvValid=1` durchgehend erwartet; `sizeOk` prüfen; echte Gate-OPEN mit `xess_vk.dll`.

## ✅ Task 13: State-Extent-Fix (Candidate-Sync + Effective Extent) (10.12.2026)

**Problem:** Quake nach Task 12: `layoutOk=1`, `mvValid=1`, aber `depthValid=0` nach Korrelations-Update. Ursache: `sizeMatch` für Retro in Phase 2 gelockert, aber prüft `candidate.width/height` (0x0) statt Backfill-Extent aus `GameImageState`. Framebuffer-Backfill aktualisierte nur `GameImageState`, nicht Candidate-Einträge.

**Fix:**
- `UpdateCandidateExtent` Helper; `TrackRenderPassAttachments` synchronisiert Backfill-Extent in `gameDepthCandidates` / `gameMotionVectorCandidates`.
- `SelectGameSignal` (Phase 1 + 2): liest effektive Extent primär aus `GameImageState` (Backfill), Fallback Candidate. Retro-Regel: `sizeKnown==false` → `sizeMatch=true`; bekannt → Extent-Check.
- `TASK-017 cand:` Log nutzt ebenfalls effektive Extent.

**Verifiziert:** Debug/Release-Build, Deploy, Selftests 0, .NET 0W/0E. vkcube `--c 3`: Retro-Depth `0x0` → `sizeMatch=1` (Retro-Regel funktioniert).

**Offen:** Quake-Rerun; `depthValid=1 mvValid=1` erwarten; `sizeOk` prüfen; echte Gate-OPEN mit `xess_vk.dll`.

## ✅ Task 12: Retro-Extent-Backfill + sizeMatch-Lockerung + MV-Priorisierung (10.12.2026)

**Problem:** Quake nach Task 11: `layoutOk=1` (Attachment-Layouts OK), aber `depthValid=0 mvValid=1 gate=CLOSED`. Grund: Retro-Kandidaten Extent 0x0 → `sizeMatch=0` blockiert Selektion; MV `rpHits=0` (Compute/Raytracing, kein Renderpass) → Phase 1 leer, Phase 2 ohne Usage-Priorisierung.

**Fix:**
- `TrackedFramebuffer` + `width`/`height`; `HookCreateFramebuffer` speichert Extent.
- `TrackRenderPassAttachments`: Backfill Extent aus Framebuffer für Retro-Images (0x0).
- `GameImageState.usage` hinzugefügt (aus `createInfo->usage` / Retro-Default Attachment+Sampled+Transfer).
- `SelectGameSignal` Phase 2: `sizeMatch` für Retro (`sizeKnown==false`) = true; MV ohne `rpHits` priorisiert nach `usage` (STORAGE > SAMPLED > TRANSFER) + `lastUse`.

**Verifiziert:** Debug/Release-Build, Deploy, Selftests 0, .NET 0W/0E. vkcube: `rp=1..3`, Retro-Depth `0x0` → `sizeMatch` gelockert (aber vkcube hat bekanntes Swapchain-Extent).

**Offen:** Quake-Rerun; `depthValid=1 mvValid=1` erwarten; `sizeOk` prüfen; echte Gate-OPEN mit `xess_vk.dll`.

## ✅ Task 11: finalLayout-Tracking + Kandidaten-Selektion + Gate-Layout-Fix (10.12.2026)

**Problem:** Quake nach Task 10: `rp=13523`, aber `depth/mv layout=UNDEFINED` → `layoutOk=0` → Gate `CLOSED`; `candMV=4` aber `mv hit=[rp=0]` — MV liegt nicht im Renderpass; Attachment-Layouts wurden nicht in `lastLayout` übernommen (Retro-Schutz).

**Fix:**
- `HookCreateRenderPass`/`HookCreateRenderPass2` tracken `finalLayout` pro Attachment in `renderPassFinalLayouts`.
- `HookCreateFramebuffer` übernimmt `finalLayouts` aus dem zugehörigen Renderpass in `TrackedFramebuffer`.
- `TrackRenderPassAttachments` schreibt `finalLayout` als `lastLayout` (statt `UNDEFINED`); inkrementiert `renderPassHitCount`.
- `SelectGameSignal` zweiphasig: Phase 1 nur `renderPassHitCount > 0` (echte Renderpass-Nutzung), Phase 2 Fallback.
- Kandidaten-Log `TASK-017 cand: DEPTH/MV ...` einmal pro Korrelationswechsel: alle Handles mit Format, Extent, Usage, Layout, rpHits, Selektions-Status.
- `EvaluateGameSignalGate.layoutOk` akzeptiert Attachment-Layouts (`DEPTH_STENCIL_ATTACHMENT_OPTIMAL`, `COLOR_ATTACHMENT_OPTIMAL`, `DEPTH_ATTACHMENT_OPTIMAL`) + Retro-`UNDEFINED`.

**Verifiziert:** Debug/Release-Build, Deploy, Selftests 0, .NET 0W/0E. vkcube: `rp=1..3`, Depth-Kandidat `layout=DEPTH_STENCIL_ATTACHMENT_OPTIMAL`, `rpHits=1..3`, aber `sizeMatch=0` (Retro: 0x0) → nicht selektiert. Layout-Akzeptanz OK; Selektion wartet auf bekannte Extent.

**Offen:** Quake-Rerun; `sizeMatch` für Retro (Extent 0x0) evtl. lockern; echte Gate-OPEN mit `xess_vk.dll`.

## ✅ Task 10: Pfad-Instrumentierung + Handle-Match (10.12.2026)

**Problem:** Gate-Diag loggte nur einmal pro Swapchain (erster Present, oft vor dem Renderpass); kein Nachweis, ob `HookCmdBeginRenderPass2` aufgerufen wird.

**Fix:** `lastLoggedGateStatus` in `SwapchainInfo`; `LogGameSignalGateDiagnostics` loggt erneut, wenn sich `layoutOk`, Depth-/MV-Layout, `viewsOk`, `sizeOk`, `transferOk` oder `formatOk` ändern. `DeviceState.renderPass2Count` (atomic) zählt BeginRenderPass2/KHR; erster Treffer wird geloggt; Present-Diag enthält `rp2=<count>`.

**Verifiziert:** Release/Debug-Build, Deploy, Selftests 0, .NET 0W/0E, vkcube 10 s (`depthValid=1`, `rp2=0`, Log vorhanden).

**Quake-Lauf 10.12.2026 (17:20–17:27):** frischer Lauf bestätigt; `TASK-017 renderpass2:` = 0, `rp2=0` in 6.322 Present-Zeilen, `gate diag` = 1 (`layoutOk=0`, depth/mv `UNDEFINED`, `sizeOk=0`), `Step 3 gate` = 0. **Offen:** Pfad-Instrumentierung (rp/rp2/rend/bar/missFb/missView) im Present-Diag; danach `finalLayout` aus `VkRenderPassCreateInfo(2)` tracken.

## ✅ Task 8: vkCmdBeginRenderPass2-Hook + Gate-Diagnose (10.12.2026)

**Problem:** Quake II RTX: Depth/MV `CORRELATED`, beide Layouts `UNDEFINED`, Gate `CLOSED` ohne Begründung im Log.

**Fix:** `vkCmdBeginRenderPass2`/`KHR` gehooked (PFN-Feld, Init, Dispatch) und an gemeinsames `TrackRenderPassAttachments` delegiert. Gate-Checks in `EvaluateGameSignalGate` gebündelt; `LogGameSignalGateDiagnostics` loggt einmal pro Swapchain `layoutOk` (Depth/MV-Layout), `viewsOk`, `sizeOk`, `transferOk`, `formatOk`, wenn Depth+MV gültig sind, das Gate aber zu bleibt.

**Verifiziert:** Release/Debug-Build, Deploy, Selftests 0, .NET 0W/0E, vkcube läuft (`depthValid=1`, Gate-Diag erwartungsgemäß nicht geloggt, da MV fehlt).

**Offen:** Quake-II-RTX-Lauf mit Gate-Diag; falls Layout weiter nicht lesbar, `finalLayout` aus `VkRenderPass` tracken.

## ✅ Task 7: Retro-Fallback für Depth/MV-Images (10.12.2026)

**Problem:** Quake II RTX erzeugte 0 `TASK-017 track`-Einträge; Depth/MV-Images wurden vor Layer-Init erstellt und liefen nie durch `HookCreateImage`.

**Fix:** `HookCreateImageView` prüft nach erfolgreichem Create unter `gameSignalMutex`, ob das Image bereits in `gameImages` steht. Fehlt es und passt das View-Format zu Depth (D16/D24/D32 inkl. S8) oder MV (R16G16_SFLOAT/SNORM, R32G32_SFLOAT), wird rückwirkend ein `GameImageState` (`width=0`, `height=0`, `lastLayout=UNDEFINED`, Attachment-Flag) angelegt, als Kandidat eingetragen und `TASK-017 retro: ... via ImageView` geloggt. `SelectGameSignal` akzeptiert unbekannte Extent und `UNDEFINED`-Layout für Retro-Kandidaten.

**Verifiziert:** vkcube → `candDepth=1 depthValid=1 candMV=0 mvValid=0 gate=CLOSED` (keine MV in vkcube); Release/Debug-Build, Deploy, Selftests, .NET-Build grün.

**Offen:** Quake-II-RTX-Lauf mit Depth **und** MV → `gate=OPEN`; `xess_vk.dll` fehlt lokal.

### Task 5: TASK-004 ZeroHook-Exitcode (non-admin) — **IMPLEMENTIERT**
- **Problem:** `Invoke-ApplyBlock`/`Invoke-RestoreBlock` nutzten bei Nicht-Admin `Write-ErrorLog` → PowerShell error stream befüllt → Launcher sah `ps.Streams.Error.Count > 0` → ExitCode 1, obwohl `Error` property sauber gesetzt war.
- **Fix in `ZeroHook.ps1`:** `Invoke-ApplyBlock`/`Invoke-RestoreBlock` (Non-Admin): `Write-Log $err "WARNING"` statt `Write-ErrorLog`; return `[ordered]@{ Error=$err }`. `Invoke-HookScan` war sauber. `Write-ErrorLog` nur noch für echte unerwartete Fehler.
- **Launcher (`ZeroHookLauncher.cs`)**: Prüft `ps.Streams.Error.Count` UND returned objects `Error` property. Verhalten war korrekt; nur Skript hat error stream nicht mehr verschmutzt.
- **Test:** `--showallapps` → ExitCode 0 ✅; `--autoblock`/`--afterupdate` non-elevated → ExitCode 1 (Error property: "Admin required") ✅.

### Task 4: Auto-Quality-Gate — **IMPLEMENTIERT**
- `CreateXessVulkanResources`: `xessColorImage` (Input) bei Render-Auflösung (`xessRenderWidth x xessRenderHeight`), `xessOutputImage` (Output) bei Swapchain-Extent.
- `CanConsumeGameSignals`: `sizeOk` prüft `0 < render ≤ swapchain` → Gate offen für Native AA (1:1) **und** Auto-Quality (Downscale).
- `SubmitXessDispatch`: Input-Copy via `vkCmdBlitImage` (Linear-Filter) bei unterschiedlichen Extents, `vkCmdCopyImage` bei gleichen; Output-Copy via `vkCmdCopyImage` (gleiche Extent). Layouts sauber wiederhergestellt (`PRESENT_SRC_KHR` für Swapchain, `GENERAL` für Output).

### Task 3: Getrennte Debug/Release-Output-Verzeichnisse (CMake) — **IMPLEMENTIERT**
- `CMakeLists.txt`: Config-spezifische Output-Dirs `build/bin/Release` / `build/bin/Debug` für DLLs/EXEs/Libs; gemeinsame Artefakte (Manifest, SPIR-V Shaders in `build/bin/shaders`) bleiben in `build/bin`.
- `deploy_hooks.ps1`: Parameter `-BuildConfig` (Default `Release`); kopiert DLLs aus Config-spezifischem Build-Ordner, Shaders aus `build/bin/shaders`, Manifest aus `build/bin`.
- Verifiziert: Release-DLL (488.448 Bytes) und Debug-DLL (3.253.248 Bytes) liegen getrennt; Deploy kopiert Release-Artefakte; Selftests laufen aus `build/bin/Release`.

### C-04 Layout-Race-Audit in HookQueuePresentKHR — **IMPLEMENTIERT**
- **Befund 1 (Self-Deadlock):** Registry-Locks (`g_instancesMutex`/`instanceMutex`) während Dispatch gehalten → verschachtelte Layer-Hooks beim Resource-Create versuchten dieselben Locks → `std::mutex` Self-Deadlock.
- **Befund 2 (Global-Lock bei GPU-Arbeit):** `vkQueueSubmit`/`vkQueueWaitIdle` unter Registry-Locks → alle Devices blockiert.
- **Befund 3 (OOB):** `CreateUpscaleResources` setzt Flag ohne `imageViews` zu füllen; Present griff ungeschützt auf `imageViews[imageIndex]` zu.
- **Befund 4 (Layout-Heuristik):** Barrier-Record-Zeit vs. Submit-Zeit; bewusst nicht gefixt, Gate verlangt Attachment-Nutzung.
- **Fix:** Zweiphasiger Lookup — Phase 1 snapshottet Device/Config/Backend-Flags unter Registry-Locks, Phase 2 verarbeitet mit nur `swapchainMutex` + `gameSignalMutex`. `vkDestroyCommandPool` via `ResolveDeviceProc`. Bounds-Check im Generic-Pfad.

### TASK-017 Step 3: Color-Copy & Layout-Transitions — **IMPLEMENTIERT**
- Swapchain-Images + `imageUsage` werden beim Swapchain-Create gecacht (`vkGetSwapchainImagesKHR` via `nextGDPA`).
- `SubmitXessDispatch`: Swapchain→Layer-Color-Image via `vkCmdBlitImage` (Auto-Quality) / `vkCmdCopyImage` (Native AA), XeSS-Execute mit **echten** Game-Depth/MV-Views, Output→Swapchain-Copy, alle Layouts werden zurückgesetzt. Game-Depth/MV werden nie transitioniert.
- `CanConsumeGameSignals()`: Gate öffnet bei korrelierten Inputs, passenden Formaten (MV `R16G16_SFLOAT`, Depth `D32_SFLOAT`/`D16_UNORM`), lesbarem Layout, `render ≤ swapchain` und `TRANSFER_SRC|TRANSFER_DST` in der Swapchain-Usage. Sonst sauberer Fallback.
- Latente SDK-Compile-Fehler behoben: PFN-Aliase/XessInitFlags galten nur im Fallback, `xessGetJitterScale` fehlte, `VK_FORMAT_R16G16_FLOAT` existiert nicht, fehlende Forward-Declaration. SDK-Pfad kompiliert jetzt vollständig (temporärer Build mit vendored Headern).

### TASK-017 Step 2: Renderpass-Korrelation — **IMPLEMENTIERT**
- Hooks: `vkCreateImageView`, `vkCreateFramebuffer`, `vkAllocateCommandBuffers`, `vkCmdBeginRenderPass`, `vkCmdBeginRendering` (+KHR), `vkCmdPipelineBarrier` (alle Pass-Through über `nextGDPA`).
- Kandidaten: bis zu 4 pro Rolle, Auswahl nach exakter Renderauflösung + letzter Verwendung + größter Fläche (Shadow-Images verdrängen Hauptkandidaten nicht).
- `hasGameDepth`/`hasGameMotionVectors` werden erst gesetzt, wenn der Kandidat als Depth-/Color-Attachment benutzt und in ein lesbares Layout überführt wurde (`SHADER_READ_ONLY_OPTIMAL`/`GENERAL`, Depth auch `DEPTH_READ_ONLY_OPTIMAL`).
- `gameSignalConsumptionEnabled = false`: XeSS-SDK-Konsum bleibt gesperrt, bis der Game-Color-Input-Pfad (Step 3) existiert; sonst würden Dummy-Color-/Output-Images verwendet.
- Layout-Übergang wird geprüft/geloggt, aber noch nicht ausgeführt.

### ERR-015: vkcube mit Layer — **FIXED**
- `pfnGetPhysicalDeviceProcAddr` zeigt jetzt auf `JimmyGetInstanceProcAddr`.
- Queue-Family/Queue kommen aus `VkDeviceCreateInfo`; Device-Aufrufe aus Hooks laufen über `nextGDPA` statt über direkte Loader-Exports.
- Verifiziert: vkcube rendert, Swapchain/Present werden abgefangen, Korrelationslog erscheint.

### TASK-017 Step 1: Passive Signal-Erkennung — **TEILWEISE ERLEDIGT**
- `HookCreateImage`/`HookDestroyImage` tracken Depth- (D16/D24/D32-Formate, `DEPTH_STENCIL_ATTACHMENT+SAMPLED`) und MV-Kandidaten (R16G16_SFLOAT/SNORM, R32G32_SFLOAT, `COLOR_ATTACHMENT+SAMPLED`, min. 320x180) pro Device.
- `LogGameSignalCandidates()` loggt einmal pro Swapchain die Übereinstimmung mit der XeSS-Renderauflösung — **nur Beobachtung**, keine Nutzung der Spiel-Images.
- `hasGameDepth`/`hasGameMotionVectors` bleiben absichtlich false; XeSS-SDK-Pfad bleibt deaktiviert bis Renderpass-/Framebuffer-Korrelation + Layout-Transfer vorhanden sind.
- Latenter XeSS-Compile-Fehler (`useGameMV`/`useGameDepth` undeclared) behoben.

### ERR-014: Vulkan-Layer Device-Erzeugung — **FIXED**
- Loader-Link-Info wurde nicht verkettet, Next-GIPA/GDPA nie gesetzt, `InitializeLayer()` nie aufgerufen → `vkCreateDevice` schlug fehl.
- Jetzt: Negotiate setzt GIPA/GDPA, `FindInstanceChainInfo`/`FindDeviceChainInfo`, korrekte Chain-Weiterreichung, `InitializeLogging()` in `JimmyCreateInstance`.
- Verifiziert: `vulkaninfoSDK.exe --summary` Exit 0 mit aktivem Layer (RX 6650 XT).

### Non-Game-Task 1: `vkCmdPipelineBarrier2` (+KHR)-Tracking — **IMPLEMENTIERT**
- `DeviceState::origCmdPipelineBarrier2`, `HookCmdPipelineBarrier2`, GDPA-Interception.
- Layout-Update unter `gameSignalMutex` (gleiches Muster wie Barrier 1.0).
- Zusätzlich: `xess_vk.dll`-Ladepfad: Layer-Verzeichnis zuerst, dann Fallback `LoadLibraryW`.

### C-05 Clean Rewrite (3 Stages) — **COMPLETE**
**File:** `NativeHooks/src/vulkan_layer/jimmy_vulkan_layer.cpp`

#### Stage 1: Core Structs + Instance/Device Management ✅
- InstanceState, DeviceState, SwapchainInfo (each defined ONCE)
- FfxBackendContext (top-level for hooks), FfxResourceVk
- g_instances (shared_ptr map), g_instancesMutex, config per InstanceState
- GetOrCreateInstanceState, GetOrCreateDeviceState, FindDeviceStateFromDevice
- DestroyInstanceState, DestroyDeviceState

#### Stage 2: Hook Functions ✅
- HookCreateSwapchainKHR (creates command pool for XeSS)
- HookDestroySwapchainKHR (passes deviceState to destroy helpers)
- HookQueuePresentKHR (per-instance/device state, fixed #if/#else braces, config snapshot)
- HookAcquireNextImageKHR
- 10 helper stubs: CreateFfxContexts/DestroyFfxContexts/SubmitFfxDispatch, CreateXessContext/DestroyXessContext/SubmitXessDispatch/DestroyXessVulkanResources, FindMemoryType

#### Stage 3: Layer Init + Trampolines + Exports ✅
- vkNegotiateLoaderLayerInterfaceVersion (SDK struct, loaderLayerInterfaceVersion only)
- vkInitializeLayer, vkInitializeLayerDevice, vkLayerDestroyInstance, vkLayerDestroyDevice
- JimmyGetInstanceProcAddr / JimmyGetDeviceProcAddr
- JimmyCreateInstance / JimmyCreateDevice (LoadLibrary xess_vk.dll, GetProcAddress all functions)
- Main export: vkGetInstanceProcAddr
- .def exports updated

#### R-M01 + R-M05: CMake Modernization ✅
- `find_package(Vulkan REQUIRED)` instead of manual find_path
- Vulkan_VERSION → major.minor.0 for api_version in manifest
- Imported target `Vulkan::Vulkan` for linking
- Standalone `jimmy_manifest_generator` executable
- Manifest template `layer_manifest.json.in` with `@VULKAN_API_VERSION@`

#### IPC Lifecycle Fix (Vulkan Layer)
- `SetConfigQueryCallback` added to IPCServer for config query responses
- Config callback captures `weak_ptr<InstanceState>` → prevents use-after-free
- `g_ipcServerInitialized` atomic flag replaces non-resettable `std::once_flag`
- IPC server stops when last InstanceState destroyed (`vkLayerDestroyInstance`)

#### D3D11 Hook IPC Error Handling
- Explicit error check for `g_ipcServer.Start()` in `InstallHooks()`
- Logs error but continues with file-based config (graceful degradation)

#### C-02 FFX Backend Callbacks (14 Callbacks)
- Create/Destroy BackendContext, GetDevice, Get/Return CommandList
- Create/Destroy/Register/Unregister Resource
- **MapResource** (returns FFX_ERROR_INVALID_OPERATION — device-local images)
- **UnmapResource** (no-op)
- **GetResourceDeviceAddress** (returns 0 — Vulkan images no single address)
- StageUploadBuffer, SubmitUploadBuffer (stubs)
- `InitializeLayer()` initializes ffxBackend (device, commandPool, graphicsQueue)

#### C-01 Motion Vectors/Depth Fallback
- HookQueuePresentKHR: Falls back to generic upscale when XeSS SDK requested but MV/Depth unavailable
- SubmitXessDispatch: Hard guard with clear warning if MV/Depth unavailable
- XeSS SDK path only taken when both MV and Depth available

#### XeSS Conditional Compilation Fix
- Fixed 5 XeSS functions: bodies moved inside `#if defined(XESS_VK_AVAILABLE)` blocks
- SubmitXessDispatch, DestroyXessContext, DestroyXessVulkanResources, FindMemoryType, CreateXessVulkanResources

---

## 🔧 Build Commands

```powershell
# Native build
cd "G:\KI Projekte\Local Projekt\Jim-m-my\NativeHooks"
cmake --build build --config Release

# Deploy
powershell -ExecutionPolicy Bypass -File deploy_hooks.ps1

# .NET build
cd "G:\KI Projekte\Local Projekt\Jim-m-my"
dotnet build -v q --nologo
```

---

## 🧪 Test Commands

```powershell
# Config selftest
& "G:\KI Projekte\Local Projekt\Jim-m-my\NativeHooks\build\bin\Release\jimmy_config_selftest.exe"

# D3D11 hook smoketest
& "G:\KI Projekte\Local Projekt\Jim-m-my\NativeHooks\build\bin\Release\jimmy_d3d11_hook_smoketest.exe"

# Vulkan layer check
vulkaninfoSDK.exe --summary | findstr "VK_LAYER_JIMMY"

# Debug build (larger, with symbols)
cmake --build build --config Debug
```

---

## 🎮 Hardware Available
- **GPU:** RX 6650 XT (RDNA 2) — **Ready for ERR-009 / TASK-010**
- **Admin:** NOT available (ERR-008, TASK-003 blocked)

---

## 📋 Next Tasks Priority Order

| # | Task | Status | Est. Time |
|---|------|--------|-----------|
| 1 | C-05 Stage 1: Structs + Management | ✅ DONE | ~2h |
| 2 | C-05 Stage 2: Hooks | ✅ DONE | ~2h |
| 3 | C-05 Stage 3: Layer Init + Trampolines | ✅ DONE | ~1h |
| 4 | R-M01: Vulkan Manifest api_version | ✅ DONE | 0.5d |
| 5 | R-M05: CMake Vulkan Path | ✅ DONE | 0.5d |
| 6 | C-02 FFX Backend Callbacks | ✅ DONE | 1d |
| 7 | C-01 MV/Depth Fallback | ✅ DONE | 0.5d |
| 8 | XeSS Conditional Compilation Fix | ✅ DONE | 0.5d |
| 9 | IPC Lifecycle Fix | ✅ DONE | 0.5d |
| 10 | D3D11 Hook IPC Error Handling | ✅ DONE | 0.5d |
| 11 | TASK-017 Step 1: Passives MV/Depth-Tracking | ✅ DONE | - |
| 11b | TASK-017 Step 2: Renderpass-/Framebuffer-Korrelation + Layout-Prüfung | ✅ DONE (In-Game offen) | - |
| 11c | TASK-017 Step 3: Game-Color-Input + Layout-Übergang + SDK-Konsum | ✅ DONE (SDK-Laufzeit offen) | - |
| 11d | TASK-017 Step 4: In-Game-Verifikation (echtes Depth/MV, `xess_vk.dll`) | BLOCKED (kein Spiel) | 1d |
| 11e | Non-Game: `vkCmdPipelineBarrier2` (+KHR)-Tracking | ✅ DONE | - |
| 12 | C-05 Audit: C-04 Layout Race | ✅ DONE | - |
| 13 | C-05 Audit: C-02 FFX Callbacks (MapResource/GetResourceDeviceAddress) | ✅ DONE | - |
| 14 | C-05 Audit: C-01 MV/Depth Fallback | ✅ DONE | - |
| 15 | C-05 Audit: C-05 Global State→Per-Instance | ✅ DONE | - |
| 16 | ERR-012: In-Game Test | BLOCKED (need game) | - |
| 17 | Non-Game: Debug/Release-Output-Trennung (CMake) | ✅ DONE | 0.5d |
| 18 | Task 4: Auto-Quality-Gate (Color-Image an Renderauflösung) | ✅ DONE | 1d |
| 19 | Task 5: TASK-004 ZeroHook-Exitcode (non-admin) | ✅ DONE | 0.5d |
| 20 | Task 6: Depth/MV Heuristik-Erweiterung + Diagnose-Logging | ✅ DONE | 0.5d |
| 21 | Task 7: Retro-Fallback Depth/MV via `HookCreateImageView` | ✅ DONE (In-Game offen) | 0.5d |
| 22 | Task 8: `vkCmdBeginRenderPass2`-Hook + Gate-Diagnose | ✅ DONE (Quake-Lauf offen) | 0.5d |
| 23 | Task 9: Zustandsbasierte Gate-Diagnose + `rp2`-Zähler | ✅ DONE (Quake: rp2=0, Layout offen) | 0.5d |
| 24 | Game-Profile: „Anwenden“-Pfad verifizieren (`LastUsed`/`UseCount`, `changelog.json`) | OFFEN (`UNVERIFIED`) | - |
| 25 | Game-Profile: Magpie-/OptiScaler-Import verifizieren (Id + JSON-Datei) | OFFEN (`UNVERIFIED`) | - |

---

## 📁 Key Files to Watch

| File | Purpose |
|------|---------|
| `NativeHooks/src/vulkan_layer/jimmy_vulkan_layer.cpp` | **Main focus** — TASK-017 XeSS complete |
| `NativeHooks/CMakeLists.txt` | R-M01, R-M05 (DONE) |
| `NativeHooks/deploy_hooks.ps1` | Deploy |
| `Jim-m-my.Core/UpscalingManager.vb` | GPU detection, config push |
| `Jim-m-my.Core/NativeInterop.vb` | P/Invoke structs (R-H01 fixed) |
| `Jim-m-my.Core/Services.vb` | ProcessProvider, ZeroHook, ServiceManager, GameProfileManager |
| `PROJECT_HANDOVER.md` | Main status doc |
| `CHANGELOG_DEVELOPMENT.md` | History |
| `audit/PROJECT_AUDIT_STATUS.md` | Audit tracking |
| `audit/FINDINGS.md` | 24 findings (5 Critical, 5 High, 5 Medium, 4 Low, 5 Hardware) |

---

## 🐛 Known Issues

| Issue | Location | Status |
|-------|----------|--------|
| Motion Vectors/Depth Heuristik | XeSS/FSR3 SDK paths | Tracking + Korrelation + Konsum ✅ implementiert; In-Game-Verifikation offen |
| GameProfile-Apply-Statistik | `ModuleGameProfileManager.vb` / `GameProfileManager` | Code korrekt (Apply zählt selbst, Edit nicht); Laufzeitprüfung offen |
| Boost-ChangeLog `Success=false` | `MainForm.RunBoostAsync` | `.Success` wird nicht gesetzt → Log zeigt false auch bei Erfolg; offen, reine Logging-Semantik |
| Admin tests blocked | ERR-008, TASK-003 | Need admin shell |
| XeSS SDK-Konsum bei nativer Renderauflösung und Auto-Quality | `jimmy_vulkan_layer.cpp` | Gate öffnet für `render ≤ swapchain` (Blit für Downscale, Copy für 1:1) |
| `xess_vk.dll` lokal nicht vorhanden | Runtime | SDK-Pfad kompiliert, aber nicht ausgeführt |
| Gate-Diagnose nach BeginRenderPass2 | `HookQueuePresentKHR` | ✅ Task 9: zustandsbasiert; Quake 17:20–17:27: `rp2=0`, Layout `UNDEFINED`, `gate diag`=1 → Pfad-Instrumentierung offen |

---

## 🚀 Quick Restart Checklist

1. Open `G:\KI Projekte\Local Projekt\Jim-m-my\NativeHooks\src\vulkan_layer\jimmy_vulkan_layer.cpp`
2. Verify C-05 Stages 1-3 complete (structs, hooks, trampolines)
3. Verify R-M01/R-M05 complete (CMake, manifest generator)
4. Verify C-02 FFX Backend Callbacks complete (14 callbacks)
5. Verify C-01 MV/Depth Fallback + TASK-017 Step 1 (passives Tracking) complete
6. Run: `cmake --build build --config Release`
7. Deploy: `powershell -ExecutionPolicy Bypass -File deploy_hooks.ps1` (nutzt Release-Build automatisch)
8. Build .NET: `dotnet build -v q --nologo`
9. Next: Game-Profile-Laufzeittest (Profil „Anwenden“ → `UseCount`/`LastUsed`; Magpie-/OptiScaler-Import), dann Quake-II-RTX-Rerun (Layer-Log `layoutOk`/`sizeOk`/`gate` prüfen); danach **TASK-017 Step 4** (echtes Depth/MV + `xess_vk.dll`); **ERR-012** In-Game-Test Vulkan + D3D11; Admin-Tasks (ERR-008, TASK-003) blockiert

---

## 📊 Build Status (Last Verified: 11.12.2026)

| Config | DLL Size | Location | Exports Verified |
|--------|----------|----------|------------------|
| Debug | nach Task 9 neu gebaut, Größe nicht erfasst (vorher 3.253.248 Bytes) | `build/bin/Debug/` | vkNegotiateLoaderLayerInterfaceVersion, vkGetInstanceProcAddr, vkGetDeviceProcAddr |
| Release | 495.104 Bytes (10.12.2026 17:19:57, deployt) | `build/bin/Release/` | vkNegotiateLoaderLayerInterfaceVersion, vkGetInstanceProcAddr, vkGetDeviceProcAddr |

| Test | Result |
|------|--------|
| `jimmy_config_selftest.exe` | ✅ OK: config_parser Roundtrip |
| `jimmy_d3d11_hook_smoketest.exe` | ✅ OK: Present abgefangen (1), Hooks installiert/entfernt |
| .NET build (`dotnet build`, 11.12.2026) | ✅ 0W/0E |
| Game-Profile anlegen/speichern (11.12.2026) | ✅ `GameProfiles\0e77ee9d-....json` geschrieben, Inhalt valide, nach Neustart geladen |
| Native Release build | ✅ |
| Native Debug build | ✅ |
| `vulkaninfoSDK.exe --summary` (Layer aktiv) | ✅ Exit 0, RX 6650 XT, keine Fehler (ERR-014-Fix) |
| `vkcube.exe` (Layer aktiv) | ✅ Swapchain/Present abgefangen, Korrelation geloggt, kein Crash (ERR-015-Fix) |
| `vkcube.exe` (Task 7 Retro-Fallback) | ✅ `TASK-017 retro: DEPTH fmt=124`, `candDepth=1 depthValid=1`, `gate=CLOSED` (keine MV) |
| `vkcube.exe` (Task 8 BeginRenderPass2/Gate-Diag) | ✅ läuft, `depthValid=1`, `gate=CLOSED`; Gate-Diag erwartungsgemäß nicht geloggt (keine MV) |
| `vkcube.exe` (Task 9 zustandsbasierte Diag/rp2) | ✅ läuft 10 s, `depthValid=1 mvValid=0 gate=CLOSED rp2=0`, Log vorhanden (92.933 Bytes) |
| Quake II RTX (Task 9, 17:20–17:27) | ✅ frischer Lauf, 6.322 Presents, `rp2=0`, `gate diag`=1 (`layout UNDEFINED`, `sizeOk=0`), `Step 3 gate`=0 |

---

*Updated: 11.12.2026 | Quick ref for fast context recovery*