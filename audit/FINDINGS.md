# FINDINGS.md — Jim-m-my Audit Findings

> **Projekt:** Jim-m-my — Windows Gaming Optimizer  
> **Format:** Nach Fehleranalyse-Skill §6 Mindestformat  
> **Stand:** 12.12.2026 (Basis 08.12.2026; Statuskorrekturen nach Code-Prüfung, FFX SDK 2.4.0 Integration, LowBudgetScaling Erweiterung, D3D11 CAS Post-Sharpen, Exklusive Upscaler-Checkboxes)

---

## Legende

| Priorität | Bedeutung |
|-----------|-----------|
| 🔴 **KRITISCH** | Build/Start unmöglich, Datenverlust, Security, Speicherkorruption, Kernabläufe defekt |
| 🟠 **HOCH** | Zentrale Funktion fehlerhaft, schwerer Integrationsfehler, regelmäßige Laufzeitfehler |
| 🟡 **MITTEL** | Fehler in Szenarien, Randfälle fehlen, Redundanz mit Wartungsrisiko |
| 🟢 **NIEDRIG** | Kleine Qualitätsprobleme, begrenzte Duplikate |
| 🔵 **HINWEIS** | Plausibles Risiko, Auswirkung nicht nachgewiesen |

| Belegsicherheit | Bedeutung |
|-----------------|-----------|
| **hoch** | Direkter Code-Beleg, reproduzierbarer Build/Test, offizielle Doku |
| **mittel** | Starke Indizien, Code-Pfad nachvollziehbar, aber Test fehlt |
| **niedrig** | Plausible Annahme, Code-Muster deutet darauf hin |

| Status | Bedeutung |
|--------|-----------|
| **Offen** | Noch nicht behoben |
| **Behoben** | Korrigiert und erneut geprüft |
| **Nicht verifizierbar** | Test/Umgebung fehlt, Aussage nicht belegbar |

---

## KRITISCHE BEFUNDE

### C-01: Motion Vectors / Depth Extraction fehlt — XeSS/FSR3 SDK läuft nicht

| Feld | Wert |
|------|------|
| **ID** | C-01 |
| **Titel** | Motion Vectors / Depth Extraction fehlt — XeSS/FSR3 SDK läuft nicht |
| **Kategorie** | Logikfehler / Integrationsfehler |
| **Priorität** | 🔴 KRITISCH |
| **Belegsicherheit** | hoch |
| **Status** | Offen (Renderpass-Correlation + Gates implementiert, Consumption noch Placeholder) |
| **Datei/Pfad** | `NativeHooks/src/vulkan_layer/jimmy_vulkan_layer.cpp` |
| **Fundstelle** | `SubmitXessDispatch()` Zeilen ~1408-1414; `CreateXessVulkanResources()` Zeilen ~886-889; `SubmitFfxDispatch()` Zeilen ~1287, 1323 |
| **Beobachtung** | XeSS Vulkan SDK (`xessVKExecute`) und FSR 3 (`ffxFsr3Dispatch`) benötigen zwingend gültige Motion Vector und Depth Resources. Der generische Layer setzt diese auf `VK_NULL_HANDLE`. In `SubmitXessDispatch()` erfolgt Early-Return mit Fallback auf Custom Shader wenn MV/Depth fehlen. FSR 3 Dispatch übergibt `{0}` (null resource) für motionVectors. |
| **Ursache** | Vulkan Implicit Layer interceptet nur Swapchain-Creation/Present, nicht die Game-Renderpasses. Ohne `vkCmdBegin/EndRenderPass` Hooking können Motion Vectors und Depth nicht extrahiert werden. |
| **Auswirkung** | **XeSS SDK-Pfad läuft NIEMALS** — fällt immer auf Custom Compute Shader zurück. **FSR 3 Frame Gen produziert Artefakte** (Ghosting/Flickering) durch fehlende MV. Nur Custom Shaders (Integer/Bilinear/Lanczos/FSR1) und FSR 2 Upscaling (ohne FG) funktionieren. |
| **Nachweis** | Code-Inspection: `SubmitXessDispatch` Zeilen 1408-1414: `if (!info.xessMotionVectorImageView || !info.xessDepthImageView) { return; }`; `CreateXessVulkanResources` Zeilen 886-889 setzt beide auf `VK_NULL_HANDLE`; `SubmitFfxDispatch` Zeilen 1287, 1323: `dispatchDesc.motionVectors = {0}` |
| **Reproduktionsbedingungen** | Vulkan-Spiel starten mit aktiviertem XeSS oder FSR3 Frame Gen Mode → Layer lädt, aber Upscaling bleibt auf Custom Shader / FG Artefakte |
| **Empfohlene Korrektur** | Option A: Renderpass-Hooking implementieren (`vkCmdBeginRenderPass`/`vkCmdEndRenderPass` intercepten, Attachments identifizieren, MV/Depth extrahieren). Option B: XeSS/FSR3 SDK als "requires game integration" dokumentieren und Default auf Custom Shader setzen. |
| **Betroffene Abhängigkeiten** | `SubmitXessDispatch`, `CreateXessVulkanResources`, `SubmitFfxDispatch` (FSR3), GameProfile Config (XeSS/FSR3 Mode) |
| **Erforderliche Nachprüfung** | In-Game-Test mit Vulkan-Titel (z.B. Doom Eternal, Valheim) + VK_LOADER_DEBUG=layer + jimmy_hooks.log |

---

### C-02: FFX Backend unvollständig — FSR 2/3 SDK-Pfad funktionslos

| Feld | Wert |
|------|------|
| **ID** | C-02 |
| **Titel** | FFX Backend unvollständig — FSR 2/3 SDK-Pfad funktionslos |
| **Kategorie** | Logikfehler / Integrationsfehler |
| **Priorität** | 🔴 KRITISCH |
| **Belegsicherheit** | hoch |
| **Status** | Offen (FFX SDK 2.4.0 integriert, Code-complete, Runtime unverifiziert) |
| **Datei/Pfad** | `Jim-m-my.Core/UpscalingManager.vb` (`SetupFfxInterface` Zeilen 442-468); `NativeHooks/src/vulkan_layer/jimmy_vulkan_layer.cpp` (`CreateFfxBackendInterface` Zeilen 963-989) |
| **Beobachtung** | FFX SDK erfordert 14 Callback-Funktionen im `FfxInterface` für Vulkan Backend. In `UpscalingManager.SetupFfxInterface()` werden **alle** Function Pointers auf `IntPtr.Zero` gesetzt (Stub). In Native Layer `CreateFfxBackendInterface()` wird zwar ein Interface mit Callbacks erstellt, aber die Callbacks (`ffxCreateResource`, `ffxDestroyResource`, etc.) sind nur teilweise implementiert und nutzen globale Statics ohne Device-Kontext. |
| **Ursache** | FFX Backend für Vulkan nie fertig implementiert. Kommentar in Code: "For now, we use the Vulkan device directly and rely on the SDK's internal Vulkan support" — aber SDK braucht vollständiges Backend. |
| **Auswirkung** | **FSR 2/3 über SDK läuft NICHT** — nur Fallback Custom Compute Shaders funktionieren. `CreateFfxContexts` schlägt fehl oder Contexts sind nutzlos ohne Backend. |
| **Nachweis** | `UpscalingManager.vb` Zeilen 447-467: alle `Fp*` auf `IntPtr.Zero`; `jimmy_vulkan_layer.cpp` Zeilen 963-989: Interface erstellt aber `fpCreateBackendContext` etc. fehlen oder sind Stubs; FFX SDK Doku fordert 14 Callbacks. |
| **Reproduktionsbedingungen** | FidelityFX SDK DLLs vorhanden (`ffx_fsr2.dll`, `ffx_fsr3.dll`), Game Profil auf FSR2/FSR3 gesetzt → Context Creation schlägt fehl oder Dispatch no-op. |
| **Empfohlene Korrektur** | Vollständiges FFX Vulkan Backend implementieren (14 Callbacks: Resource Mgmt, CommandList, Sync, Memory, Mapping) ODER SDK-Abhängigkeit entfernen und nur Custom Shaders unterstützen. |
| **Betroffene Abhängigkeiten** | `CreateFfxContexts`, `SubmitFfxDispatch`, `UpscalingManager.InitializeNativeLibs`, GameProfile Config (FSR2/FSR3 Mode) |
| **Erforderliche Nachprüfung** | FidelityFX SDK 2.4+ vorhanden, Vulkan Game starten, FSR2 Mode testen, `jimmy_hooks.log` prüfen |

---

### C-03: CommandBuffer Management — Race Condition / GPU Hang Risiko

