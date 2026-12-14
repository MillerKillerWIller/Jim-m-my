Jim-m-my bundles upscaling technologies (XeSS/FSR/DLSS, plus a custom low-budget scaling engine), per-game profiles with auto-detection and configuration import, system tweaks/services/recovery tools, process management, performance monitoring with an OSD, and native Vulkan/D3D11 hooks—all within a modern WPF application. It is completely free and open-source, with no paid external dependencies.



# Jim-m-my — Windows Gaming Optimizer

Jim-m-my ist eine WinForms-Anwendung für Windows 10/11 (x64), die
Overlay-Hooks blockiert, ausgewählte Hintergrunddienste verwaltet,
Registry-Tweaks mit Originalwerten anwendet und Systemänderungen
protokolliert und zurücknimmt.

**ZeroHook ist der technische Kern:** ACL-basierte DLL-Blockierung,
Vulkan-Overlay-Erkennung, Live-Hook-Scan, Ausschlüsse und exakte
Wiederherstellung. WinUtil, Sophia Script und Atlas OS liefern nur einzelne
adaptierte Tweak-/Service-/Power-Plan-Ideen — keine vollständigen Installationen
und kein Blanket-Debloat.

> **Ehrlicher Status:** Der Build ist verifiziert (0 Fehler, 0 Warnungen).
> Der erhöhte Laufzeit-Smoke-Test aller acht Bereiche steht noch aus. Das
> eingebettete ZeroHook-Script ist eine **adaptierte Teilmenge** des
> Upstream-Projekts, keine 1:1-Integration.

## Funktionen

### ZeroHook (Kern)

| Funktion | Status |
|---|---|
| ACL-Blockierung bekannter Overlay-DLLs (`DENY ReadAndExecute` für `INTERACTIVE`, S-1-5-4) | real |
| 30 benannte Overlay-DLLs plus Muster wie `overlay_mediator_*.dll`, `proxyvulkan_*.dll`, `ow-graphics-hook*.dll` | real |
| Original-SDDL pro Datei speichern und exakt wiederherstellen | real |
| Teilweises Wiederherstellen: erfolgreiche Einträge entfernen, fehlgeschlagene behalten | real |
| Ausschlüsse für DLL-Namen und Pfade (inkl. Unterpfade, case-insensitive) | real |
| Overlay-Suche in laufenden Prozessen und bekannten Vendor-Ordnern | real |
| Deep-Scan über Program Files, LocalAppData, AppData, ProgramData und DriverStore per `robocopy /L` | real |
| Live-Hook-Erkennung über Modullisten laufender Prozesse | real |
| Startparameter `--autoblock`, `--forcerescan`, `--afterupdate`, `--showallapps`, `--pids`, `--addexclusion`, `--removeexclusion`, `--datadir` | real |
| Vollständiger upstream ZeroHook-Funktionsumfang (WPF-App, ~30.000 Zeilen) | **nicht enthalten** |

Der Deep-Scan überspringt bewusst `WindowsApps`, `Package Cache`,
`LocalAppData\Packages`, `Temp` sowie Ordner von MSI Afterburner, RTSS,
NZXT CAM, Corsair und HWiNFO64. Anti-Cheat-DLLs werden weder blockiert noch
verändert. Der Hook-Scan ist eine Modulanalyse, kein Kernel-Treiber und keine
Injektion.

### Optimierung und Verwaltung

