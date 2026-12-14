#include "jimmy_common.h"
#include <MinHook.h>
#include <atomic>
#include <mutex>

// D3D11 Present hook (MinHook). Injected via LoadLibrary into the target process.
// Captures IDXGISwapChain::Present / Present1 / ResizeBuffers from a throw-away
// swapchain vtable (identical for every swapchain of the same interface version).

namespace {

std::mutex g_configMutex;
jimmy::UpscaleConfig g_config;
jimmy::IPCServer g_ipcServer;

IDXGISwapChain_Present_t g_origPresent = nullptr;
IDXGISwapChain_Present1_t g_origPresent1 = nullptr;
IDXGISwapChain_ResizeBuffers_t g_origResizeBuffers = nullptr;

std::atomic<bool> g_hooked{false};
std::atomic<uint64_t> g_presentCalls{0};
std::mutex g_hookMutex;
bool g_minHookInitialized = false;

void OnConfigUpdate(const jimmy::UpscaleConfig& config) {
    {
        std::lock_guard<std::mutex> lock(g_configMutex);
        g_config = config;
    }
    jimmy::LogMessage(jimmy::LogLevel::Info,
                      "D3D11 hook: config updated - mode=%d fg=%d sharpness=%.2f",
                      static_cast<int>(config.mode),
                      static_cast<int>(config.frameGen),
                      config.sharpness);
}

jimmy::UpscaleConfig CurrentConfig() {
    std::lock_guard<std::mutex> lock(g_configMutex);
    return g_config;
}

static bool g_casInitialized = false;
static ID3D11Device* g_casDevice = nullptr;

HRESULT STDMETHODCALLTYPE Hook_Present(IDXGISwapChain* swapChain, UINT syncInterval, UINT flags) {
    g_presentCalls.fetch_add(1, std::memory_order_relaxed);
    const auto config = CurrentConfig();
    if (config.mode != jimmy::UpscaleConfig::Mode::Off) {
        jimmy::DispatchUpscalingD3D11(swapChain, config);
    }
    
    // CAS post-sharpen (for LowBudgetScaling or generic sharpening)
    if (config.sharpness > 0.0f) {
        ID3D11Device* device = nullptr;
        swapChain->GetDevice(__uuidof(ID3D11Device), reinterpret_cast<void**>(&device));
        if (device) {
            if (!g_casInitialized) {
                g_casInitialized = jimmy::InitializeCasResources(device);
                if (g_casInitialized) g_casDevice = device;
            }
            
            if (g_casInitialized && g_casDevice == device) {
                ID3D11DeviceContext* context = nullptr;
                device->GetImmediateContext(&context);
                
                // Get back buffer
                ID3D11Texture2D* backBuffer = nullptr;
                if (SUCCEEDED(swapChain->GetBuffer(0, __uuidof(ID3D11Texture2D), reinterpret_cast<void**>(&backBuffer)))) {
                    D3D11_TEXTURE2D_DESC desc = {};
                    backBuffer->GetDesc(&desc);
                    
                    // Create SRV for input
                    ID3D11ShaderResourceView* inputSRV = nullptr;
                    device->CreateShaderResourceView(backBuffer, nullptr, &inputSRV);
                    
                    // Create UAV for output (same texture, in-place)
                    ID3D11UnorderedAccessView* outputUAV = nullptr;
                    device->CreateUnorderedAccessView(backBuffer, nullptr, &outputUAV);
                    
                    if (inputSRV && outputUAV && context) {
                        jimmy::DispatchCas(context, inputSRV, outputUAV,
                                           desc.Width, desc.Height, desc.Width, desc.Height,
                                           config.sharpness);
                    }
                    
                    if (inputSRV) inputSRV->Release();
                    if (outputUAV) outputUAV->Release();
                    if (context) context->Release();
                    backBuffer->Release();
                }
            }
            device->Release();
        }
    }
    
    return g_origPresent(swapChain, syncInterval, flags);
}

HRESULT STDMETHODCALLTYPE Hook_Present1(IDXGISwapChain* swapChain, UINT syncInterval, UINT flags,
                                        const DXGI_PRESENT_PARAMETERS* params) {
    g_presentCalls.fetch_add(1, std::memory_order_relaxed);
    const auto config = CurrentConfig();
    if (config.mode != jimmy::UpscaleConfig::Mode::Off) {
        jimmy::DispatchUpscalingD3D11(swapChain, config);
    }
    
    // CAS post-sharpen (for LowBudgetScaling or generic sharpening)
    if (config.sharpness > 0.0f) {
        ID3D11Device* device = nullptr;
        swapChain->GetDevice(__uuidof(ID3D11Device), reinterpret_cast<void**>(&device));
        if (device) {
            if (!g_casInitialized) {
                g_casInitialized = jimmy::InitializeCasResources(device);
                if (g_casInitialized) g_casDevice = device;
            }
            
            if (g_casInitialized && g_casDevice == device) {
                ID3D11DeviceContext* context = nullptr;
                device->GetImmediateContext(&context);
                
                // Get back buffer
                ID3D11Texture2D* backBuffer = nullptr;
                if (SUCCEEDED(swapChain->GetBuffer(0, __uuidof(ID3D11Texture2D), reinterpret_cast<void**>(&backBuffer)))) {
                    D3D11_TEXTURE2D_DESC desc = {};
                    backBuffer->GetDesc(&desc);
                    
                    // Create SRV for input
                    ID3D11ShaderResourceView* inputSRV = nullptr;
                    device->CreateShaderResourceView(backBuffer, nullptr, &inputSRV);
                    
                    // Create UAV for output (same texture, in-place)
                    ID3D11UnorderedAccessView* outputUAV = nullptr;
                    device->CreateUnorderedAccessView(backBuffer, nullptr, &outputUAV);
                    
                    if (inputSRV && outputUAV && context) {
                        jimmy::DispatchCas(context, inputSRV, outputUAV,
                                           desc.Width, desc.Height, desc.Width, desc.Height,
                                           config.sharpness);
                    }
                    
                    if (inputSRV) inputSRV->Release();
                    if (outputUAV) outputUAV->Release();
                    if (context) context->Release();
                    backBuffer->Release();
                }
            }
            device->Release();
        }
    }
    
    return g_origPresent1(swapChain, syncInterval, flags, params);
}

HRESULT STDMETHODCALLTYPE Hook_ResizeBuffers(IDXGISwapChain* swapChain, UINT bufferCount,
                                             UINT width, UINT height, DXGI_FORMAT format,
                                             UINT swapChainFlags) {
    jimmy::LogMessage(jimmy::LogLevel::Info, "D3D11: ResizeBuffers %ux%u (format %d)",
                      width, height, static_cast<int>(format));
    // Reset CAS resources on resize (device might be recreated)
    if (g_casInitialized) {
        jimmy::CleanupCasResources();
        g_casInitialized = false;
        g_casDevice = nullptr;
    }
    return g_origResizeBuffers(swapChain, bufferCount, width, height, format, swapChainFlags);
}

// Fetches Present/Present1/ResizeBuffers addresses from a temporary swapchain.
bool ResolveSwapChainFunctions() {
    ID3D11Device* device = nullptr;
    ID3D11DeviceContext* context = nullptr;
    D3D_FEATURE_LEVEL featureLevel = D3D_FEATURE_LEVEL_11_0;

    HRESULT hr = D3D11CreateDevice(nullptr, D3D_DRIVER_TYPE_HARDWARE, nullptr,
                                   D3D11_CREATE_DEVICE_BGRA_SUPPORT, nullptr, 0,
                                   D3D11_SDK_VERSION, &device, &featureLevel, &context);
    if (FAILED(hr) || !device) {
        jimmy::LogMessage(jimmy::LogLevel::Error, "D3D11CreateDevice failed: 0x%08X", hr);
        return false;
    }

    IDXGIDevice* dxgiDevice = nullptr;
    IDXGIAdapter* adapter = nullptr;
    IDXGIFactory* factory = nullptr;
    IDXGISwapChain* swapChain = nullptr;

    hr = device->QueryInterface(__uuidof(IDXGIDevice), reinterpret_cast<void**>(&dxgiDevice));
    if (SUCCEEDED(hr)) hr = dxgiDevice->GetAdapter(&adapter);
    if (SUCCEEDED(hr)) hr = adapter->GetParent(__uuidof(IDXGIFactory), reinterpret_cast<void**>(&factory));

    if (SUCCEEDED(hr) && factory) {
        DXGI_SWAP_CHAIN_DESC desc = {};
        desc.BufferCount = 1;
        desc.BufferDesc.Width = 64;
        desc.BufferDesc.Height = 64;
        desc.BufferDesc.Format = DXGI_FORMAT_R8G8B8A8_UNORM;
        desc.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT;
        desc.OutputWindow = GetDesktopWindow();
        desc.SampleDesc.Count = 1;
        desc.Windowed = TRUE;
        desc.SwapEffect = DXGI_SWAP_EFFECT_DISCARD;
        hr = factory->CreateSwapChain(device, &desc, &swapChain);
    }

    if (swapChain) {
        void** vtable = *reinterpret_cast<void***>(swapChain);
        g_origPresent = reinterpret_cast<IDXGISwapChain_Present_t>(vtable[8]);
        g_origResizeBuffers = reinterpret_cast<IDXGISwapChain_ResizeBuffers_t>(vtable[13]);
        g_origPresent1 = reinterpret_cast<IDXGISwapChain_Present1_t>(vtable[22]);
        swapChain->Release();
    } else {
        jimmy::LogMessage(jimmy::LogLevel::Error, "Failed to create probe swapchain: 0x%08X", hr);
    }

    if (factory) factory->Release();
    if (adapter) adapter->Release();
    if (dxgiDevice) dxgiDevice->Release();
    if (context) context->Release();
    device->Release();

    return g_origPresent != nullptr && g_origPresent1 != nullptr && g_origResizeBuffers != nullptr;
}

// Hook-Code muss im Prozess bleiben, auch wenn ein Injector FreeLibrary aufruft.
void PinModule() {
    static bool pinned = false;
    if (pinned) return;
    HMODULE self = nullptr;
    GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_PIN,
                       reinterpret_cast<LPCWSTR>(&PinModule), &self);
    pinned = true;
}

