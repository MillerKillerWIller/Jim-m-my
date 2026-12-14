# Build-Anleitung

## Voraussetzungen

- Windows 10 oder Windows 11, x64
- .NET SDK 9.0.x (getestet mit 9.0.321)
- Internetzugang für den ersten NuGet-Restore
- Administratorrechte zum Ausführen der App (nicht zum Bauen)

PowerShell 7 muss nicht global installiert sein. Der Launcher nutzt das
NuGet-Paket `System.Management.Automation` 7.4.0 und wird mit seinen
Laufzeitdateien in den UI-Output kopiert.

## Bauen

Im Projektverzeichnis:

```powershell
dotnet restore Jim-m-my.sln
dotnet build Jim-m-my.sln -c Debug
```

Für eine Release-Version:

```powershell
dotnet build Jim-m-my.sln -c Release
```

Erwartetes Ergebnis: alle drei Projekte bauen mit **0 Fehlern**. Der Build
wurde zuletzt mit `-v q --nologo` als Debug-Build geprüft (0 Warnungen,
0 Fehler).

Alternativ:

```powershell
.\build.ps1 -Configuration Release
.\build.ps1 -Configuration Release -Clean
.\build.ps1 -Configuration Release -Run
```

## Output und Launcher-Dateien

Der UI-Output liegt unter:

```text
Jim-m-my.UI\bin\<Configuration>\net9.0-windows\
```

Dort müssen neben `Jim-m-my.exe` auch diese Dateien liegen:

```text
Jim-m-my.ZeroHookLauncher.exe
Jim-m-my.ZeroHookLauncher.dll
Jim-m-my.ZeroHookLauncher.deps.json
Jim-m-my.ZeroHookLauncher.runtimeconfig.json
runtimes\win\lib\net8.0\System.Management.Automation.dll
```

Die UI hat einen Projektverweis auf den Launcher. Dadurch kopiert ein
vollständiger Build diese Dateien automatisch. Fehlt der Launcher, schlägt
jede ZeroHook-Aktion mit einer klaren Fehlermeldung fehl; die App tut dann
nicht so, als wäre blockiert worden.

## Starten

```powershell
.\Jim-m-my.UI\bin\Debug\net9.0-windows\Jim-m-my.exe
```

Die UI läuft mit `asInvoker` und fragt beim Start, ob sie als Administrator
neu gestartet werden soll. Ohne Adminrechte bleiben ACL-Blockierung,
Dienständerungen, HKLM-Tweaks, Energiepläne und Timer-Änderungen gesperrt.
Der Launcher selbst besitzt ein `requireAdministrator`-Manifest.

## Native C++ Hooks bauen (`NativeHooks/`)

Das Projekt enthält native C++-Komponenten (`jimmy_vulkan_layer.dll`, `jimmy_d3d11_hook.dll`, Tests) im Ordner `NativeHooks/`. Diese werden nicht von `dotnet build` erzeugt, sondern über CMake und Visual Studio 2022.

**Voraussetzungen:**
- Visual Studio 2022 (Community oder höher) mit Workload *Desktop development with C++*
- Vulkan SDK (z. B. 1.4.x)
- Intel XeSS SDK (optional, im Ordner neben `Jim-m-my/` oder als `XESS_SDK_DIR`)
- FidelityFX SDK / OpenSource (`nlohmann/json` im Pfad oder neben dem Repo)

**Bauen über CMake (Visual Studio 2022):**

```powershell
cd NativeHooks
mkdir build
cd build
cmake -G "Visual Studio 17 2022" -A x64 ..
cmake --build . --config Release
```

Die Artefakte landen unter `NativeHooks/build/bin/`.
Ein automatisches Deployment auf `%LOCALAPPDATA%\Jim-m-my\Native` erfolgt über das Skript `NativeHooks/deploy_hooks.ps1` (optional mit `-Sign` / `-Trust`).

```powershell
# Build prüfen
dotnet build Jim-m-my.sln -v q --nologo

# PowerShell-Syntax des eingebetteten Scripts prüfen (führt es nicht aus)
$errors = $null
[System.Management.Automation.Language.Parser]::ParseFile(
    "Jim-m-my.ZeroHookLauncher\ZeroHook.ps1", [ref]$null, [ref]$errors) | Out-Null
if ($errors.Count -eq 0) { "PARSE_OK" } else { $errors }
```

## Datenverzeichnis

Standardpfad:

```text
%LOCALAPPDATA%\Jim-m-my\
├── config.json
├── changelog.json
├── GameProfiles\
└── ZeroHook\
    ├── settings.json
    ├── blocked_files.json
    └── hook_detection.json
```

Das Datenverzeichnis lässt sich in den Einstellungen ändern. ZeroHook-Daten
liegen standardmäßig unter `%LOCALAPPDATA%\Jim-m-my\ZeroHook`.

## Bekannte Build- und Laufzeitgrenzen

- Der Build ist verifiziert; ein vollständiger erhöhter Smoke-Test aller neun
  Navigationsbereiche wurde in dieser Umgebung noch nicht durchgeführt.
- Der ZeroHook-Launcher ist ein separater Prozess. Virenscanner oder
  SmartScreen können ihn beim ersten Start prüfen.
- Die GPU-Anzeige hängt von den Windows-Leistungsindikatoren „GPU Engine“ ab.
  Fehlen sie, zeigt die App bewusst „nicht verfügbar“ statt eines erfundenen
  Werts.
- Ein `dotnet clean` entfernt den gesamten Output. Danach immer vollständig
  neu bauen, damit der Launcher wieder neben der UI liegt.

## Fehlerbehebung

**`Jim-m-my.ZeroHookLauncher.exe` fehlt**
Ursache: Nur die UI wurde gebaut oder der Output wurde teilweise gelöscht.
Lösung: `dotnet build Jim-m-my.sln` im Projektverzeichnis ausführen.

**NU1202 / Ziel framework**
Alle Projekte zielen auf `net9.0-windows`. .NET Framework 4.8 wird nicht
unterstützt, weil `System.Management.Automation` 7.4.0 dies nicht anbietet.

**Keine Adminrechte**
Die App starten und den UAC-Dialog bestätigen. Alternativ die erzeugte
Verknüpfung/EXE mit „Als Administrator ausführen“ starten.

**ZeroHook-Scan findet eine DLL nicht**
Erst Ausschlüsse prüfen (`ExcludedDLLs`, `ExcludedPaths`). Der Deep-Scan
durchsucht Program Files, LocalAppData, AppData, ProgramData und den
DriverStore. WindowsApps, Package Cache, LocalAppData\Packages, Temp sowie
Ordner von Lüfter-/Monitoring-Software bleiben absichtlich ausgeschlossen.