| Feld | Wert |
|------|------|
| **ID** | C-03 |
| **Titel** | CommandBuffer Management — Race Condition / GPU Hang Risiko |
| **Kategorie** | Programmierfehler / Threading / Synchronisation |
| **Priorität** | 🔴 KRITISCH |
| **Belegsicherheit** | hoch |
| **Status** | ✅ **Behoben** (08.12.2026) |
| **Datei/Pfad** | `NativeHooks/src/vulkan_layer/jimmy_vulkan_layer.cpp` |
| **Fundstelle** | `SubmitUpscaleDispatch` (vorher: single `info.commandBuffer`), `SubmitXessDispatch` (vorher: single `info.commandBuffer`) |
| **Beobachtung** | Ursprünglich wurde ein einzelner `VkCommandBuffer` pro Swapchain über alle Frames wiederverwendet ohne Fence-Synchronisation. Bei Multi-Swapchain, Async Compute oder wenn GPU noch nicht fertig ist → Race Condition, GPU Hang, Validation Errors. |
| **Ursache** | Design-Annahme: Single-Swapchain, Single-Queue, synchrone Frames. Vulkan erfordert explizite Synchronisation. |
| **Auswirkung** | **GPU Hang / Crash / Validation Errors** bei: mehreren Swapchains, Async Compute, Treiber der Puffer noch nutzt, Frame-Time > GPU-Ausführungszeit. |
| **Nachweis** | Code vor Fix: `info.commandBuffer` einzelner Buffer, `vkResetCommandBuffer` ohne Fence-Wait, `vkQueueSubmit` ohne Sync-Objekt. |
| **Reproduktionsbedingungen** | Vulkan-App mit mehreren Swapchains oder hoher Frame-Rate (> GPU Durchsatz) starten. |
| **Empfohlene Korrektur** | ✅ **IMPLEMENTIERT** (08.12.2026): Triple-buffered CommandBuffer Pool (3 Buffers) mit Fence-Sync: `AcquireCommandBuffer()` (Round-robin + `vkGetFenceStatus`, Auto-Wait 100ms), `ReleaseCommandBuffer()`. In `SubmitUpscaleDispatch` und `SubmitXessDispatch` integriert. Cleanup in `DestroyUpscaleResources`. |
| **Betroffene Abhängigkeiten** | `SubmitUpscaleDispatch`, `SubmitXessDispatch`, `CreateUpscaleResources`, `DestroyUpscaleResources` |
| **Erforderliche Nachprüfung** | Build erfolgreich ✅, Deploy ✅, Layer Discovery ✅. **In-Game-Test mit hoher Last / Multi-Swapchain App ausstehend**. |

---

### C-04: Swapchain Image Layout Race — Validation Errors / Corrupted Frames

| Feld | Wert |
|------|------|
| **ID** | C-04 |
| **Titel** | Swapchain Image Layout Race — Validation Errors / Corrupted Frames |
| **Kategorie** | Programmierfehler / Synchronisation / Logikfehler |
| **Priorität** | 🔴 KRITISCH |
| **Belegsicherheit** | mittel |
| **Status** | Offen |
| **Datei/Pfad** | `NativeHooks/src/vulkan_layer/jimmy_vulkan_layer.cpp` |
| **Fundstelle** | `SubmitXessDispatch` Zeilen ~1600-1640 (`TransitionXessResourceLayout` Calls); `SubmitUpscaleDispatch` Zeilen ~654-666, ~698-703 |
| **Beobachtung** | Layer führt Layout-Transitions durch (`TransitionXessResourceLayout`) basierend auf getracktem `info.xessColorLayout` etc., aber der **echte** Layout-Zustand des Swapchain-Images nach Game-Renderpass ist unbekannt. Game könnte Image in `PRESENT_SRC_KHR`, `COLOR_ATTACHMENT_OPTIMAL` oder `GENERAL` hinterlassen. Transition von falschem `oldLayout` → Validation Error / Corrupted Frame. |
| **Ursache** | Layer hat keinen Zugriff auf Game-Renderpass-Ende. `currentLayout` in `xess_vk_image_view_info_t` ist Annahme, nicht Realität. |
| **Auswirkung** | **Validation Layer Errors** (VUID-VkImageMemoryBarrier-oldLayout), **visuelle Artefakte**, **Driver Crashes** bei Layout-Mismatch. |
| **Nachweis** | `SubmitXessDispatch` Zeilen 1601, 1606, 1611, 1618: `TransitionXessResourceLayout` mit `info.xessColorLayout` (getrackt) aber echter Layout unbekannt. `SubmitUpscaleDispatch` Zeilen 657, 701: Hardcoded `oldLayout = VK_IMAGE_LAYOUT_PRESENT_SRC_KHR` — Annahme. |
| **Reproduktionsbedingungen** | Vulkan Validation Layer aktivieren (`VK_LAYER_KHRONOS_validation`), Game starten, Layer laden → Validation Errors bei Layout-Transitions. |
| **Empfohlene Korrektur** | Option A: Renderpass-Hooking für echtes Layout-Tracking. Option B: `VK_IMAGE_LAYOUT_GENERAL` als universelle Quelle nutzen (leistungsschwächer, aber sicher). Option C: Dokumentation dass Layout `PRESENT_SRC_KHR` angenommen wird — Game muss kompatibel sein. |
| **Betroffene Abhängigkeiten** | `SubmitXessDispatch`, `SubmitUpscaleDispatch`, `TransitionXessResourceLayout`, Vulkan Validation Layer Tests |
| **Erforderliche Nachprüfung** | Validation Layer aktivieren, Vulkan Game testen, Validation Errors protokollieren. |

---

### C-05: Global State Single-Instance — Crash/UB bei Multi-App

| Feld | Wert |
|------|------|
| **ID** | C-05 |
| **Titel** | Global State Single-Instance — Crash/UB bei Multi-App |
| **Kategorie** | Programmierfehler / Architektur / Threading |
| **Priorität** | 🔴 KRITISCH |
| **Belegsicherheit** | hoch |
| **Status** | ✅ **Behoben** (11.12.2026, Per-Instance/Device State isoliert) |
| **Datei/Pfad** | `NativeHooks/src/vulkan_layer/jimmy_vulkan_layer.cpp` |
| **Fundstelle** | Früher Namespace-scope Globals; aktuell: `g_instancesMutex` + `g_instances` (`unordered_map<VkInstance, shared_ptr<InstanceState>>`, Zeilen 55-57), `InstanceState`/`DeviceState` mit eigenen Mutexen, `g_commandBufferDevices`/`g_lastCreatedDevice` für `vkCmd*`-Lookup (Zeilen 63-67) |
| **Beobachtung** | Der Layer-State wurde per-Instance/per-Device isoliert. Verbleibende Globals sind Trampoline (`g_nextGIPA`, `g_nextGDPA`, `g_nextCreateInstance`, `g_nextCreateDevice`), die IPC-Server-Singleton und CommandBuffer-Lookup; Konfiguration liegt in `InstanceState`. |
| **Ursache** | Ursprünglich Design für Single-Game-Session. |
| **Auswirkung** | Keine prozessweite State-Kollision mehr im geprüften Code; Multi-App-Verhalten zur Laufzeit weiterhin ungetestet. |
| **Nachweis** | Code-Review 11.12.2026: `GetInstanceState`/`GetDeviceState`-Lookup über `g_instances` (z. B. Zeilen 717-760), per-Instance-Mutex (`instanceMutex`), per-Device-Swapchain-/Resource-Mutex; keine alten `g_instance`/`g_physicalDevice`/`g_ffxState`/`g_xessState`/`g_swapchains` mehr im aktuellen Code gefunden. |
| **Erforderliche Nachprüfung** | Zwei Vulkan-Apps parallel starten, Layer-Logs auf State-Kollisionen prüfen (weiterhin offen, Hardware/Umgebung). |
| **Erforderliche Nachprüfung** | Zwei Vulkan-Apps parallel starten, Layer-Logs prüfen auf State-Kollisionen. |

---

## HOHE BEFUNDE

### H-01: NativeInterop Struct Layout — AccessViolation / Silent Corruption

| Feld | Wert |
|------|------|
| **ID** | H-01 |
| **Titel** | NativeInterop Struct Layout — AccessViolation / Silent Corruption |
| **Kategorie** | Programmierfehler / P/Invoke / Marshaling |
| **Priorität** | 🟠 HOCH |
| **Belegsicherheit** | hoch |
| **Status** | ✅ **Code behoben 11.12.2026 — SDK-ABI-Nachweis offen** |
| **Datei/Pfad** | `Jim-m-my.Core/NativeInterop.vb` |
| **Fundstelle** | `FfxInterface`, `Fsr2DispatchDescription`, `Fsr3DispatchDescription`, `CasDispatchDescription`, `ValidateStructLayouts` |
| **Beobachtung** | Die 08.12.2026 eingeführte Explicit-Layout-Korrektur war in sich widersprüchlich: `FfxInterface` deklarierte `Size:=112`, enthielt aber Felder bis Offset 144; `Fsr2DispatchDescription` `Size:=280` bei Feldern bis 504; `Fsr3DispatchDescription` `Size:=300` bei 516; `CasDispatchDescription` `Size:=80` bei 136. |
| **Ursache** | `Size` wurde bei der Umstellung nicht an die tatsächlichen Feld-Offsets angepasst. |
| **Auswirkung** | Beim ersten Marshalling dieser Typen warf .NET eine `TypeLoadException`; jeder FSR-/CAS-Pfad scheiterte **vor** dem SDK-Aufruf. |
| **Nachweis** | 11.12.2026: `Size` korrigiert auf 152 (FfxInterface), 512 (Fsr2), 520 (Fsr3), 144 (CAS); `ValidateStructLayouts()` prüft per `Marshal.SizeOf`/`Marshal.OffsetOf`, dass jedes Feldende innerhalb der Struct-Größe liegt. Build 0 Warnungen/0 Fehler; Selbsttest-Ausgabe „OK: FFX struct layouts valid“. |
| **Reproduktionsbedingungen** | Beliebiger Aufruf, der eines dieser Structs marshalt (z. B. `Marshal.SizeOf(Of FfxInterface)()` oder SDK-Context-Aufruf), sobald die Typen geladen werden. |
| **Empfohlene Korrektur** | `Size` exakt aus den SDK-Headern berechnen und mit nativem `sizeof(T)` abgleichen; der Selbsttest deckt nur die `Size`-/Offset-Invariante ab, nicht die SDK-ABI. |
| **Durchgeführte Korrektur (11.12.2026)** | `Size`-Werte korrigiert; `NativeInterop.ValidateStructLayouts()` ergänzt; Aufruf in `Program.Main` unter `#If DEBUG`. |
| **Betroffene Abhängigkeiten** | `UpscalingManager.InitializeNativeLibs`, `CreateContexts`, `Apply`, alle SDK-Calls (`ffxFsr2CreateContext`, `ffxFsr3Dispatch`, `xessCreateContext`, `xessExecute`). |
| **Erforderliche Nachprüfung** | Struct-Layout gegen FFX-SDK-Header der Zielversion validieren (Feldtypen/Reihenfolge, nicht nur Größe); danach Test mit SDK-DLLs. |

