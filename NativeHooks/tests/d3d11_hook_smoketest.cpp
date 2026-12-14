// Rauchtest: laedt jimmy_d3d11_hook.dll, installiert die Present-Hooks,
// erzeugt einen echten D3D11-Swapchain, ruft Present() auf und prueft, ob der
// Hook den Aufruf abgefangen hat (JimmyPresentCallCount).
#include <windows.h>
#include <d3d11.h>
#include <dxgi.h>
#include <cstdio>
#include <cstdlib>

namespace {

LRESULT CALLBACK WndProc(HWND hwnd, UINT msg, WPARAM wp, LPARAM lp) {
    return DefWindowProcW(hwnd, msg, wp, lp);
}

// Erzeugt Device + Swapchain und ruft genau einmal Present() auf.
bool PresentOnce() {
    WNDCLASSEXW wc = { sizeof(wc) };
    wc.lpfnWndProc = WndProc;
    wc.hInstance = GetModuleHandleW(nullptr);
    wc.lpszClassName = L"JimmyHookSmokeTest";
    RegisterClassExW(&wc);
    HWND hwnd = CreateWindowExW(0, wc.lpszClassName, L"", WS_OVERLAPPEDWINDOW, 0, 0, 128, 128,
                                nullptr, nullptr, wc.hInstance, nullptr);
    if (!hwnd) {
        std::printf("FAIL: Fenster konnte nicht erstellt werden\n");
        return false;
    }

    ID3D11Device* device = nullptr;
    ID3D11DeviceContext* context = nullptr;
    D3D_FEATURE_LEVEL level = D3D_FEATURE_LEVEL_11_0;
    if (FAILED(D3D11CreateDevice(nullptr, D3D_DRIVER_TYPE_HARDWARE, nullptr, 0, nullptr, 0,
                                 D3D11_SDK_VERSION, &device, &level, &context))) {
        std::printf("FAIL: D3D11CreateDevice\n");
        DestroyWindow(hwnd);
        return false;
    }

    DXGI_SWAP_CHAIN_DESC desc = {};
    desc.BufferCount = 1;
    desc.BufferDesc.Width = 128;
    desc.BufferDesc.Height = 128;
    desc.BufferDesc.Format = DXGI_FORMAT_R8G8B8A8_UNORM;
    desc.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT;
    desc.OutputWindow = hwnd;
    desc.SampleDesc.Count = 1;
    desc.Windowed = TRUE;
    desc.SwapEffect = DXGI_SWAP_EFFECT_DISCARD;

    IDXGIDevice* dxgiDevice = nullptr;
    IDXGIAdapter* adapter = nullptr;
    IDXGIFactory* factory = nullptr;
    IDXGISwapChain* swapChain = nullptr;

    HRESULT hr = device->QueryInterface(__uuidof(IDXGIDevice), reinterpret_cast<void**>(&dxgiDevice));
    if (SUCCEEDED(hr)) hr = dxgiDevice->GetAdapter(&adapter);
    if (SUCCEEDED(hr)) hr = adapter->GetParent(__uuidof(IDXGIFactory), reinterpret_cast<void**>(&factory));
    if (SUCCEEDED(hr)) hr = factory->CreateSwapChain(device, &desc, &swapChain);

    bool ok = false;
    if (SUCCEEDED(hr) && swapChain) {
        ok = SUCCEEDED(swapChain->Present(0, 0));
        swapChain->Release();
    } else {
        std::printf("FAIL: Swapchain-Erstellung 0x%08lX\n", hr);
    }

    if (factory) factory->Release();
    if (adapter) adapter->Release();
    if (dxgiDevice) dxgiDevice->Release();
    if (context) context->Release();
    device->Release();
    DestroyWindow(hwnd);
    return ok;
}

} // namespace

int main(int argc, char** argv) {
    const char* dllPath = (argc > 1) ? argv[1] : "jimmy_d3d11_hook.dll";

    HMODULE module = LoadLibraryA(dllPath);
    if (!module) {
        std::printf("FAIL: LoadLibrary(%s) error %lu\n", dllPath, GetLastError());
        return EXIT_FAILURE;
    }

    auto install = reinterpret_cast<BOOL(WINAPI*)()>(GetProcAddress(module, "JimmyInstallD3D11Hook"));
    auto remove = reinterpret_cast<void(WINAPI*)()>(GetProcAddress(module, "JimmyRemoveD3D11Hook"));
    auto presentCount = reinterpret_cast<unsigned long long(WINAPI*)()>(GetProcAddress(module, "JimmyPresentCallCount"));

    if (!install || !remove || !presentCount) {
        std::printf("FAIL: Exports fehlen (JimmyInstallD3D11Hook/JimmyRemoveD3D11Hook/JimmyPresentCallCount)\n");
        return EXIT_FAILURE;
    }

    if (!install()) {
        std::printf("FAIL: Hook-Installation (D3D11 Device/Swapchain oder MinHook)\n");
        return EXIT_FAILURE;
    }

    const unsigned long long before = presentCount();
    const bool presented = PresentOnce();
    const unsigned long long after = presentCount();

    remove();
    FreeLibrary(module);

    if (!presented) {
        std::printf("FAIL: Present() fehlgeschlagen\n");
        return EXIT_FAILURE;
    }
    if (after <= before) {
        std::printf("FAIL: Present wurde nicht abgefangen (counter %llu -> %llu)\n", before, after);
        return EXIT_FAILURE;
    }

    std::printf("OK: Present abgefangen (%llu Aufrufe), Hooks installiert und entfernt\n", after - before);
    return EXIT_SUCCESS;
}