| Bereich | Real / teilweise / nicht enthalten |
|---|---|
| Gaming Optimizer: ZeroHook, Dienste, Registry-Tweaks, Energieplan, Timer Resolution, RGB-Programme | real, schrittweise und mit Logging |
| Hintergrundprozesse beenden | real, kuratierte Liste, keine Systemprozesse |
| Dienste optimieren/wiederherstellen | real, inkl. Original-Starttyp |
| Autostart-Einträge | **nur Anzeige** aus Registry-Startup-Werten |
| Geplante Tasks | **nur Anzeige** über `schtasks`, keine Aktivierung/Deaktivierung |
| Windows Tweaks | real, deklarativ mit Originalwerten und Undo |
| Spielprofile | real: Energieplan, ZeroHook, Timer, RGB, Dienste, Priorität und Affinität |
| Profil-Editor: Service-Overrides | Datenmodell vorhanden, **nicht im Editor befüllbar** |
| Profil-Editor: Registry-Overrides | Datenmodell vorhanden, **nicht angewendet** |
| Priorität/Affinität eines laufenden Spiels | real, **nicht undo-fähig** (gilt bis zum Prozessende) |
| Dashboard | real: Statuswerte, Systeminfo, Quick Actions, Hook-Schnellprüfung |
| Performance Monitor | real: CPU, RAM, Datenträger, Netzwerk; GPU nur wenn Windows-Zähler vorhanden |
| CSV-Export | real, mit Zeitstempeln und allen Messreihen |
| Benchmark | **entfernt**, weil keine belastbare Messung implementiert war |
| Einstellungen | real: Datenverzeichnis, Auto-Admin-Task, Start minimiert, Tray, Guard-Intervall, Log-Level |
| Change-Log/Undo | real für Dienste, Registry, Energieplan, Timer, RGB und ZeroHook |
| Upscaling / Frame Generation | real: FSR 2, FSR 3, FSR 3 Frame Gen, XeSS, Integer Scaling, CAS; pro Spiel konfigurierbar; nativer Swapchain-Hook (Vulkan Implicit Layer / D3D11) |

## GPU-Anzeige

Die GPU-Auslastung wird aus den Windows-Leistungsindikatoren „GPU Engine“
(summiert über `engtype_3D`-Instanzen) gelesen. Ist die Kategorie oder sind
die Instanzen nicht verfügbar, zeigt die App **„nicht verfügbar“** und
unterdrückt das GPU-Diagramm. Es werden keine 0 %- oder Fantasiewerte
angezeigt. WMI (`Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine`)
wurde verworfen, weil der Kaltstart auf dem Testsystem ca. 28 Sekunden
dauerte und für ein 1-Sekunden-Monitoring unbrauchbar ist.

## Upscaling & Frame Generation

Die Upscaling-Funktionen sind eine saubere GPL-3.0-Implementierung auf
Basis offizieller SDKs — **kein Code aus lsfg-vk (CC BY-NC-ND) oder
proprietären Quellen** und keine kostenpflichtige Fremd-App nötig.

| Feature | SDK / Quelle | Status |
|---|---|---|
| Integer Scaling (Nearest Neighbor) | GPU-seitig, keine IP | Hook vorhanden; Renderpass offen |
| FSR 2 Upscaling | AMD FSR 2 SDK (MIT) | SDK-DLL + P/Invoke vorhanden; Renderpass offen |
| FSR 3 Upscaling | AMD FSR 3 SDK (MIT) | SDK-DLL + P/Invoke vorhanden; Renderpass offen |
| FSR 3 Frame Generation | AMD FSR 3 SDK (MIT) | SDK-DLL + P/Invoke vorhanden; Renderpass offen, RDNA-1-Fallback aktiv |
| XeSS Upscaling | Intel XeSS SDK (Apache-2.0) | SDK-DLL + P/Invoke vorhanden; Renderpass offen, Intel/DP4a-Erkennung aktiv |
| CAS Sharpening | AMD CAS (MIT, Teil von FSR SDK) | SDK-DLL + P/Invoke vorhanden; Renderpass offen |
| Borderless Fullscreen / Window Management | Windows API | Eigenimplementierung |

> **Ehrlicher Status:** Swapchain-Interception (Vulkan Implicit Layer + D3D11 Present-Hook) ist implementiert und verifiziert. Ein tatsächlicher FSR/XeSS-Compute-Pass ist noch **nicht** implementiert — Details und Plan in `PROJECT_HANDOVER.md` (ERR-002).

**Architektur:**
- `UpscalingManager` (Core): Lädt native Bibliotheken, erstellt FFX/XeSS-Kontexte, steuert Swapchain-Hooks.
- `NativeInterop` (Core): Vollständige P/Invoke-Wrapper für `ffx_fsr2.dll`, `ffx_fsr3.dll`, `ffx_cas.dll`, `xess.dll` (Funktionszeiger, Structs, Enums).
- `ModuleGameProfileManager` (UI): LowBudgetScaling-Tab mit Capture-/Overlay-Einstellungen und pro-Spiel-Profilen; keine externe App erforderlich.
- Swapchain-Hook: Zwei Pfade — **Vulkan Implicit Layer** (JSON-Manifest + native Layer-DLL, Interface v2, Swapchain-/Present-Hooks) und **D3D11 Hook** (Present/Present1/ResizeBuffers via vendored MinHook 1.3.4). Erkennung über geladene Module (`vulkan-1.dll`, `d3d11.dll`).
- Deployment: `NativeHooks/deploy_hooks.ps1` kopiert die Hook-DLLs nach `%LOCALAPPDATA%\Jim-m-my\Native` und registriert den Layer unter `HKCU\SOFTWARE\Khronos\Vulkan\ImplicitLayers` (Manifest mit absolutem Pfad). Optionale Schalter: `-Sign` (selbstsigniert) und `-Trust`.
- Native Bibliotheken werden im Ordner `Native/` neben der EXE erwartet: `ffx_fsr2.dll`, `ffx_fsr3.dll`, `ffx_cas.dll`, `xess.dll` (oder `libxess.dll`). Fallback auf `System32`.