---

### H-02: XeSS Init Params — Format Hardcoded (DXGI_FORMAT_R8G8B8A8_UNORM)

| Feld | Wert |
|------|------|
| **ID** | H-02 |
| **Titel** | XeSS Init Params — Format Hardcoded |
| **Kategorie** | Logikfehler / Integrationsfehler |
| **Priorität** | 🟠 HOCH |
| **Belegsicherheit** | hoch |
| **Status** | Offen (IPC SwapchainFormat Push implementiert, Format-Mapping VkFormat→DXGI fehlt) |
| **Datei/Pfad** | `Jim-m-my.Core/UpscalingManager.vb` Zeile 421 (`.Format = 0`), `NativeInterop.vb` Zeile 496 (`Format As UInt32`) |
| **Beobachtung** | `XessInitParams.Format` wird auf `0` (DXGI_FORMAT_R8G8B8A8_UNORM) hardcoded. Swapchain-Format wird nicht abgefragt. Bei HDR (R16G16B16A16_FLOAT, R10G10B10A2_UNORM) oder 10-bit Swapchains → Format Mismatch. |
| **Ursache** | Swapchain-Format nicht an Managed Layer durchgereicht. |
| **Auswirkung** | **Format Mismatch** → XeSS Context Creation schlägt fehl oder produziert falsche Farben/Artefakte bei HDR/10-bit. |
| **Nachweis** | Code: `XessInitParams.Format = 0` ohne Query. XeSS SDK Doku: Format muss Swapchain-Format matchen. |
| **Reproduktionsbedingungen** | HDR-fähiges Spiel mit R16G16B16A16_FLOAT Swapchain, XeSS Mode aktivieren. |
| **Empfohlene Korrektur** | Swapchain-Format über IPC von Native Layer an Managed Layer durchreichen (`VkFormat` → `DXGI_FORMAT` Mapping), in `XessInitParams` setzen. |
| **Betroffene Abhängigkeiten** | `UpscalingManager.CreateContexts`, `XessInitParams`, IPC Config Push. |
| **Erforderliche Nachprüfung** | HDR-Spiel testen, XeSS Context Creation prüfen. |

---

### H-03: FSR3 Dispatch Missing Motion Vectors — Frame Gen Artefakte

| Feld | Wert |
|------|------|
| **ID** | H-03 |
| **Titel** | FSR3 Dispatch Missing Motion Vectors — Frame Gen Artefakte |
| **Kategorie** | Logikfehler / Integrationsfehler |
| **Priorität** | 🟠 HOCH |
| **Belegsicherheit** | hoch |
| **Status** | Offen (abhängig von C-01) |
| **Datei/Pfad** | `NativeHooks/src/vulkan_layer/jimmy_vulkan_layer.cpp` Zeilen ~1287, ~1323 |
| **Beobachtung** | `SubmitFfxDispatch` setzt `dispatchDesc.motionVectors = {0}` (null resource) für beide FSR2 und FSR3 Dispatch. FSR 3 Frame Gen **erfordert** gültige Motion Vectors für temporale Stabilität. Ohne MV → Ghosting, Flickering, Verzerrungen. |
| **Ursache** | MV nicht verfügbar (siehe C-01). Code übergibt null statt Fehler zu melden oder Fallback zu deaktivieren. |
| **Auswirkung** | **FSR 3 Frame Gen produziert schwere Artefakte** (Ghosting, Flickering, "Wackeln"). FSR 2 Upscaling ohne FG funktioniert (MV optional für Quality). |
| **Nachweis** | Zeilen 1287, 1323: `dispatchDesc.motionVectors = {0}`; FFX SDK Doku: FSR3 FG requires motion vectors. |
| **Reproduktionsbedingungen** | FSR3 Mode + FrameGen=FSR3 im GameProfile, Game starten → Frame Gen Artefakte. |
| **Empfohlene Korrektur** | Abhängig von C-01: Wenn MV verfügbar → übergeben. Wenn nicht → **FSR3 Frame Gen deaktivieren** (auf `FrameGenMode.Off` fallen) statt Artefakte zu produzieren. In `UpscalingManager.Apply` bereits teilweise implementiert (RDNA1 Check), aber MV-Check fehlt. |
| **Betroffene Abhängigkeiten** | `SubmitFfxDispatch`, `UpscalingManager.Apply` (RDNA1 Check Zeile 165-168), GameProfile Config. |
| **Erforderliche Nachprüfung** | RDNA 2/3 GPU, FSR3 FG Mode testen, Artefakte vs. Deaktivierung vergleichen. |

---

### H-04: GPU Detection via WMI — Langsam, Unreliable, Locale-Sensitive

| Feld | Wert |
|------|------|
| **ID** | H-04 |
| **Titel** | GPU Detection via WMI — Langsam, Unreliable, Locale-Sensitive |
| **Kategorie** | Performance / Robustheit / Plattformabhängigkeit |
| **Priorität** | 🟠 HOCH |
| **Belegsicherheit** | hoch |
| **Status** | ✅ **Behoben** (08.12.2026) |
| **Datei/Pfad** | `Jim-m-my.Core/UpscalingManager.vb` (`DetectPrimaryGpu`) |
| **Beobachtung** | `ManagementObjectSearcher("SELECT Name, PNPDeviceID FROM Win32_VideoController")` — WMI ist langsam (100-500ms), kann Timeouten, erfordert Admin-Rechte für manche Properties, PNPDeviceID Parsing via Regex fehleranfällig. Falls WMI deaktiviert/korrupt → Fallback auf Namens-Heuristik (`RX 5300|5500|5600|5700`) ungenau. |
| **Ursache** | WMI als "Standard" Windows API gewählt ohne Alternativen. |
| **Auswirkung** | **Startverzögerung** (UI friert bei erster Erkennung), **Falsche GPU-Erkennung** (falscher XeSS Pfad XMX vs DP4a, falscher FSR3 FG Eligibility), **Crash bei WMI-Fehler** (Try-Catch fängt ab aber leeres GpuInfo zurück). |
| **Nachweis** | Code: `ManagementObjectSearcher` + Regex `VEN_1002&DEV_([0-9A-F]{4})`; WMI bekannte Probleme dokumentiert. Bessere Alternative: DXGI Adapter Enum (`IDXGIFactory1::EnumAdapters1` → `DXGI_ADAPTER_DESC1` mit `VendorId`/`DeviceId`). |
| **Durchgeführte Korrektur** | ✅ **IMPLEMENTIERT** (08.12.2026):
- DXGI Enum via P/Invoke (`CreateDXGIFactory1`, `EnumAdapters1`, `GetDesc1`, `Release`)
- `DXGI_ADAPTER_DESC1` Struct mit `VendorId`, `DeviceId`, `Flags`, `Description`
- Primär-Methode: DXGI Enum (schnell ~1-5ms, keine Admin-Rechte, zuverlässige PCI IDs)
- Discrete GPU Präferenz: Filtert Software-Adapters, bevorzugt Non-Intel/Non-Software
- RDNA-1 Erkennung direkt via `VendorId=0x1002` + `DeviceId` Range Check (0x7310-0x731F, 0x7340-0x7341, 0x7360-0x736F)
- Fallback: WMI bleibt als Fallback erhalten (falls DXGI fehlschlägt)
- Build: ✅ .NET 0W/0E (1 Warning BC42108 für `desc` Variable)
- Native Build & Deploy: ✅ Erfolgreich
- Layer Discovery: ✅ Funktional |
| **Betroffene Abhängigkeiten** | `UpscalingManager.DetectPrimaryGpu`, `Apply` (XeSS Pfad XMX/DP4a, FSR3 FG RDNA1 Check). |
| **Erforderliche Nachprüfung** | Auf Multi-GPU System testen (iGPU + dGPU), Erkennungsgenauigkeit vergleichen. |