bool InstallHooks() {
    // DllMain-Thread und Export koennen gleichzeitig installieren -> einmalig ausfuehren.
    std::lock_guard<std::mutex> lock(g_hookMutex);
    if (g_hooked.load()) return true;

    PinModule();

    MH_STATUS initStatus = MH_Initialize();
    if (initStatus == MH_OK) {
        g_minHookInitialized = true;
    } else if (initStatus != MH_ERROR_ALREADY_INITIALIZED) {
        jimmy::LogMessage(jimmy::LogLevel::Error, "MH_Initialize failed: %d", initStatus);
        return false;
    }

    if (!ResolveSwapChainFunctions()) {
        if (g_minHookInitialized) {
            MH_Uninitialize();
            g_minHookInitialized = false;
        }
        return false;
    }

    HRESULT(STDMETHODCALLTYPE * present)(IDXGISwapChain*, UINT, UINT) = Hook_Present;
    HRESULT(STDMETHODCALLTYPE * present1)(IDXGISwapChain*, UINT, UINT, const DXGI_PRESENT_PARAMETERS*) = Hook_Present1;
    HRESULT(STDMETHODCALLTYPE * resize)(IDXGISwapChain*, UINT, UINT, UINT, DXGI_FORMAT, UINT) = Hook_ResizeBuffers;

    auto detour = [](void* target, void* hook, void** original, const char* name) {
        MH_STATUS status = MH_CreateHook(target, hook, original);
        if (status != MH_OK) {
            jimmy::LogMessage(jimmy::LogLevel::Error, "MH_CreateHook(%s) failed: %d", name, status);
            return false;
        }
        return true;
    };

    if (!detour(reinterpret_cast<void*>(g_origPresent), reinterpret_cast<void*>(present),
                reinterpret_cast<void**>(&g_origPresent), "Present")) return false;
    if (!detour(reinterpret_cast<void*>(g_origPresent1), reinterpret_cast<void*>(present1),
                reinterpret_cast<void**>(&g_origPresent1), "Present1")) return false;
    if (!detour(reinterpret_cast<void*>(g_origResizeBuffers), reinterpret_cast<void*>(resize),
                reinterpret_cast<void**>(&g_origResizeBuffers), "ResizeBuffers")) return false;

    if (MH_EnableHook(MH_ALL_HOOKS) != MH_OK) {
        jimmy::LogMessage(jimmy::LogLevel::Error, "MH_EnableHook failed");
        return false;
    }

    g_hooked.store(true);

    // Same shared config as the UI/layer; IPC then only carries live updates.
    if (jimmy::LoadConfigFromFile(jimmy::GetConfigPath().c_str(), g_config)) {
        jimmy::LogMessage(jimmy::LogLevel::Info, "D3D11 hook: config loaded from file (mode=%d)",
                          static_cast<int>(g_config.mode));
    }

    g_ipcServer.SetConfigCallback(OnConfigUpdate);
    if (!g_ipcServer.Start()) {
        jimmy::LogMessage(jimmy::LogLevel::Error, "D3D11 hook: IPC server start failed - config updates disabled");
        // Continue anyway - config from file still works, live updates just won't arrive
    }
    jimmy::LogMessage(jimmy::LogLevel::Info, "D3D11 hooks installed (Present/Present1/ResizeBuffers)");
    return true;
}

