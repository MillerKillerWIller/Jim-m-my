# TEST_PROTOCOL.md — Jim-m-my Build & Test Protokoll

> **Projekt:** Jim-m-my — Windows Gaming Optimizer  
> **Format:** Nach Fehleranalyse-Skill §11.E  
> **Stand:** 12.12.2026 (11.12.2026 + FFX SDK 2.4.0 Integration, LowBudgetScaling+CAS, Exklusive Upscaler, MainForm Partial, OptiScaler DLSS Mapping, Build 0W/0E)  

---

## 1. Build- und Compilerprüfung

| Prüfung | Ergebnis | Nachweis/Details |
|---------|----------|------------------|
| **Projektkonfiguration (.sln, .csproj, .vbproj, CMakeLists.txt)** | ✅ Bestanden | Solution lädt, 4 Projekte (3 .NET + 1 Native), Target Framework net9.0-windows, C++20 |
| **Compiler (.NET)** | ✅ Bestanden | 08.12.: `dotnet build -v q --nologo` → 0 Warnungen, 0 Fehler. 11.12.: `dotnet build Jim-m-my.sln -v q --nologo` → 0 Warnungen, 0 Fehler (2,71 s). 12.12.: `dotnet build Jim-m-my.sln -v q --nologo` → 0 Warnungen, 0 Fehler (alle neuen Features: LowBudgetScaling+CAS, Exklusive Upscaler, MainForm Partial, OptiScaler Mapping) |
| **Compiler (Native C++)** | ✅ Bestanden | 08.12.: Success, 1 Warning C4244. 11.12.: `cmake --build build --config Release` → alle Targets neu gebaut, keine Fehler. 12.12.: FFX SDK 2.4.0 Integration (FFX Loader + Unified API), LowBudgetScaling+CAS (D3D11), jimmy_vulkan_layer.dll + jimmy_d3d11_hook.dll → 0 Fehler, 0 Warnungen |
| **Linker (Native)** | ✅ Bestanden | `jimmy_vulkan_layer.dll`, `jimmy_d3d11_hook.dll`, `minhook.lib`, `jimmy_config_selftest.exe`, `jimmy_d3d11_hook_smoketest.exe`, `jimmy_manifest_generator.exe` erzeugt |
| **Statische Analyse** | ⚠️ Teilweise | Compiler Warnings nur (C4244). Kein Clang-Tidy, cppcheck, PVS-Studio, .NET Analyzer konfiguriert. |
| **NuGet Audit** | ✅ Bestanden | 0 Vulnerabilities reported |

---

## 2. Unit-Tests

| Prüfung | Ergebnis | Nachweis/Details |
|---------|----------|------------------|
| **jimmy_config_selftest.exe** | ✅ Bestanden | 11.12.2026 erneut ausgeführt: `OK: config_parser Roundtrip`, Exit 0. Test nur für bestehende 6 Felder — `swapchainFormat`/`xeSSRequireGameMV` nicht abgedeckt (M-07). |
| **jimmy_d3d11_hook_smoketest.exe** | ✅ Bestanden | 11.12.2026 erneut ausgeführt: D3D11 Present/Present1/ResizeBuffers gehooked, IPC-Server gestartet/gestoppt, `OK: Present abgefangen (1 Aufrufe), Hooks installiert und entfernt`, Exit 0. |
| **.NET Unit Tests (Core/UI/Launcher)** | ❌ **Nicht vorhanden** | Keine xUnit/NUnit/MSTest Projekte in Solution. Keine `dotnet test` Ziele. |
| **PowerShell Script Tests** | ❌ **Nicht vorhanden** | Keine Pester Tests für ZeroHook.ps1. |

**Bewertung:** Nur 2 Smoke-Tests für Native Layer. Keine Unit-Tests für Business Logic (Services, UpscalingManager, RegistryTweakManager, ZeroHookService, Models).

---

## 3. Integrationstests