---

### H-05: ServiceManager sc.exe Locale Dependency — Silent Failure

| Feld | Wert |
|------|------|
| **ID** | H-05 |
| **Titel** | ServiceManager sc.exe Locale Dependency — Silent Failure |
| **Kategorie** | Robustheit / Plattformabhängigkeit / Integration |
| **Priorität** | 🟠 HOCH |
| **Belegsicherheit** | hoch |
| **Status** | ✅ **Behoben** (11.12.2026, im Code verifiziert) |
| **Datei/Pfad** | `Jim-m-my.Core/Services.vb` (`SetServiceStartupAsync`, Zeilen 527-566) |
| **Beobachtung** | Der alte `sc.exe`-Aufruf ist vollständig entfernt. `SetServiceStartupAsync` nutzt WMI `Win32_Service.ChangeStartMode` (lokalisierungsunabhängig), validiert den Dienst gegen die bekannte Liste und protokolliert Fehler. `GetStatus`/`GetServiceStartup` nutzen `ServiceController` (StartType/Status). |
| **Ursache** | Ursprüngliche Annahme: `sc.exe`-ExitCode reicht; Lokalisierung nicht berücksichtigt. |
| **Auswirkung** | Kein Locale-abhängiges Silent Failure mehr im geprüften Code; Laufzeit unter Admin weiterhin ungetestet. |
| **Nachweis** | Code-Review 11.12.2026: WMI-Aufruf in `SetServiceStartupAsync`, Kommentar Zeile 526, keine `sc.exe`-Verwendung in `Services.vb` gefunden (Grep). |
| **Reproduktionsbedingungen** | Windows auf FR/ES/JP/etc. stellen, Service Startup ändern, Ergebnis prüfen. |
| **Empfohlene Korrektur** | WMI `Win32_Service.ChangeStartMode` oder `ServiceController.StartType` statt `sc.exe`. |
| **Durchgeführte Korrektur** | ✅ **IMPLEMENTIERT** (11.12.2026 verifiziert): WMI `ChangeStartMode` mit Dienst-Validierung und Fehler-Logging, kein `sc.exe` mehr. |
| **Betroffene Abhängigkeiten** | `ServiceManager.SetServiceStartupAsync`, `Optimize`, `Restore`, `RestoreServiceAsync`, GameProfile Service Overrides. |
| **Erforderliche Nachprüfung** | WMI-Änderung unter Admin auf DE/EN/FR Systemen testen (weiterhin offen). |

---

### H-06: UpscalingManager meldet Erfolg, obwohl Hook-Installation simuliert ist

| Feld | Wert |
|------|------|
| **ID** | H-06 |
| **Titel** | UpscalingManager meldet Erfolg, obwohl Hook-Installation simuliert ist |
| **Kategorie** | Logikfehler / Integrationsfehler / Falsche Erfolgsmeldung |
| **Priorität** | 🟠 HOCH |
| **Belegsicherheit** | hoch |
| **Status** | Offen |
| **Datei/Pfad** | `Jim-m-my.Core/UpscalingManager.vb` |
| **Fundstelle** | `HookVulkanLayer` Zeilen 525-548, `HookD3D11` Zeilen 551-571; Aufrufkette `Apply` → `HookSwapchain` |
| **Beobachtung** | Beide Hook-Methoden loggen nur „simulated (native layer DLL required for production)“ und geben `Success = True` zurück. `Apply` setzt danach den Status „Upscaling active“. Es wird kein Hook installiert. |
| **Ursache** | Platzhalter-Implementierung, deren Rückgabewert nicht von einer echten Installation abhängt. |
| **Auswirkung** | Der Benutzer erhält eine Erfolgsmeldung („Upscaling active“), obwohl weder Vulkan- noch D3D11-Hook aktiv sind. Die UI verschleiert dadurch den realen Zustand; Fehlersuche wird erschwert. |
| **Nachweis** | Direkter Code-Beleg: `Return HookResult` mit `Success = True` in beiden Stub-Methoden; Log-Text „simulated“. |
| **Reproduktionsbedingungen** | Upscaling in der UI aktivieren (beliebiger Modus) → Erfolgsmeldung ohne installierten Hook. |
| **Empfohlene Korrektur** | Bis zur echten Implementierung `Success = False` und einen klaren Hinweis zurückgeben („Hook-Installation nicht implementiert“) oder den Aufruf entfernen und den Status entsprechend setzen. Keine simulierte Erfolgsmeldung. |
| **Betroffene Abhängigkeiten** | `Apply`, `HookSwapchain`, UI-Statusanzeige, GameProfile-Apply. |
| **Erforderliche Nachprüfung** | Nach Änderung: UI-Status bei fehlendem natives Layer prüfen; später echter Hook-Test. |

---

## MITTEL BEFUNDE

### M-01: Vulkan Layer Manifest api_version Veraltet

| Feld | Wert |
|------|------|
| **ID** | M-01 |
| **Titel** | Vulkan Layer Manifest api_version Veraltet |
| **Kategorie** | Konfiguration / Kompatibilität |
| **Priorität** | 🟡 MITTEL |
| **Belegsicherheit** | hoch |
| **Status** | ✅ **Behoben** (11.12.2026, im Code verifiziert) |
| **Datei/Pfad** | `NativeHooks/layer_manifest.json.in`, `NativeHooks/CMakeLists.txt` |
| **Beobachtung** | `"api_version": "1.4.0"` hardcoded. Vulkan Loader erwartet Versionsstring kompatibel zu `VK_API_VERSION_1_3` (1.3.x) oder `VK_API_VERSION_1_4`. Hardcoded String wird nicht bei SDK-Update mitgezogen. |
| **Ursache** | Manifest Template nicht parametrisiert. |
| **Auswirkung** | **Loader Warnung** oder **Layer-Ablehnung** bei zukünftigen Vulkan SDK Versionen. Aktuell funktioniert es (Loader toleriert), aber technisch inkorrekt. |
| **Nachweis** | Vulkan Layer Spec: `api_version` sollte `VK_API_VERSION_1_3` (als String "1.3.0") oder `VK_API_VERSION_1_4` sein. CMakeLists.txt nutzt Vulkan 1.4.363.1. |
| **Empfohlene Korrektur** | In `CMakeLists.txt`: `configure_file(layer_manifest.json.in ... @VULKAN_API_VERSION@)` mit `set(VULKAN_API_VERSION "1.3.0")` oder aus `VULKAN_HEADER_VERSION` ableiten. |
| **Durchgeführte Korrektur** | ✅ `CMakeLists.txt` leitet `VULKAN_API_VERSION` aus `Vulkan_VERSION` ab und ersetzt `@VULKAN_API_VERSION@` im Manifest (verifiziert 11.12.2026). |
| **Betroffene Abhängigkeiten** | `layer_manifest.json.in`, `CMakeLists.txt`, Deploy. |

---

### M-02: XeSS Quality Mapping Inkonsistenz

| Feld | Wert |
|------|------|
| **ID** | M-02 |
| **Titel** | XeSS Quality Mapping Inkonsistenz |
| **Kategorie** | Logikfehler / Dateninkonsistenz |
| **Priorität** | 🟡 MITTEL |
| **Belegsicherheit** | mittel |
| **Status** | Offen |
| **Datei/Pfad** | `Jim-m-my.Core/Models.vb` (`UpscaleQuality` Enum Zeilen 388-399) vs `NativeInterop.vb` (`XessQualityMode` Enum Zeilen 467-474) |
| **Beobachtung** | `UpscaleQuality`: `UltraQuality=0, Quality=1, Balanced=2, Performance=3, UltraPerformance=4`. `XessQualityMode`: `UltraQuality=0, Quality=1, Balanced=2, Performance=3, UltraPerformance=4, Automatic=5`. Mapping in `UpscalingManager.CreateContexts` Zeile 422: `CType(config.Quality, NativeInterop.XessQualityMode)` — **funktioniert aktuell** da Werte identisch, aber `Automatic=5` in NativeInterop ungenutzt. Bei Enum-Änderung bricht Mapping stillschweigend. |
| **Ursache** | Zwei separate Enum-Definitionen ohne Single Source of Truth. |
| **Auswirkung** | **Stillschweigender Bug** bei Enum-Änderung. `Automatic` Mode ungenutzt. |
| **Empfohlene Korrektur** | Shared Enum Definition (z.B. in `Models.vb`) oder `Static Assert` / Unit Test der Werte-Equivalenz. `Automatic` in Managed Enum hinzufügen oder entfernen. |

---

### M-03: FFX Resource Handle 32-bit Split — Kollision möglich