void UninstallHooks() {
    std::lock_guard<std::mutex> lock(g_hookMutex);
    if (!g_hooked.exchange(false)) return;
    g_ipcServer.Stop();
    MH_DisableHook(MH_ALL_HOOKS);
    if (g_minHookInitialized) {
        MH_Uninitialize();
        g_minHookInitialized = false;
    }
    if (g_casInitialized) {
        jimmy::CleanupCasResources();
        g_casInitialized = false;
        g_casDevice = nullptr;
    }
    jimmy::LogMessage(jimmy::LogLevel::Info, "D3D11 hooks removed");
}

// Runs off DllMain: D3D11 device creation must not happen under the loader lock.
DWORD WINAPI InitThreadProc(LPVOID) {
    jimmy::InitializeLogging();
    InstallHooks();
    return 0;
}

} // namespace

extern "C" __declspec(dllexport) BOOL WINAPI JimmyInstallD3D11Hook() {
    return InstallHooks() ? TRUE : FALSE;
}

extern "C" __declspec(dllexport) void WINAPI JimmyRemoveD3D11Hook() {
    UninstallHooks();
}

// Diagnose: Anzahl der abgefangenen Present/Present1-Aufrufe.
extern "C" __declspec(dllexport) unsigned long long WINAPI JimmyPresentCallCount() {
    return g_presentCalls.load(std::memory_order_relaxed);
}

BOOL APIENTRY DllMain(HMODULE module, DWORD reason, LPVOID) {
    if (reason == DLL_PROCESS_ATTACH) {
        DisableThreadLibraryCalls(module);
        HANDLE thread = CreateThread(nullptr, 0, InitThreadProc, nullptr, 0, nullptr);
        if (thread) CloseHandle(thread);
    } else if (reason == DLL_PROCESS_DETACH) {
        UninstallHooks();
    }
    return TRUE;
}