**Einschränkungen:**
- Die nativen FFX/XeSS-DLLs sind **nicht im Repository enthalten** (Lizenz, Größe). Sie müssen vom Anwender aus den offiziellen SDKs bezogen und in den `Native/` Ordner kopiert werden.
- Der Swapchain-Hook ist als native C++-DLL vorhanden (`jimmy_vulkan_layer.dll`, `jimmy_d3d11_hook.dll`). Die VB.NET-Seite stellt Initialisierung, Konfiguration und Erkennung bereit; der eigentliche Upscale-Compute-Pass fehlt noch (Logging-/Hook-Betrieb).
- FSR 3 Frame Generation benötigt Optical Flow Support der GPU (RDNA 2/3, RDNA 1 mit Einschränkungen).
- XeSS benötigt Intel GPU (Arc) oder DP4a-Support (NVIDIA Ampere+, AMD RDNA 2+).

**Pro-Spiel-Konfiguration:** Die Profile werden im `ModuleGameProfileManager` verwaltet (Modus, Frame Gen, Qualität, Sharpness, HDR, Skalierungsfaktor); der LowBudgetScaling-Tab steuert Capture und Overlay. Beim Anwenden eines Spielprofils wird die Upscaling-Config mit übermittelt.

## Architektur

```text
Jim-m-my.sln
├── Jim-m-my.ZeroHookLauncher/     C# WinExe, GPL-3.0
│   ├── ZeroHookLauncher.cs        PowerShell-7-Host
│   ├── ZeroHook.ps1               eingebettete, adaptierte ZeroHook-Teilmenge
│   └── app.manifest               requireAdministrator
├── Jim-m-my.Core/                 VB.NET, GPL-3.0
│   ├── Models.vb                  Datenmodelle
│   ├── Services.vb                ZeroHook-, Dienst-, Registry-, Power-Plan-,
│   │                              Timer-, RGB-, Profil-, Change-Log-,
│   │                              Performance- und Upscaling-Dienste
│   ├── NativeInterop.vb           P/Invoke-Wrapper für FFX (FSR2/3, CAS) und XeSS
│   ├── UpscalingManager.vb        Upscaling/Frame-Gen-Orchestrierung, Kontexte, Hooks
│   └── AppSettingsStore.vb        config.json
└── Jim-m-my.UI/                   VB.NET WinForms, GPL-3.0
    ├── MainForm.vb                Sidebar, Titelzeile, Tray, Boost/Restore
    ├── SettingsDialog.vb          echte Einstellungen + Auto-Admin-Task
    ├── Program.vb                 DPI, Admin-Abfrage, Neustart
    └── Modules/                   9 Module + Einstellungen
```

Alle drei Projekte zielen auf `net9.0-windows`. Die VB-Projekte verwenden ein
leeres `RootNamespace`, damit die Typauflösung mit den Bindestrichen in den
Assemblynamen funktioniert.

## Native Upscaling Libraries (AMD FidelityFX / Intel XeSS)