| Feld | Wert |
|------|------|
| **ID** | M-03 |
| **Titel** | FFX Resource Handle 32-bit Split — Kollision möglich |
| **Kategorie** | Design / Skalierbarkeit |
| **Priorität** | 🟡 MITTEL |
| **Belegsicherheit** | mittel |
| **Status** | Offen |
| **Datei/Pfad** | `NativeHooks/src/vulkan_layer/jimmy_vulkan_layer.cpp` Zeilen 1932-1934, 1319-1321, 1944-1945 |
| **Beobachtung** | `FfxResource.Handle` nutzt `internalIndex` (low 32 bit) + `heapIndex` (high 32 bit) als 64-bit ID Split. `nextResourceId` ist `uint64_t` aber Split limitiert effektiv auf 2^32 Resources pro Heap. Bei extrem lang laufenden Sessions mit vielen Resource-Creates (pro Frame neue Resources in `SubmitFfxDispatch`) → Wraparound / Kollision nach ~4 Mrd Resources. |
| **Ursache** | FFX SDK Interface Design (legacy 32-bit Handle) nachgebildet ohne 64-bit Native Handle. |
| **Auswirkung** | **Theoretische Kollision** nach sehr langer Laufzeit. Praktisch unwahrscheinlich aber Design-Schwäche. |
| **Empfohlene Korrektur** | `FfxResource` als einzelnes `uint64_t` Handle führen (FFX SDK erlaubt opaque 64-bit), oder `std::atomic<uint64_t>` für `nextResourceId` ohne Split. |

---

### M-04: Config Sync IPC/File Race Condition

| Feld | Wert |
|------|------|
| **ID** | M-04 |
| **Titel** | Config Sync IPC/File Race Condition |
| **Kategorie** | Integrationsfehler / Concurrency |
| **Priorität** | 🟡 MITTEL |
| **Belegsicherheit** | mittel |
| **Status** | Offen |
| **Datei/Pfad** | `Jim-m-my.Core/UpscalingManager.vb` Zeilen 131-140 (`UpdateConfig`) |
| **Beobachtung** | `UpdateConfig` → `SaveConfig()` (File Write) + `NativeIpcClient.TrySendConfig()` (IPC Send). Keine Synchronisation: Hook könnte Config lesen **während** File Write unvollständig ist, oder IPC vor File Write ankommen. |
| **Ursache** | Fire-and-Forget IPC + File Write ohne Sequenzierung. |
| **Auswirkung** | **Stale Config** im Hook möglich (alter Wert aus File, neuer via IPC oder umgekehrt). |
| **Empfohlene Korrektur** | File-System-Watcher im Native Layer für Config-Datei ODER Named-Pipe Ack/Response für Config-Reload. Einfacher: `SaveConfig()` → `Flush()` → `TrySendConfig()` mit kurzer Wartezeit, oder Atomic Write (Temp-Datei + Rename). |

---

### M-05: CMake Hardcoded Vulkan SDK Path

| Feld | Wert |
|------|------|
| **ID** | M-05 |
| **Titel** | CMake Hardcoded Vulkan SDK Path |
| **Kategorie** | Build / Portabilität |
| **Priorität** | 🟡 MITTEL |
| **Belegsicherheit** | hoch |
| **Status** | ✅ **Behoben** (11.12.2026, im Code verifiziert) |
| **Datei/Pfad** | `NativeHooks/CMakeLists.txt` |
| **Beobachtung** | Der hardcoded Pfad `C:/VulkanSDK/1.4.363.1/Lib` ist entfernt. `CMakeLists.txt` nutzt `find_package(Vulkan REQUIRED)`; SDK-/Abhängigkeitspfade werden über `third_party/` und Umgebungsvariablen aufgelöst. |
| **Ursache** | Früherer Quick-Fix für lokale Build-Probleme. |
| **Auswirkung** | Build ist nicht mehr an eine bestimmte SDK-Installation gebunden; portabel innerhalb der dokumentierten Voraussetzungen. |
| **Nachweis** | Code-Review 11.12.2026 (CMakeLists gelesen); Release-Build mit `cmake --build build --config Release` erfolgreich. |
| **Empfohlene Korrektur** | `find_library` ohne `NO_DEFAULT_PATH` und ohne hardcoded Pfad. `VULKAN_SDK` Env-Var nutzen. `find_package(Vulkan REQUIRED)` moderner CMake Way. |

---

### M-06: D3D11-Hook — unvollständiger Rollback bei partiellem Installationsfehler

| Feld | Wert |
|------|------|
| **ID** | M-06 |
| **Titel** | D3D11-Hook — unvollständiger Rollback bei partiellem Installationsfehler |
| **Kategorie** | Programmierfehler / Ressourcenverwaltung |
| **Priorität** | 🟡 MITTEL |
| **Belegsicherheit** | hoch |
| **Status** | Offen |
| **Datei/Pfad** | `NativeHooks/src/d3d11_hook/d3d11_hook.cpp` (`InstallHooks`) |
| **Beobachtung** | Schlägt `MH_CreateHook`/`MH_EnableHook` für einen der drei Hooks fehl, werden bereits erstellte/aktivierte Hooks nicht zurückgerollt; `g_hooked` bleibt `false`. Ein erneuter Installationsversuch kann Hooks duplizieren, `UninstallHooks` räumt wegen `g_hooked == false` nicht auf. |
| **Ursache** | Fehlerpfad ohne Cleanup-Sprungmarke. |
| **Auswirkung** | Prozess kann mit teilweise installierten Hooks verbleiben; wiederholte Aktivierung verschlechtert den Zustand. |
| **Nachweis** | Code-Review: Ressourcen-/Hook-Erstellung und `g_hooked`-Setzung sind nicht durch einen gemeinsamen Cleanup-Pfad gesichert. |
| **Empfohlene Korrektur** | Rollback-Label: bei jedem Fehler bereits erstellte Hooks via `MH_RemoveHook` entfernen, `MH_Uninitialize` nur wenn initialisiert; `g_hooked` erst nach vollständigem Erfolg setzen. |
| **Betroffene Abhängigkeiten** | `JimmyInstallD3D11Hook`, `UninstallHooks`, Smoketest. |
| **Erforderliche Nachprüfung** | Fehlerfall künstlich erzwingen (z. B. ungültige Zieladresse), Zustand prüfen; erneuter Install/Uninstall. |

---

### M-07: Native Config-Parser verliert `swapchainFormat` und `xeSSRequireGameMV`

| Feld | Wert |
|------|------|
| **ID** | M-07 |
| **Titel** | Native Config-Parser verliert `swapchainFormat` und `xeSSRequireGameMV` |
| **Kategorie** | Integrationsfehler / Datenkonsistenz |
| **Priorität** | 🟡 MITTEL |
| **Belegsicherheit** | hoch |
| **Status** | Offen |
| **Datei/Pfad** | `NativeHooks/src/common/config_parser.cpp` |
| **Fundstelle** | `LoadConfigFromFile`, `SaveConfigToFile` |
| **Beobachtung** | Beide Funktionen behandeln nur `mode`, `frameGen`, `quality`, `sharpness`, `enableHDR`, `customResolutionScale`. Die in `jimmy_common.h`, IPC und im Managed-Modell vorhandenen Felder `swapchainFormat` und `xeSSRequireGameMV` fehlen, sodass ein Datei-Roundtrip sie verliert. |
| **Ursache** | Felder wurden später ergänzt, Parser nicht mitgezogen. |
| **Auswirkung** | Nach Neustart/Hook-Start können Format- und XeSS-Game-MV-Einstellungen auf Defaults zurückfallen, obwohl die UI sie gespeichert hat; inkonsistent zu IPC. |
| **Nachweis** | Code-Review; `jimmy_config_selftest.exe` deckt nur die vorhandenen Felder ab und schlägt daher nicht an. |
| **Empfohlene Korrektur** | Beide Felder in Load/Save ergänzen; Selftest um Roundtrip dieser Felder erweitern. |
| **Betroffene Abhängigkeiten** | `UpscaleConfig` (native/managed), IPC, `upscale_config.json`, `jimmy_config_selftest`. |
| **Erforderliche Nachprüfung** | Selftest erweitern und ausführen; Datei-Roundtrip prüfen. |

---

### M-08: IPC-Server — blockierende Pipe ohne Timeout, Stop-Race

| Feld | Wert |
|------|------|
| **ID** | M-08 |
| **Titel** | IPC-Server — blockierende Pipe ohne Timeout, Stop-Race |
| **Kategorie** | Threading / Robustheit / Integrationsfehler |
| **Priorität** | 🟡 MITTEL |
| **Belegsicherheit** | mittel |
| **Status** | Offen |
| **Datei/Pfad** | `NativeHooks/src/common/ipc_named_pipe.cpp` |
| **Beobachtung** | Der Server läuft single-threaded mit blockierendem `ConnectNamedPipe`/`ReadFile`/`WriteFile` (trotz `FILE_FLAG_OVERLAPPED`), ohne Lese-Timeout. `Stop()` verbindet sich als Dummy, wartet 5 s und schließt dann das Handle, während der Thread noch blockiert sein kann. Ein Client, der verbindet aber nichts sendet, blockiert den einzigen Server-Thread. |
| **Ursache** | Synchrone Pipe-API in einem Thread; Overlapped-Flag ohne echte asynchrone Verarbeitung. |
| **Auswirkung** | Config-Updates können ausbleiben/hängen; Stop kann Ressourcen freigeben, die der Thread noch nutzt. |
| **Nachweis** | Code-Review der Server-Schleife und `Stop()`. |
| **Empfohlene Korrektur** | Timeout bei `ReadFile` (z. B. `SetNamedPipeHandleState`/Overlapped + `WaitForSingleObject`), pro Verbindung sauberer Abbau; Stop erst nach beendetem Thread. |
| **Betroffene Abhängigkeiten** | Vulkan Layer/D3D11 Hook Config-Push, `jimmy_d3d11_hook_smoketest`. |
| **Erforderliche Nachprüfung** | Client simulieren, der verbindet und nicht sendet; Stop/Neustart prüfen. |