| Prüfung | Ergebnis | Nachweis/Details |
|---------|----------|------------------|
| **Vulkan Layer Discovery** | ✅ Bestanden | `vulkaninfoSDK.exe --summary` listet `VK_LAYER_JIMMY_UPSCALING` v1.4.0 (Instance+Device). Layer Manifest korrekt registriert. |
| **Deploy Script** | ✅ Bestanden | `deploy_hooks.ps1` → Artefakte nach `%LOCALAPPDATA%\Jim-m-my\Native\` kopiert, Manifest in HKCU `SOFTWARE\Khronos\Vulkan\ImplicitLayers` registriert. |
| **Deploy mit Signing/Trust** | ⚠️ Teilweise | `deploy_hooks.ps1 -Sign -Trust` non-elevated: CurrentUser\TrustedPublisher OK, Root Store Warnung (Admin nötig). Elevated nicht getestet. |
| **ZeroHook Launcher CLI** | ⚠️ Code-Fix nur | ERR-001 Fix implementiert (Return Values propagiert). **Laufzeit-Test ausstehend** (Script Execution Policy, Admin). |
| **UpscalingManager → Native Layer IPC** | ❌ **Nicht getestet** | `NativeIpcClient.TrySendConfig` implementiert, aber kein Live-Test mit geladenem Layer. |
| **ServiceManager (sc.exe / WMI)** | ❌ **Nicht getestet** | Kein Admin für Service-Änderungen. WMI Query ungetestet auf Zielsystem. |
| **RegistryTweakManager** | ❌ **Nicht getestet** | HKLM/HKCU Schreiben/Lesen ungetestet (Admin/User Kontext). |
| **GameProfile Auto-Detect** | ❌ **Nicht getestet** | Steam/Install-Ordner Scan, `DetectedGame` Liste — manuell nicht verifiziert. |
| **LowBudgetScaling Desktop Duplication** | ❌ **Nicht getestet** | Separates Projekt, nicht in Solution. Capture/Overlay ungetestet. |

---

## 4. Start- und Laufzeittests

| Prüfung | Ergebnis | Nachweis/Details |
|---------|----------|------------------|
| **UI App Start** | ✅ **Teilweise bestanden** | 11.12.2026: Jim-m-my.exe gestartet; Game-Profile anlegen/speichern funktioniert, JSON unter `%LOCALAPPDATA%\Jim-m-my\GameProfiles\` erzeugt und nach Neustart geladen. Profil-„Anwenden“-Statistik und Importe nicht verifiziert. |
| **ZeroHook Launcher Start** | ❌ **Nicht getestet** | CLI Args Parsing, PS Host Init, Embedded Script Load — ungetestet. |
| **Vulkan Layer Load in Game** | ❌ **Nicht getestet** | ERR-012: Kein Vulkan-Game Test. Nur `vulkaninfoSDK.exe` synthetisch. |
| **D3D11 Hook in Game** | ❌ **Nicht getestet** | Kein D3D11-Game Test. Nur Smoke-Test (Load/Unload). |
| **XeSS/FSR2/3 SDK Path in Game** | ❌ **Nicht verifizierbar** | Kein Vulkan-Game, keine RDNA 2/3 GPU, SDK DLLs nicht vorhanden (Optional in CMake). |
| **Custom Shader Path (Integer/Bilinear/Lanczos/FSR1)** | ❌ **Nicht in Game getestet** | Nur synthetisch via `vulkaninfo` / Swapchain Creation Hook. |
| **FSR 3 Frame Gen Optical Flow** | ❌ **Nicht verifizierbar** | Keine RDNA 2/3 Hardware. |
| **HDR / 10-bit Swapchain** | ❌ **Nicht verifizierbar** | Kein HDR Display. |
| **Multi-Monitor / Multi-GPU** | ❌ **Nicht verifizierbar** | Keine Hardware. |
| **Elevated Smoke-Test (alle 9 Module)** | ❌ **Blockiert** | ERR-008: Keine Admin-Shell verfügbar (TASK-003). |

---

## 5. Performance- / Stresstests

| Prüfung | Ergebnis | Nachweis/Details |
|---------|----------|------------------|
| **CommandBuffer Pool unter Last** | ❌ **Nicht getestet** | C-03 Fix implementiert, aber kein Multi-Swapchain / High-FPS Test. |
| **Memory Leaks (Native)** | ❌ **Nicht getestet** | Kein Valgrind / Dr. Memory / Visual Studio Diagnostic Tools Run. |
| **Handle Leaks (Managed)** | ❌ **Nicht getestet** | `Process.GetProcesses()` Cache Disposal implementiert, aber Langzeit-Test fehlt. |
| **IPC Throughput/Latency** | ❌ **Nicht getestet** | Named Pipe IPC zwischen Managed ↔ Native ungetestet unter Last. |
| **Shader Compile Time** | ✅ Bestanden | `glslangValidator` kompiliert 3 Shader (<1s each). |

---

## 6. Sicherheitstests

| Prüfung | Ergebnis | Nachweis/Details |
|---------|----------|------------------|
| **ACL Manipulation (ZeroHook)** | ❌ **Nicht getestet** | Admin nötig. `Block-File` / `Restore-File` Logik implementiert, ungetestet. |
| **DLL Signing / Trust Chain** | ⚠️ Teilweise | Self-signed Cert, Deploy `-Trust` implementiert. `signtool verify /pa` non-elevated failed (Root Store). Elevated nicht getestet. |
| **IPC Security (Named Pipe)** | ❌ **Nicht getestet** | `NativeIpcClient` — Pipe Security Descriptor, Impersonation, Access Control ungetestet. |
| **Input Validation (Config/IPC)** | ❌ **Nicht getestet** | JSON Deserialisierung, Config Push — keine Fuzzing/Invalid Input Tests. |
| **P/Invoke Safety (NativeInterop)** | ❌ **Nicht getestet** | Struct Layout (H-01) Risk — AccessViolation möglich. |

---

## 6. Test-Abdeckungs-Zusammenfassung

| Kategorie | Gesamt | Bestanden | Fehlgeschlagen | Nicht getestet | Nicht verifizierbar |
|-----------|--------|-----------|----------------|----------------|---------------------|
| Build/Compiler | 5 | 5 | 0 | 0 | 0 |
| Unit-Tests | 4 | 2 | 0 | 2 | 0 |
| Integrationstests | 9 | 3 | 0 | 5 | 1 |
| Laufzeittests | 11 | 1 | 0 | 5 | 5 |
| Performance | 5 | 1 | 0 | 4 | 0 |
| Sicherheit | 5 | 0 | 0 | 4 | 1 |
| **Gesamt** | **39** | **12** | **0** | **20** | **7** |

**Abdeckungsquote (Bestanden / (Bestanden + Fehlgeschlagen + Nicht getestet)):** 12 / 32 = **37,5%**

**Neue Tests 12.12.2026 (Build-verifiziert):**
- LowBudgetScaling + CAS Post-Sharpen (D3D11 Hook Compile/Link)
- Exklusive Upscaler Checkboxes + ActiveUpscaler Enum (UI)
- OptiScaler DLSS Mapping (dlss → FSR2)
- MainForm Partial Class (Designer Merge)
- FFX SDK 2.4.0 Unified API Integration (Vulkan Layer)

**Hauptlücken:**
- Keine Unit-Tests für .NET Business Logic
- Keine In-Game-Tests (Hardware/Umgebung fehlt)
- Keine Elevated/Admin Tests (Berechtigung fehlt)
- Keine Memory/Handle Leak Tests

---

## 7. Nächste Test-Schritte (Priorisiert)

1. **H-01 Marshal-Selbsttest** — `Marshal.SizeOf` für `FfxInterface`/`Fsr2DispatchDescription`/`Fsr3DispatchDescription`/`CasDispatchDescription` gegen erwartete Offsets; derzeit `TypeLoadException`-Risiko.
2. **Unit-Tests für .NET Core** — xUnit Projekt für `Services.vb`, `UpscalingManager.vb`, `Models.vb`, `RegistryTweakManager.vb`
3. **Elevated Smoke-Test** — Admin PowerShell, `deploy_hooks.ps1 -Sign -Trust`, ServiceManager, RegistryTweakManager
4. **In-Game Vulkan Test** — Doom Eternal / Valheim / Talos Principle, `VK_LOADER_DEBUG=layer`, `jimmy_hooks.log`
5. **In-Game D3D11 Test** — Skyrim SE / Witcher 3 DX11, MinHook Present Interception
6. **Memory/Handle Leak Test** — Visual Studio Diagnostic Tools / Dr. Memory über 30+ min Laufzeit
7. **IPC Stress Test** — Config Rapid-Fire Push, Concurrent Reads; Timeout-/Hänge-Fälle (M-08/M-09)

---

*Erstellt: 08.12.2026 | Letzte Aktualisierung: 11.12.2026 | Auditor: Fehleranalyse Skill*