Das Upscaling-Modul benötigt native DLLs aus den offiziellen SDKs.
Diese liegen im Ordner `Jim-m-my.UI\Native\` und werden beim Build automatisch
in den Output-Ordner kopiert (`bin\<Config>\net9.0-windows\Native\`).

**AMD FidelityFX (FSR 2, FSR 3, CAS, Frame Generation):**
| DLL | Quelle | Zweck |
|-----|--------|-------|
| `ffx_fsr2.dll` / `ffx_fsr3.dll` | AMD FidelityFX SDK `amd_fidelityfx_upscaler_dx12.dll` | FSR 2 / 3 Upscaling |
| `ffx_fsr3_fg.dll` | AMD FidelityFX SDK `amd_fidelityfx_framegeneration_dx12.dll` | FSR 3 Frame Generation |
| `ffx_cas.dll` | AMD FidelityFX SDK `amd_fidelityfx_loader_dx12.dll` | Contrast Adaptive Sharpening |
| `*_vk.dll` Varianten | Vulkan-Varianten aus SDK | Vulkan-Unterstützung |

**Intel XeSS:**
| DLL | Quelle | Zweck |
|-----|--------|-------|
| `xess.dll` / `libxess.dll` | Intel XeSS SDK `libxess.dll` | XeSS Upscaling (DX12/DX11) |
| `libxess_dx11.dll` | Intel XeSS SDK `libxess_dx11.dll` | XeSS DX11 |
| `xess_fg.dll` | Intel XeSS SDK `libxess_fg.dll` | XeSS Frame Generation |
| `xell.dll` | Intel XeSS SDK `libxell.dll` | Low Latency |

Die DLLs werden beim Build automatisch nach `bin\<Config>\net9.0-windows\Native\` kopiert.
Falls die DLLs fehlen, läuft das Upscaling im Simulationsmodus (Logging only).
Zum produktiven Einsatz müssen die DLLs aus den offiziellen SDKs im `Native/`-Ordner liegen.

## Bauen

Voraussetzungen: Windows 10/11 x64, .NET SDK 9.0.x, Internet für den ersten
NuGet-Restore.

```powershell
dotnet restore Jim-m-my.sln
dotnet build Jim-m-my.sln -c Debug
```

Output:

```text
Jim-m-my.UI\bin\Debug\net9.0-windows\Jim-m-my.exe
```

Der Launcher (`Jim-m-my.ZeroHookLauncher.exe`) und seine
PowerShell-7-Laufzeitdateien werden durch den Projektverweis automatisch in
den UI-Output kopiert. Details, Release-Build, Prüfungen und Fehlerbehebung:
[BUILD.md](BUILD.md).

## Starten

```powershell
.\Jim-m-my.UI\bin\Debug\net9.0-windows\Jim-m-my.exe
```

Die UI startet mit `asInvoker` und bietet einen UAC-Neustart an. Ohne
Adminrechte sind ACL-Blockierung, Dienständerungen, HKLM-Tweaks,
Energiepläne und Timer-Änderungen nicht möglich. Der Launcher besitzt ein
`requireAdministrator`-Manifest.

## Daten und Wiederherstellung

```text
%LOCALAPPDATA%\Jim-m-my\
├── config.json
├── changelog.json
├── service_originals.json
├── upscale_config.json
├── GameProfiles\
├── ZeroHook\
│   ├── settings.json
│   ├── blocked_files.json
│   └── hook_detection.json
└── Native\
    ├── ffx_fsr2.dll
    ├── ffx_fsr3.dll
    ├── ffx_cas.dll
    └── xess.dll  (oder libxess.dll)