---

### M-09: Managed IPC-Client — blockierendes Lesen ohne Timeout im UI-Pfad

| Feld | Wert |
|------|------|
| **ID** | M-09 |
| **Titel** | Managed IPC-Client — blockierendes Lesen ohne Timeout im UI-Pfad |
| **Kategorie** | Stabilität / UI-Responsiveness |
| **Priorität** | 🟡 MITTEL |
| **Belegsicherheit** | mittel |
| **Status** | Offen |
| **Datei/Pfad** | `Jim-m-my.Core/NativeIpcClient.vb` |
| **Fundstelle** | `TrySendConfig` (Pipe-Read der 104-Byte-Antwort) |
| **Beobachtung** | Nach dem Schreiben wartet der Client mit `ReadExactly` blockierend auf eine Antwort, ohne Timeout. Aufruf erfolgt im Apply-/Update-Pfad; hängt der Hook-Server, blockiert der aufrufende Thread (UI). Ein leerer Catch wandelt den Fehler in `False`, ohne Diagnose. |
| **Ursache** | Synchrone Pipe-API ohne Lesetimeout. |
| **Auswirkung** | UI-Freeze möglich, wenn der native Server nicht antwortet (siehe M-08). |
| **Nachweis** | Code-Review. |
| **Empfohlene Korrektur** | `ReadAsync`/CancellationToken mit Timeout oder `WaitForPipeDrain`-freie, überlappende Implementierung; Fehler loggen. |
| **Betroffene Abhängigkeiten** | `UpscalingManager.UpdateConfig`, `Apply`, UI-Thread. |
| **Erforderliche Nachprüfung** | Server gezielt anhalten, UI-Verhalten messen. |

---

### M-10: ZeroHookLauncher — Stdout/Stderr-Lesereihenfolge und ignorierter Timeout

| Feld | Wert |
|------|------|
| **ID** | M-10 |
| **Titel** | ZeroHookLauncher — Stdout/Stderr-Lesereihenfolge und ignorierter Timeout |
| **Kategorie** | Programmierfehler / Prozessintegration |
| **Priorität** | 🟡 MITTEL |
| **Belegsicherheit** | hoch |
| **Status** | Offen |
| **Datei/Pfad** | `Jim-m-my.ZeroHookLauncher/ZeroHookLauncher.cs` |
| **Fundstelle** | `RunZeroHook`, Zeilen ~217-234 |
| **Beobachtung** | `StandardOutput.ReadToEnd()` wird vor `StandardError.ReadToEnd()` und vor `WaitForExit` gelesen. Füllt der Kindprozess den Stderr-Puffer, blockieren beide Seiten (klassischer Pipe-Deadlock). `WaitForExit(300000)`-Rückgabewert wird ignoriert; danach wird `ExitCode` gelesen, was bei noch laufendem Prozess wirft. |
| **Ursache** | Synchrone sequentielle Stream-Lesung. |
| **Auswirkung** | Launcher kann dauerhaft hängen; Fehler wird u. U. nicht sauber gemeldet. |
| **Nachweis** | Code-Review. |
| **Empfohlene Korrektur** | `OutputDataReceived`/`ErrorDataReceived` mit `BeginOutputReadLine`/`BeginErrorReadLine` oder beide Streams asynchron lesen; `WaitForExit`-Ergebnis prüfen und Prozess bei Timeout beenden. |
| **Betroffene Abhängigkeiten** | ZeroHook-Ausführung, UI-Aufruf, Logging. |
| **Erforderliche Nachprüfung** | Skript mit viel Stderr-Ausgabe ausführen; Timeout-Fall simulieren. |

---

### M-11: IPC-Nachricht überträgt uninitialisierte Padding-Bytes

| Feld | Wert |
|------|------|
| **ID** | M-11 |
| **Titel** | IPC-Nachricht überträgt uninitialisierte Padding-Bytes |
| **Kategorie** | Sicherheit / Datenhygiene |
| **Priorität** | 🟡 MITTEL |
| **Belegsicherheit** | hoch |
| **Status** | Offen |
| **Datei/Pfad** | `NativeHooks/include/jimmy_common.h`, `NativeHooks/src/common/ipc_named_pipe.cpp` |
| **Fundstelle** | `IPCMessage::padding[64]`; stack-instanziierte `IPCMessage` in `SendConfig`/`ProcessClient` |
| **Beobachtung** | Das Padding-Array wird im Default-Konstruktor nicht genullt; Stack-Instanzen senden daher uninitialisierte Bytes über die Named Pipe. |
| **Ursache** | Kein `memset`/Zero-Initialisierung des Structs. |
| **Auswirkung** | Informationsleck aus Prozessspeicher (gering), nicht deterministische Nachrichten; für Debugging verwirrend. |
| **Nachweis** | Code-Review. |
| **Empfohlene Korrektur** | `char padding[64] = {};` oder `IPCMessage msg{};` an allen Instanziierungsstellen. |
| **Betroffene Abhängigkeiten** | IPC-Client/Server, Managed-Pipe-Puffer. |
| **Erforderliche Nachprüfung** | Bytes der Nachricht auf Nullpadding prüfen. |

---

## NIEDRIGE BEFUNDE

### L-01: Shader Compile Validation Fehlt

| Feld | Wert |
|------|------|
| **ID** | L-01 |
| **Titel** | Shader Compile Validation Fehlt |
| **Kategorie** | Build / Quality Assurance |
| **Priorität** | 🟢 NIEDRIG |
| **Belegsicherheit** | hoch |
| **Status** | Offen |
| **Datei/Pfad** | `NativeHooks/CMakeLists.txt` Funktion `add_shader_spirv` Zeilen 172-197 |
| **Beobachtung** | `glslangValidator` Exit-Code wird nicht geprüft (Custom Command prüft nicht `RESULT_VARIABLE`). SPIR-V Validation (`spirv-val`) nicht integriert. Fehlende Shader werden stillschweigend übersprungen (`message(WARNING ...)`). |
| **Auswirkung** | **Defekte Shader** werden nicht erkannt → Runtime Crash oder Black Screen. |
| **Empfohlene Korrektur** | `add_custom_command` mit `RESULT_VARIABLE` + `if(RESULT)` Error. `spirv-val` als zusätzlicher Step integrieren. |

---

### L-02: Dead Code — XessGetOptimalResolutionDelegate

| Feld | Wert |
|------|------|
| **ID** | L-02 |
| **Titel** | Dead Code — XessGetOptimalResolutionDelegate |
| **Kategorie** | Code Hygiene / Dead Code |
| **Priorität** | 🟢 NIEDRIG |
| **Belegsicherheit** | hoch |
| **Status** | Offen |
| **Datei/Pfad** | `Jim-m-my.Core/NativeInterop.vb` Zeile 558-562 |
| **Beobachtung** | `Public Delegate Function XessGetOptimalResolutionDelegate(...)` definiert aber **niemals aufgerufen** oder per `GetProc` gebunden. |
| **Empfohlene Korrektur** | Entfernen oder kommentieren mit TODO. |

---

### L-03: Magic Numbers — Hardcoded Default Resolution

| Feld | Wert |
|------|------|
| **ID** | L-03 |
| **Titel** | Magic Numbers — Hardcoded Default Resolution |
| **Kategorie** | Code Hygiene / Wartbarkeit |
| **Priorität** | 🟢 NIEDRIG |
| **Belegsicherheit** | hoch |
| **Status** | Offen |
| **Datei/Pfad** | `Jim-m-my.Core/UpscalingManager.vb` Zeilen 344-347 (`renderWidth=1920`, `renderHeight=1080`) |
| **Beobachtung** | Default Render/Display Resolution hardcoded auf 1920x1080. Echte Swapchain-Größe nicht abgefragt (TODO Kommentar Zeile 349). |
| **Auswirkung** | Falsche Context-Größen bei nicht-1080p Spielen bis Config Push oder IPC Update greift. |
| **Empfohlene Korrektur** | Swapchain-Größe über Native Layer IPC durchreichen, oder `GetClientRect` / `DXGI_SWAP_CHAIN_DESC1` abfragen. |

---

### L-04: Logging Inconsistency — Drei Systeme Parallel

