# Third-Party Notices

Jim-m-my contains original code plus adapted ideas, configuration values and
one adapted PowerShell component. No upstream project is bundled as a full
application, installer or ISO.

## ZeroHook (GS-ZeroHook/ZeroHook)

- Upstream: https://github.com/GS-ZeroHook/ZeroHook
- License: GPL-3.0
- Used in: `Jim-m-my.ZeroHookLauncher/ZeroHook.ps1` (embedded resource) and the
  launcher that executes it.
- Nature of use: **adapted subset, not a 1:1 copy**. The upstream project is a
  WPF application with roughly 30,000 lines and a different data model. The
  embedded script (`ZeroHook.ps1`, version 1.1.0) reimplements only the parts
  Jim-m-my needs: ACL-based overlay DLL blocking with saved original SDDL,
  exact restore, exclusions, overlay discovery and live hook detection. It
  deliberately does not perform service, registry, power-plan, timer, RGB or
  Windows-update changes; those are handled by Jim-m-my.Core with its own
  change log.
- Because the launcher project contains this adapted GPL-3.0 script, the
  `Jim-m-my.ZeroHookLauncher` project as a whole is distributed under GPL-3.0.
  The full license text is in `LICENSES/GPL-3.0.txt`.

## WinUtil (christitustech/winutil)

- Upstream: https://github.com/christitustech/winutil
- License: MIT
- Used in: adapted registry tweak definitions and categories in
  `Jim-m-my.Core/Services.vb` (`GetDefaultTweaks`), for example Game Bar/DVR,
  network throttling, visual effects and telemetry-related tweaks. The tweaks
  were rewritten for declarative apply/revert with saved original values; no
  WinUtil scripts are executed.

## Sophia Script for Windows (farag2/Sophia-Script-for-Windows)

- Upstream: https://github.com/farag2/Sophia-Script-for-Windows
- License: MIT
- Used in: adapted, reversible privacy/performance tweak values. No Sophia
  module is bundled or invoked.

## Atlas OS (atlas-os/atlas)

- Upstream: https://github.com/atlas-os/atlas
- License: GPL-3.0
- Used in: inspiration and individual reversible service/power-plan/tweak
  values. Jim-m-my does **not** include the Atlas installer, ISO changes,
  unattended answer files or blanket debloat scripts.

## Magpie (Blinue/Magpie)

- Upstream: https://github.com/Blinue/Magpie
- License: GPL-3.0
- Used in: Upscaling/Frame Generation integration via FSR 2/3, XeSS, DSL.
  Magpie's architecture (C# WPF, Vulkan/D3D11 swapchain hooking) serves as
  reference for `Jim-m-my.Core/UpscalingManager.vb` and the UI module.
  No Magpie binaries are bundled; only the GPL-3.0 compatible integration
  patterns and public SDK usage are adopted.

## Optiscaler (Optimizer-dev/Optiscaler)

- Upstream: https://github.com/Optimizer-dev/Optiscaler
- License: GPL-3.0
- Used in: Driver-level upscaling fallback reference architecture.
  Integration via Optiscaler's documented configuration and Vulkan layer
  approach; no Optiscaler binaries bundled.

## Official SDKs (MIT / Apache-2.0)

| SDK | License | Purpose |
|-----|---------|---------|
| AMD FidelityFX FSR 2/3 (FidelityFX SDK) | MIT | Upscaling, Frame Generation, CAS Sharpening |
| Intel XeSS SDK | Apache-2.0 | AI-accelerated upscaling |
| NVIDIA DLSS SDK | Proprietary (NDA) | **Not used** — requires NDA |

## Native dependencies (`NativeHooks/`)

| Component | License | Purpose |
|-----------|---------|---------|
| MinHook 1.3.4 (`third_party/minhook-1.3.4/`) | BSD 2-Clause | Function hooking for the D3D11 `Present`/`Present1`/`ResizeBuffers` hook |
| nlohmann/json (from FidelityFX SDK `Kits/OpenSource`, not vendored) | MIT | `upscale_config.json` parsing in `config_parser.cpp` |
| Vulkan-Headers (Vulkan SDK / `vk_layer.h`) | Apache-2.0 | Vulkan layer interface declarations |

The MinHook license text is in `NativeHooks/third_party/minhook-1.3.4/LICENSE.txt`.
No FidelityFX or XeSS source is vendored; only their public headers and
prebuilt DLLs are referenced at build time.

## NuGet packages

| Package | Version | License |
|---|---|---|
| Newtonsoft.Json | 13.0.4 | MIT |
| System.Management | 9.0.0 | MIT |
| System.Diagnostics.PerformanceCounter | 9.0.0 | MIT |
| System.ServiceProcess.ServiceController | 9.0.0 | MIT |
| System.Management.Automation | 7.4.22 | MIT |

Package license texts are available from their respective NuGet packages.

## Trademarks

Windows, Xbox, Steam, Discord, NVIDIA, AMD, Intel and other product names are
trademarks of their respective owners. Jim-m-my is not affiliated with or
endorsed by any of them.