#pragma once

#include <windows.h>
#if defined(_WIN32)
#include <d3d11.h>
#include <dxgi.h>
#include <dxgi1_2.h>
#endif
#include <vulkan/vulkan.h>
#include <string>
#include <vector>
#include <atomic>
#include <mutex>
#include <condition_variable>
#include <queue>
#include <thread>
#include <chrono>
#include <functional>
#include <unordered_map>
#include <nlohmann/json.hpp>

#if defined(_WIN32)
// D3D11 hook signatures (IDXGISwapChain vtable: Present=8, ResizeBuffers=13, Present1=22)
typedef HRESULT(STDMETHODCALLTYPE* IDXGISwapChain_Present_t)(IDXGISwapChain*, UINT, UINT);
typedef HRESULT(STDMETHODCALLTYPE* IDXGISwapChain_Present1_t)(IDXGISwapChain*, UINT, UINT,
                                                              const DXGI_PRESENT_PARAMETERS*);
typedef HRESULT(STDMETHODCALLTYPE* IDXGISwapChain_ResizeBuffers_t)(IDXGISwapChain*, UINT, UINT,
                                                                   UINT, DXGI_FORMAT, UINT);
#endif

namespace jimmy {

// Configuration structures
struct UpscaleConfig {
    enum class Mode : uint32_t {
        Off = 0,
        IntegerScaling = 1,
        FSR2 = 2,
        FSR3 = 3,
        XeSS = 4
    };
    
    enum class FrameGenMode : uint32_t {
        Off = 0,
        FSR3 = 1
    };
    
    enum class Quality : uint32_t {
        UltraQuality = 0,
        Quality = 1,
        Balanced = 2,
        Performance = 3,
        UltraPerformance = 4
    };
    
    Mode mode = Mode::Off;
    FrameGenMode frameGen = FrameGenMode::Off;
    Quality quality = Quality::Balanced;
    float sharpness = 0.0f;
    bool enableHDR = false;
    float customResolutionScale = 1.0f;
    uint32_t swapchainFormat = 0; // VkFormat for XeSS (e.g., VK_FORMAT_R8G8B8A8_UNORM)
    bool xeSSRequireGameMV = false; // Require game-provided motion vectors for XeSS (fail if unavailable)
};

// Global configuration shared between Vulkan layer and IPC server
extern UpscaleConfig g_currentConfig;

struct IPCMessage {
    enum class Type : uint32_t {
        ConfigUpdate = 1,
        Shutdown = 2,
        StatusQuery = 3,
        StatusResponse = 4
    };
    
    Type type = Type::ConfigUpdate;
    UpscaleConfig config;
    uint32_t processId = 0;
    char padding[64]; // For future expansion
};

// Named pipe names
constexpr const char* IPC_PIPE_NAME = "\\\\.\\pipe\\jimmy_upscaling_ipc";
constexpr const char* IPC_PIPE_EVENT = "Global\\JimMyUpscalingIPCEvent";

// Logging
enum class LogLevel : uint32_t {
    Debug = 0,
    Info = 1,
    Warning = 2,
    Error = 3
};

void LogMessage(LogLevel level, const char* format, ...);
void InitializeLogging();
void ShutdownLogging();

// Configuration management
bool LoadConfigFromFile(const wchar_t* path, UpscaleConfig& outConfig);
bool SaveConfigToFile(const wchar_t* path, const UpscaleConfig& config);

// IPC Server/Client
class IPCServer {
public:
    IPCServer();
    ~IPCServer();
    
    bool Start();
    void Stop();
    
    // Callback for config updates
    using ConfigCallback = std::function<void(const UpscaleConfig&)>;
    void SetConfigCallback(ConfigCallback cb);
    
    // Callback for config queries (returns current config)
    using ConfigQueryCallback = std::function<void(UpscaleConfig&)>;
    void SetConfigQueryCallback(ConfigQueryCallback cb);
    
private:
    HANDLE m_pipeHandle = INVALID_HANDLE_VALUE;
    HANDLE m_threadHandle = nullptr;
    std::atomic<bool> m_running{false};
    ConfigCallback m_configCallback;
    ConfigQueryCallback m_configQueryCallback;
    
    static DWORD WINAPI ServerThreadProc(LPVOID lpParameter);
    void ProcessClient(HANDLE hPipe);
};

class IPCClient {
public:
    IPCClient();
    ~IPCClient();
    
    bool Connect(uint32_t timeoutMs = 5000);
    void Disconnect();
    
    bool SendConfig(const UpscaleConfig& config);
    bool SendShutdown();
    bool QueryStatus(UpscaleConfig& outConfig);
    
private:
    HANDLE m_pipeHandle = INVALID_HANDLE_VALUE;
    bool m_connected = false;
};

// Utility functions
std::wstring GetModuleDirectory();
std::wstring GetConfigPath();
bool FileExists(const wchar_t* path);

// Vulkan upscaling dispatch
void DispatchUpscaling(VkCommandBuffer cmdBuffer, VkImage srcImage, VkImage dstImage,
                       const UpscaleConfig& config);

#if defined(_WIN32)
// Post-present upscaling dispatch (called from the Present hook)
void DispatchUpscalingD3D11(IDXGISwapChain* swapChain, const UpscaleConfig& config);

// CAS (Contrast Adaptive Sharpening) post-sharpen for D3D11
// Uses AMD FidelityFX CAS algorithm ported to compute shader
bool InitializeCasResources(ID3D11Device* device);
void CleanupCasResources();
void DispatchCas(ID3D11DeviceContext* context, ID3D11ShaderResourceView* inputSRV, ID3D11UnorderedAccessView* outputUAV,
                 uint32_t inputWidth, uint32_t inputHeight, uint32_t outputWidth, uint32_t outputHeight, float sharpness);
#endif

} // namespace jimmy