| Feld | Wert |
|------|------|
| **ID** | L-04 |
| **Titel** | Logging Inconsistency — Drei Systeme Parallel |
| **Kategorie** | Wartbarkeit / Observability |
| **Priorität** | 🟢 NIEDRIG |
| **Belegsicherheit** | hoch |
| **Status** | Offen |
| **Datei/Pfad** | Projektweit: `jimmy::LogMessage` (Native), `Console.WriteLine` / `Debug.WriteLine` (Managed), `Write-Host` / `Write-Error` (PowerShell) |
| **Beobachtung** | Drei komplett getrennte Logging-Systeme mit unterschiedlichen Levels, Formaten, Ausgaben. Keine zentrale Korrelation (Trace-ID, Timestamp-Sync). |
| **Empfohlene Korrektur** | Einheitliches Logging-Interface (z.B. `ILogger` in Managed, Callback in Native, PS Host UI), strukturiert (JSON), korrelierbar. |

---

### L-05: UpscalingManager — Dispose-/Config-Hygiene

| Feld | Wert |
|------|------|
| **ID** | L-05 |
| **Titel** | UpscalingManager — Dispose-/Config-Hygiene |
| **Kategorie** | Ressourcenverwaltung / Robustheit |
| **Priorität** | 🟢 NIEDRIG |
| **Belegsicherheit** | hoch |
| **Status** | Offen |
| **Datei/Pfad** | `Jim-m-my.Core/UpscalingManager.vb` |
| **Beobachtung** | `Dispose` ruft `Remove()` und `FreeLibrary` auf, ohne die Handles danach zu nullen (Double-Dispose-Risiko). `LoadConfig` fängt alle Fehler still ab und liefert Defaults; `SaveConfig` schreibt nicht atomar. Der Delegat `XessGetInputResolution` wird gebunden, aber nie aufgerufen (L-02-Teil). |
| **Auswirkung** | Begrenzt: doppeltes Dispose kann ungültige Handles freigeben; stille Config-Fehler erschweren Diagnose. |
| **Nachweis** | Code-Review. |
| **Empfohlene Korrektur** | Handles nach Freigabe auf `IntPtr.Zero` setzen; Config-Lesefehler loggen; atomares Schreiben (Temp + Rename); ungenutzten Delegaten entfernen. |
| **Erforderliche Nachprüfung** | Dispose zweimal aufrufen; defekte Config-Datei testen. |

---

### L-06: ChangeLogManager — stilles Laden, ungeschütztes Speichern

| Feld | Wert |
|------|------|
| **ID** | L-06 |
| **Titel** | ChangeLogManager — stilles Laden, ungeschütztes Speichern |
| **Kategorie** | Fehlerbehandlung / Datenintegrität |
| **Priorität** | 🟢 NIEDRIG |
| **Belegsicherheit** | hoch |
| **Status** | Offen |
| **Datei/Pfad** | `Jim-m-my.Core/Services.vb` (`ChangeLogManager`) |
| **Beobachtung** | `LoadLog` besitzt einen leeren Catch (defekte `changelog.json` wird still verworfen). `SaveLog` schreibt nicht atomar und ohne Try/Catch; IO-Fehler propagieren in den Aufrufer. |
| **Auswirkung** | Verlorene Änderungshistorie ohne Hinweis; ein IO-Fehler kann den Boost-Ablauf stören. |
| **Nachweis** | Code-Review (Zeilen ~1985-1999). |
| **Empfohlene Korrektur** | Ladefehler loggen; atomar schreiben; Fehler abfangen und loggen. |
| **Erforderliche Nachprüfung** | Defekte/gesperrte Datei testen. |

---

## HINWEISE (Plausibel, Nicht Verifiziert)

### HW-01: In-Game XeSS/FSR Quality Nicht Verifiziert

| Feld | Wert |
|------|------|
| **ID** | HW-01 |
| **Titel** | In-Game XeSS/FSR Quality Nicht Verifiziert |
| **Kategorie** | Funktionstest / Verifikation |
| **Priorität** | 🔵 HINWEIS |
| **Belegsicherheit** | niedrig |
| **Status** | Nicht verifizierbar |
| **Begründung** | Kein Vulkan-Game, keine RDNA 2/3 Hardware, kein HDR-Display für Test verfügbar. Build + Deploy + Layer Discovery erfolgreich, aber **kein Real-World Test**. |
| **Fehlende Voraussetzung** | Vulkan Game (Doom Eternal, Valheim, etc.), RDNA 2/3 GPU, HDR Display, Admin-Shell für Elevated Tests. |
| **Auswirkung** | **Unbekannt** ob SDK-Pfade (XeSS, FSR2/3) visuell korrekte Ergebnisse liefern. Custom Shader Path funktioniert synthetisch. |

---

### HW-02: FSR 3 Frame Gen Optical Flow Nicht Getestet

| Feld | Wert |
|------|------|
| **ID** | HW-02 |
| **Titel** | FSR 3 Frame Gen Optical Flow Nicht Getestet |
| **Kategorie** | Funktionstest / Hardware |
| **Priorität** | 🔵 HINWEIS |
| **Belegsicherheit** | niedrig |
| **Status** | Nicht verifizierbar |
| **Begründung** | Keine RDNA 2/3 GPU (RX 6000/7000 Series) verfügbar. Optical Flow Hardware-Beschleunigung nicht testbar. RDNA 1 Fallback (Software) Code implementiert aber ungetestet. |
| **Fehlende Voraussetzung** | RX 6000/7000 Series GPU. |

---

### HW-03: ZeroHook ACL Blocking Real-World Nicht Getestet

| Feld | Wert |
|------|------|
| **ID** | HW-03 |
| **Titel** | ZeroHook ACL Blocking Real-World Nicht Getestet |
| **Kategorie** | Funktionstest / Security / UAC |
| **Priorität** | 🔵 HINWEIS |
| **Belegsicherheit** | niedrig |
| **Status** | Nicht verifizierbar |
| **Begründung** | Kein Admin-Shell für Elevated Test. Code-Logik (ERR-001 Fix) implementiert, aber **nicht laufzeitgetestet** mit echten Overlay DLLs (Steam, Discord, etc.). UAC/Integrity Level Edge Cases ungetestet. |
| **Fehlende Voraussetzung** | Admin PowerShell, Steam/Discord/Overlay Apps laufen. |

---

### HW-04: D3D11 Hook Present-Interception Nicht In Game Getestet

| Feld | Wert |
|------|------|
| **ID** | HW-04 |
| **Titel** | D3D11 Hook Present-Interception Nicht In Game Getestet |
| **Kategorie** | Funktionstest / Integration |
| **Priorität** | 🔵 HINWEIS |
| **Belegsicherheit** | niedrig |
| **Status** | Nicht verifizierbar |
| **Begründung** | `jimmy_d3d11_hook_smoketest.exe` testet nur Load/Unload + Hook Install/Remove. **Kein D3D11 Game Test** (Present-Hook Interception, Upscaling Dispatch). |
| **Fehlende Voraussetzung** | D3D11 Game (ältere Titel, z.B. Skyrim, Witcher 3 DX11 Mode), Admin für Injection. |

---

### HW-05: Multi-GPU / Multi-Monitor Support Ungetestet

| Feld | Wert |
|------|------|
| **ID** | HW-05 |
| **Titel** | Multi-GPU / Multi-Monitor Support Ungetestet |
| **Kategorie** | Funktionstest / Hardware |
| **Priorität** | 🔵 HINWEIS |
| **Belegsicherheit** | niedrig |
| **Status** | Nicht verifizierbar |
| **Begründung** | Keine Multi-GPU (iGPU + dGPU) oder Multi-Monitor Hardware. GPU Detection (WMI) liefert erstes Device — bei Hybrid-Grafik (Optimus) evtl. falsche GPU. Vulkan Layer `g_physicalDevice` Global — bei Multi-Device undefiniert. |
| **Fehlende Voraussetzung** | Laptop mit iGPU + dGPU (Optimus), Desktop mit 2+ GPUs, Multi-Monitor Setup. |

---

### N-01: Boost-ChangeLog protokolliert Erfolg als `Success=false`

| Feld | Wert |
|------|------|
| **ID** | N-01 |
| **Titel** | Boost-ChangeLog protokolliert Erfolg als `Success=false` |
| **Kategorie** | Logging / Diagnose |
| **Priorität** | 🔵 HINWEIS |
| **Belegsicherheit** | hoch |
| **Status** | Offen |
| **Datei/Pfad** | `Jim-m-my.UI/MainForm.vb` (`RunBoostAsync`, Zeilen ~535-633) |
| **Beobachtung** | Die `ChangeLogEntry`-Objekte für ZeroHook/Services/Registry/PowerPlan/Timer/RGB werden ohne Zuweisung von `.Success` erzeugt; der Default ist `False`. Auch erfolgreiche Aktionen erscheinen daher als `Success=false` im ChangeLog. |
| **Ursache** | Erfolgswert wird nicht aus den Modulergebnissen übernommen. |
| **Auswirkung** | Kein Funktionsfehler, aber irreführende Diagnose/Undo-Historie; könnte als Fehlschlag interpretiert werden. |
| **Nachweis** | Code-Review; `changelog.json` nach Testlauf enthält nur `Success=false`-Einträge für globale Boost-Aktionen. |
| **Empfohlene Korrektur** | `.Success = result.Success` (bzw. modulabhängiges Ergebnis) beim Erzeugen setzen. |
| **Erforderliche Nachprüfung** | Boost ausführen, `changelog.json` prüfen. |

---