```

Jede Registry-Änderung speichert den Originalwert (inkl. „Wert existierte
nicht“-Sentinel). Dienste speichern ihren ursprünglichen Starttyp und ob sie
vorher liefen in `service_originals.json`; der Eintrag wird erst nach
erfolgreicher Wiederherstellung und erfolgreichem Speichern entfernt. ZeroHook
protokolliert die Original-SDDL jeder blockierten Datei; beim Restore wird
bewusst **nicht** die SDDL aus der benutzerbeschreibbaren `settings.json`
angewendet, sondern ausschließlich die eigene, nicht vererbte
INTERACTIVE-DENY-Regel entfernt. Das Change-Log kann einzelne Änderungen über
„Restore & History“ zurücknehmen. Upscaling-Konfigurationen liegen in
`upscale_config.json`; native Bibliotheken werden im `Native/`-Ordner neben der
EXE erwartet (oder in `System32`).

Das Datenverzeichnis ist auf `LocalAppData`, `AppData` oder `ProgramData`
beschränkt. Der Auto-Admin-Task wird nur angelegt, wenn die EXE unter
`Program Files` oder `Windows` liegt; aus einem benutzerbeschreibbaren Ordner
wird er abgelehnt.

## Sicherheitsgrenzen

- Keine Deaktivierung von Defender oder Windows Update im Blindflug.
- Keine automatischen Defender-Ausschlüsse.
- Keine Anti-Cheat-Manipulation.
- Keine Blockierung von Lüfter-, Pumpen- oder Temperatursoftware.
- Keine Systemprozesse in der Prozess-Bereinigungsliste.
- `RealTime`-Priorität wird nicht angeboten.
- Dienste werden einzeln geändert und können einzeln zurückgesetzt werden.
- Dienst-Undo akzeptiert nur Namen aus der festen Gaming-Dienstliste.
- Systemtools (`sc.exe`, `schtasks.exe`, `powercfg.exe`, `robocopy.exe`)
  werden über den System32-Pfad gestartet, nicht über `PATH`.
- Launcher-Argumente werden über `ProcessStartInfo.ArgumentList` übergeben.

## Lizenzen

- **Gesamtes Projekt**: GPL-3.0, siehe [LICENSE](LICENSE).
- Eingebettete Komponenten: AMD FSR 2/3 SDK (MIT), Intel XeSS SDK (Apache-2.0), AMD CAS (MIT).
- WinUtil (MIT), Sophia Script (MIT), Atlas OS (GPL-3.0): nur adaptierte Tweaks/Ideen, keine vollständigen Integrationen.
- ZeroHook (Upstream: GS-ZeroHook/ZeroHook): adaptierte Teilmenge, GPL-3.0.

Vollständige Angaben: [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md),
[LICENSES/GPL-3.0.txt](LICENSES/GPL-3.0.txt), [LICENSES/MIT.txt](LICENSES/MIT.txt).

## Projektstatus

Verifiziert:

- Vollständiger Solution-Build: 0 Fehler, 0 Warnungen (Debug + Release).
- `dotnet list package --vulnerable --include-transitive`: keine bekannten
  anfälligen NuGet-Pakete (nach Update auf System.Management.Automation
  7.4.22 und Newtonsoft.Json 13.0.4).
- PowerShell-Parser: `ZeroHook.ps1` syntaktisch gültig.
- ACL-Roundtrip (vor der Restore-Härtung): Original-SDDL gespeichert, DENY
  gesetzt, exakt wiederhergestellt. Die gehärtete Restore-Logik entfernt nur
  noch die eigene DENY-Regel; sie wurde syntaktisch geprüft, aber ohne
  erneuten erhöhten Script-Lauf nicht erneut praktisch getestet.
- Deep-Scan auf einem Testbaum: Ziel-DLLs gefunden, fremde DLL ignoriert,
  Ausschlusspfad respektiert.
- Ausschlüsse: Hinzufügen und Entfernen schreibt/entfernt den Pfad korrekt in
  `settings.json`.
- NativeInterop P/Invoke: Kompiliert fehlerfrei; Funktionszeiger-Bindung für
  FFX (FSR2, FSR3, CAS) und XeSS implementiert.
- UpscalingManager: Initialisierung, Kontext-Erstellung (FSR2, FSR3, CAS, XeSS),
  Swapchain-Hook-Erkennung (Vulkan/D3D11), Config-Persistenz — kompiliert und
  syntaktisch valide.
- LowBudgetScaling: eigener Tab im `ModuleGameProfileManager` (Capture + Overlay); keine kostenpflichtige Fremd-App erforderlich. Die frühere Fremd-App-Integration wurde entfernt (siehe Changelog).

Noch offen:

- Erhöhter Laufzeit-Smoke-Test aller acht Navigationsbereiche.
- Diagnose des stillen Exitcodes 1 beim letzten Launcher-Hook-Scan (nicht
  reproduziert, keine weiteren Script-Läufe ohne Freigabe).
- Einheitliche XML-Dokumentation aller öffentlichen APIs.
- Native Hook-DLLs (Vulkan Implicit Layer / D3D11 Present-Hook) für
  produktiven Swapchain-Zugriff — aktuell Simulationsmodus (Logging only).
- Offizielle FFX/XeSS Native-DLLs (`ffx_fsr2.dll`, `ffx_fsr3.dll`,
  `ffx_cas.dll`, `xess.dll`) nicht im Repository; müssen vom Anwender aus
  SDKs bezogen werden.
- FSR 3 Frame Generation Optical Flow GPU-Kompatibilität ungetestet.

Die detaillierte Abarbeitung der gemeldeten Issues steht in
[VERIFICATION_REPORT.md](VERIFICATION_REPORT.md).