## NEU IMPLEMENTIERTE FEATURES (12.12.2026)

### F-01: LowBudgetScaling Erweiterung — Magpie Shader + CAS Post-Sharpen

| Feld | Wert |
|------|------|
| **ID** | F-01 |
| **Titel** | LowBudgetScaling: Magpie Shader (FSRCNNX, Anime4K, RAVU, xBRZ) + CAS Post-Sharpen |
| **Kategorie** | Feature / Erweiterung |
| **Priorität** | 🟢 NIEDRIG (Feature-Complete) |
| **Belegsicherheit** | hoch |
| **Status** | ✅ **Implementiert & Build-verifiziert** |
| **Datei/Pfad** | `Models.vb`, `ModuleGameProfileManager.vb`, `upscaling_dispatch_d3d11.cpp`, `d3d11_hook.cpp`, `jimmy_common.h` |
| **Beobachtung** | LowBudgetScaling (Desktop Duplication Capture + Overlay) unterstützt jetzt 10+ Scaler (FSR1, Integer, Bilinear, Sharp Bilinear, Lanczos3, FSRCNNX, Anime4K, RAVU, xBRZ, CAS) und optionalen CAS Post-Sharpen (AMD FidelityFX CAS Port). D3D11 Hook führt CAS Compute Shader als Post-Process in Present/Present1 aus. |
| **Ursache** | Nutzer-Request: Magpie Shader-Bibliothek für LowBudgetScaling nutzbar machen. |
| **Auswirkung** | Mehr Upscaling-Optionen für Windowed/Borderless Games ohne Hooks. CAS schärft jedes D3D11-Present-Output. |
| **Nachweis** | Build 0W/0E (.NET + Native D3D11). CAS Shader portiert von AMD FFX CAS / Magpie HLSL. UI-Checkboxes für Exklusivität implementiert. |
| **Empfohlene Korrektur** | Keine — Feature complete. In-Game-Test mit D3D11 Titel für CAS Quality offen. |

---

### F-02: Exklusive Upscaler-Auswahl + ActiveUpscaler Enum

| Feld | Wert |
|------|------|
| **ID** | F-02 |
| **Titel** | Exklusive Upscaler-Checkboxes + ActiveUpscaler Persistenz |
| **Kategorie** | Feature / UX / Bugfix |
| **Priorität** | 🟢 NIEDRIG (Feature-Complete) |
| **Belegsicherheit** | hoch |
| **Status** | ✅ **Implementiert & Build-verifiziert** |
| **Datei/Pfad** | `Models.vb` (`ActiveUpscaler` Enum), `ModuleGameProfileManager.vb` (`UpscalerExclusiveCheck`, `GetProfile`, `LoadProfile`) |
| **Beobachtung** | Zuvor konnten Magpie/OptiScaler/DLSS/LowBudgetScaling gleichzeitig "Enabled" sein — letzter setzte `UpscaleConfig.Mode` und überschrieb andere. Jetzt: Radio-Button-ähnliches Verhalten via Checkboxes (`UpscalerExclusiveCheck`), nur aktiver Upscaler wird gespeichert/angewendet. `ActiveUpscaler` Enum (None, NativeVulkanLayer, Magpie, OptiScaler, DLSS, LowBudgetScaling) in JSON persistiert. |
| **Ursache** | Profil-Editor speicherte alle Enabled-Flags, `GetProfile` verarbeitete sie nacheinander. |
| **Auswirkung** | Keine Überschneidung/Überschreibung mehr. Profil lädt korrekten Tab. |
| **Nachweis** | Code-Review: `GetProfile` prüft `Enabled.Checked` und setzt nur diesen in `UpscaleConfig.Mode`; `LoadProfile` setzt nur `ActiveUpscaler`-Checkbox. Build 0W/0E. |

---

### F-03: OptiScaler DLSS Mapping Bug — Falsches XeSS Mapping behoben

| Feld | Wert |
|------|------|
| **ID** | F-03 |
| **Titel** | MapOptiMode: "dlss" → UpscaleMode.XeSS war falsch, korrigiert auf FSR2 |
| **Kategorie** | Bugfix / Logikfehler |
| **Priorität** | 🟠 HOCH (war kritisch für AMD-Nutzer) |
| **Belegsicherheit** | hoch |
| **Status** | ✅ **Behoben 12.12.2026** |
| **Datei/Pfad** | `ModuleGameProfileManager.vb` (`MapOptiMode`, Zeile ~1626) |
| **Beobachtung** | `MapOptiMode("dlss")` gab `UpscaleMode.XeSS` zurück → Vulkan-Layer startete XeSS-Pfad (Intel) statt FSR/FFX (AMD) bei OptiScaler DLSS-Auswahl. |
| **Ursache** | Falsches Mapping in `MapOptiMode` Switch-Case. |
| **Auswirkung** | AMD RX 6650 XT bekam XeSS-Pfad (Intel XMX/DP4a) statt FSR2/3. Jetzt: DLSS via OptiScaler → FSR2 (Native Vulkan Layer FFX). |
| **Nachweis** | Code-Review: Case "dlss" → `UpscaleMode.FSR2`. Build 0W/0E. |

---

### F-04: MainForm Partial Class Fix — Designer Merge

| Feld | Wert |
|------|------|
| **ID** | F-04 |
| **Titel** | MainForm.vb nicht Partial — Designer Controls/Events nicht gefunden |
| **Kategorie** | Build / WinForms Designer |
| **Priorität** | 🟢 NIEDRIG (Build-Blocker behoben) |
| **Belegsicherheit** | hoch |
| **Status** | ✅ **Behoben 12.12.2026** |
| **Datei/Pfad** | `Jim-m-my.UI/MainForm.vb` (Zeile 15: `Partial Public Class MainForm`) |
| **Beobachtung** | `MainForm.Designer.vb` war `Partial Public Class MainForm`, aber `MainForm.vb` fehlte `Partial` → Designer-Merge fehlgeschlagen, Controls/Events zur Laufzeit nicht gefunden. |
| **Ursache** | Partial Keyword fehlte in Hauptdatei. |
| **Auswirkung** | Designer-CS Merge funktioniert wieder; Build 0W/0E. |
| **Nachweis** | `Partial Public Class MainForm` ergänzt; dotnet build 0W/0E. |

---

## Zusammenfassung (Aktualisiert 12.12.2026)

| Kategorie | Anzahl |
|-----------|--------|
| 🔴 **KRITISCH** | 5 (C-01 bis C-05) |
| 🟠 **HOCH** | 6 (H-01 bis H-06) |
| 🟡 **MITTEL** | 11 (M-01 bis M-11) |
| 🟢 **NIEDRIG** | 10 (L-01 bis L-06, **F-01 bis F-04**) |
| 🔵 **HINWEIS / NICHT VERIFIZIERBAR** | 6 (HW-01 bis HW-05, N-01) |
| **Gesamt** | **38** |

**Behoben (Code-Review 12.12.2026):** C-03 (CommandBuffer Pool), C-05 (Per-Instance-State), **H-01** (Struct-Size/Selbsttest), H-04 (DXGI GPU-Erkennung), H-05 (WMI Service-Startup), M-01 (dynamische Manifest-Version), M-05 (portables CMake), **F-03** (OptiScaler DLSS Mapping), **F-04** (MainForm Partial) ✅  
**Offen:** 24 (C-01, C-02, C-04, H-02, H-03, H-06, M-02..M-11, L-01..L-06, N-01)  
**Nicht verifizierbar (Hardware/Umgebung):** 5 (HW-01 bis HW-05)

**Neu implementierte Features (Build-verifiziert, Runtime offen):** F-01 LowBudgetScaling+Magpie+CAS, F-02 Exklusive Upscaler+ActiveUpscaler, F-04 MainForm Partial.

**Statuskorrektur 12.12.2026:** H-01 im Code behoben (Size 152/512/520/144, `ValidateStructLayouts` + Build 0W/0E). FFX SDK 2.4.0 integriert (C-02 Code-complete, Runtime unverifiziert). C-01 Correlation+Gates implementiert, Consumption Placeholder.

---

## Nächste Schritte (Remediation Plan Priorisierung 12.12.2026)

1. **C-01** Motion Vectors/Depth Extraction (KRITISCH, blockiert XeSS/FSR3 SDK)
2. **C-02** FFX Backend Runtime-Verifikation (KRITISCH, Code-complete mit SDK 2.4.0, braucht Vulkan Game Test)
3. **C-04** Layout Race (KRITISCH, Validation Errors)
4. **H-06** Simulierte Hook-Installation meldet Erfolg (HOCH, falsche UI-Erfolgsmeldung)
5. **H-02/H-03** XeSS-Format / FSR3-MV (HOCH, abhängig von C-01)
6. **M-02 bis M-11** IPC-/Config-/Hook-Robustheit
7. **L-01 bis L-06** Code-Hygiene
8. **F-01** LowBudgetScaling + CAS In-Game-Test (D3D11 Titel)
9. **HW-01 bis HW-05** Hardware-/In-Game-Tests (erfordern Umgebung)

---

*Erstellt: 08.12.2026 | Letzte Aktualisierung: 12.12.2026 | Auditor: Fehleranalyse Skill*