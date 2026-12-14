// Jim-My Vulkan Implicit Layer - C-05 Stage 1-3: Core Structs + Instance/Device Management + Hooks + Trampolines

#include "jimmy_common.h"
#include <vulkan/vulkan.h>
#include <vulkan/vk_layer.h>
#include <cstring>
#include <mutex>
#include <unordered_map>
#include <vector>
#include <nlohmann/json.hpp>

#if defined(_WIN32) && defined(FFX_SDK_AVAILABLE)
#include <windows.h>
// FidelityFX SDK 2.4.0 unified API
#include <ffx_api.h>
#include <ffx_api_types.h>
#include <vk/ffx_api_vk.h>
#include <ffx_upscale.h>
#endif

#if defined(_WIN32) && defined(XESS_VK_AVAILABLE)
#include <xess/xess_vk.h>
#endif

// XeSS quality setting constants (match XeSS SDK xess_quality_settings_t).
// Defined explicitly to avoid relying on SDK header when XESS_VK_AVAILABLE=0.
#ifndef XESS_QUALITY_SETTING_ULTRA_QUALITY
#define XESS_QUALITY_SETTING_ULTRA_QUALITY 0
#endif
#ifndef XESS_QUALITY_SETTING_QUALITY
#define XESS_QUALITY_SETTING_QUALITY 1
#endif
#ifndef XESS_QUALITY_SETTING_BALANCED
#define XESS_QUALITY_SETTING_BALANCED 2
#endif
#ifndef XESS_QUALITY_SETTING_PERFORMANCE
#define XESS_QUALITY_SETTING_PERFORMANCE 3
#endif
#ifndef XESS_QUALITY_SETTING_ULTRA_PERFORMANCE
#define XESS_QUALITY_SETTING_ULTRA_PERFORMANCE 4
#endif
#ifndef XESS_QUALITY_SETTING_AUTO
#define XESS_QUALITY_SETTING_AUTO 0xFFFFFFFF
#endif

// ============================================================================
// Forward declarations
// ============================================================================
struct SwapchainInfo;
struct DeviceState;
struct InstanceState;

// ============================================================================
// Global state
// ============================================================================
std::mutex g_instancesMutex;
using InstanceStatePtr = std::shared_ptr<InstanceState>;
std::unordered_map<VkInstance, InstanceStatePtr> g_instances;

PFN_vkGetInstanceProcAddr g_nextGIPA = nullptr;
PFN_vkGetDeviceProcAddr g_nextGDPA = nullptr;
PFN_vkCreateInstance g_nextCreateInstance = nullptr;

// TASK-017: command buffer -> device, needed by vkCmd* hooks (no device argument).
std::mutex g_commandBufferMutex;
std::unordered_map<VkCommandBuffer, VkDevice> g_commandBufferDevices;
VkDevice g_lastCreatedDevice = VK_NULL_HANDLE;
PFN_vkCreateDevice g_nextCreateDevice = nullptr;

// TASK-017: vkCmd* hooks have no device argument. When the command-buffer lookup
// fails there is no DeviceState to count on, so this miss is global.
std::atomic<uint64_t> g_cmdBufferDeviceMisses{0};

// IPC server for config updates (started once per process)
static jimmy::IPCServer* g_ipcServer = nullptr;
static std::atomic<bool> g_ipcServerInitialized{false};

// Forward declarations for trampolines (needed for function pointer casts)
VkResult VKAPI_CALL JimmyCreateInstance(const VkInstanceCreateInfo* pCreateInfo, const VkAllocationCallbacks* pAllocator, VkInstance* pInstance);
VkResult VKAPI_CALL JimmyCreateDevice(VkPhysicalDevice physicalDevice, const VkDeviceCreateInfo* pCreateInfo, const VkAllocationCallbacks* pAllocator, VkDevice* pDevice);
PFN_vkVoidFunction VKAPI_CALL JimmyGetDeviceProcAddr(VkDevice device, const char* pName);

// Forward declaration for IPC server initialization
static void InitializeIpcServer(InstanceStatePtr instanceState);

// Fallback XeSS types when SDK not available (the PFN aliases below are needed
// in both builds: they are our own function-pointer signatures).
#if !defined(XESS_VK_AVAILABLE)
using xess_context_handle_t = void*;
using xess_quality_settings_t = int;
using xess_result_t = int;
constexpr uint32_t XESS_INIT_FLAG_NONE = 0;
#endif
// Flag parameter type used by our PFN aliases (SDK passes plain uint32_t).
using XessInitFlags = uint32_t;

using PFN_xessVKCreateContext = xess_result_t(*)(VkInstance, VkPhysicalDevice, VkDevice, xess_context_handle_t*);
using PFN_xessVKInit = xess_result_t(*)(xess_context_handle_t, const void*);
using PFN_xessVKExecute = xess_result_t(*)(xess_context_handle_t, VkCommandBuffer, const void*);
using PFN_xessVKBuildPipelines = xess_result_t(*)(xess_context_handle_t, VkPipelineCache, bool, XessInitFlags);
using PFN_xessDestroyContext = xess_result_t(*)(xess_context_handle_t);
using PFN_xessGetInputResolution = void(*)(xess_context_handle_t, uint32_t*, uint32_t*);
using PFN_xessGetOptimalInputResolution = void(*)(xess_context_handle_t, uint32_t*, uint32_t*, xess_quality_settings_t);
using PFN_xessCreateContext = xess_result_t(*)(void*, const void*);
using PFN_xessExecute = xess_result_t(*)(void*, const void*);
using PFN_xessGetJitterScale = xess_result_t(*)(xess_context_handle_t, float*, float*);

// TASK-017 Step 3.7: gate evidence bundled once for the consumption gate and
// the state-based diagnostic. Read-only; a closed gate always means generic fallback.
struct GameSignalGateStatus {
    bool formatOk = false;
    bool layoutOk = false;
    bool viewsOk = false;
    bool sizeOk = false;
    bool transferOk = false;
    bool canConsume = false;
    VkImageLayout depthLayout = VK_IMAGE_LAYOUT_UNDEFINED;
    VkImageLayout motionVectorLayout = VK_IMAGE_LAYOUT_UNDEFINED;
};

// ============================================================================
// Swapchain Info
// ============================================================================
struct SwapchainInfo {
    VkDevice device = VK_NULL_HANDLE;
    VkPhysicalDevice physicalDevice = VK_NULL_HANDLE;
    VkFormat format = VK_FORMAT_UNDEFINED;
    VkExtent2D extent{};
    VkSwapchainKHR swapchain = VK_NULL_HANDLE;
    
    VkPipelineLayout pipelineLayout = VK_NULL_HANDLE;
    VkPipeline pipeline = VK_NULL_HANDLE;
    VkDescriptorSetLayout descriptorSetLayout = VK_NULL_HANDLE;
    VkDescriptorPool descriptorPool = VK_NULL_HANDLE;
    VkDescriptorSet descriptorSet = VK_NULL_HANDLE;
    VkCommandPool commandPool = VK_NULL_HANDLE;
    
    struct CmdBufferEntry {
        VkCommandBuffer cmdBuffer = VK_NULL_HANDLE;
        VkFence fence = VK_NULL_HANDLE;
        bool inUse = false;
    };
    std::vector<CmdBufferEntry> cmdBuffers;
    uint32_t currentCmdBufferIndex = 0;
    std::vector<VkImage> images;
    std::vector<VkImageView> imageViews;
    VkSampler sampler = VK_NULL_HANDLE;
    VkExtent2D imageExtent{};
    bool resourcesCreated = false;
    uint32_t queueFamilyIndex = UINT32_MAX;
    VkQueue graphicsQueue = VK_NULL_HANDLE;
    
#if defined(FFX_SDK_AVAILABLE)
    // Unified FFX API state (per-swapchain)
    std::unordered_map<VkSwapchainKHR, ffxContext> ffxUpscaleContexts;
    bool ffxContextsCreated = false;
    uint32_t ffxFrameIndex = 0;
    FfxApiDimensions2D ffxRenderSize{};
    FfxApiDimensions2D ffxDisplaySize{};
#endif

    // XeSS members (always present, use fallback types when SDK not available)
    xess_context_handle_t xessContext = nullptr;
    bool xessContextCreated = false;
    uint32_t xessFrameIndex = 0;
    XessInitFlags xessFlags = XESS_INIT_FLAG_NONE;
    uint32_t xessRenderWidth = 0;
    uint32_t xessRenderHeight = 0;
    uint32_t xessDisplayWidth = 0;
    uint32_t xessDisplayHeight = 0;
    VkImageView xessColorImageView = VK_NULL_HANDLE;
    VkImageView xessOutputImageView = VK_NULL_HANDLE;
    VkImageView xessMotionVectorImageView = VK_NULL_HANDLE;
    VkImageView xessDepthImageView = VK_NULL_HANDLE;
    VkImage xessColorImage = VK_NULL_HANDLE;
    VkImage xessOutputImage = VK_NULL_HANDLE;
    VkImage xessMotionVectorImage = VK_NULL_HANDLE;
    VkImage xessDepthImage = VK_NULL_HANDLE;
    VkDeviceMemory xessColorMemory = VK_NULL_HANDLE;
    VkDeviceMemory xessOutputMemory = VK_NULL_HANDLE;
    VkDeviceMemory xessMotionVectorMemory = VK_NULL_HANDLE;
    VkDeviceMemory xessDepthMemory = VK_NULL_HANDLE;
    VkImageLayout xessColorLayout = VK_IMAGE_LAYOUT_UNDEFINED;
    VkImageLayout xessOutputLayout = VK_IMAGE_LAYOUT_UNDEFINED;
    VkImageLayout xessMotionVectorLayout = VK_IMAGE_LAYOUT_UNDEFINED;
    VkImageLayout xessDepthLayout = VK_IMAGE_LAYOUT_UNDEFINED;
    bool xessResourcesValid = false;
    bool xessFeaturesValidated = false;
    
    // Back-reference to instance state for O(1) lookups
    InstanceState* instanceState = nullptr;
    
    // Game-provided MV/Depth availability (set only after render-pass correlation)
    bool hasGameMotionVectors = false;
    bool hasGameDepth = false;
    bool xeSSRequireGameMV = false;

    // TASK-017 Step 2: correlation evidence is available, but the SDK path still
    // lacks the game color-input copy. Keep consumption off until that exists.
    // ponytail: flip to true only together with the color input path (Step 3).
    bool gameSignalConsumptionEnabled = false;

    // Correlated game inputs (valid while hasGame* is true)
    VkImage gameDepthImage = VK_NULL_HANDLE;
    VkImage gameMotionVectorImage = VK_NULL_HANDLE;
    VkFormat gameDepthFormat = VK_FORMAT_UNDEFINED;
    VkFormat gameMotionVectorFormat = VK_FORMAT_UNDEFINED;
    VkImageLayout gameDepthLayout = VK_IMAGE_LAYOUT_UNDEFINED;
    VkImageLayout gameMotionVectorLayout = VK_IMAGE_LAYOUT_UNDEFINED;
    uint32_t gameDepthWidth = 0;
    uint32_t gameDepthHeight = 0;
    uint32_t gameMotionVectorWidth = 0;
    uint32_t gameMotionVectorHeight = 0;
    VkImageView gameDepthImageView = VK_NULL_HANDLE;
    VkImageView gameMotionVectorImageView = VK_NULL_HANDLE;

    // TASK-017 Step 3: swapchain usage, needed to verify the color round-trip
    // (TRANSFER_SRC into the layer color image, TRANSFER_DST back to the swapchain).
    VkImageUsageFlags imageUsage = 0;
    
    // One-time warning flags
    bool xessWarnedMissingMV = false;
    bool xessWarnedMissingDepth = false;

    // TASK-017: one-time diagnostic for passively tracked game MV/Depth candidates
    bool gameSignalReported = false;
    bool gameSignalConsumptionWarned = false;
    bool gameSignalGateDiagLogged = false;
    GameSignalGateStatus lastLoggedGateStatus;
    bool presentLogged = false;
};

// TASK-017: A tracked image matching a game depth/MV heuristic. Never owned or
// destroyed by the layer; only used to build correlation evidence.
struct GameImageSignal {
    VkImage image = VK_NULL_HANDLE;
    VkFormat format = VK_FORMAT_UNDEFINED;
    uint32_t width = 0;
    uint32_t height = 0;
};

// Up to 4 candidates per role: shadow/SSAO/auxiliary images must not evict the
// main target. Selection prefers exact render size, then most recent use.
constexpr uint32_t kMaxGameSignalCandidates = 4;

struct GameImageSignalList {
    GameImageSignal items[kMaxGameSignalCandidates];
    uint32_t count = 0;
};

// Per-image evidence collected from render-pass/framebuffer/barrier tracking.
struct GameImageState {
    VkFormat format = VK_FORMAT_UNDEFINED;
    uint32_t width = 0;
    uint32_t height = 0;
    VkImageAspectFlags aspect = 0;
    VkImageLayout lastLayout = VK_IMAGE_LAYOUT_UNDEFINED;
    VkImageUsageFlags usage = 0;       // TASK-017 Step 12: for MV prioritization in compute/raytracing paths
    bool depthAttachmentUsed = false;
    bool colorAttachmentUsed = false;
    uint32_t renderPassHitCount = 0;  // TASK-017: number of times hit in renderpass
    uint64_t lastUse = 0;
};

struct TrackedImageView {
    VkImage image = VK_NULL_HANDLE;
    VkFormat format = VK_FORMAT_UNDEFINED;
};

struct TrackedFramebuffer {
    VkImage depthImage = VK_NULL_HANDLE;
    VkImageLayout depthFinalLayout = VK_IMAGE_LAYOUT_UNDEFINED;
    std::vector<VkImage> colorImages;
    std::vector<VkImageLayout> colorFinalLayouts;
    uint32_t width = 0;
    uint32_t height = 0;
};

// ============================================================================
// Device State (one per VkDevice)
// ============================================================================
struct DeviceState {
    VkDevice device = VK_NULL_HANDLE;
    VkPhysicalDevice physicalDevice = VK_NULL_HANDLE;
    
    PFN_vkGetDeviceProcAddr nextGDPA = nullptr;
    PFN_vkCreateSwapchainKHR origCreateSwapchain = nullptr;
    PFN_vkDestroySwapchainKHR origDestroySwapchain = nullptr;
    PFN_vkQueuePresentKHR origQueuePresent = nullptr;
    PFN_vkAcquireNextImageKHR origAcquireNext = nullptr;
    PFN_vkCreateImage origCreateImage = nullptr;
    PFN_vkDestroyImage origDestroyImage = nullptr;
    PFN_vkCreateImageView origCreateImageView = nullptr;
    PFN_vkDestroyImageView origDestroyImageView = nullptr;
    PFN_vkCreateFramebuffer origCreateFramebuffer = nullptr;
    PFN_vkDestroyFramebuffer origDestroyFramebuffer = nullptr;
    PFN_vkAllocateCommandBuffers origAllocateCommandBuffers = nullptr;
    PFN_vkFreeCommandBuffers origFreeCommandBuffers = nullptr;
    PFN_vkCmdBeginRenderPass origCmdBeginRenderPass = nullptr;
    PFN_vkCmdBeginRenderPass2 origCmdBeginRenderPass2 = nullptr;
    PFN_vkCmdBeginRendering origCmdBeginRendering = nullptr;
    PFN_vkCmdPipelineBarrier origCmdPipelineBarrier = nullptr;
    PFN_vkCmdPipelineBarrier2 origCmdPipelineBarrier2 = nullptr;
    PFN_vkCreateRenderPass origCreateRenderPass = nullptr;
    PFN_vkCreateRenderPass2 origCreateRenderPass2 = nullptr;
    
    // TASK-017 Step 2: render-pass correlation evidence (no image ownership)
    GameImageSignalList gameDepthCandidates;
    GameImageSignalList gameMotionVectorCandidates;
    std::unordered_map<VkImage, GameImageState> gameImages;
    std::unordered_map<VkImageView, TrackedImageView> gameImageViews;
    std::unordered_map<VkFramebuffer, TrackedFramebuffer> gameFramebuffers;
    // TASK-017: renderPass handle -> finalLayout per attachment index.
    std::unordered_map<VkRenderPass, std::vector<VkImageLayout>> renderPassFinalLayouts;
    uint64_t gameUseCounter = 0;
    std::atomic<uint64_t> renderPass2Count{0};

    // TASK-017: cmd-path instrumentation. Counts are atomic because hooks may run
    // on multiple threads; the handle-match flags below live under gameSignalMutex.
    std::atomic<uint64_t> renderPassCount{0};
    std::atomic<uint64_t> beginRenderingCount{0};
    std::atomic<uint64_t> pipelineBarrierCount{0};
    std::atomic<uint64_t> missFramebufferCount{0};
    std::atomic<uint64_t> missImageViewCount{0};
    std::atomic<uint64_t> missBarrierImageCount{0};

    // Selected depth/MV handles mirrored from the swapchain correlation, plus
    // bit0-2 = depth hit in renderpass/rendering/barrier, bit3-5 = MV.
    VkImage matchedDepthImage = VK_NULL_HANDLE;
    VkImage matchedMotionVectorImage = VK_NULL_HANDLE;
    uint32_t handleHits = 0;
    uint32_t handleHitsLogged = 0;
    bool handleSelectionLogged = false;
    std::mutex gameSignalMutex;  // guards all tracking fields above

    // Resolved once at device creation (instance-level calls are unsafe in device hooks)
    uint32_t graphicsQueueFamilyIndex = UINT32_MAX;
    VkQueue graphicsQueue = VK_NULL_HANDLE;
    
    // Back-reference to owning instance state
    InstanceState* instanceState = nullptr;
    
#if defined(FFX_SDK_AVAILABLE)
    // Unified FFX API state (replaces legacy FfxBackendContext/FfxInterface)
    struct FfxUpscaleState {
        // Function pointers loaded from amd_fidelityfx_loader_vk.dll
        PfnFfxCreateContext   ffxCreateContext = nullptr;
        PfnFfxDestroyContext  ffxDestroyContext = nullptr;
        PfnFfxConfigure       ffxConfigure = nullptr;
        PfnFfxQuery           ffxQuery = nullptr;
        PfnFfxDispatch        ffxDispatch = nullptr;
        
        // Per-swapchain upscale contexts
        std::unordered_map<VkSwapchainKHR, ffxContext> upscaleContexts;
        
        // Per-swapchain resources (created/destroyed with context)
        std::unordered_map<VkSwapchainKHR, VkImage> colorImages;
        std::unordered_map<VkSwapchainKHR, VkImageView> colorImageViews;
        std::unordered_map<VkSwapchainKHR, VkImage> outputImages;
        std::unordered_map<VkSwapchainKHR, VkImageView> outputImageViews;
        std::unordered_map<VkSwapchainKHR, VkDeviceMemory> colorMemories;
        std::unordered_map<VkSwapchainKHR, VkDeviceMemory> outputMemories;
        
        HMODULE loaderModule = nullptr;
        bool initialized = false;
    };
    FfxUpscaleState ffxUpscale;
#endif

#if defined(XESS_VK_AVAILABLE)
    xess_context_handle_t xessContext = nullptr;
    bool xessInitialized = false;
#endif

    std::unordered_map<VkSwapchainKHR, SwapchainInfo> swapchains;
    std::mutex swapchainMutex;
};

// ============================================================================
// Instance State (one per VkInstance)
// ============================================================================
struct InstanceState {
    VkInstance instance = VK_NULL_HANDLE;
    PFN_vkGetInstanceProcAddr nextGIPA = nullptr;
    PFN_vkCreateDevice nextCreateDevice = nullptr;
    bool layerInitialized = false;
    
    // Per-instance upscale config (replaces global g_currentConfig)
    jimmy::UpscaleConfig config;
    std::mutex configMutex;
    
#if defined(FFX_SDK_AVAILABLE)
    // Unified FFX API loader state (replaces legacy per-effect modules)
    struct FfxLoaderState {
        HMODULE loaderModule = nullptr;
        
        // Unified API function pointers (loaded from amd_fidelityfx_loader_vk.dll)
        PfnFfxCreateContext  ffxCreateContext = nullptr;
        PfnFfxDestroyContext ffxDestroyContext = nullptr;
        PfnFfxConfigure      ffxConfigure = nullptr;
        PfnFfxQuery          ffxQuery = nullptr;
        PfnFfxDispatch       ffxDispatch = nullptr;
        
        bool initialized = false;
    };
    FfxLoaderState ffxLoader;
#endif

// XeSS state (always present, uses fallback types when SDK not available)
    struct XessState {
        HMODULE xessModule = nullptr;
        PFN_xessVKCreateContext xessVKCreateContext = nullptr;
        PFN_xessVKInit xessVKInit = nullptr;
        PFN_xessVKExecute xessVKExecute = nullptr;
        PFN_xessVKBuildPipelines xessVKBuildPipelines = nullptr;
        PFN_xessDestroyContext xessDestroyContext = nullptr;
        PFN_xessGetInputResolution xessGetInputResolution = nullptr;
        PFN_xessGetOptimalInputResolution xessGetOptimalInputResolution = nullptr;
        PFN_xessGetJitterScale xessGetJitterScale = nullptr;
        PFN_xessCreateContext xessCreateContext = nullptr;
        PFN_xessExecute xessExecute = nullptr;
        bool initialized = false;
    };
    XessState xessState;

    std::mutex instanceMutex;
    std::unordered_map<VkDevice, DeviceState*> devices;
};
 
// ============================================================================
// Shared Helper Functions (needed by FFX/XeSS sections)
// ============================================================================
 
// Helper to find DEVICE_LOCAL memory type
static uint32_t FindMemoryType(VkPhysicalDevice physicalDevice, uint32_t typeFilter, VkMemoryPropertyFlags properties) {
    VkPhysicalDeviceMemoryProperties memProperties;
    vkGetPhysicalDeviceMemoryProperties(physicalDevice, &memProperties);
    for (uint32_t i = 0; i < memProperties.memoryTypeCount; ++i) {
        if ((typeFilter & (1 << i)) && (memProperties.memoryTypes[i].propertyFlags & properties) == properties) {
            return i;
        }
    }
    return UINT32_MAX;
}
 
// Find device state from device handle
static DeviceState* FindDeviceStateFromDevice(VkDevice device) {
    std::lock_guard<std::mutex> lock(g_instancesMutex);
    for (auto& [instance, instanceState] : g_instances) {
        std::lock_guard<std::mutex> lock2(instanceState->instanceMutex);
        auto it = instanceState->devices.find(device);
        if (it != instanceState->devices.end()) {
            return it->second;
        }
    }
    return nullptr;
}
 
// Resolve device function pointer through layer chain
template <typename Func>
static Func ResolveDeviceProc(DeviceState* deviceState, VkDevice device, const char* name) {
    if (device == VK_NULL_HANDLE) device = g_lastCreatedDevice;
    Func fn = nullptr;
    if (deviceState && deviceState->nextGDPA && device != VK_NULL_HANDLE) {
        fn = reinterpret_cast<Func>(deviceState->nextGDPA(device, name));
    }
    if (!fn && g_nextGDPA && device != VK_NULL_HANDLE) {
        fn = reinterpret_cast<Func>(g_nextGDPA(device, name));
    }
    return fn;
}
 
// Shared image layout transition helper (used by both XeSS and FFX)
static void ImageBarrier(PFN_vkCmdPipelineBarrier cmdPipelineBarrier, VkCommandBuffer cmd, VkImage image,
                         VkImageAspectFlags aspect, VkImageLayout oldLayout, VkImageLayout newLayout,
                         VkAccessFlags srcAccess, VkAccessFlags dstAccess,
                         VkPipelineStageFlags srcStage, VkPipelineStageFlags dstStage) {
    VkImageMemoryBarrier barrier{VK_STRUCTURE_TYPE_IMAGE_MEMORY_BARRIER};
    barrier.srcAccessMask = srcAccess;
    barrier.dstAccessMask = dstAccess;
    barrier.oldLayout = oldLayout;
    barrier.newLayout = newLayout;
    barrier.srcQueueFamilyIndex = VK_QUEUE_FAMILY_IGNORED;
    barrier.dstQueueFamilyIndex = VK_QUEUE_FAMILY_IGNORED;
    barrier.image = image;
    barrier.subresourceRange = {aspect, 0, 1, 0, 1};
    cmdPipelineBarrier(cmd, srcStage, dstStage, 0, 0, nullptr, 0, nullptr, 1, &barrier);
}
 
// ============================================================================
// FFX/XeSS Helper Types
// ============================================================================
 
#if defined(FFX_SDK_AVAILABLE)
// Unified FFX API resource wrapper for Vulkan
struct FfxApiResourceVk {
    FfxApiResource resource = {};
    VkImage image = VK_NULL_HANDLE;
    VkImageView view = VK_NULL_HANDLE;
    VkFormat format = VK_FORMAT_UNDEFINED;
    uint32_t width = 0;
    uint32_t height = 0;
    VkDeviceMemory memory = VK_NULL_HANDLE;
    bool valid = false;
};

// Initialize the unified FFX API loader (loads amd_fidelityfx_loader_vk.dll)
static bool InitializeFfxLoader(InstanceState* instanceState) {
    if (!instanceState || instanceState->ffxLoader.initialized) {
        return instanceState && instanceState->ffxLoader.initialized;
    }
    
    // Load the loader DLL which will resolve effect DLLs
    HMODULE loaderModule = LoadLibraryW(L"amd_fidelityfx_loader_vk.dll");
    if (!loaderModule) {
        jimmy::LogMessage(jimmy::LogLevel::Error, "FFX: Failed to load amd_fidelityfx_loader_vk.dll (GetLastError=%lu)", GetLastError());
        return false;
    }
    
    // Get unified API function pointers
    instanceState->ffxLoader.ffxCreateContext = (PfnFfxCreateContext)GetProcAddress(loaderModule, "ffxCreateContext");
    instanceState->ffxLoader.ffxDestroyContext = (PfnFfxDestroyContext)GetProcAddress(loaderModule, "ffxDestroyContext");
    instanceState->ffxLoader.ffxConfigure = (PfnFfxConfigure)GetProcAddress(loaderModule, "ffxConfigure");
    instanceState->ffxLoader.ffxQuery = (PfnFfxQuery)GetProcAddress(loaderModule, "ffxQuery");
    instanceState->ffxLoader.ffxDispatch = (PfnFfxDispatch)GetProcAddress(loaderModule, "ffxDispatch");
    
    if (!instanceState->ffxLoader.ffxCreateContext || !instanceState->ffxLoader.ffxDestroyContext ||
        !instanceState->ffxLoader.ffxConfigure || !instanceState->ffxLoader.ffxQuery ||
        !instanceState->ffxLoader.ffxDispatch) {
        jimmy::LogMessage(jimmy::LogLevel::Error, "FFX: Failed to get required function pointers from loader DLL");
        FreeLibrary(loaderModule);
        return false;
    }
    
    instanceState->ffxLoader.loaderModule = loaderModule;
    instanceState->ffxLoader.initialized = true;
    jimmy::LogMessage(jimmy::LogLevel::Info, "FFX: Unified API loader initialized successfully");
    return true;
}

// Shutdown the FFX loader
static void ShutdownFfxLoader(InstanceState* instanceState) {
    if (instanceState && instanceState->ffxLoader.loaderModule) {
        FreeLibrary(instanceState->ffxLoader.loaderModule);
        instanceState->ffxLoader.loaderModule = nullptr;
        instanceState->ffxLoader.initialized = false;
        instanceState->ffxLoader.ffxCreateContext = nullptr;
        instanceState->ffxLoader.ffxDestroyContext = nullptr;
        instanceState->ffxLoader.ffxConfigure = nullptr;
        instanceState->ffxLoader.ffxQuery = nullptr;
        instanceState->ffxLoader.ffxDispatch = nullptr;
        jimmy::LogMessage(jimmy::LogLevel::Info, "FFX: Loader shut down");
    }
}

// Helper to create FfxApiResource from Vulkan image
static FfxApiResource CreateFfxApiResourceVk(VkDevice device, VkPhysicalDevice physicalDevice,
                                              VkImage image, VkImageView view, VkFormat format,
                                              uint32_t width, uint32_t height, uint32_t state) {
    VkImageCreateInfo createInfo{VK_STRUCTURE_TYPE_IMAGE_CREATE_INFO};
    // We need the original create info to build the resource description
    // For simplicity, we'll construct a minimal description
    FfxApiResourceDescription desc{};
    desc.flags = FFX_API_RESOURCE_FLAGS_NONE;
    desc.usage = FFX_API_RESOURCE_USAGE_READ_ONLY;
    desc.width = width;
    desc.height = height;
    desc.mipCount = 1;
    desc.format = ffxApiGetSurfaceFormatVK(format);
    desc.type = FFX_API_RESOURCE_TYPE_TEXTURE2D;
    desc.depth = 1;
    
    // Check for depth/stencil
    if (ffxApiIsDepthFormat(format)) {
        desc.usage |= FFX_API_RESOURCE_USAGE_DEPTHTARGET;
    }
    
    return ffxApiGetResourceVK(image, desc, state);
}

// Create upscale resources for a swapchain (color input + output images)
static bool CreateFfxUpscaleResources(VkDevice device, VkPhysicalDevice physicalDevice,
                                       DeviceState* deviceState, SwapchainInfo& info,
                                       const VkExtent2D& extent, VkFormat format) {
    // Color input image (at render resolution)
    VkImageCreateInfo imageInfo{VK_STRUCTURE_TYPE_IMAGE_CREATE_INFO};
    imageInfo.imageType = VK_IMAGE_TYPE_2D;
    imageInfo.extent = {extent.width, extent.height, 1};
    imageInfo.mipLevels = 1;
    imageInfo.arrayLayers = 1;
    imageInfo.samples = VK_SAMPLE_COUNT_1_BIT;
    imageInfo.tiling = VK_IMAGE_TILING_OPTIMAL;
    imageInfo.initialLayout = VK_IMAGE_LAYOUT_UNDEFINED;
    imageInfo.sharingMode = VK_SHARING_MODE_EXCLUSIVE;
    imageInfo.format = format;
    imageInfo.usage = VK_IMAGE_USAGE_SAMPLED_BIT | VK_IMAGE_USAGE_STORAGE_BIT |
                      VK_IMAGE_USAGE_COLOR_ATTACHMENT_BIT | VK_IMAGE_USAGE_TRANSFER_DST_BIT;
    
    VkMemoryAllocateInfo allocInfo{VK_STRUCTURE_TYPE_MEMORY_ALLOCATE_INFO};
    VkMemoryRequirements memReqs;
    
    uint32_t memTypeIndex = FindMemoryType(physicalDevice, 0xFFFFFFFF, VK_MEMORY_PROPERTY_DEVICE_LOCAL_BIT);
    if (memTypeIndex == UINT32_MAX) {
        jimmy::LogMessage(jimmy::LogLevel::Error, "FFX: Failed to find DEVICE_LOCAL memory type");
        return false;
    }
    
    // Color image
    VkImage colorImage = VK_NULL_HANDLE;
    if (vkCreateImage(device, &imageInfo, nullptr, &colorImage) != VK_SUCCESS) return false;
    vkGetImageMemoryRequirements(device, colorImage, &memReqs);
    allocInfo.allocationSize = memReqs.size;
    allocInfo.memoryTypeIndex = memTypeIndex;
    VkDeviceMemory colorMemory = VK_NULL_HANDLE;
    if (vkAllocateMemory(device, &allocInfo, nullptr, &colorMemory) != VK_SUCCESS) {
        vkDestroyImage(device, colorImage, nullptr);
        return false;
    }
    vkBindImageMemory(device, colorImage, colorMemory, 0);
    
    VkImageViewCreateInfo viewInfo{VK_STRUCTURE_TYPE_IMAGE_VIEW_CREATE_INFO};
    viewInfo.image = colorImage;
    viewInfo.viewType = VK_IMAGE_VIEW_TYPE_2D;
    viewInfo.format = format;
    viewInfo.subresourceRange = {VK_IMAGE_ASPECT_COLOR_BIT, 0, 1, 0, 1};
    VkImageView colorView = VK_NULL_HANDLE;
    vkCreateImageView(device, &viewInfo, nullptr, &colorView);
    
    // Output image (at display resolution)
    imageInfo.extent = {info.extent.width, info.extent.height, 1};
    imageInfo.usage = VK_IMAGE_USAGE_SAMPLED_BIT | VK_IMAGE_USAGE_STORAGE_BIT |
                      VK_IMAGE_USAGE_COLOR_ATTACHMENT_BIT | VK_IMAGE_USAGE_TRANSFER_SRC_BIT;
    
    VkImage outputImage = VK_NULL_HANDLE;
    if (vkCreateImage(device, &imageInfo, nullptr, &outputImage) != VK_SUCCESS) {
        vkDestroyImageView(device, colorView, nullptr);
        vkDestroyImage(device, colorImage, nullptr);
        vkFreeMemory(device, colorMemory, nullptr);
        return false;
    }
    vkGetImageMemoryRequirements(device, outputImage, &memReqs);
    allocInfo.allocationSize = memReqs.size;
    VkDeviceMemory outputMemory = VK_NULL_HANDLE;
    if (vkAllocateMemory(device, &allocInfo, nullptr, &outputMemory) != VK_SUCCESS) {
        vkDestroyImage(device, outputImage, nullptr);
        vkDestroyImageView(device, colorView, nullptr);
        vkDestroyImage(device, colorImage, nullptr);
        vkFreeMemory(device, colorMemory, nullptr);
        return false;
    }
    vkBindImageMemory(device, outputImage, outputMemory, 0);
    
    viewInfo.image = outputImage;
    VkImageView outputView = VK_NULL_HANDLE;
    vkCreateImageView(device, &viewInfo, nullptr, &outputView);
    
    // Store in device state
    auto& upscale = deviceState->ffxUpscale;
    upscale.colorImages[info.swapchain] = colorImage;
    upscale.colorImageViews[info.swapchain] = colorView;
    upscale.outputImages[info.swapchain] = outputImage;
    upscale.outputImageViews[info.swapchain] = outputView;
    upscale.colorMemories[info.swapchain] = colorMemory;
    upscale.outputMemories[info.swapchain] = outputMemory;
    
    return true;
}

// Destroy upscale resources for a swapchain
static void DestroyFfxUpscaleResources(VkDevice device, DeviceState* deviceState, SwapchainInfo& info) {
    auto& upscale = deviceState->ffxUpscale;
    VkSwapchainKHR swapchain = info.swapchain;
    
    if (upscale.colorImageViews.count(swapchain)) {
        vkDestroyImageView(device, upscale.colorImageViews[swapchain], nullptr);
        upscale.colorImageViews.erase(swapchain);
    }
    if (upscale.colorImages.count(swapchain)) {
        vkDestroyImage(device, upscale.colorImages[swapchain], nullptr);
        upscale.colorImages.erase(swapchain);
    }
    if (upscale.colorMemories.count(swapchain)) {
        vkFreeMemory(device, upscale.colorMemories[swapchain], nullptr);
        upscale.colorMemories.erase(swapchain);
    }
    if (upscale.outputImageViews.count(swapchain)) {
        vkDestroyImageView(device, upscale.outputImageViews[swapchain], nullptr);
        upscale.outputImageViews.erase(swapchain);
    }
    if (upscale.outputImages.count(swapchain)) {
        vkDestroyImage(device, upscale.outputImages[swapchain], nullptr);
        upscale.outputImages.erase(swapchain);
    }
    if (upscale.outputMemories.count(swapchain)) {
        vkFreeMemory(device, upscale.outputMemories[swapchain], nullptr);
        upscale.outputMemories.erase(swapchain);
    }
}

// Create FFX upscale context for a swapchain using unified API
static void CreateFfxContexts(VkDevice device, VkSwapchainKHR swapchain, SwapchainInfo& info, const jimmy::UpscaleConfig& config) {
    DeviceState* deviceState = FindDeviceStateFromDevice(device);
    if (!deviceState) return;
    
    InstanceState* instanceState = deviceState->instanceState;
    if (!instanceState) return;
    
    // Initialize loader if not already done
    if (!InitializeFfxLoader(instanceState)) {
        jimmy::LogMessage(jimmy::LogLevel::Error, "FFX: Failed to initialize loader, skipping context creation");
        return;
    }
    
    // Create upscale resources
    if (!CreateFfxUpscaleResources(device, deviceState->physicalDevice, deviceState, info, info.extent, info.format)) {
        jimmy::LogMessage(jimmy::LogLevel::Error, "FFX: Failed to create upscale resources");
        return;
    }
    
    // Build create context descriptor chain
    ffxCreateBackendVKDesc backendDesc{};
    backendDesc.header.type = FFX_API_CREATE_CONTEXT_DESC_TYPE_BACKEND_VK;
    backendDesc.header.pNext = nullptr;
    backendDesc.deviceContext.vkDevice = device;
    backendDesc.deviceContext.vkPhysicalDevice = deviceState->physicalDevice;
    backendDesc.deviceContext.vkDeviceProcAddr = deviceState->nextGDPA ? deviceState->nextGDPA : g_nextGDPA;
    
    ffxCreateContextDescUpscale upscaleDesc{};
    upscaleDesc.header.type = FFX_API_CREATE_CONTEXT_DESC_TYPE_UPSCALE;
    upscaleDesc.header.pNext = &backendDesc.header;
    
    // Set flags based on config
    uint32_t flags = 0;
    if (config.enableHDR) flags |= FFX_UPSCALE_ENABLE_HIGH_DYNAMIC_RANGE;
    // Depth is typically inverted in Vulkan (1.0 = near, 0.0 = far)
    flags |= FFX_UPSCALE_ENABLE_DEPTH_INVERTED;
    upscaleDesc.flags = flags;
    
    upscaleDesc.maxRenderSize = {info.extent.width, info.extent.height};
    upscaleDesc.maxUpscaleSize = {info.extent.width, info.extent.height};
    upscaleDesc.fpMessage = [](uint32_t type, const wchar_t* msg) {
        jimmy::LogLevel level = (type == FFX_API_MESSAGE_TYPE_ERROR) ? jimmy::LogLevel::Error : jimmy::LogLevel::Warning;
        jimmy::LogMessage(level, "FFX: %ls", msg);
    };
    
    // Create context
    ffxContext context = nullptr;
    ffxReturnCode_t result = instanceState->ffxLoader.ffxCreateContext(&context, &upscaleDesc.header, nullptr);
    
    if (result != FFX_API_RETURN_OK) {
        jimmy::LogMessage(jimmy::LogLevel::Error, "FFX: ffxCreateContext failed with code %u", result);
        DestroyFfxUpscaleResources(device, deviceState, info);
        return;
    }
    
    // Store context
    auto& upscale = deviceState->ffxUpscale;
    upscale.upscaleContexts[swapchain] = context;
    info.ffxContextsCreated = true;
    
    jimmy::LogMessage(jimmy::LogLevel::Info, "FFX: Upscale context created for swapchain %p (%ux%u)", swapchain, info.extent.width, info.extent.height);
}

// Destroy FFX upscale context
static void DestroyFfxContexts(DeviceState* deviceState, SwapchainInfo& info) {
    if (!deviceState || !deviceState->instanceState) return;
    
    InstanceState* instanceState = deviceState->instanceState;
    if (!instanceState->ffxLoader.initialized) return;
    
    VkSwapchainKHR swapchain = info.swapchain;
    auto& upscale = deviceState->ffxUpscale;
    
    if (upscale.upscaleContexts.count(swapchain)) {
        ffxContext context = upscale.upscaleContexts[swapchain];
        ffxReturnCode_t result = instanceState->ffxLoader.ffxDestroyContext(&context, nullptr);
        if (result != FFX_API_RETURN_OK) {
            jimmy::LogMessage(jimmy::LogLevel::Warning, "FFX: ffxDestroyContext returned %u", result);
        }
        upscale.upscaleContexts.erase(swapchain);
    }
    
    DestroyFfxUpscaleResources(info.device, deviceState, info);
    info.ffxContextsCreated = false;
    
    jimmy::LogMessage(jimmy::LogLevel::Info, "FFX: Upscale context destroyed for swapchain %p", swapchain);
}

// Submit FFX upscale dispatch (mirrors XeSS SubmitXessDispatch pattern)
static void SubmitFfxDispatch(VkDevice device, SwapchainInfo& info, uint32_t imageIndex, const jimmy::UpscaleConfig& config) {
    DeviceState* deviceState = FindDeviceStateFromDevice(device);
    if (!deviceState) return;
    
    InstanceState* instanceState = deviceState->instanceState;
    if (!instanceState || !instanceState->ffxLoader.initialized) return;
    
    auto& upscale = deviceState->ffxUpscale;
    VkSwapchainKHR swapchain = info.swapchain;
    
    // Check context exists
    if (!upscale.upscaleContexts.count(swapchain)) return;
    ffxContext context = upscale.upscaleContexts[swapchain];
    
    // Check resources
    if (!upscale.colorImages.count(swapchain) || !upscale.outputImages.count(swapchain)) return;
    
    // Game depth/MV must be available (gate from C-01)
    if (!info.gameSignalConsumptionEnabled) return;
    if (!info.hasGameDepth || !info.hasGameMotionVectors) {
        // Optionally: could run without depth/MV but quality suffers
        if (info.xeSSRequireGameMV || true) { // Require MV for FFX too
            return;
        }
    }
    if (imageIndex >= info.images.size()) return;
    
    VkImage swapchainImage = info.images[imageIndex];
    if (swapchainImage == VK_NULL_HANDLE) return;
    
    // Resolve device functions
    auto allocateCommandBuffers = ResolveDeviceProc<PFN_vkAllocateCommandBuffers>(deviceState, device, "vkAllocateCommandBuffers");
    auto beginCommandBuffer = ResolveDeviceProc<PFN_vkBeginCommandBuffer>(deviceState, device, "vkBeginCommandBuffer");
    auto endCommandBuffer = ResolveDeviceProc<PFN_vkEndCommandBuffer>(deviceState, device, "vkEndCommandBuffer");
    auto cmdPipelineBarrier = ResolveDeviceProc<PFN_vkCmdPipelineBarrier>(deviceState, device, "vkCmdPipelineBarrier");
    auto cmdCopyImage = ResolveDeviceProc<PFN_vkCmdCopyImage>(deviceState, device, "vkCmdCopyImage");
    auto cmdBlitImage = ResolveDeviceProc<PFN_vkCmdBlitImage>(deviceState, device, "vkCmdBlitImage");
    auto queueSubmit = ResolveDeviceProc<PFN_vkQueueSubmit>(deviceState, device, "vkQueueSubmit");
    auto queueWaitIdle = ResolveDeviceProc<PFN_vkQueueWaitIdle>(deviceState, device, "vkQueueWaitIdle");
    auto freeCommandBuffers = ResolveDeviceProc<PFN_vkFreeCommandBuffers>(deviceState, device, "vkFreeCommandBuffers");
    
    if (!allocateCommandBuffers || !beginCommandBuffer || !endCommandBuffer || !cmdPipelineBarrier ||
        !cmdCopyImage || !cmdBlitImage || !queueSubmit || !queueWaitIdle || !freeCommandBuffers) {
        jimmy::LogMessage(jimmy::LogLevel::Warning, "FFX: Required device functions unavailable, skipping dispatch");
        return;
    }
    
    VkCommandBuffer cmdBuffer = VK_NULL_HANDLE;
    VkCommandBufferAllocateInfo allocInfo{VK_STRUCTURE_TYPE_COMMAND_BUFFER_ALLOCATE_INFO};
    allocInfo.commandPool = info.commandPool;
    allocInfo.level = VK_COMMAND_BUFFER_LEVEL_PRIMARY;
    allocInfo.commandBufferCount = 1;
    if (allocateCommandBuffers(device, &allocInfo, &cmdBuffer) != VK_SUCCESS || cmdBuffer == VK_NULL_HANDLE) {
        jimmy::LogMessage(jimmy::LogLevel::Warning, "FFX: No command buffer available for dispatch");
        return;
    }
    
    VkCommandBufferBeginInfo beginInfo{VK_STRUCTURE_TYPE_COMMAND_BUFFER_BEGIN_INFO};
    beginInfo.flags = VK_COMMAND_BUFFER_USAGE_ONE_TIME_SUBMIT_BIT;
    beginCommandBuffer(cmdBuffer, &beginInfo);
    
    const VkImageAspectFlags colorAspect = VK_IMAGE_ASPECT_COLOR_BIT;
    const VkImageAspectFlags depthAspect = VK_IMAGE_ASPECT_DEPTH_BIT;
    
    VkImage colorImage = upscale.colorImages[swapchain];
    VkImage outputImage = upscale.outputImages[swapchain];
    
    // Present image -> transfer src, color image -> transfer dst, blit/copy
    // Input: swapchain at swapchain extent -> colorImage at render extent
    ImageBarrier(cmdPipelineBarrier, cmdBuffer, swapchainImage, colorAspect,
                     VK_IMAGE_LAYOUT_PRESENT_SRC_KHR, VK_IMAGE_LAYOUT_TRANSFER_SRC_OPTIMAL,
                     VK_ACCESS_MEMORY_READ_BIT, VK_ACCESS_TRANSFER_READ_BIT,
                     VK_PIPELINE_STAGE_ALL_COMMANDS_BIT, VK_PIPELINE_STAGE_TRANSFER_BIT);
    ImageBarrier(cmdPipelineBarrier, cmdBuffer, colorImage, colorAspect,
                     VK_IMAGE_LAYOUT_UNDEFINED, VK_IMAGE_LAYOUT_TRANSFER_DST_OPTIMAL,
                     0, VK_ACCESS_TRANSFER_WRITE_BIT,
                     VK_PIPELINE_STAGE_ALL_COMMANDS_BIT, VK_PIPELINE_STAGE_TRANSFER_BIT);
    
    // Blit when extents differ (dynamic resolution), copy when equal
    bool needsBlit = (info.extent.width != info.extent.width) || (info.extent.height != info.extent.height); // placeholder
    // For now always copy since render extent == display extent in this simple implementation
    VkImageCopy colorCopy{};
    colorCopy.srcSubresource = {colorAspect, 0, 0, 1};
    colorCopy.dstSubresource = {colorAspect, 0, 0, 1};
    colorCopy.extent = {info.extent.width, info.extent.height, 1};
    cmdCopyImage(cmdBuffer, swapchainImage, VK_IMAGE_LAYOUT_TRANSFER_SRC_OPTIMAL,
                 colorImage, VK_IMAGE_LAYOUT_TRANSFER_DST_OPTIMAL, 1, &colorCopy);
    
    // Color input -> SHADER_READ_ONLY_OPTIMAL
    ImageBarrier(cmdPipelineBarrier, cmdBuffer, colorImage, colorAspect,
                     VK_IMAGE_LAYOUT_TRANSFER_DST_OPTIMAL, VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL,
                     VK_ACCESS_TRANSFER_WRITE_BIT, VK_ACCESS_SHADER_READ_BIT,
                     VK_PIPELINE_STAGE_TRANSFER_BIT, VK_PIPELINE_STAGE_ALL_COMMANDS_BIT);
    
    // Restore swapchain image
    ImageBarrier(cmdPipelineBarrier, cmdBuffer, swapchainImage, colorAspect,
                     VK_IMAGE_LAYOUT_TRANSFER_SRC_OPTIMAL, VK_IMAGE_LAYOUT_PRESENT_SRC_KHR,
                     VK_ACCESS_TRANSFER_READ_BIT, VK_ACCESS_MEMORY_READ_BIT,
                     VK_PIPELINE_STAGE_TRANSFER_BIT, VK_PIPELINE_STAGE_ALL_COMMANDS_BIT);
    
    // Game depth -> SHADER_READ_ONLY_OPTIMAL (track original layout for restore)
    VkImageLayout gameDepthOrigLayout = info.gameDepthLayout;
    if (info.gameDepthImage != VK_NULL_HANDLE) {
        ImageBarrier(cmdPipelineBarrier, cmdBuffer, info.gameDepthImage, depthAspect,
                         gameDepthOrigLayout, VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL,
                         gameDepthOrigLayout == VK_IMAGE_LAYOUT_UNDEFINED ? 0 : VK_ACCESS_SHADER_READ_BIT,
                         VK_ACCESS_SHADER_READ_BIT,
                         VK_PIPELINE_STAGE_ALL_COMMANDS_BIT, VK_PIPELINE_STAGE_ALL_COMMANDS_BIT);
        info.gameDepthLayout = VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL;
    }
    
    // Game motion vectors -> SHADER_READ_ONLY_OPTIMAL
    VkImageLayout gameMVOrigLayout = info.gameMotionVectorLayout;
    if (info.gameMotionVectorImage != VK_NULL_HANDLE) {
        ImageBarrier(cmdPipelineBarrier, cmdBuffer, info.gameMotionVectorImage, colorAspect,
                         gameMVOrigLayout, VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL,
                         gameMVOrigLayout == VK_IMAGE_LAYOUT_UNDEFINED ? 0 : VK_ACCESS_SHADER_READ_BIT,
                         VK_ACCESS_SHADER_READ_BIT,
                         VK_PIPELINE_STAGE_ALL_COMMANDS_BIT, VK_PIPELINE_STAGE_ALL_COMMANDS_BIT);
        info.gameMotionVectorLayout = VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL;
    }
    
    // Output image -> GENERAL
    ImageBarrier(cmdPipelineBarrier, cmdBuffer, outputImage, colorAspect,
                     VK_IMAGE_LAYOUT_UNDEFINED, VK_IMAGE_LAYOUT_GENERAL,
                     0, VK_ACCESS_SHADER_READ_BIT | VK_ACCESS_SHADER_WRITE_BIT,
                     VK_PIPELINE_STAGE_ALL_COMMANDS_BIT, VK_PIPELINE_STAGE_ALL_COMMANDS_BIT);
    
    // Build dispatch descriptor
    ffxDispatchDescUpscale dispatchDesc{};
    dispatchDesc.header.type = FFX_API_DISPATCH_DESC_TYPE_UPSCALE;
    dispatchDesc.header.pNext = nullptr;
    dispatchDesc.commandList = cmdBuffer;
    
    // Color input
    dispatchDesc.color = CreateFfxApiResourceVk(device, deviceState->physicalDevice,
        colorImage, upscale.colorImageViews[swapchain], info.format,
        info.extent.width, info.extent.height, FFX_API_RESOURCE_STATE_COMPUTE_READ);
    
    // Depth input
    dispatchDesc.depth = CreateFfxApiResourceVk(device, deviceState->physicalDevice,
        info.gameDepthImage, info.gameDepthImageView, info.gameDepthFormat,
        info.gameDepthWidth, info.gameDepthHeight, FFX_API_RESOURCE_STATE_COMPUTE_READ);
    
    // Motion vectors input
    dispatchDesc.motionVectors = CreateFfxApiResourceVk(device, deviceState->physicalDevice,
        info.gameMotionVectorImage, info.gameMotionVectorImageView, info.gameMotionVectorFormat,
        info.gameMotionVectorWidth, info.gameMotionVectorHeight, FFX_API_RESOURCE_STATE_COMPUTE_READ);
    
    // Optional resources (exposure, reactive, transparency) - null for now
    dispatchDesc.exposure.resource = nullptr;
    dispatchDesc.reactive.resource = nullptr;
    dispatchDesc.transparencyAndComposition.resource = nullptr;
    
    // Output
    dispatchDesc.output = CreateFfxApiResourceVk(device, deviceState->physicalDevice,
        outputImage, upscale.outputImageViews[swapchain], info.format,
        info.extent.width, info.extent.height, FFX_API_RESOURCE_STATE_UNORDERED_ACCESS);
    
    // Motion vector scale (assuming UV space [0,1] -> multiply by render size)
    dispatchDesc.motionVectorScale = {(float)info.extent.width, (float)info.extent.height};
    
    dispatchDesc.renderSize = {info.extent.width, info.extent.height};
    dispatchDesc.upscaleSize = {info.extent.width, info.extent.height};
    dispatchDesc.enableSharpening = config.sharpness > 0.0f;
    dispatchDesc.sharpness = config.sharpness;
    dispatchDesc.frameTimeDelta = 16.67f; // ~60fps placeholder
    dispatchDesc.preExposure = 1.0f;
    dispatchDesc.reset = false;
    dispatchDesc.cameraNear = 0.1f;
    dispatchDesc.cameraFar = 1000.0f;
    dispatchDesc.cameraFovAngleVertical = 1.047f; // 60 degrees in radians
    dispatchDesc.viewSpaceToMetersFactor = 1.0f;
    dispatchDesc.flags = 0;
    
    // Jitter offset - simple frame-based jitter (TODO: use proper jitter sequence or FFX query)
    dispatchDesc.jitterOffset = {0.0f, 0.0f};
    
    // Motion vector scale (assuming UV space [0,1] -> multiply by render size)
    dispatchDesc.motionVectorScale = {(float)info.extent.width, (float)info.extent.height};
    
    // Dispatch
    ffxReturnCode_t result = instanceState->ffxLoader.ffxDispatch(&context, &dispatchDesc.header);
    
    if (result != FFX_API_RETURN_OK) {
        jimmy::LogMessage(jimmy::LogLevel::Warning, "FFX: ffxDispatch returned %u", result);
    }
    
    // Restore game depth layout
    if (info.gameDepthImage != VK_NULL_HANDLE) {
        ImageBarrier(cmdPipelineBarrier, cmdBuffer, info.gameDepthImage, depthAspect,
                         VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL, gameDepthOrigLayout,
                         VK_ACCESS_SHADER_READ_BIT,
                         gameDepthOrigLayout == VK_IMAGE_LAYOUT_UNDEFINED ? 0 : VK_ACCESS_SHADER_READ_BIT,
                         VK_PIPELINE_STAGE_ALL_COMMANDS_BIT, VK_PIPELINE_STAGE_ALL_COMMANDS_BIT);
        info.gameDepthLayout = gameDepthOrigLayout;
    }
    
    // Restore game MV layout
    if (info.gameMotionVectorImage != VK_NULL_HANDLE) {
        ImageBarrier(cmdPipelineBarrier, cmdBuffer, info.gameMotionVectorImage, colorAspect,
                         VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL, gameMVOrigLayout,
                         VK_ACCESS_SHADER_READ_BIT,
                         gameMVOrigLayout == VK_IMAGE_LAYOUT_UNDEFINED ? 0 : VK_ACCESS_SHADER_READ_BIT,
                         VK_PIPELINE_STAGE_ALL_COMMANDS_BIT, VK_PIPELINE_STAGE_ALL_COMMANDS_BIT);
        info.gameMotionVectorLayout = gameMVOrigLayout;
    }
    
    // Output image -> TRANSFER_SRC
    ImageBarrier(cmdPipelineBarrier, cmdBuffer, outputImage, colorAspect,
                     VK_IMAGE_LAYOUT_GENERAL, VK_IMAGE_LAYOUT_TRANSFER_SRC_OPTIMAL,
                     VK_ACCESS_SHADER_WRITE_BIT, VK_ACCESS_TRANSFER_READ_BIT,
                     VK_PIPELINE_STAGE_ALL_COMMANDS_BIT, VK_PIPELINE_STAGE_TRANSFER_BIT);
    
    // Swapchain image -> TRANSFER_DST
    ImageBarrier(cmdPipelineBarrier, cmdBuffer, swapchainImage, colorAspect,
                     VK_IMAGE_LAYOUT_PRESENT_SRC_KHR, VK_IMAGE_LAYOUT_TRANSFER_DST_OPTIMAL,
                     VK_ACCESS_MEMORY_READ_BIT, VK_ACCESS_TRANSFER_WRITE_BIT,
                     VK_PIPELINE_STAGE_ALL_COMMANDS_BIT, VK_PIPELINE_STAGE_TRANSFER_BIT);
    
    // Copy output back to swapchain
    VkImageCopy outputCopy{};
    outputCopy.srcSubresource = {colorAspect, 0, 0, 1};
    outputCopy.dstSubresource = {colorAspect, 0, 0, 1};
    outputCopy.extent = {info.extent.width, info.extent.height, 1};
    cmdCopyImage(cmdBuffer, outputImage, VK_IMAGE_LAYOUT_TRANSFER_SRC_OPTIMAL,
                 swapchainImage, VK_IMAGE_LAYOUT_TRANSFER_DST_OPTIMAL, 1, &outputCopy);
    
    // Restore swapchain image
    ImageBarrier(cmdPipelineBarrier, cmdBuffer, swapchainImage, colorAspect,
                     VK_IMAGE_LAYOUT_TRANSFER_DST_OPTIMAL, VK_IMAGE_LAYOUT_PRESENT_SRC_KHR,
                     VK_ACCESS_TRANSFER_WRITE_BIT, VK_ACCESS_MEMORY_READ_BIT,
                     VK_PIPELINE_STAGE_TRANSFER_BIT, VK_PIPELINE_STAGE_ALL_COMMANDS_BIT);
    
    // Restore output image
    ImageBarrier(cmdPipelineBarrier, cmdBuffer, outputImage, colorAspect,
                     VK_IMAGE_LAYOUT_TRANSFER_SRC_OPTIMAL, VK_IMAGE_LAYOUT_GENERAL,
                     VK_ACCESS_TRANSFER_READ_BIT, VK_ACCESS_SHADER_READ_BIT | VK_ACCESS_SHADER_WRITE_BIT,
                     VK_PIPELINE_STAGE_TRANSFER_BIT, VK_PIPELINE_STAGE_ALL_COMMANDS_BIT);
    
    endCommandBuffer(cmdBuffer);
    
    VkSubmitInfo submitInfo{VK_STRUCTURE_TYPE_SUBMIT_INFO};
    submitInfo.commandBufferCount = 1;
    submitInfo.pCommandBuffers = &cmdBuffer;
    queueSubmit(info.graphicsQueue, 1, &submitInfo, VK_NULL_HANDLE);
    queueWaitIdle(info.graphicsQueue);
    freeCommandBuffers(device, info.commandPool, 1, &cmdBuffer);
}
#endif

// ============================================================================
// Instance/Device State Management Helpers
// ============================================================================

static InstanceStatePtr GetOrCreateInstanceState(VkInstance instance) {
    std::lock_guard<std::mutex> lock(g_instancesMutex);
    auto it = g_instances.find(instance);
    if (it == g_instances.end()) {
        auto state = std::make_shared<InstanceState>();
        state->instance = instance;
        g_instances[instance] = state;
        return state;
    }
    return it->second;
}

static DeviceState* GetOrCreateDeviceState(InstanceStatePtr instanceState, VkDevice device) {
    std::lock_guard<std::mutex> lock(instanceState->instanceMutex);
    auto it = instanceState->devices.find(device);
    if (it == instanceState->devices.end()) {
        auto* state = new DeviceState();
        state->device = device;
        state->instanceState = instanceState.get();  // raw ptr for back-ref, owned by shared_ptr
        instanceState->devices[device] = state;
        return state;
    }
    return it->second;
}

static DeviceState* FindDeviceState(VkInstance instance, VkDevice device) {
    std::lock_guard<std::mutex> lock(g_instancesMutex);
    auto it = g_instances.find(instance);
    if (it == g_instances.end()) return nullptr;
    
    std::lock_guard<std::mutex> lock2(it->second->instanceMutex);
    auto it2 = it->second->devices.find(device);
    if (it2 == it->second->devices.end()) return nullptr;
    return it2->second;
}

// ============================================================================
// TASK-017: Game MV/Depth signal heuristics + render-pass correlation
// ============================================================================
// An implicit layer sees images, not render pass semantics. A format+usage+extent
// match is a heuristic, never a guarantee: depth could be a shadow/SSAO target and
// a 2-channel float color target could be unrelated. Step 2 therefore only accepts
// a candidate after it was used as an attachment in a render pass AND transitioned
// to a readable layout. XeSS consumption stays gated until the color input path
// (Step 3) exists; no game image is ever written by the layer.

static const char* LayoutName(VkImageLayout layout) {
    switch (layout) {
        case VK_IMAGE_LAYOUT_UNDEFINED: return "UNDEFINED";
        case VK_IMAGE_LAYOUT_GENERAL: return "GENERAL";
        case VK_IMAGE_LAYOUT_COLOR_ATTACHMENT_OPTIMAL: return "COLOR_ATTACHMENT_OPTIMAL";
        case VK_IMAGE_LAYOUT_DEPTH_STENCIL_ATTACHMENT_OPTIMAL: return "DEPTH_STENCIL_ATTACHMENT_OPTIMAL";
        case VK_IMAGE_LAYOUT_DEPTH_READ_ONLY_OPTIMAL: return "DEPTH_READ_ONLY_OPTIMAL";
        case VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL: return "SHADER_READ_ONLY_OPTIMAL";
        case VK_IMAGE_LAYOUT_PRESENT_SRC_KHR: return "PRESENT_SRC_KHR";
        default: return "other";
    }
}

static bool IsDepthStencilFormat(VkFormat format) {
    switch (format) {
        case VK_FORMAT_D16_UNORM:
        case VK_FORMAT_D16_UNORM_S8_UINT:
        case VK_FORMAT_X8_D24_UNORM_PACK32:
        case VK_FORMAT_D24_UNORM_S8_UINT:
        case VK_FORMAT_D32_SFLOAT:
        case VK_FORMAT_D32_SFLOAT_S8_UINT:
            return true;
        default:
            return false;
    }
}

static bool IsMotionVectorCandidateFormat(VkFormat format) {
    switch (format) {
        case VK_FORMAT_R16G16_SFLOAT:
        case VK_FORMAT_R16G16_SNORM:
        case VK_FORMAT_R32G32_SFLOAT:
            return true;
        default:
            return false;
    }
}

static void InsertGameSignalCandidate(GameImageSignalList& list, const GameImageSignal& candidate) {
    for (uint32_t i = 0; i < list.count; ++i) {
        if (list.items[i].image == candidate.image) {
            list.items[i] = candidate;
            return;
        }
    }
    if (list.count < kMaxGameSignalCandidates) {
        list.items[list.count++] = candidate;
        return;
    }
    // Keep the largest candidate: shadow/aux images are typically smaller.
    uint32_t smallest = 0;
    uint64_t smallestArea = static_cast<uint64_t>(list.items[0].width) * list.items[0].height;
    for (uint32_t i = 1; i < list.count; ++i) {
        const uint64_t area = static_cast<uint64_t>(list.items[i].width) * list.items[i].height;
        if (area < smallestArea) {
            smallest = i;
            smallestArea = area;
        }
    }
    const uint64_t candidateArea = static_cast<uint64_t>(candidate.width) * candidate.height;
    if (candidateArea >= smallestArea) list.items[smallest] = candidate;
}

static void RemoveGameSignalCandidate(GameImageSignalList& list, VkImage image) {
    for (uint32_t i = 0; i < list.count; ++i) {
        if (list.items[i].image == image) {
            list.items[i] = list.items[list.count - 1];
            list.items[list.count - 1] = GameImageSignal{};
            --list.count;
            return;
        }
    }
}

// Update candidate extent in the candidate list (called when backfilling from framebuffer).
static void UpdateCandidateExtent(GameImageSignalList& list, VkImage image, uint32_t width, uint32_t height) {
    for (uint32_t i = 0; i < list.count; ++i) {
        if (list.items[i].image == image) {
            list.items[i].width = width;
            list.items[i].height = height;
            return;
        }
    }
}

static void TrackGameImageSignal(VkDevice device, const VkImageCreateInfo* createInfo, VkImage image) {
    if (!createInfo || image == VK_NULL_HANDLE) return;

    DeviceState* deviceState = FindDeviceStateFromDevice(device);
    if (!deviceState) return;

    GameImageState state;
    state.format = createInfo->format;
    state.width = createInfo->extent.width;
    state.height = createInfo->extent.height;
    state.aspect = IsDepthStencilFormat(createInfo->format) ? VK_IMAGE_ASPECT_DEPTH_BIT : VK_IMAGE_ASPECT_COLOR_BIT;
    state.usage = createInfo->usage;

    const bool is2D = createInfo->imageType == VK_IMAGE_TYPE_2D;
    const bool largeEnough = createInfo->extent.width >= 320 && createInfo->extent.height >= 180;

    // Accept images usable as Depth/MV even without SAMPLED (e.g., Input Attachment, Transfer, General).
    const VkImageUsageFlags depthUsageMask = VK_IMAGE_USAGE_DEPTH_STENCIL_ATTACHMENT_BIT |
                                             VK_IMAGE_USAGE_INPUT_ATTACHMENT_BIT |
                                             VK_IMAGE_USAGE_TRANSFER_SRC_BIT |
                                             VK_IMAGE_USAGE_TRANSFER_DST_BIT |
                                             VK_IMAGE_USAGE_SAMPLED_BIT;
    const VkImageUsageFlags mvUsageMask = VK_IMAGE_USAGE_COLOR_ATTACHMENT_BIT |
                                          VK_IMAGE_USAGE_INPUT_ATTACHMENT_BIT |
                                          VK_IMAGE_USAGE_TRANSFER_SRC_BIT |
                                          VK_IMAGE_USAGE_TRANSFER_DST_BIT |
                                          VK_IMAGE_USAGE_SAMPLED_BIT;

    // Depth: depth-stencil format + attachment/transfer/input + plausible render size.
    const bool isDepth = is2D && largeEnough && IsDepthStencilFormat(createInfo->format) &&
                         (createInfo->usage & depthUsageMask) != 0;
    // Motion vectors: 2-channel float format + attachment/transfer/input + plausible render size.
    const bool isMotionVector = is2D && largeEnough && IsMotionVectorCandidateFormat(createInfo->format) &&
                                (createInfo->usage & mvUsageMask) != 0;

    std::lock_guard<std::mutex> lock(deviceState->gameSignalMutex);
    deviceState->gameImages[image] = state;
    if (isDepth) {
        InsertGameSignalCandidate(deviceState->gameDepthCandidates, {image, state.format, state.width, state.height});
        jimmy::LogMessage(jimmy::LogLevel::Debug,
                          "TASK-017 track: DEPTH candidate img=%p fmt=%d %ux%u usage=0x%x",
                          image, static_cast<int>(state.format), state.width, state.height, createInfo->usage);
    }
    if (isMotionVector) {
        InsertGameSignalCandidate(deviceState->gameMotionVectorCandidates, {image, state.format, state.width, state.height});
        jimmy::LogMessage(jimmy::LogLevel::Debug,
                          "TASK-017 track: MV candidate img=%p fmt=%d %ux%u usage=0x%x",
                          image, static_cast<int>(state.format), state.width, state.height, createInfo->usage);
    }
}

static void UntrackGameImageSignal(VkDevice device, VkImage image) {
    DeviceState* deviceState = FindDeviceStateFromDevice(device);
    if (!deviceState) return;

    std::lock_guard<std::mutex> lock(deviceState->gameSignalMutex);
    RemoveGameSignalCandidate(deviceState->gameDepthCandidates, image);
    RemoveGameSignalCandidate(deviceState->gameMotionVectorCandidates, image);
    deviceState->gameImages.erase(image);
    for (auto it = deviceState->gameImageViews.begin(); it != deviceState->gameImageViews.end();) {
        if (it->second.image == image) it = deviceState->gameImageViews.erase(it);
        else ++it;
    }
}

// Caller must hold gameSignalMutex.
static void MarkGameImageUsed(DeviceState* deviceState, VkImage image, bool depth, bool color, VkImageLayout layout) {
    if (image == VK_NULL_HANDLE) return;
    auto it = deviceState->gameImages.find(image);
    if (it == deviceState->gameImages.end()) return;
    GameImageState& state = it->second;
    if (depth) state.depthAttachmentUsed = true;
    if (color) state.colorAttachmentUsed = true;
    if (layout != VK_IMAGE_LAYOUT_UNDEFINED) state.lastLayout = layout;
    state.lastUse = ++deviceState->gameUseCounter;
}

// Caller must hold gameSignalMutex.
static bool SelectGameSignal(DeviceState* deviceState, const GameImageSignalList& list, bool requireDepth,
                             uint32_t width, uint32_t height, GameImageSignal& outSignal, GameImageState& outState) {
    // Helper lambda: get effective extent (from GameImageState if backfilled, else candidate).
    auto getEffectiveExtent = [&](const GameImageSignal& candidate, uint32_t& outW, uint32_t& outH) {
        auto it = deviceState->gameImages.find(candidate.image);
        if (it != deviceState->gameImages.end() && (it->second.width != 0 || it->second.height != 0)) {
            outW = it->second.width;
            outH = it->second.height;
        } else {
            outW = candidate.width;
            outH = candidate.height;
        }
    };

    // First pass: prefer candidates that were actually hit in renderpasses (renderPassHitCount > 0).
    bool found = false;
    for (uint32_t i = 0; i < list.count; ++i) {
        const GameImageSignal& candidate = list.items[i];
        uint32_t effW = 0, effH = 0;
        getEffectiveExtent(candidate, effW, effH);
        const bool sizeKnown = (effW != 0 && effH != 0);
        const bool sizeMatch = !sizeKnown || (effW == width && effH == height);
        if (!sizeMatch) continue;
        auto it = deviceState->gameImages.find(candidate.image);
        if (it == deviceState->gameImages.end()) continue;
        const GameImageState& state = it->second;
        const bool usedAsAttachment = requireDepth ? state.depthAttachmentUsed : state.colorAttachmentUsed;
        if (!usedAsAttachment) continue;
        if (state.renderPassHitCount == 0) continue;  // prefer images actually used in renderpass
        const bool readable = requireDepth
            ? (state.lastLayout == VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL ||
               state.lastLayout == VK_IMAGE_LAYOUT_GENERAL ||
               state.lastLayout == VK_IMAGE_LAYOUT_DEPTH_READ_ONLY_OPTIMAL ||
               state.lastLayout == VK_IMAGE_LAYOUT_DEPTH_STENCIL_ATTACHMENT_OPTIMAL ||
               state.lastLayout == VK_IMAGE_LAYOUT_DEPTH_ATTACHMENT_OPTIMAL ||
               state.lastLayout == VK_IMAGE_LAYOUT_UNDEFINED) // retro: unknown layout
            : (state.lastLayout == VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL ||
               state.lastLayout == VK_IMAGE_LAYOUT_GENERAL ||
               state.lastLayout == VK_IMAGE_LAYOUT_COLOR_ATTACHMENT_OPTIMAL ||
               state.lastLayout == VK_IMAGE_LAYOUT_UNDEFINED); // retro: unknown layout
        if (!readable) continue;
        if (!found || state.lastUse >= outState.lastUse) {
            found = true;
            outSignal = candidate;
            outState = state;
        }
    }
    // Second pass: fallback to any valid candidate (including those without renderpass hits)
    // if no renderpass-hit candidate was found.
    // For retro candidates (sizeKnown==false, extent 0x0), relax sizeMatch to allow selection.
    // For MV (requireDepth==false) without renderpass hits, prioritize by usage relevance
    // (STORAGE/SAMPLED/TRANSFER) and lastUse to handle Compute/Raytracing paths like Quake II RTX.
    if (!found) {
        uint64_t bestScore = 0;
        for (uint32_t i = 0; i < list.count; ++i) {
            const GameImageSignal& candidate = list.items[i];
            uint32_t effW = 0, effH = 0;
            getEffectiveExtent(candidate, effW, effH);
            const bool sizeKnown = (effW != 0 && effH != 0);
            // Retro candidates with unknown extent (0x0) pass sizeMatch regardless of swapchain extent
            const bool sizeMatch = !sizeKnown || (effW == width && effH == height);
            if (!sizeMatch) continue;
            auto it = deviceState->gameImages.find(candidate.image);
            if (it == deviceState->gameImages.end()) continue;
            const GameImageState& state = it->second;
            const bool usedAsAttachment = requireDepth ? state.depthAttachmentUsed : state.colorAttachmentUsed;
            if (!usedAsAttachment) continue;
            const bool readable = requireDepth
                ? (state.lastLayout == VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL ||
                   state.lastLayout == VK_IMAGE_LAYOUT_GENERAL ||
                   state.lastLayout == VK_IMAGE_LAYOUT_DEPTH_READ_ONLY_OPTIMAL ||
                   state.lastLayout == VK_IMAGE_LAYOUT_DEPTH_STENCIL_ATTACHMENT_OPTIMAL ||
                   state.lastLayout == VK_IMAGE_LAYOUT_DEPTH_ATTACHMENT_OPTIMAL ||
                   state.lastLayout == VK_IMAGE_LAYOUT_UNDEFINED) // retro: unknown layout
                : (state.lastLayout == VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL ||
                   state.lastLayout == VK_IMAGE_LAYOUT_GENERAL ||
                   state.lastLayout == VK_IMAGE_LAYOUT_COLOR_ATTACHMENT_OPTIMAL ||
                   state.lastLayout == VK_IMAGE_LAYOUT_UNDEFINED); // retro: unknown layout
            if (!readable) continue;
            // Score: prioritize by renderPassHitCount (0 for compute/raytracing paths), then usage bits,
            // then lastUse. This ensures MV images used in compute/raytracing can be selected.
            uint64_t score = 0;
            score += state.renderPassHitCount * 10000;  // renderpass hits still preferred
            // Usage relevance for non-renderpass paths (STORAGE > SAMPLED > TRANSFER > OTHER)
            // Usage bits from VkImageUsageFlags: STORAGE=0x1000, SAMPLED=0x20, TRANSFER_SRC=0x400, TRANSFER_DST=0x800
            VkImageUsageFlags usage = state.usage;
            if (usage & VK_IMAGE_USAGE_STORAGE_BIT) score += 1000;
            else if (usage & VK_IMAGE_USAGE_SAMPLED_BIT) score += 100;
            else if (usage & (VK_IMAGE_USAGE_TRANSFER_SRC_BIT | VK_IMAGE_USAGE_TRANSFER_DST_BIT)) score += 10;
            score += state.lastUse;  // recency as tiebreaker
            if (score > bestScore) {
                bestScore = score;
                found = true;
                outSignal = candidate;
                outState = state;
            }
        }
    }
    return found;
}

// Caller must hold gameSignalMutex.
static VkImageView FindGameImageViewLocked(DeviceState* deviceState, const GameImageSignal& signal) {
    for (const auto& entry : deviceState->gameImageViews) {
        if (entry.second.image == signal.image && entry.second.format == signal.format) {
            return entry.first;
        }
    }
    return VK_NULL_HANDLE;
}

// TASK-017: selected-handle evidence, one bit per cmd path (renderpass, dynamic
// rendering, barrier) for depth in bit0-2 and MV in bit3-5. Caller holds gameSignalMutex.
constexpr uint32_t kHandleHitRenderPass = 1u;
constexpr uint32_t kHandleHitRendering = 2u;
constexpr uint32_t kHandleHitBarrier = 4u;

static void NoteSelectedHandleHit(DeviceState* deviceState, VkImage image, uint32_t pathBit) {
    if (image == VK_NULL_HANDLE) return;
    if (image == deviceState->matchedDepthImage) deviceState->handleHits |= pathBit;
    if (image == deviceState->matchedMotionVectorImage) deviceState->handleHits |= pathBit << 3;
}

// TASK-017: log once per selection and again only when a new cmd path hits the
// selected handles. Evidence is reset by UpdateGameSignalCorrelation on change.
static void LogSelectedHandleMatch(DeviceState* deviceState) {
    std::lock_guard<std::mutex> lock(deviceState->gameSignalMutex);
    if (deviceState->matchedDepthImage == VK_NULL_HANDLE &&
        deviceState->matchedMotionVectorImage == VK_NULL_HANDLE) {
        return;
    }
    const bool selectionPending = !deviceState->handleSelectionLogged;
    if (!selectionPending && deviceState->handleHits == deviceState->handleHitsLogged) return;

    const uint32_t hits = deviceState->handleHits;
    jimmy::LogMessage(jimmy::LogLevel::Info,
                      "TASK-017 handle match: depth=%p hit=[rp=%d rend=%d bar=%d], "
                      "mv=%p hit=[rp=%d rend=%d bar=%d]",
                      deviceState->matchedDepthImage,
                      (hits & kHandleHitRenderPass) != 0, (hits & kHandleHitRendering) != 0,
                      (hits & kHandleHitBarrier) != 0,
                      deviceState->matchedMotionVectorImage,
                      (hits & (kHandleHitRenderPass << 3)) != 0,
                      (hits & (kHandleHitRendering << 3)) != 0,
                      (hits & (kHandleHitBarrier << 3)) != 0);
    deviceState->handleSelectionLogged = true;
    deviceState->handleHitsLogged = deviceState->handleHits;
}

// TASK-017 Step 3.7: gate evidence bundled once for the consumption gate and
// the state-based diagnostic. Read-only; a closed gate always means generic fallback.
// layoutOk accepts attachment layouts (DEPTH_STENCIL_ATTACHMENT_OPTIMAL, COLOR_ATTACHMENT_OPTIMAL)
// because they can be transitioned to SHADER_READ_ONLY_OPTIMAL before XeSS dispatch.
static GameSignalGateStatus EvaluateGameSignalGate(const SwapchainInfo& info) {
    GameSignalGateStatus gate;
    gate.formatOk = info.gameMotionVectorFormat == VK_FORMAT_R16G16_SFLOAT &&
                    (info.gameDepthFormat == VK_FORMAT_D32_SFLOAT ||
                     info.gameDepthFormat == VK_FORMAT_D16_UNORM);
    const bool depthLayoutReadable =
        info.gameDepthLayout == VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL ||
        info.gameDepthLayout == VK_IMAGE_LAYOUT_GENERAL ||
        info.gameDepthLayout == VK_IMAGE_LAYOUT_DEPTH_READ_ONLY_OPTIMAL ||
        info.gameDepthLayout == VK_IMAGE_LAYOUT_DEPTH_STENCIL_ATTACHMENT_OPTIMAL ||
        info.gameDepthLayout == VK_IMAGE_LAYOUT_DEPTH_ATTACHMENT_OPTIMAL ||
        info.gameDepthLayout == VK_IMAGE_LAYOUT_UNDEFINED;  // retro fallback
    const bool mvLayoutReadable =
        info.gameMotionVectorLayout == VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL ||
        info.gameMotionVectorLayout == VK_IMAGE_LAYOUT_GENERAL ||
        info.gameMotionVectorLayout == VK_IMAGE_LAYOUT_COLOR_ATTACHMENT_OPTIMAL ||
        info.gameMotionVectorLayout == VK_IMAGE_LAYOUT_UNDEFINED;  // retro fallback
    gate.layoutOk = depthLayoutReadable && mvLayoutReadable;
    gate.depthLayout = info.gameDepthLayout;
    gate.motionVectorLayout = info.gameMotionVectorLayout;
    gate.viewsOk = info.gameDepthImageView != VK_NULL_HANDLE &&
                   info.gameMotionVectorImageView != VK_NULL_HANDLE;
    // Auto-Quality support: render resolution can be <= swapchain extent (downscale for upscaling).
    // xessColorImage is created at render resolution (xessRenderWidth/Height); input copy uses blit.
    // xessOutputImage is created at swapchain extent; output copy uses regular copy.
    gate.sizeOk = info.xessRenderWidth != 0 && info.xessRenderHeight != 0 &&
                  info.xessRenderWidth <= info.extent.width &&
                  info.xessRenderHeight <= info.extent.height;
    gate.transferOk =
        (info.imageUsage & (VK_IMAGE_USAGE_TRANSFER_SRC_BIT | VK_IMAGE_USAGE_TRANSFER_DST_BIT)) ==
        (VK_IMAGE_USAGE_TRANSFER_SRC_BIT | VK_IMAGE_USAGE_TRANSFER_DST_BIT);
    gate.canConsume = info.hasGameDepth && info.hasGameMotionVectors &&
                      gate.formatOk && gate.layoutOk && gate.viewsOk && gate.sizeOk && gate.transferOk;
    return gate;
}

// TASK-017 Step 3.8: state-based diagnostic. Logs the first time depth+MV are
// valid with a closed gate, then only when any logged gate evidence changes.
static void LogGameSignalGateDiagnostics(SwapchainInfo& info) {
    if (!info.hasGameDepth || !info.hasGameMotionVectors) return;
    if (info.gameSignalConsumptionEnabled) return;

    const GameSignalGateStatus gate = EvaluateGameSignalGate(info);
    const bool unchanged = info.gameSignalGateDiagLogged &&
                           gate.layoutOk == info.lastLoggedGateStatus.layoutOk &&
                           gate.depthLayout == info.lastLoggedGateStatus.depthLayout &&
                           gate.motionVectorLayout == info.lastLoggedGateStatus.motionVectorLayout &&
                           gate.viewsOk == info.lastLoggedGateStatus.viewsOk &&
                           gate.sizeOk == info.lastLoggedGateStatus.sizeOk &&
                           gate.transferOk == info.lastLoggedGateStatus.transferOk &&
                           gate.formatOk == info.lastLoggedGateStatus.formatOk;
    if (unchanged) return;

    info.gameSignalGateDiagLogged = true;
    info.lastLoggedGateStatus = gate;
    jimmy::LogMessage(jimmy::LogLevel::Info,
                      "TASK-017 gate diag: layoutOk=%d (depth=%s mv=%s), viewsOk=%d, "
                      "sizeOk=%d [render=%ux%u swap=%ux%u], transferOk=%d, formatOk=%d",
                      gate.layoutOk, LayoutName(info.gameDepthLayout), LayoutName(info.gameMotionVectorLayout),
                      gate.viewsOk, gate.sizeOk,
                      info.xessRenderWidth, info.xessRenderHeight,
                      info.extent.width, info.extent.height,
                      gate.transferOk, gate.formatOk);
}

// TASK-017 Step 3: final consumption gate. Evaluated per present before dispatch.
// All checks are read-only; a closed gate always means clean generic fallback.
static bool CanConsumeGameSignals(SwapchainInfo& info) {
    const GameSignalGateStatus gate = EvaluateGameSignalGate(info);

    if (gate.canConsume != info.gameSignalConsumptionEnabled) {
        jimmy::LogMessage(jimmy::LogLevel::Info,
                          "TASK-017 Step 3 gate: %s (depth fmt=%d/layout=%s, mv fmt=%d/layout=%s, "
                          "views=%s, size=%s [render=%ux%u swap=%ux%u], transfer=%s)",
                          gate.canConsume ? "OPEN - XeSS consumes game depth/MV" : "closed - generic fallback",
                          static_cast<int>(info.gameDepthFormat), LayoutName(info.gameDepthLayout),
                          static_cast<int>(info.gameMotionVectorFormat), LayoutName(info.gameMotionVectorLayout),
                          gate.viewsOk ? "ok" : "missing",
                          gate.sizeOk ? "ok" : "invalid render extent",
                          info.xessRenderWidth, info.xessRenderHeight,
                          info.extent.width, info.extent.height,
                          gate.transferOk ? "ok" : "swapchain lacks TRANSFER_SRC/DST");
        info.gameSignalConsumptionEnabled = gate.canConsume;
        if (gate.canConsume) info.gameSignalGateDiagLogged = false;
    }
    return gate.canConsume;
}

static void UpdateGameSignalCorrelation(DeviceState* deviceState, SwapchainInfo& info) {
    if (!deviceState) return;

    const uint32_t width = info.xessRenderWidth ? info.xessRenderWidth : info.extent.width;
    const uint32_t height = info.xessRenderHeight ? info.xessRenderHeight : info.extent.height;

    // Diagnostic: collect candidate stats under lock.
    uint32_t depthCandCount = 0, mvCandCount = 0;
    std::vector<std::pair<GameImageSignal, GameImageState>> depthDetails;
    std::vector<std::pair<GameImageSignal, GameImageState>> mvDetails;
    {
        std::lock_guard<std::mutex> lock(deviceState->gameSignalMutex);
        depthCandCount = deviceState->gameDepthCandidates.count;
        mvCandCount = deviceState->gameMotionVectorCandidates.count;
        for (uint32_t i = 0; i < deviceState->gameDepthCandidates.count; ++i) {
            const auto& c = deviceState->gameDepthCandidates.items[i];
            auto it = deviceState->gameImages.find(c.image);
            if (it != deviceState->gameImages.end()) depthDetails.emplace_back(c, it->second);
        }
        for (uint32_t i = 0; i < deviceState->gameMotionVectorCandidates.count; ++i) {
            const auto& c = deviceState->gameMotionVectorCandidates.items[i];
            auto it = deviceState->gameImages.find(c.image);
            if (it != deviceState->gameImages.end()) mvDetails.emplace_back(c, it->second);
        }
    }

    bool depthValid = false;
    bool motionVectorValid = false;
    GameImageSignal depthSignal;
    GameImageSignal motionVectorSignal;
    GameImageState depthState;
    GameImageState motionVectorState;
    VkImageView depthImageView = VK_NULL_HANDLE;
    VkImageView motionVectorImageView = VK_NULL_HANDLE;

    {
        std::lock_guard<std::mutex> lock(deviceState->gameSignalMutex);
        depthValid = SelectGameSignal(deviceState, deviceState->gameDepthCandidates, true,
                                      width, height, depthSignal, depthState);
        motionVectorValid = SelectGameSignal(deviceState, deviceState->gameMotionVectorCandidates, false,
                                             width, height, motionVectorSignal, motionVectorState);
        if (depthValid) depthImageView = FindGameImageViewLocked(deviceState, depthSignal);
        if (motionVectorValid) motionVectorImageView = FindGameImageViewLocked(deviceState, motionVectorSignal);

        // TASK-017: publish the current selection for the cmd-path hit evidence.
        const VkImage selectedDepth = depthValid ? depthSignal.image : VK_NULL_HANDLE;
        const VkImage selectedMv = motionVectorValid ? motionVectorSignal.image : VK_NULL_HANDLE;
        if (deviceState->matchedDepthImage != selectedDepth ||
            deviceState->matchedMotionVectorImage != selectedMv) {
            deviceState->matchedDepthImage = selectedDepth;
            deviceState->matchedMotionVectorImage = selectedMv;
            deviceState->handleHits = 0;
            deviceState->handleHitsLogged = 0;
            deviceState->handleSelectionLogged = false;
        }
    }

    const bool changed = depthValid != info.hasGameDepth ||
                         motionVectorValid != info.hasGameMotionVectors ||
                         (depthValid && info.gameDepthImage != depthSignal.image) ||
                         (motionVectorValid && info.gameMotionVectorImage != motionVectorSignal.image);

    // Diagnostic log: why candidates were rejected + full candidate dump once per correlation change.
    if ((!depthValid && depthCandCount > 0) || (!motionVectorValid && mvCandCount > 0) || changed) {
        // Log full candidate set once per correlation change so we can see all candMV/candDepth handles
        // with format, extent, usage, lastLayout, and rp-hit-status.
        // Use effective extent from GameImageState (backfilled) with fallback to candidate extent.
        auto getEffectiveExtent = [&](VkImage img, const GameImageSignal& c, uint32_t& outW, uint32_t& outH) {
            auto it = deviceState->gameImages.find(img);
            if (it != deviceState->gameImages.end() && (it->second.width != 0 || it->second.height != 0)) {
                outW = it->second.width;
                outH = it->second.height;
            } else {
                outW = c.width;
                outH = c.height;
            }
        };
        if (depthCandCount > 0) {
            for (const auto& [c, s] : depthDetails) {
                uint32_t effW = 0, effH = 0;
                getEffectiveExtent(c.image, c, effW, effH);
                const bool sizeKnown = (effW != 0 && effH != 0);
                const bool sizeMatch = !sizeKnown || (effW == width && effH == height);
                const bool usedAsAttach = s.depthAttachmentUsed;
                const bool readable = (s.lastLayout == VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL ||
                                       s.lastLayout == VK_IMAGE_LAYOUT_GENERAL ||
                                       s.lastLayout == VK_IMAGE_LAYOUT_DEPTH_READ_ONLY_OPTIMAL ||
                                       s.lastLayout == VK_IMAGE_LAYOUT_UNDEFINED);
                const bool isSelected = depthValid && c.image == depthSignal.image;
                jimmy::LogMessage(jimmy::LogLevel::Info,
                                  "TASK-017 cand: DEPTH img=%p fmt=%d %ux%u sizeMatch=%d attach=%d layout=%s readable=%d rpHits=%u sel=%d",
                                  c.image, static_cast<int>(c.format), effW, effH,
                                  sizeMatch, usedAsAttach, LayoutName(s.lastLayout), readable,
                                  s.renderPassHitCount, isSelected);
            }
        }
        if (mvCandCount > 0) {
            for (const auto& [c, s] : mvDetails) {
                uint32_t effW = 0, effH = 0;
                getEffectiveExtent(c.image, c, effW, effH);
                const bool sizeKnown = (effW != 0 && effH != 0);
                const bool sizeMatch = !sizeKnown || (effW == width && effH == height);
                const bool usedAsAttach = s.colorAttachmentUsed;
                const bool readable = (s.lastLayout == VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL ||
                                       s.lastLayout == VK_IMAGE_LAYOUT_GENERAL ||
                                       s.lastLayout == VK_IMAGE_LAYOUT_UNDEFINED);
                const bool isSelected = motionVectorValid && c.image == motionVectorSignal.image;
                jimmy::LogMessage(jimmy::LogLevel::Info,
                                  "TASK-017 cand: MV img=%p fmt=%d %ux%u sizeMatch=%d attach=%d layout=%s readable=%d rpHits=%u sel=%d",
                                  c.image, static_cast<int>(c.format), effW, effH,
                                  sizeMatch, usedAsAttach, LayoutName(s.lastLayout), readable,
                                  s.renderPassHitCount, isSelected);
            }
        }
    }

    info.hasGameDepth = depthValid;
    info.hasGameMotionVectors = motionVectorValid;
    if (depthValid) {
        info.gameDepthImage = depthSignal.image;
        info.gameDepthFormat = depthSignal.format;
        info.gameDepthLayout = depthState.lastLayout;
        info.gameDepthWidth = depthSignal.width;
        info.gameDepthHeight = depthSignal.height;
        info.gameDepthImageView = depthImageView;
    } else {
        info.gameDepthImage = VK_NULL_HANDLE;
        info.gameDepthFormat = VK_FORMAT_UNDEFINED;
        info.gameDepthLayout = VK_IMAGE_LAYOUT_UNDEFINED;
        info.gameDepthWidth = info.gameDepthHeight = 0;
        info.gameDepthImageView = VK_NULL_HANDLE;
    }
    if (motionVectorValid) {
        info.gameMotionVectorImage = motionVectorSignal.image;
        info.gameMotionVectorFormat = motionVectorSignal.format;
        info.gameMotionVectorLayout = motionVectorState.lastLayout;
        info.gameMotionVectorWidth = motionVectorSignal.width;
        info.gameMotionVectorHeight = motionVectorSignal.height;
        info.gameMotionVectorImageView = motionVectorImageView;
    } else {
        info.gameMotionVectorImage = VK_NULL_HANDLE;
        info.gameMotionVectorFormat = VK_FORMAT_UNDEFINED;
        info.gameMotionVectorLayout = VK_IMAGE_LAYOUT_UNDEFINED;
        info.gameMotionVectorWidth = info.gameMotionVectorHeight = 0;
        info.gameMotionVectorImageView = VK_NULL_HANDLE;
    }

    CanConsumeGameSignals(info);

    if (!info.gameSignalReported || changed) {
        uint32_t depthCandidates = 0;
        uint32_t motionVectorCandidates = 0;
        {
            std::lock_guard<std::mutex> lock(deviceState->gameSignalMutex);
            depthCandidates = deviceState->gameDepthCandidates.count;
            motionVectorCandidates = deviceState->gameMotionVectorCandidates.count;
        }
        jimmy::LogMessage(jimmy::LogLevel::Info,
                          "TASK-017 renderpass correlation (%ux%u): depth=%s (fmt=%d, layout=%s, %u candidates), "
                          "motion-vectors=%s (fmt=%d, layout=%s, %u candidates); SDK consumption=%s",
                          width, height,
                          depthValid ? "CORRELATED" : "none", static_cast<int>(depthSignal.format),
                          LayoutName(depthState.lastLayout), depthCandidates,
                          motionVectorValid ? "CORRELATED" : "none", static_cast<int>(motionVectorSignal.format),
                          LayoutName(motionVectorState.lastLayout), motionVectorCandidates,
                          info.gameSignalConsumptionEnabled ? "enabled" : "gated");
        info.gameSignalReported = true;
    }
}

static DeviceState* GetCommandBufferDeviceState(VkCommandBuffer commandBuffer) {
    VkDevice device = VK_NULL_HANDLE;
    {
        std::lock_guard<std::mutex> lock(g_commandBufferMutex);
        auto it = g_commandBufferDevices.find(commandBuffer);
        if (it == g_commandBufferDevices.end()) return nullptr;
        device = it->second;
    }
    return FindDeviceStateFromDevice(device);
}

// Some loaders return their own trampoline for vkAllocateCommandBuffers instead
// of the layer hook (observed with vkcube), so the command buffer map may stay
// empty. Fall back to objects that are already tracked and cache the result.
template <typename Contains>
static DeviceState* FindDeviceStateByTracking(Contains contains) {
    std::vector<DeviceState*> states;
    {
        std::lock_guard<std::mutex> lock(g_instancesMutex);
        for (auto& [instance, instanceState] : g_instances) {
            std::lock_guard<std::mutex> deviceLock(instanceState->instanceMutex);
            for (auto& [device, deviceState] : instanceState->devices) {
                states.push_back(deviceState);
            }
        }
    }
    for (DeviceState* deviceState : states) {
        std::lock_guard<std::mutex> lock(deviceState->gameSignalMutex);
        if (contains(*deviceState)) return deviceState;
    }
    return nullptr;
}

static DeviceState* BindCommandBufferDevice(VkCommandBuffer commandBuffer, DeviceState* deviceState) {
    if (!deviceState) return nullptr;
    std::lock_guard<std::mutex> lock(g_commandBufferMutex);
    g_commandBufferDevices[commandBuffer] = deviceState->device;
    return deviceState;
}

static DeviceState* BindCommandBufferByFramebuffer(VkCommandBuffer commandBuffer, VkFramebuffer framebuffer) {
    if (framebuffer == VK_NULL_HANDLE) return nullptr;
    DeviceState* deviceState = FindDeviceStateByTracking([framebuffer](DeviceState& state) {
        return state.gameFramebuffers.find(framebuffer) != state.gameFramebuffers.end();
    });
    return BindCommandBufferDevice(commandBuffer, deviceState);
}

static DeviceState* BindCommandBufferByImageView(VkCommandBuffer commandBuffer, VkImageView imageView) {
    if (imageView == VK_NULL_HANDLE) return nullptr;
    DeviceState* deviceState = FindDeviceStateByTracking([imageView](DeviceState& state) {
        return state.gameImageViews.find(imageView) != state.gameImageViews.end();
    });
    return BindCommandBufferDevice(commandBuffer, deviceState);
}

static DeviceState* BindCommandBufferByImage(VkCommandBuffer commandBuffer, VkImage image) {
    if (image == VK_NULL_HANDLE) return nullptr;
    DeviceState* deviceState = FindDeviceStateByTracking([image](DeviceState& state) {
        return state.gameImages.find(image) != state.gameImages.end();
    });
    return BindCommandBufferDevice(commandBuffer, deviceState);
}

static void DestroyDeviceState(InstanceStatePtr instanceState, VkDevice device) {
    std::lock_guard<std::mutex> lock(instanceState->instanceMutex);
    auto it = instanceState->devices.find(device);
    if (it != instanceState->devices.end()) {
        delete it->second;
        instanceState->devices.erase(it);
    }
}

static void DestroyInstanceState(VkInstance instance) {
    std::lock_guard<std::mutex> lock(g_instancesMutex);
    auto it = g_instances.find(instance);
    if (it != g_instances.end()) {
        InstanceStatePtr instanceState = it->second;
        
        // Shutdown FFX loader
#if defined(FFX_SDK_AVAILABLE)
        ShutdownFfxLoader(instanceState.get());
#endif
        
        // Clean up device states first
        for (auto& [device, deviceState] : instanceState->devices) {
            delete deviceState;
        }
        // shared_ptr will auto-delete InstanceState when erased
        g_instances.erase(it);
        
        // If no more instances, stop IPC server
        if (g_instances.empty() && g_ipcServer) {
            g_ipcServer->Stop();
            delete g_ipcServer;
            g_ipcServer = nullptr;
            // Reset atomic flag so IPC can be reinitialized if new instance created
            g_ipcServerInitialized.store(false);
            jimmy::LogMessage(jimmy::LogLevel::Info, "IPC Server stopped (no more Vulkan instances)");
        }
    }
}

#if defined(XESS_VK_AVAILABLE)
static void CreateXessContext(VkDevice device, VkSwapchainKHR swapchain, SwapchainInfo& info, const jimmy::UpscaleConfig& config) {
    // Use back-reference for O(1) lookup
    InstanceState* instanceState = info.instanceState;
    
    if (!instanceState || !instanceState->xessState.initialized || 
        !instanceState->xessState.xessVKCreateContext || !instanceState->xessState.xessVKInit) {
        jimmy::LogMessage(jimmy::LogLevel::Warning, "XeSS not initialized, skipping context creation");
        return;
    }

    // Create XeSS context
    xess_context_handle_t xessContext = nullptr;
    xess_result_t result = instanceState->xessState.xessVKCreateContext(
        instanceState->instance, info.physicalDevice, device, &xessContext);
    
    if (result != XESS_RESULT_SUCCESS) {
        jimmy::LogMessage(jimmy::LogLevel::Error, "xessVKCreateContext failed: %d", result);
        return;
    }

    // Map quality setting with Auto support (M-02: explicit quality mapping).
    xess_quality_settings_t qualitySetting;
    bool useAutoQuality = false;
    switch (config.quality) {
        case jimmy::UpscaleConfig::Quality::UltraQuality:       qualitySetting = XESS_QUALITY_SETTING_ULTRA_QUALITY; break;
        case jimmy::UpscaleConfig::Quality::Quality:            qualitySetting = XESS_QUALITY_SETTING_QUALITY; break;
        case jimmy::UpscaleConfig::Quality::Balanced:           qualitySetting = XESS_QUALITY_SETTING_BALANCED; break;
        case jimmy::UpscaleConfig::Quality::Performance:        qualitySetting = XESS_QUALITY_SETTING_PERFORMANCE; break;
        case jimmy::UpscaleConfig::Quality::UltraPerformance:   qualitySetting = XESS_QUALITY_SETTING_ULTRA_PERFORMANCE; break;
        default:                                                qualitySetting = XESS_QUALITY_SETTING_BALANCED; break;
    }

    // Auto-quality: let XeSS choose optimal input resolution for current quality preset.
    // Handled by xessGetOptimalInputResolution call below (useAutoQuality flag).

    // Setup init params
    xess_vk_init_params_t initParams{};
    initParams.outputResolution = {info.extent.width, info.extent.height};
    initParams.qualitySetting = qualitySetting;
    initParams.initFlags = XESS_INIT_FLAG_NONE; // TODO: Add flags based on available features
    initParams.creationNodeMask = 1;
    initParams.visibleNodeMask = 1;
    initParams.tempBufferHeap = VK_NULL_HANDLE;
    initParams.bufferHeapOffset = 0;
    initParams.tempTextureHeap = VK_NULL_HANDLE;
    initParams.textureHeapOffset = 0;
    initParams.pipelineCache = VK_NULL_HANDLE;

    // Call xessGetOptimalInputResolution for Quality-Auto tuning (before init)
    // Signature: void xessGetOptimalInputResolution(xess_context_handle_t, uint32_t*, uint32_t*, xess_quality_settings_t)
    if (instanceState->xessState.xessGetOptimalInputResolution) {
        uint32_t optimalInputWidth = 0, optimalInputHeight = 0;
        instanceState->xessState.xessGetOptimalInputResolution(
            xessContext, &optimalInputWidth, &optimalInputHeight, qualitySetting);
        if (optimalInputWidth > 0 && optimalInputHeight > 0) {
            initParams.outputResolution = {optimalInputWidth, optimalInputHeight};
            useAutoQuality = true;
            jimmy::LogMessage(jimmy::LogLevel::Info, "XeSS optimal input resolution: %ux%u (quality=%d)", 
                              optimalInputWidth, optimalInputHeight, qualitySetting);
        }
    }
    // Build pipelines (non-blocking, wait on init)
    if (instanceState->xessState.xessVKBuildPipelines) {
        result = instanceState->xessState.xessVKBuildPipelines(xessContext, VK_NULL_HANDLE, false, initParams.initFlags);
        if (result != XESS_RESULT_SUCCESS && result != XESS_RESULT_ERROR_OPERATION_IN_PROGRESS) {
            jimmy::LogMessage(jimmy::LogLevel::Warning, "xessVKBuildPipelines returned: %d", result);
        }
    }

    // Initialize XeSS
    if (result != XESS_RESULT_SUCCESS) {
        jimmy::LogMessage(jimmy::LogLevel::Error, "xessVKInit failed: %d", result);
        if (instanceState->xessState.xessDestroyContext) {
            instanceState->xessState.xessDestroyContext(xessContext);
        }
        return;
    }

    // Store context in swapchain info
    info.xessContext = xessContext;
    info.xessContextCreated = true;
    info.xessRenderWidth = initParams.outputResolution.x;
    info.xessRenderHeight = initParams.outputResolution.y;
    info.xessDisplayWidth = info.extent.width;
    info.xessDisplayHeight = info.extent.height;
    info.xessFlags = initParams.initFlags;
    info.xessFrameIndex = 0;

    // TODO: Create XeSS required resources (color, motion vector, depth, output images/views)
    // For now, mark resources as needing creation on first dispatch
    info.xessResourcesValid = false;

    jimmy::LogMessage(jimmy::LogLevel::Info, "XeSS context created for swapchain %p (render=%ux%u, display=%ux%u)%s", 
                      swapchain, info.xessRenderWidth, info.xessRenderHeight, 
                      info.xessDisplayWidth, info.xessDisplayHeight,
                      useAutoQuality ? " [auto-res]" : "");
}
#else
// No-op implementations when XeSS VK is not available
static void CreateXessContext(VkDevice, VkSwapchainKHR, SwapchainInfo&, const jimmy::UpscaleConfig&) {}
#endif

#if defined(XESS_VK_AVAILABLE)
static void CreateXessVulkanResources(VkDevice device, VkPhysicalDevice physicalDevice, SwapchainInfo& info);

static void SubmitXessDispatch(VkDevice device, SwapchainInfo& info, uint32_t imageIndex, const jimmy::UpscaleConfig& config) {
    InstanceState* instanceState = info.instanceState;

    if (!instanceState || !instanceState->xessState.initialized ||
        !instanceState->xessState.xessVKExecute || !info.xessContext) {
        return;
    }

    // Step 3 gate: never touch game images unless every requirement was verified.
    if (!info.gameSignalConsumptionEnabled) return;
    if (imageIndex >= info.images.size()) return;

    // Ensure XeSS Vulkan resources are created
    if (!info.xessResourcesValid) {
        CreateXessVulkanResources(info.device, info.physicalDevice, info);
        if (!info.xessResourcesValid) {
            jimmy::LogMessage(jimmy::LogLevel::Warning, "Failed to create XeSS resources, skipping dispatch");
            return;
        }
    }

    const VkImage swapchainImage = info.images[imageIndex];
    if (swapchainImage == VK_NULL_HANDLE ||
        info.xessColorImage == VK_NULL_HANDLE || info.xessColorImageView == VK_NULL_HANDLE ||
        info.xessOutputImage == VK_NULL_HANDLE || info.xessOutputImageView == VK_NULL_HANDLE ||
        info.gameDepthImageView == VK_NULL_HANDLE || info.gameMotionVectorImageView == VK_NULL_HANDLE ||
        info.commandPool == VK_NULL_HANDLE || info.graphicsQueue == VK_NULL_HANDLE) {
        return;
    }

    // Config guard: if xeSSRequireGameMV is set and no game MV available, skip dispatch
    if (info.xeSSRequireGameMV && !info.hasGameMotionVectors) {
        return;
    }

    // Get jitter for this frame
    float jitterX = 0.0f, jitterY = 0.0f;
    if (instanceState->xessState.xessGetJitterScale) {
        instanceState->xessState.xessGetJitterScale(info.xessContext, &jitterX, &jitterY);
    }

    // Setup execute params
    xess_vk_execute_params_t execParams{};
    execParams.colorTexture.imageView = info.xessColorImageView;
    execParams.colorTexture.image = info.xessColorImage;
    execParams.colorTexture.format = info.format;
    execParams.colorTexture.width = info.xessRenderWidth;
    execParams.colorTexture.height = info.xessRenderHeight;
    execParams.colorTexture.subresourceRange = {VK_IMAGE_ASPECT_COLOR_BIT, 0, 1, 0, 1};

    // Step 3: real game motion vectors and depth (verified by the gate; never transitioned).
    execParams.velocityTexture.imageView = info.gameMotionVectorImageView;
    execParams.velocityTexture.image = info.gameMotionVectorImage;
    execParams.velocityTexture.format = info.gameMotionVectorFormat;
    execParams.velocityTexture.width = info.gameMotionVectorWidth;
    execParams.velocityTexture.height = info.gameMotionVectorHeight;
    execParams.velocityTexture.subresourceRange = {VK_IMAGE_ASPECT_COLOR_BIT, 0, 1, 0, 1};

    execParams.depthTexture.imageView = info.gameDepthImageView;
    execParams.depthTexture.image = info.gameDepthImage;
    execParams.depthTexture.format = info.gameDepthFormat;
    execParams.depthTexture.width = info.gameDepthWidth;
    execParams.depthTexture.height = info.gameDepthHeight;
    execParams.depthTexture.subresourceRange = {VK_IMAGE_ASPECT_DEPTH_BIT, 0, 1, 0, 1};

    execParams.outputTexture.imageView = info.xessOutputImageView;
    execParams.outputTexture.image = info.xessOutputImage;
    execParams.outputTexture.format = info.format;
    execParams.outputTexture.width = info.xessDisplayWidth;
    execParams.outputTexture.height = info.xessDisplayHeight;
    execParams.outputTexture.subresourceRange = {VK_IMAGE_ASPECT_COLOR_BIT, 0, 1, 0, 1};

    execParams.jitterOffsetX = jitterX;
    execParams.jitterOffsetY = jitterY;
    execParams.exposureScale = 1.0f;
    execParams.resetHistory = (info.xessFrameIndex == 0) ? 1 : 0;
    execParams.inputWidth = info.xessRenderWidth;
    execParams.inputHeight = info.xessRenderHeight;

    // Step 3: resolve device functions through the layer chain (direct loader
    // calls are unsafe from inside present hooks).
    DeviceState* deviceState = FindDeviceStateFromDevice(device);
    auto allocateCommandBuffers = ResolveDeviceProc<PFN_vkAllocateCommandBuffers>(deviceState, device, "vkAllocateCommandBuffers");
    auto beginCommandBuffer = ResolveDeviceProc<PFN_vkBeginCommandBuffer>(deviceState, device, "vkBeginCommandBuffer");
    auto endCommandBuffer = ResolveDeviceProc<PFN_vkEndCommandBuffer>(deviceState, device, "vkEndCommandBuffer");
    auto cmdPipelineBarrier = ResolveDeviceProc<PFN_vkCmdPipelineBarrier>(deviceState, device, "vkCmdPipelineBarrier");
    auto cmdCopyImage = ResolveDeviceProc<PFN_vkCmdCopyImage>(deviceState, device, "vkCmdCopyImage");
    auto cmdBlitImage = ResolveDeviceProc<PFN_vkCmdBlitImage>(deviceState, device, "vkCmdBlitImage");
    auto queueSubmit = ResolveDeviceProc<PFN_vkQueueSubmit>(deviceState, device, "vkQueueSubmit");
    auto queueWaitIdle = ResolveDeviceProc<PFN_vkQueueWaitIdle>(deviceState, device, "vkQueueWaitIdle");
    auto freeCommandBuffers = ResolveDeviceProc<PFN_vkFreeCommandBuffers>(deviceState, device, "vkFreeCommandBuffers");
    if (!allocateCommandBuffers || !beginCommandBuffer || !endCommandBuffer || !cmdPipelineBarrier ||
        !cmdCopyImage || !cmdBlitImage || !queueSubmit || !queueWaitIdle || !freeCommandBuffers) {
        jimmy::LogMessage(jimmy::LogLevel::Warning, "XeSS Step 3: required device functions unavailable, skipping dispatch");
        return;
    }

    VkCommandBuffer cmdBuffer = VK_NULL_HANDLE;
    VkCommandBufferAllocateInfo allocInfo{VK_STRUCTURE_TYPE_COMMAND_BUFFER_ALLOCATE_INFO};
    allocInfo.commandPool = info.commandPool;
    allocInfo.level = VK_COMMAND_BUFFER_LEVEL_PRIMARY;
    allocInfo.commandBufferCount = 1;
    if (allocateCommandBuffers(device, &allocInfo, &cmdBuffer) != VK_SUCCESS || cmdBuffer == VK_NULL_HANDLE) {
        jimmy::LogMessage(jimmy::LogLevel::Warning, "No command buffer available for XeSS dispatch");
        return;
    }

    VkCommandBufferBeginInfo beginInfo{VK_STRUCTURE_TYPE_COMMAND_BUFFER_BEGIN_INFO};
    beginInfo.flags = VK_COMMAND_BUFFER_USAGE_ONE_TIME_SUBMIT_BIT;
    beginCommandBuffer(cmdBuffer, &beginInfo);

    const VkImageAspectFlags colorAspect = VK_IMAGE_ASPECT_COLOR_BIT;

    // Render resolution (input to XeSS) - may differ from swapchain extent for Auto-Quality
    uint32_t renderWidth = info.xessRenderWidth ? info.xessRenderWidth : info.extent.width;
    uint32_t renderHeight = info.xessRenderHeight ? info.xessRenderHeight : info.extent.height;
    const bool needsBlit = (renderWidth != info.extent.width) || (renderHeight != info.extent.height);

    // 1) Present image -> transfer src, layer color image -> transfer dst, blit/copy.
    // Input: swapchain at swapchain extent -> xessColorImage at render extent.
    // Use blit when extents differ (Auto-Quality), copy when equal (Native AA).
    ImageBarrier(cmdPipelineBarrier, cmdBuffer, swapchainImage, colorAspect,
                     VK_IMAGE_LAYOUT_PRESENT_SRC_KHR, VK_IMAGE_LAYOUT_TRANSFER_SRC_OPTIMAL,
                     VK_ACCESS_MEMORY_READ_BIT, VK_ACCESS_TRANSFER_READ_BIT,
                     VK_PIPELINE_STAGE_ALL_COMMANDS_BIT, VK_PIPELINE_STAGE_TRANSFER_BIT);
    ImageBarrier(cmdPipelineBarrier, cmdBuffer, info.xessColorImage, colorAspect,
                     info.xessColorLayout, VK_IMAGE_LAYOUT_TRANSFER_DST_OPTIMAL,
                     info.xessColorLayout == VK_IMAGE_LAYOUT_UNDEFINED ? 0 : VK_ACCESS_SHADER_READ_BIT,
                     VK_ACCESS_TRANSFER_WRITE_BIT,
                     VK_PIPELINE_STAGE_ALL_COMMANDS_BIT, VK_PIPELINE_STAGE_TRANSFER_BIT);

    if (needsBlit) {
        // Blit with scaling for Auto-Quality (swapchain extent -> render extent)
        VkImageBlit blitRegion{};
        blitRegion.srcSubresource = {colorAspect, 0, 0, 1};
        blitRegion.srcOffsets[0] = {0, 0, 0};
        blitRegion.srcOffsets[1] = {static_cast<int32_t>(info.extent.width), static_cast<int32_t>(info.extent.height), 1};
        blitRegion.dstSubresource = {colorAspect, 0, 0, 1};
        blitRegion.dstOffsets[0] = {0, 0, 0};
        blitRegion.dstOffsets[1] = {static_cast<int32_t>(renderWidth), static_cast<int32_t>(renderHeight), 1};
        cmdBlitImage(cmdBuffer, swapchainImage, VK_IMAGE_LAYOUT_TRANSFER_SRC_OPTIMAL,
                     info.xessColorImage, VK_IMAGE_LAYOUT_TRANSFER_DST_OPTIMAL,
                     1, &blitRegion, VK_FILTER_LINEAR);
    } else {
        // Copy for Native AA (same extent)
        VkImageCopy colorCopy{};
        colorCopy.srcSubresource = {colorAspect, 0, 0, 1};
        colorCopy.dstSubresource = {colorAspect, 0, 0, 1};
        colorCopy.extent = {info.extent.width, info.extent.height, 1};
        cmdCopyImage(cmdBuffer, swapchainImage, VK_IMAGE_LAYOUT_TRANSFER_SRC_OPTIMAL,
                     info.xessColorImage, VK_IMAGE_LAYOUT_TRANSFER_DST_OPTIMAL, 1, &colorCopy);
    }
    info.xessColorLayout = VK_IMAGE_LAYOUT_TRANSFER_DST_OPTIMAL;

    // 2) Color input -> SHADER_READ_ONLY_OPTIMAL (XeSS requirement), swapchain restored.
    ImageBarrier(cmdPipelineBarrier, cmdBuffer, info.xessColorImage, colorAspect,
                     VK_IMAGE_LAYOUT_TRANSFER_DST_OPTIMAL, VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL,
                     VK_ACCESS_TRANSFER_WRITE_BIT, VK_ACCESS_SHADER_READ_BIT,
                     VK_PIPELINE_STAGE_TRANSFER_BIT, VK_PIPELINE_STAGE_ALL_COMMANDS_BIT);
    info.xessColorLayout = VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL;
    ImageBarrier(cmdPipelineBarrier, cmdBuffer, swapchainImage, colorAspect,
                     VK_IMAGE_LAYOUT_TRANSFER_SRC_OPTIMAL, VK_IMAGE_LAYOUT_PRESENT_SRC_KHR,
                     VK_ACCESS_TRANSFER_READ_BIT, VK_ACCESS_MEMORY_READ_BIT,
                     VK_PIPELINE_STAGE_TRANSFER_BIT, VK_PIPELINE_STAGE_ALL_COMMANDS_BIT);

    // 3) Transition game Depth/MV to SHADER_READ_ONLY_OPTIMAL (XeSS requirement).
    // Track original layouts for restore.
    VkImageLayout gameDepthOrigLayout = info.gameDepthLayout;
    VkImageLayout gameMVOrigLayout = info.gameMotionVectorLayout;

    if (info.gameDepthImage != VK_NULL_HANDLE) {
        ImageBarrier(cmdPipelineBarrier, cmdBuffer, info.gameDepthImage, VK_IMAGE_ASPECT_DEPTH_BIT,
                         gameDepthOrigLayout, VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL,
                         gameDepthOrigLayout == VK_IMAGE_LAYOUT_UNDEFINED ? 0 : VK_ACCESS_SHADER_READ_BIT,
                         VK_ACCESS_SHADER_READ_BIT,
                         VK_PIPELINE_STAGE_ALL_COMMANDS_BIT, VK_PIPELINE_STAGE_ALL_COMMANDS_BIT);
        info.gameDepthLayout = VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL;
    }
    if (info.gameMotionVectorImage != VK_NULL_HANDLE) {
        ImageBarrier(cmdPipelineBarrier, cmdBuffer, info.gameMotionVectorImage, VK_IMAGE_ASPECT_COLOR_BIT,
                         gameMVOrigLayout, VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL,
                         gameMVOrigLayout == VK_IMAGE_LAYOUT_UNDEFINED ? 0 : VK_ACCESS_SHADER_READ_BIT,
                         VK_ACCESS_SHADER_READ_BIT,
                         VK_PIPELINE_STAGE_ALL_COMMANDS_BIT, VK_PIPELINE_STAGE_ALL_COMMANDS_BIT);
        info.gameMotionVectorLayout = VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL;
    }

    // 4) Output image -> GENERAL for XeSS.
    ImageBarrier(cmdPipelineBarrier, cmdBuffer, info.xessOutputImage, colorAspect,
                     info.xessOutputLayout, VK_IMAGE_LAYOUT_GENERAL,
                     (info.xessOutputLayout == VK_IMAGE_LAYOUT_UNDEFINED ||
                      info.xessOutputLayout == VK_IMAGE_LAYOUT_GENERAL) ? 0 : VK_ACCESS_SHADER_READ_BIT,
                     VK_ACCESS_SHADER_READ_BIT | VK_ACCESS_SHADER_WRITE_BIT,
                     VK_PIPELINE_STAGE_ALL_COMMANDS_BIT, VK_PIPELINE_STAGE_ALL_COMMANDS_BIT);
    info.xessOutputLayout = VK_IMAGE_LAYOUT_GENERAL;

    xess_result_t result = instanceState->xessState.xessVKExecute(info.xessContext, cmdBuffer, &execParams);
    if (result != XESS_RESULT_SUCCESS) {
        jimmy::LogMessage(jimmy::LogLevel::Warning, "xessVKExecute returned: %d - resetting history next frame", result);
        info.xessFrameIndex = UINT32_MAX; // Will wrap to 0 on next increment
    }

    // 5) Restore game Depth/MV original layouts (they were transitioned for XeSS read).
    if (info.gameDepthImage != VK_NULL_HANDLE) {
        ImageBarrier(cmdPipelineBarrier, cmdBuffer, info.gameDepthImage, VK_IMAGE_ASPECT_DEPTH_BIT,
                         VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL, gameDepthOrigLayout,
                         VK_ACCESS_SHADER_READ_BIT,
                         gameDepthOrigLayout == VK_IMAGE_LAYOUT_UNDEFINED ? 0 : VK_ACCESS_SHADER_READ_BIT,
                         VK_PIPELINE_STAGE_ALL_COMMANDS_BIT, VK_PIPELINE_STAGE_ALL_COMMANDS_BIT);
        info.gameDepthLayout = gameDepthOrigLayout;
    }
    if (info.gameMotionVectorImage != VK_NULL_HANDLE) {
        ImageBarrier(cmdPipelineBarrier, cmdBuffer, info.gameMotionVectorImage, VK_IMAGE_ASPECT_COLOR_BIT,
                         VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL, gameMVOrigLayout,
                         VK_ACCESS_SHADER_READ_BIT,
                         gameMVOrigLayout == VK_IMAGE_LAYOUT_UNDEFINED ? 0 : VK_ACCESS_SHADER_READ_BIT,
                         VK_PIPELINE_STAGE_ALL_COMMANDS_BIT, VK_PIPELINE_STAGE_ALL_COMMANDS_BIT);
        info.gameMotionVectorLayout = gameMVOrigLayout;
    }

    // 6) Copy the result back into the present image (both at swapchain extent), restoring layouts.
    ImageBarrier(cmdPipelineBarrier, cmdBuffer, info.xessOutputImage, colorAspect,
                     VK_IMAGE_LAYOUT_GENERAL, VK_IMAGE_LAYOUT_TRANSFER_SRC_OPTIMAL,
                     VK_ACCESS_SHADER_WRITE_BIT, VK_ACCESS_TRANSFER_READ_BIT,
                     VK_PIPELINE_STAGE_ALL_COMMANDS_BIT, VK_PIPELINE_STAGE_TRANSFER_BIT);
        ImageBarrier(cmdPipelineBarrier, cmdBuffer, swapchainImage, colorAspect,
                         VK_IMAGE_LAYOUT_PRESENT_SRC_KHR, VK_IMAGE_LAYOUT_TRANSFER_DST_OPTIMAL,
                         VK_ACCESS_MEMORY_READ_BIT, VK_ACCESS_TRANSFER_WRITE_BIT,
                         VK_PIPELINE_STAGE_ALL_COMMANDS_BIT, VK_PIPELINE_STAGE_TRANSFER_BIT);

        VkImageCopy outputCopy{};
        outputCopy.srcSubresource = {colorAspect, 0, 0, 1};
        outputCopy.dstSubresource = {colorAspect, 0, 0, 1};
        outputCopy.extent = {info.extent.width, info.extent.height, 1};
        cmdCopyImage(cmdBuffer, info.xessOutputImage, VK_IMAGE_LAYOUT_TRANSFER_SRC_OPTIMAL,
                     swapchainImage, VK_IMAGE_LAYOUT_TRANSFER_DST_OPTIMAL, 1, &outputCopy);

        ImageBarrier(cmdPipelineBarrier, cmdBuffer, swapchainImage, colorAspect,
                         VK_IMAGE_LAYOUT_TRANSFER_DST_OPTIMAL, VK_IMAGE_LAYOUT_PRESENT_SRC_KHR,
                         VK_ACCESS_TRANSFER_WRITE_BIT, VK_ACCESS_MEMORY_READ_BIT,
                         VK_PIPELINE_STAGE_TRANSFER_BIT, VK_PIPELINE_STAGE_ALL_COMMANDS_BIT);
        ImageBarrier(cmdPipelineBarrier, cmdBuffer, info.xessOutputImage, colorAspect,
                         VK_IMAGE_LAYOUT_TRANSFER_SRC_OPTIMAL, VK_IMAGE_LAYOUT_GENERAL,
                         VK_ACCESS_TRANSFER_READ_BIT, VK_ACCESS_SHADER_READ_BIT | VK_ACCESS_SHADER_WRITE_BIT,
                         VK_PIPELINE_STAGE_TRANSFER_BIT, VK_PIPELINE_STAGE_ALL_COMMANDS_BIT);
    }

    endCommandBuffer(cmdBuffer);

    VkSubmitInfo submitInfo{VK_STRUCTURE_TYPE_SUBMIT_INFO};
    submitInfo.commandBufferCount = 1;
    submitInfo.pCommandBuffers = &cmdBuffer;
    queueSubmit(info.graphicsQueue, 1, &submitInfo, VK_NULL_HANDLE);
    queueWaitIdle(info.graphicsQueue);
    freeCommandBuffers(device, info.commandPool, 1, &cmdBuffer);

    info.xessFrameIndex++;
}
#else
// No-op implementations when XeSS VK is not available
static void SubmitXessDispatch(VkDevice, SwapchainInfo&, uint32_t, const jimmy::UpscaleConfig&) {}
#endif

#if defined(XESS_VK_AVAILABLE)
static void DestroyXessContext(DeviceState* deviceState, SwapchainInfo& info) {
    // Use back-reference for O(1) lookup
    InstanceState* instanceState = info.instanceState;
    
    if (!instanceState || !instanceState->xessState.initialized || 
        !instanceState->xessState.xessDestroyContext || !info.xessContext) {
        info.xessContextCreated = false;
        return;
    }

    xess_result_t result = instanceState->xessState.xessDestroyContext(info.xessContext);
    if (result != XESS_RESULT_SUCCESS) {
        jimmy::LogMessage(jimmy::LogLevel::Warning, "xessDestroyContext returned: %d", result);
    }

    info.xessContext = nullptr;
    info.xessContextCreated = false;
    info.xessFrameIndex = 0;
    // Reset warning flags for potential re-creation
    info.xessWarnedMissingMV = false;
    info.xessWarnedMissingDepth = false;
    jimmy::LogMessage(jimmy::LogLevel::Info, "XeSS context destroyed");
}
#else
// No-op implementations when XeSS VK is not available
static void DestroyXessContext(DeviceState*, SwapchainInfo&) {}
#endif

#if defined(XESS_VK_AVAILABLE)
static void DestroyXessVulkanResources(VkDevice device, SwapchainInfo& info) {
    if (info.xessColorImageView) {
        vkDestroyImageView(device, info.xessColorImageView, nullptr);
        info.xessColorImageView = VK_NULL_HANDLE;
    }
    if (info.xessColorImage) {
        vkDestroyImage(device, info.xessColorImage, nullptr);
        info.xessColorImage = VK_NULL_HANDLE;
    }
    if (info.xessColorMemory) {
        vkFreeMemory(device, info.xessColorMemory, nullptr);
        info.xessColorMemory = VK_NULL_HANDLE;
    }
    if (info.xessOutputImageView) {
        vkDestroyImageView(device, info.xessOutputImageView, nullptr);
        info.xessOutputImageView = VK_NULL_HANDLE;
    }
    if (info.xessOutputImage) {
        vkDestroyImage(device, info.xessOutputImage, nullptr);
        info.xessOutputImage = VK_NULL_HANDLE;
    }
    if (info.xessOutputMemory) {
        vkFreeMemory(device, info.xessOutputMemory, nullptr);
        info.xessOutputMemory = VK_NULL_HANDLE;
    }
    if (info.xessMotionVectorImageView) {
        vkDestroyImageView(device, info.xessMotionVectorImageView, nullptr);
        info.xessMotionVectorImageView = VK_NULL_HANDLE;
    }
    if (info.xessMotionVectorImage) {
        vkDestroyImage(device, info.xessMotionVectorImage, nullptr);
        info.xessMotionVectorImage = VK_NULL_HANDLE;
    }
    if (info.xessMotionVectorMemory) {
        vkFreeMemory(device, info.xessMotionVectorMemory, nullptr);
        info.xessMotionVectorMemory = VK_NULL_HANDLE;
    }
    if (info.xessDepthImageView) {
        vkDestroyImageView(device, info.xessDepthImageView, nullptr);
        info.xessDepthImageView = VK_NULL_HANDLE;
    }
    if (info.xessDepthImage) {
        vkDestroyImage(device, info.xessDepthImage, nullptr);
        info.xessDepthImage = VK_NULL_HANDLE;
    }
    if (info.xessDepthMemory) {
        vkFreeMemory(device, info.xessDepthMemory, nullptr);
        info.xessDepthMemory = VK_NULL_HANDLE;
    }
    info.xessResourcesValid = false;
}
#else
// No-op implementations when XeSS VK is not available
static void DestroyXessVulkanResources(VkDevice, SwapchainInfo&) {}
#endif

#if defined(XESS_VK_AVAILABLE)
static void CreateXessVulkanResources(VkDevice device, VkPhysicalDevice physicalDevice, SwapchainInfo& info) {
    // Create XeSS required images: color (input), motion vectors, depth, output
    // Auto-Quality support:
    // - xessColorImage (input to XeSS) created at render resolution (xessRenderWidth x xessRenderHeight)
    // - xessOutputImage (output from XeSS) created at swapchain extent (display resolution)
    // - Input copy: swapchain (swapchain extent) -> xessColorImage (render extent) via blit
    // - Output copy: xessOutputImage (swapchain extent) -> swapchain (swapchain extent) via copy
    
    VkFormat colorFormat = info.format;
    VkFormat mvFormat = VK_FORMAT_R16G16_SFLOAT;
    VkFormat depthFormat = VK_FORMAT_D32_SFLOAT;
    
    VkMemoryAllocateInfo allocInfo{VK_STRUCTURE_TYPE_MEMORY_ALLOCATE_INFO};
    VkMemoryRequirements memReqs;

    // Find DEVICE_LOCAL memory type
    uint32_t memTypeIndex = FindMemoryType(physicalDevice, 0xFFFFFFFF, VK_MEMORY_PROPERTY_DEVICE_LOCAL_BIT);
    if (memTypeIndex == UINT32_MAX) {
        jimmy::LogMessage(jimmy::LogLevel::Error, "Failed to find DEVICE_LOCAL memory type");
        return;
    }

    // --- Color image (input to XeSS; TRANSFER_DST for the blit from swapchain) ---
    // Created at render resolution (xessRenderWidth x xessRenderHeight), which may be <= swapchain extent.
    uint32_t renderWidth = info.xessRenderWidth ? info.xessRenderWidth : info.extent.width;
    uint32_t renderHeight = info.xessRenderHeight ? info.xessRenderHeight : info.extent.height;

    VkImageCreateInfo imageInfo{VK_STRUCTURE_TYPE_IMAGE_CREATE_INFO};
    imageInfo.imageType = VK_IMAGE_TYPE_2D;
    imageInfo.extent = {renderWidth, renderHeight, 1};
    imageInfo.mipLevels = 1;
    imageInfo.arrayLayers = 1;
    imageInfo.samples = VK_SAMPLE_COUNT_1_BIT;
    imageInfo.tiling = VK_IMAGE_TILING_OPTIMAL;
    imageInfo.initialLayout = VK_IMAGE_LAYOUT_UNDEFINED;
    imageInfo.sharingMode = VK_SHARING_MODE_EXCLUSIVE;
    imageInfo.format = colorFormat;
    imageInfo.usage = VK_IMAGE_USAGE_SAMPLED_BIT | VK_IMAGE_USAGE_STORAGE_BIT |
                      VK_IMAGE_USAGE_COLOR_ATTACHMENT_BIT | VK_IMAGE_USAGE_TRANSFER_DST_BIT;
    if (vkCreateImage(device, &imageInfo, nullptr, &info.xessColorImage) != VK_SUCCESS) return;
    vkGetImageMemoryRequirements(device, info.xessColorImage, &memReqs);
    allocInfo.allocationSize = memReqs.size;
    allocInfo.memoryTypeIndex = memTypeIndex;
    if (vkAllocateMemory(device, &allocInfo, nullptr, &info.xessColorMemory) != VK_SUCCESS) return;
    vkBindImageMemory(device, info.xessColorImage, info.xessColorMemory, 0);
    
    VkImageViewCreateInfo viewInfo{VK_STRUCTURE_TYPE_IMAGE_VIEW_CREATE_INFO};
    viewInfo.image = info.xessColorImage;
    viewInfo.viewType = VK_IMAGE_VIEW_TYPE_2D;
    viewInfo.format = colorFormat;
    viewInfo.subresourceRange = {VK_IMAGE_ASPECT_COLOR_BIT, 0, 1, 0, 1};
    vkCreateImageView(device, &viewInfo, nullptr, &info.xessColorImageView);
    info.xessColorLayout = VK_IMAGE_LAYOUT_UNDEFINED;

    // --- Motion vector image (placeholder for Step 2 correlation; created at render resolution) ---
    imageInfo.format = mvFormat;
    imageInfo.extent = {renderWidth, renderHeight, 1};
    imageInfo.usage = VK_IMAGE_USAGE_SAMPLED_BIT | VK_IMAGE_USAGE_STORAGE_BIT | VK_IMAGE_USAGE_COLOR_ATTACHMENT_BIT;
    if (vkCreateImage(device, &imageInfo, nullptr, &info.xessMotionVectorImage) != VK_SUCCESS) return;
    vkGetImageMemoryRequirements(device, info.xessMotionVectorImage, &memReqs);
    allocInfo.allocationSize = memReqs.size;
    allocInfo.memoryTypeIndex = memTypeIndex;
    if (vkAllocateMemory(device, &allocInfo, nullptr, &info.xessMotionVectorMemory) != VK_SUCCESS) return;
    vkBindImageMemory(device, info.xessMotionVectorImage, info.xessMotionVectorMemory, 0);
    
    viewInfo.image = info.xessMotionVectorImage;
    viewInfo.format = mvFormat;
    viewInfo.subresourceRange = {VK_IMAGE_ASPECT_COLOR_BIT, 0, 1, 0, 1};
    vkCreateImageView(device, &viewInfo, nullptr, &info.xessMotionVectorImageView);
    info.xessMotionVectorLayout = VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL;

    // --- Depth image (placeholder; created at render resolution) ---
    imageInfo.format = depthFormat;
    imageInfo.usage = VK_IMAGE_USAGE_SAMPLED_BIT | VK_IMAGE_USAGE_DEPTH_STENCIL_ATTACHMENT_BIT;
    if (vkCreateImage(device, &imageInfo, nullptr, &info.xessDepthImage) != VK_SUCCESS) return;
    vkGetImageMemoryRequirements(device, info.xessDepthImage, &memReqs);
    allocInfo.allocationSize = memReqs.size;
    allocInfo.memoryTypeIndex = memTypeIndex;
    if (vkAllocateMemory(device, &allocInfo, nullptr, &info.xessDepthMemory) != VK_SUCCESS) return;
    vkBindImageMemory(device, info.xessDepthImage, info.xessDepthMemory, 0);
    
    viewInfo.image = info.xessDepthImage;
    viewInfo.format = depthFormat;
    viewInfo.subresourceRange = {VK_IMAGE_ASPECT_DEPTH_BIT, 0, 1, 0, 1};
    vkCreateImageView(device, &viewInfo, nullptr, &info.xessDepthImageView);
    info.xessDepthLayout = VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL;

    // --- Output image (TRANSFER_SRC for the copy back into the swapchain) ---
    // Created at swapchain extent (display resolution). XeSS writes upscaled output here.
    imageInfo.format = colorFormat;
    imageInfo.extent = {info.extent.width, info.extent.height, 1};
    imageInfo.usage = VK_IMAGE_USAGE_SAMPLED_BIT | VK_IMAGE_USAGE_STORAGE_BIT |
                      VK_IMAGE_USAGE_COLOR_ATTACHMENT_BIT | VK_IMAGE_USAGE_TRANSFER_SRC_BIT;
    if (vkCreateImage(device, &imageInfo, nullptr, &info.xessOutputImage) != VK_SUCCESS) return;
    vkGetImageMemoryRequirements(device, info.xessOutputImage, &memReqs);
    allocInfo.allocationSize = memReqs.size;
    allocInfo.memoryTypeIndex = memTypeIndex;
    if (vkAllocateMemory(device, &allocInfo, nullptr, &info.xessOutputMemory) != VK_SUCCESS) return;
    vkBindImageMemory(device, info.xessOutputImage, info.xessOutputMemory, 0);
    
    viewInfo.image = info.xessOutputImage;
    viewInfo.format = colorFormat;
    viewInfo.subresourceRange = {VK_IMAGE_ASPECT_COLOR_BIT, 0, 1, 0, 1};
    vkCreateImageView(device, &viewInfo, nullptr, &info.xessOutputImageView);
    info.xessOutputLayout = VK_IMAGE_LAYOUT_UNDEFINED;

    info.xessResourcesValid = true;
    jimmy::LogMessage(jimmy::LogLevel::Info, "XeSS Vulkan resources created (render=%ux%u, display=%ux%u)",
                      renderWidth, renderHeight, info.extent.width, info.extent.height);
}
#else
static void CreateXessVulkanResources(VkDevice, VkPhysicalDevice, SwapchainInfo&) {}
#endif

static void CreateUpscaleResources(VkDevice device, VkSwapchainKHR swapchain, SwapchainInfo& info, PFN_vkGetDeviceProcAddr gpa) {
    // TODO: Implement generic upscale resource creation (pipeline, descriptor sets, etc.)
    info.resourcesCreated = true;
}

static void SubmitUpscaleDispatch(VkDevice device, SwapchainInfo& info, uint32_t imageIndex, const jimmy::UpscaleConfig& config) {
    // TODO: Implement generic upscale dispatch
}

// ============================================================================
// Hook functions using new architecture
// ============================================================================

VkResult VKAPI_CALL HookCreateSwapchainKHR(VkDevice device, const VkSwapchainCreateInfoKHR* pCreateInfo, const VkAllocationCallbacks* pAllocator, VkSwapchainKHR* pSwapchain) {
    DeviceState* deviceState = FindDeviceStateFromDevice(device);
    PFN_vkCreateSwapchainKHR origCreateSwapchain = deviceState ? deviceState->origCreateSwapchain : nullptr;
    
    VkResult result = origCreateSwapchain
        ? origCreateSwapchain(device, pCreateInfo, pAllocator, pSwapchain)
        : VK_ERROR_INITIALIZATION_FAILED;

    if (result == VK_SUCCESS && pSwapchain && *pSwapchain != VK_NULL_HANDLE) {
        if (deviceState) {
            std::lock_guard<std::mutex> lock(deviceState->swapchainMutex);
            jimmy::LogMessage(jimmy::LogLevel::Info, "Swapchain intercepted (%ux%u, %u images)",
                              pCreateInfo->imageExtent.width, pCreateInfo->imageExtent.height,
                              pCreateInfo->minImageCount);
            
            // Queue info resolved once at device creation (see InitializeLayer).
            const uint32_t queueFamilyIndex = deviceState->graphicsQueueFamilyIndex;
            const VkQueue graphicsQueue = deviceState->graphicsQueue;
            VkCommandPool commandPool = VK_NULL_HANDLE;

            // Create command pool for XeSS/upscale dispatches
            if (queueFamilyIndex != UINT32_MAX) {
                VkCommandPoolCreateInfo poolInfo{VK_STRUCTURE_TYPE_COMMAND_POOL_CREATE_INFO};
                poolInfo.flags = VK_COMMAND_POOL_CREATE_RESET_COMMAND_BUFFER_BIT;
                poolInfo.queueFamilyIndex = queueFamilyIndex;
                auto createCommandPool = ResolveDeviceProc<PFN_vkCreateCommandPool>(
                    deviceState, device, "vkCreateCommandPool");
                if (createCommandPool) createCommandPool(device, &poolInfo, nullptr, &commandPool);
            }
            
            SwapchainInfo info;
            info.device = device;
            info.physicalDevice = deviceState->physicalDevice;
            info.format = pCreateInfo->imageFormat;
            info.extent = pCreateInfo->imageExtent;
            info.imageUsage = pCreateInfo->imageUsage;
            info.queueFamilyIndex = queueFamilyIndex;
            info.graphicsQueue = graphicsQueue;
            info.commandPool = commandPool;
            info.instanceState = deviceState->instanceState;

            // TASK-017 Step 3: cache swapchain images for the color round-trip.
            auto getSwapchainImages = ResolveDeviceProc<PFN_vkGetSwapchainImagesKHR>(
                deviceState, device, "vkGetSwapchainImagesKHR");
            uint32_t swapchainImageCount = 0;
            if (getSwapchainImages &&
                getSwapchainImages(device, *pSwapchain, &swapchainImageCount, nullptr) == VK_SUCCESS &&
                swapchainImageCount > 0) {
                info.images.resize(swapchainImageCount);
                getSwapchainImages(device, *pSwapchain, &swapchainImageCount, info.images.data());
            }

            info.swapchain = *pSwapchain;
            deviceState->swapchains[*pSwapchain] = info;
            
            // Update swapchainFormat in the instance's config (for XeSS init params)
            InstanceState* instState = deviceState->instanceState;
            if (instState) {
                std::lock_guard<std::mutex> configLock(instState->configMutex);
                instState->config.swapchainFormat = pCreateInfo->imageFormat;
            }
            
            jimmy::LogMessage(jimmy::LogLevel::Info, "Vulkan swapchain created: %p (%ux%u) format=%u",
                              *pSwapchain, pCreateInfo->imageExtent.width, pCreateInfo->imageExtent.height, pCreateInfo->imageFormat);
        }
    }
    return result;
}

void VKAPI_CALL HookDestroySwapchainKHR(VkDevice device, VkSwapchainKHR swapchain, const VkAllocationCallbacks* pAllocator) {
    DeviceState* deviceState = FindDeviceStateFromDevice(device);
    if (deviceState) {
        std::lock_guard<std::mutex> lock(deviceState->swapchainMutex);
        auto it = deviceState->swapchains.find(swapchain);
        if (it != deviceState->swapchains.end()) {
#if defined(FFX_SDK_AVAILABLE)
            DestroyFfxContexts(deviceState, it->second);
#endif
#if defined(XESS_VK_AVAILABLE)
            DestroyXessVulkanResources(device, it->second);
            DestroyXessContext(deviceState, it->second);
#endif
            // Clean up command pool. Resolve through nextGDPA: calling the loader
            // export directly from a layer hook loses the device dispatch context.
            if (it->second.commandPool != VK_NULL_HANDLE) {
                auto destroyCommandPool = ResolveDeviceProc<PFN_vkDestroyCommandPool>(
                    deviceState, device, "vkDestroyCommandPool");
                if (destroyCommandPool) {
                    destroyCommandPool(device, it->second.commandPool, nullptr);
                }
            }
            deviceState->swapchains.erase(it);
        }
    }
    
    PFN_vkDestroySwapchainKHR origDestroySwapchain = deviceState ? deviceState->origDestroySwapchain : nullptr;
    if (origDestroySwapchain) origDestroySwapchain(device, swapchain, pAllocator);
}

VkResult VKAPI_CALL HookQueuePresentKHR(VkQueue queue, const VkPresentInfoKHR* pPresentInfo) {
    // C-04 lock order: (phase 1) g_instancesMutex -> instanceMutex -> configMutex,
    // (phase 2) swapchainMutex -> gameSignalMutex. The registry locks are released
    // before swapchainMutex is taken; the swapchain mutex stays held while dispatching
    // (SwapchainInfo lives in the map and is mutated in place), but layer-internal
    // Vulkan calls (XeSS SDK resource creation) re-enter this layer and would
    // self-deadlock if the registry locks were still held.
    for (uint32_t i = 0; i < pPresentInfo->swapchainCount; ++i) {
        VkSwapchainKHR swapchain = pPresentInfo->pSwapchains[i];
        
        uint32_t imageIndex = 0;
        if (pPresentInfo->pImageIndices && pPresentInfo->swapchainCount == 1) {
            imageIndex = pPresentInfo->pImageIndices[i];
        }

        // C-04: two-phase lookup. Phase 1 snapshots device/config/backend flags under
        // the registry locks, phase 2 takes swapchainMutex only after they are dropped.
        // No thread ever holds a registry lock while waiting for swapchainMutex, so the
        // nested layer hooks (which lock the registry during dispatch) cannot invert the
        // order. Device lifetime is guaranteed by Vulkan external synchronization
        // (device destruction cannot legally race a present on one of its queues).
        struct PresentCandidate {
            DeviceState* deviceState;
            jimmy::UpscaleConfig config;
            bool ffxReady;
            bool xessReady;
        };
        std::vector<PresentCandidate> candidates;
        {
            std::lock_guard<std::mutex> instancesLock(g_instancesMutex);
            for (auto& [instance, instState] : g_instances) {
                std::lock_guard<std::mutex> instanceLock(instState->instanceMutex);
                for (auto& [device, devState] : instState->devices) {
                    PresentCandidate candidate{devState, {}, false, false};
                    {
                        std::lock_guard<std::mutex> configLock(instState->configMutex);
                        candidate.config = instState->config;
                    }
#if defined(FFX_SDK_AVAILABLE)
                    candidate.ffxReady = instState->ffxLoader.initialized &&
                                         (instState->ffxLoader.ffxCreateContext != nullptr);
#endif
#if defined(XESS_VK_AVAILABLE)
                    candidate.xessReady = instState->xessState.initialized &&
                                          (instState->xessState.xessVKCreateContext ||
                                           instState->xessState.xessCreateContext);
#endif
                    candidates.push_back(candidate);
                }
            }
        }

        DeviceState* deviceState = nullptr;
        SwapchainInfo* infoPtr = nullptr;
        jimmy::UpscaleConfig configSnapshot;
        bool ffxReady = false;
        bool xessReady = false;
        std::unique_lock<std::mutex> swapchainLock;

        for (const PresentCandidate& candidate : candidates) {
            std::unique_lock<std::mutex> lock(candidate.deviceState->swapchainMutex);
            auto it = candidate.deviceState->swapchains.find(swapchain);
            if (it == candidate.deviceState->swapchains.end()) continue;

            swapchainLock = std::move(lock);
            deviceState = candidate.deviceState;
            infoPtr = &it->second;
            configSnapshot = candidate.config;
            ffxReady = candidate.ffxReady;
            xessReady = candidate.xessReady;
            break;
        }

        if (!infoPtr || !deviceState || !swapchainLock.owns_lock()) continue;
        SwapchainInfo& info = *infoPtr;

        if (!info.presentLogged) {
            jimmy::LogMessage(jimmy::LogLevel::Info, "Present intercepted (swapchain %p)", swapchain);
            info.presentLogged = true;
        }

        // TASK-017 Step 2: correlate tracked candidates with actual render passes.
        // Cheap map lookups; logs only when the correlation state changes.
        UpdateGameSignalCorrelation(deviceState, info);

        // Diagnostic: log correlation summary per Present (Info level for visibility).
        {
            std::lock_guard<std::mutex> lock(deviceState->gameSignalMutex);
            uint32_t depthCand = deviceState->gameDepthCandidates.count;
            uint32_t mvCand = deviceState->gameMotionVectorCandidates.count;
            uint32_t imgCount = static_cast<uint32_t>(deviceState->gameImages.size());
            uint32_t viewCount = static_cast<uint32_t>(deviceState->gameImageViews.size());
            uint32_t fbCount = static_cast<uint32_t>(deviceState->gameFramebuffers.size());
            jimmy::LogMessage(jimmy::LogLevel::Info,
                              "TASK-017 Present diag: swap=%p img=%u candDepth=%u candMV=%u views=%u fbs=%u "
                              "depthValid=%d mvValid=%d gate=%s rp=%llu rp2=%llu rend=%llu bar=%llu "
                              "missDev=%llu missFb=%llu missView=%llu missImg=%llu",
                              swapchain, imgCount, depthCand, mvCand, viewCount, fbCount,
                              info.hasGameDepth, info.hasGameMotionVectors,
                              info.gameSignalConsumptionEnabled ? "OPEN" : "CLOSED",
                              static_cast<unsigned long long>(deviceState->renderPassCount.load()),
                              static_cast<unsigned long long>(deviceState->renderPass2Count.load()),
                              static_cast<unsigned long long>(deviceState->beginRenderingCount.load()),
                              static_cast<unsigned long long>(deviceState->pipelineBarrierCount.load()),
                              static_cast<unsigned long long>(g_cmdBufferDeviceMisses.load()),
                              static_cast<unsigned long long>(deviceState->missFramebufferCount.load()),
                              static_cast<unsigned long long>(deviceState->missImageViewCount.load()),
                              static_cast<unsigned long long>(deviceState->missBarrierImageCount.load()));
        }

        // TASK-017: one-time per selection: did the chosen depth/MV handles
        // actually show up in render-pass, dynamic-rendering or barrier calls?
        LogSelectedHandleMatch(deviceState);

        // TASK-017 Step 3.7: when depth+MV are correlated but the gate stays
        // closed, log the exact missing evidence once per swapchain.
        LogGameSignalGateDiagnostics(info);

        // Skip upscaling if mode is Off for this instance
        if (configSnapshot.mode == jimmy::UpscaleConfig::Mode::Off) {
            swapchainLock.unlock();
            continue;
        }

#if defined(FFX_SDK_AVAILABLE)
                        bool useFfxSdk = (configSnapshot.mode == jimmy::UpscaleConfig::Mode::FSR2 ||
                                          configSnapshot.mode == jimmy::UpscaleConfig::Mode::FSR3) &&
                                         ffxReady;
                        
                        if (useFfxSdk) {
                            if (!info.ffxContextsCreated) {
                                CreateFfxContexts(info.device, swapchain, info, configSnapshot);
                            }
                            if (info.ffxContextsCreated) {
                                SubmitFfxDispatch(info.device, info, imageIndex, configSnapshot);
                            }
                        }
#endif

                        bool useXessSdk = false;
#if defined(XESS_VK_AVAILABLE)
                        if (configSnapshot.mode == jimmy::UpscaleConfig::Mode::XeSS && xessReady) {
                            useXessSdk = true;
                        }
#endif
                        
                        if (useXessSdk) {
                            if (!info.xessContextCreated) {
                                CreateXessContext(info.device, swapchain, info, configSnapshot);
                            }
                            // Propagate config flag for MV guard
                            info.xeSSRequireGameMV = configSnapshot.xeSSRequireGameMV;
                            // Create XeSS Vulkan resources if needed
                            if (info.xessContextCreated && !info.xessResourcesValid) {
                                CreateXessVulkanResources(info.device, info.physicalDevice, info);
                            }
                            // C-01: In implicit layer, game-provided MV/Depth are NOT available without renderpass hooking.
                            // Only dispatch XeSS SDK if both MV and Depth are available; otherwise fall back to generic upscale.
                            if (info.xessContextCreated && info.xessResourcesValid &&
                                CanConsumeGameSignals(info)) {
                                SubmitXessDispatch(info.device, info, imageIndex, configSnapshot);
                            } else {
                                if (info.xessContextCreated && info.xessResourcesValid) {
                                    if (info.hasGameMotionVectors && info.hasGameDepth) {
                                        if (!info.gameSignalConsumptionWarned) {
                                            jimmy::LogMessage(jimmy::LogLevel::Info,
                                                "XeSS SDK: Depth/MV correlated, but Step 3 gate is closed (see 'TASK-017 Step 3 gate') - using generic upscale");
                                            info.gameSignalConsumptionWarned = true;
                                        }
                                    } else {
                                        jimmy::LogMessage(jimmy::LogLevel::Warning,
                                            "XeSS SDK: Game MV/Depth not available (implicit layer limitation) - falling back to generic upscale");
                                    }
                                }
                                // Fall through to generic upscale path below
                                useXessSdk = false;
                            }
                        } 
                        
                        if (!useXessSdk) {
                            // Fallback: generic upscale path
                            if (!info.resourcesCreated) {
                                CreateUpscaleResources(info.device, swapchain, info, deviceState->nextGDPA);
                            }
                            
                            if (info.resourcesCreated && imageIndex < info.imageViews.size()) {
                                VkDescriptorImageInfo inputInfo{};
                                inputInfo.sampler = info.sampler;
                                inputInfo.imageView = info.imageViews[imageIndex];
                                inputInfo.imageLayout = VK_IMAGE_LAYOUT_SHADER_READ_ONLY_OPTIMAL;
                            
                                VkDescriptorImageInfo outputInfo{};
                                outputInfo.imageView = info.imageViews[imageIndex];
                                outputInfo.imageLayout = VK_IMAGE_LAYOUT_GENERAL;
                            
                                VkWriteDescriptorSet writes[2]{};
                                writes[0].sType = VK_STRUCTURE_TYPE_WRITE_DESCRIPTOR_SET;
                                writes[0].dstSet = info.descriptorSet;
                                writes[0].dstBinding = 0;
                                writes[0].descriptorCount = 1;
                                writes[0].descriptorType = VK_DESCRIPTOR_TYPE_COMBINED_IMAGE_SAMPLER;
                                writes[0].pImageInfo = &inputInfo;
                            
                                writes[1].sType = VK_STRUCTURE_TYPE_WRITE_DESCRIPTOR_SET;
                                writes[1].dstSet = info.descriptorSet;
                                writes[1].dstBinding = 5;
                                writes[1].descriptorCount = 1;
                                writes[1].descriptorType = VK_DESCRIPTOR_TYPE_STORAGE_IMAGE;
                                writes[1].pImageInfo = &outputInfo;
                            
                                vkUpdateDescriptorSets(info.device, 2, writes, 0, nullptr);
                                
                                SubmitUpscaleDispatch(info.device, info, imageIndex, configSnapshot);
                            }
                        }

        swapchainLock.unlock();
    }
    
    // Find origQueuePresent from any device
    DeviceState* deviceStateForPresent = nullptr;
    {
        std::lock_guard<std::mutex> lock(g_instancesMutex);
        for (auto& [instance, instState] : g_instances) {
            std::lock_guard<std::mutex> lock2(instState->instanceMutex);
            for (auto& [device, devState] : instState->devices) {
                if (devState->origQueuePresent) {
                    deviceStateForPresent = devState;
                    goto found_present_device;
                }
            }
        }
        found_present_device: ;
    }
    PFN_vkQueuePresentKHR origQueuePresent = deviceStateForPresent ? deviceStateForPresent->origQueuePresent : nullptr;
    return origQueuePresent ? origQueuePresent(queue, pPresentInfo) : VK_ERROR_INITIALIZATION_FAILED;
}

VkResult VKAPI_CALL HookAcquireNextImageKHR(VkDevice device, VkSwapchainKHR swapchain, uint64_t timeout, VkSemaphore semaphore, VkFence fence, uint32_t* pImageIndex) {
    DeviceState* deviceState = FindDeviceStateFromDevice(device);
    PFN_vkAcquireNextImageKHR origAcquireNext = deviceState ? deviceState->origAcquireNext : nullptr;
    return origAcquireNext ? origAcquireNext(device, swapchain, timeout, semaphore, fence, pImageIndex) : VK_ERROR_INITIALIZATION_FAILED;
}

VkResult VKAPI_CALL HookCreateImage(VkDevice device, const VkImageCreateInfo* pCreateInfo, const VkAllocationCallbacks* pAllocator, VkImage* pImage) {
    DeviceState* deviceState = FindDeviceStateFromDevice(device);
    PFN_vkCreateImage origCreateImage = deviceState ? deviceState->origCreateImage : nullptr;
    if (!origCreateImage && g_nextGDPA) {
        origCreateImage = reinterpret_cast<PFN_vkCreateImage>(g_nextGDPA(device, "vkCreateImage"));
    }
    if (!origCreateImage) return VK_ERROR_INITIALIZATION_FAILED;

    VkResult result = origCreateImage(device, pCreateInfo, pAllocator, pImage);
    if (result == VK_SUCCESS && pImage) {
        TrackGameImageSignal(device, pCreateInfo, *pImage);
    }
    return result;
}

void VKAPI_CALL HookDestroyImage(VkDevice device, VkImage image, const VkAllocationCallbacks* pAllocator) {
    DeviceState* deviceState = FindDeviceStateFromDevice(device);
    PFN_vkDestroyImage origDestroyImage = deviceState ? deviceState->origDestroyImage : nullptr;
    if (!origDestroyImage && g_nextGDPA) {
        origDestroyImage = reinterpret_cast<PFN_vkDestroyImage>(g_nextGDPA(device, "vkDestroyImage"));
    }
    if (!origDestroyImage) return;

    if (image != VK_NULL_HANDLE) {
        UntrackGameImageSignal(device, image);
    }
    origDestroyImage(device, image, pAllocator);
}

// ============================================================================
// TASK-017 Step 2: render-pass correlation hooks (pass-through + tracking)
// ============================================================================

VkResult VKAPI_CALL HookCreateImageView(VkDevice device, const VkImageViewCreateInfo* pCreateInfo,
                                        const VkAllocationCallbacks* pAllocator, VkImageView* pView) {
    DeviceState* deviceState = FindDeviceStateFromDevice(device);
    auto orig = ResolveDeviceProc<PFN_vkCreateImageView>(deviceState, device, "vkCreateImageView");
    if (!orig) return VK_ERROR_INITIALIZATION_FAILED;

    VkResult result = orig(device, pCreateInfo, pAllocator, pView);
    if (result == VK_SUCCESS && pView && *pView != VK_NULL_HANDLE && deviceState) {
        std::lock_guard<std::mutex> lock(deviceState->gameSignalMutex);
        deviceState->gameImageViews[*pView] = {pCreateInfo->image, pCreateInfo->format};

        // Fallback: if image was created before layer init, check if it matches
        // Depth/MV criteria and add to tracking retroactively.
        const VkImage image = pCreateInfo->image;
        const VkFormat format = pCreateInfo->format;
        if (image != VK_NULL_HANDLE && deviceState->gameImages.find(image) == deviceState->gameImages.end()) {
            // Check if format/usage matches Depth or MV criteria.
            // Since we don't have createInfo here, we accept Depth-stencil formats
            // and 2-channel float color formats that are 2D and large enough.
            VkImageAspectFlags aspect = (format == VK_FORMAT_D16_UNORM ||
                                         format == VK_FORMAT_D16_UNORM_S8_UINT ||
                                         format == VK_FORMAT_X8_D24_UNORM_PACK32 ||
                                         format == VK_FORMAT_D24_UNORM_S8_UINT ||
                                         format == VK_FORMAT_D32_SFLOAT ||
                                         format == VK_FORMAT_D32_SFLOAT_S8_UINT) ? VK_IMAGE_ASPECT_DEPTH_BIT : VK_IMAGE_ASPECT_COLOR_BIT;

            const bool isDepthFormat = (aspect == VK_IMAGE_ASPECT_DEPTH_BIT);
            const bool isMVFormat = (!isDepthFormat) &&
                                    (format == VK_FORMAT_R16G16_SFLOAT ||
                                     format == VK_FORMAT_R16G16_SNORM ||
                                     format == VK_FORMAT_R32G32_SFLOAT);

            if (isDepthFormat || isMVFormat) {
                // Create minimal GameImageState for retroactive tracking.
                GameImageState state;
                state.format = format;
                state.aspect = aspect;
                state.width = 0;  // Unknown extent - will be filled by correlation if needed
                state.height = 0;
                state.lastLayout = VK_IMAGE_LAYOUT_UNDEFINED;
                state.depthAttachmentUsed = isDepthFormat;
                state.colorAttachmentUsed = !isDepthFormat;
                state.lastUse = ++deviceState->gameUseCounter;
                // Default usage for retro candidates: attachment + sampled + transfer
                state.usage = isDepthFormat
                    ? (VK_IMAGE_USAGE_DEPTH_STENCIL_ATTACHMENT_BIT | VK_IMAGE_USAGE_SAMPLED_BIT | VK_IMAGE_USAGE_TRANSFER_SRC_BIT | VK_IMAGE_USAGE_TRANSFER_DST_BIT)
                    : (VK_IMAGE_USAGE_COLOR_ATTACHMENT_BIT | VK_IMAGE_USAGE_SAMPLED_BIT | VK_IMAGE_USAGE_TRANSFER_SRC_BIT | VK_IMAGE_USAGE_TRANSFER_DST_BIT);

                deviceState->gameImages[image] = state;

                if (isDepthFormat) {
                    InsertGameSignalCandidate(deviceState->gameDepthCandidates,
                                             {image, format, 0, 0});
                    jimmy::LogMessage(jimmy::LogLevel::Info,
                                      "TASK-017 retro: DEPTH img=%p fmt=%d via ImageView",
                                      image, static_cast<int>(format));
                } else {
                    InsertGameSignalCandidate(deviceState->gameMotionVectorCandidates,
                                             {image, format, 0, 0});
                    jimmy::LogMessage(jimmy::LogLevel::Info,
                                      "TASK-017 retro: MV img=%p fmt=%d via ImageView",
                                      image, static_cast<int>(format));
                }
            }
        }
    }
    return result;
}

void VKAPI_CALL HookDestroyImageView(VkDevice device, VkImageView imageView, const VkAllocationCallbacks* pAllocator) {
    DeviceState* deviceState = FindDeviceStateFromDevice(device);
    auto orig = ResolveDeviceProc<PFN_vkDestroyImageView>(deviceState, device, "vkDestroyImageView");
    if (!orig) return;

    if (deviceState && imageView != VK_NULL_HANDLE) {
        std::lock_guard<std::mutex> lock(deviceState->gameSignalMutex);
        deviceState->gameImageViews.erase(imageView);
    }
    orig(device, imageView, pAllocator);
}

VkResult VKAPI_CALL HookCreateFramebuffer(VkDevice device, const VkFramebufferCreateInfo* pCreateInfo,
                                          const VkAllocationCallbacks* pAllocator, VkFramebuffer* pFramebuffer) {
    DeviceState* deviceState = FindDeviceStateFromDevice(device);
    auto orig = ResolveDeviceProc<PFN_vkCreateFramebuffer>(deviceState, device, "vkCreateFramebuffer");
    if (!orig) return VK_ERROR_INITIALIZATION_FAILED;

    VkResult result = orig(device, pCreateInfo, pAllocator, pFramebuffer);
    if (result == VK_SUCCESS && pFramebuffer && *pFramebuffer != VK_NULL_HANDLE && deviceState) {
        std::lock_guard<std::mutex> lock(deviceState->gameSignalMutex);
        TrackedFramebuffer tracked;
        // Look up finalLayouts from the renderPass this framebuffer is created for.
        auto rpIt = deviceState->renderPassFinalLayouts.find(pCreateInfo->renderPass);
        const std::vector<VkImageLayout>* rpFinalLayouts = (rpIt != deviceState->renderPassFinalLayouts.end()) ? &rpIt->second : nullptr;
        for (uint32_t i = 0; i < pCreateInfo->attachmentCount; ++i) {
            auto viewIt = deviceState->gameImageViews.find(pCreateInfo->pAttachments[i]);
            if (viewIt == deviceState->gameImageViews.end()) {
                ++deviceState->missImageViewCount;
                continue;
            }
            const VkImage image = viewIt->second.image;
            auto imageIt = deviceState->gameImages.find(image);
            if (imageIt == deviceState->gameImages.end()) continue;
            if (tracked.width == 0 && tracked.height == 0) {
                tracked.width = imageIt->second.width;
                tracked.height = imageIt->second.height;
            }
            if (imageIt->second.aspect & VK_IMAGE_ASPECT_DEPTH_BIT) {
                tracked.depthImage = image;
                if (rpFinalLayouts && i < rpFinalLayouts->size()) {
                    tracked.depthFinalLayout = (*rpFinalLayouts)[i];
                }
            } else {
                tracked.colorImages.push_back(image);
                if (rpFinalLayouts && i < rpFinalLayouts->size()) {
                    tracked.colorFinalLayouts.push_back((*rpFinalLayouts)[i]);
                }
            }
        }
        deviceState->gameFramebuffers[*pFramebuffer] = std::move(tracked);
    }
    return result;
}

void VKAPI_CALL HookDestroyFramebuffer(VkDevice device, VkFramebuffer framebuffer,
                                       const VkAllocationCallbacks* pAllocator) {
    DeviceState* deviceState = FindDeviceStateFromDevice(device);
    auto orig = ResolveDeviceProc<PFN_vkDestroyFramebuffer>(deviceState, device, "vkDestroyFramebuffer");
    if (!orig) return;

    if (deviceState && framebuffer != VK_NULL_HANDLE) {
        std::lock_guard<std::mutex> lock(deviceState->gameSignalMutex);
        deviceState->gameFramebuffers.erase(framebuffer);
    }
    orig(device, framebuffer, pAllocator);
}

// TASK-017: Track render pass finalLayout for layout-aware gate.
// Called when the application creates a render pass; stores finalLayout per attachment
// indexed by the render pass handle (which equals the framebuffer's renderPass in BeginRenderPass).
VkResult VKAPI_CALL HookCreateRenderPass(VkDevice device, const VkRenderPassCreateInfo* pCreateInfo,
                                         const VkAllocationCallbacks* pAllocator, VkRenderPass* pRenderPass) {
    DeviceState* deviceState = FindDeviceStateFromDevice(device);
    auto orig = ResolveDeviceProc<PFN_vkCreateRenderPass>(deviceState, device, "vkCreateRenderPass");
    if (!orig) return VK_ERROR_INITIALIZATION_FAILED;

    VkResult result = orig(device, pCreateInfo, pAllocator, pRenderPass);
    if (result == VK_SUCCESS && pRenderPass && *pRenderPass != VK_NULL_HANDLE && deviceState) {
        std::lock_guard<std::mutex> lock(deviceState->gameSignalMutex);
        std::vector<VkImageLayout> finalLayouts;
        finalLayouts.reserve(pCreateInfo->attachmentCount);
        for (uint32_t i = 0; i < pCreateInfo->attachmentCount; ++i) {
            finalLayouts.push_back(pCreateInfo->pAttachments[i].finalLayout);
        }
        deviceState->renderPassFinalLayouts[*pRenderPass] = std::move(finalLayouts);
    }
    return result;
}

VkResult VKAPI_CALL HookCreateRenderPass2(VkDevice device, const VkRenderPassCreateInfo2* pCreateInfo,
                                          const VkAllocationCallbacks* pAllocator, VkRenderPass* pRenderPass) {
    DeviceState* deviceState = FindDeviceStateFromDevice(device);
    auto orig = ResolveDeviceProc<PFN_vkCreateRenderPass2>(deviceState, device, "vkCreateRenderPass2");
    if (!orig) {
        orig = ResolveDeviceProc<PFN_vkCreateRenderPass2>(deviceState, device, "vkCreateRenderPass2KHR");
    }
    if (!orig) return VK_ERROR_INITIALIZATION_FAILED;

    VkResult result = orig(device, pCreateInfo, pAllocator, pRenderPass);
    if (result == VK_SUCCESS && pRenderPass && *pRenderPass != VK_NULL_HANDLE && deviceState) {
        std::lock_guard<std::mutex> lock(deviceState->gameSignalMutex);
        std::vector<VkImageLayout> finalLayouts;
        finalLayouts.reserve(pCreateInfo->attachmentCount);
        for (uint32_t i = 0; i < pCreateInfo->attachmentCount; ++i) {
            finalLayouts.push_back(pCreateInfo->pAttachments[i].finalLayout);
        }
        deviceState->renderPassFinalLayouts[*pRenderPass] = std::move(finalLayouts);
    }
    return result;
}

VkResult VKAPI_CALL HookAllocateCommandBuffers(VkDevice device, const VkCommandBufferAllocateInfo* pAllocateInfo,
                                                VkCommandBuffer* pCommandBuffers) {
    DeviceState* deviceState = FindDeviceStateFromDevice(device);
    auto orig = ResolveDeviceProc<PFN_vkAllocateCommandBuffers>(deviceState, device, "vkAllocateCommandBuffers");
    if (!orig) return VK_ERROR_INITIALIZATION_FAILED;

    VkResult result = orig(device, pAllocateInfo, pCommandBuffers);
    if (result == VK_SUCCESS && pCommandBuffers) {
        std::lock_guard<std::mutex> lock(g_commandBufferMutex);
        for (uint32_t i = 0; i < pAllocateInfo->commandBufferCount; ++i) {
            g_commandBufferDevices[pCommandBuffers[i]] = device;
        }
    }
    return result;
}

void VKAPI_CALL HookFreeCommandBuffers(VkDevice device, VkCommandPool commandPool, uint32_t commandBufferCount,
                                       const VkCommandBuffer* pCommandBuffers) {
    DeviceState* deviceState = FindDeviceStateFromDevice(device);
    auto orig = ResolveDeviceProc<PFN_vkFreeCommandBuffers>(deviceState, device, "vkFreeCommandBuffers");
    if (!orig) return;

    if (pCommandBuffers) {
        std::lock_guard<std::mutex> lock(g_commandBufferMutex);
        for (uint32_t i = 0; i < commandBufferCount; ++i) {
            g_commandBufferDevices.erase(pCommandBuffers[i]);
        }
    }
    orig(device, commandPool, commandBufferCount, pCommandBuffers);
}

// Shared by vkCmdBeginRenderPass/2(+KHR): mark framebuffer attachments as game-used.
static void TrackRenderPassAttachments(DeviceState* deviceState, const VkRenderPassBeginInfo* pRenderPassBegin) {
    if (!deviceState || !pRenderPassBegin) return;
    std::lock_guard<std::mutex> lock(deviceState->gameSignalMutex);
    auto fbIt = deviceState->gameFramebuffers.find(pRenderPassBegin->framebuffer);
    if (fbIt == deviceState->gameFramebuffers.end()) {
        ++deviceState->missFramebufferCount;
        return;
    }
    // Use finalLayout from the render pass (tracked at framebuffer creation) instead of UNDEFINED.
    // This allows the gate to see the true final layout, which can be transitioned before dispatch.
    // For retro candidates (Task 7 fallback) that have no tracked barriers, lastLayout stays UNDEFINED
    // because they are not in gameImages yet or have no barrier hits. The finalLayout here only
    // applies to images already tracked in gameImages.
    VkImageLayout depthFinalLayout = fbIt->second.depthFinalLayout;
    if (depthFinalLayout == VK_IMAGE_LAYOUT_UNDEFINED) {
        depthFinalLayout = VK_IMAGE_LAYOUT_DEPTH_STENCIL_ATTACHMENT_OPTIMAL;  // sensible default
    }
    MarkGameImageUsed(deviceState, fbIt->second.depthImage, true, false, depthFinalLayout);
    // Increment renderPassHitCount for selection preference; backfill extent from framebuffer
    // Also sync the extent to the candidate list so SelectGameSignal and cand-log use effective extent.
    auto depthIt = deviceState->gameImages.find(fbIt->second.depthImage);
    if (depthIt != deviceState->gameImages.end()) {
        depthIt->second.renderPassHitCount++;
        if (depthIt->second.width == 0 || depthIt->second.height == 0) {
            depthIt->second.width = fbIt->second.width;
            depthIt->second.height = fbIt->second.height;
            UpdateCandidateExtent(deviceState->gameDepthCandidates, fbIt->second.depthImage,
                                  fbIt->second.width, fbIt->second.height);
        }
    }
    NoteSelectedHandleHit(deviceState, fbIt->second.depthImage, kHandleHitRenderPass);
    for (size_t i = 0; i < fbIt->second.colorImages.size(); ++i) {
        VkImage image = fbIt->second.colorImages[i];
        VkImageLayout colorFinalLayout = (i < fbIt->second.colorFinalLayouts.size())
                                         ? fbIt->second.colorFinalLayouts[i]
                                         : VK_IMAGE_LAYOUT_COLOR_ATTACHMENT_OPTIMAL;
        MarkGameImageUsed(deviceState, image, false, true, colorFinalLayout);
        auto colorIt = deviceState->gameImages.find(image);
        if (colorIt != deviceState->gameImages.end()) {
            colorIt->second.renderPassHitCount++;
            if (colorIt->second.width == 0 || colorIt->second.height == 0) {
                colorIt->second.width = fbIt->second.width;
                colorIt->second.height = fbIt->second.height;
                UpdateCandidateExtent(deviceState->gameMotionVectorCandidates, image,
                                      fbIt->second.width, fbIt->second.height);
            }
        }
        NoteSelectedHandleHit(deviceState, image, kHandleHitRenderPass);
    }
}

void VKAPI_CALL HookCmdBeginRenderPass(VkCommandBuffer commandBuffer, const VkRenderPassBeginInfo* pRenderPassBegin,
                                       VkSubpassContents contents) {
    DeviceState* deviceState = GetCommandBufferDeviceState(commandBuffer);
    if (!deviceState && pRenderPassBegin) {
        deviceState = BindCommandBufferByFramebuffer(commandBuffer, pRenderPassBegin->framebuffer);
    }
    if (deviceState) ++deviceState->renderPassCount;
    else ++g_cmdBufferDeviceMisses;
    auto orig = ResolveDeviceProc<PFN_vkCmdBeginRenderPass>(deviceState, deviceState ? deviceState->device : VK_NULL_HANDLE,
                                                             "vkCmdBeginRenderPass");
    if (orig) orig(commandBuffer, pRenderPassBegin, contents);

    TrackRenderPassAttachments(deviceState, pRenderPassBegin);
}

void VKAPI_CALL HookCmdBeginRenderPass2(VkCommandBuffer commandBuffer, const VkRenderPassBeginInfo* pRenderPassBegin,
                                        const VkSubpassBeginInfo* pSubpassBeginInfo) {
    DeviceState* deviceState = GetCommandBufferDeviceState(commandBuffer);
    if (!deviceState && pRenderPassBegin) {
        deviceState = BindCommandBufferByFramebuffer(commandBuffer, pRenderPassBegin->framebuffer);
    }
    if (deviceState) {
        const uint64_t rp2Count = ++deviceState->renderPass2Count;
        if (rp2Count == 1) {
            jimmy::LogMessage(jimmy::LogLevel::Info,
                              "TASK-017 renderpass2: hook active (first vkCmdBeginRenderPass2/KHR call)");
        }
    } else {
        ++g_cmdBufferDeviceMisses;
    }
    auto orig = ResolveDeviceProc<PFN_vkCmdBeginRenderPass2>(deviceState, deviceState ? deviceState->device : VK_NULL_HANDLE,
                                                             "vkCmdBeginRenderPass2");
    if (!orig) {
        orig = ResolveDeviceProc<PFN_vkCmdBeginRenderPass2>(deviceState, deviceState ? deviceState->device : VK_NULL_HANDLE,
                                                            "vkCmdBeginRenderPass2KHR");
    }
    if (orig) orig(commandBuffer, pRenderPassBegin, pSubpassBeginInfo);

    TrackRenderPassAttachments(deviceState, pRenderPassBegin);
}

void VKAPI_CALL HookCmdBeginRendering(VkCommandBuffer commandBuffer, const VkRenderingInfo* pRenderingInfo) {
    DeviceState* deviceState = GetCommandBufferDeviceState(commandBuffer);
    if (!deviceState && pRenderingInfo) {
        if (pRenderingInfo->pDepthAttachment) {
            deviceState = BindCommandBufferByImageView(commandBuffer, pRenderingInfo->pDepthAttachment->imageView);
        }
        for (uint32_t i = 0; !deviceState && i < pRenderingInfo->colorAttachmentCount; ++i) {
            deviceState = BindCommandBufferByImageView(commandBuffer, pRenderingInfo->pColorAttachments[i].imageView);
        }
    }
    if (deviceState) ++deviceState->beginRenderingCount;
    else ++g_cmdBufferDeviceMisses;
    auto orig = ResolveDeviceProc<PFN_vkCmdBeginRendering>(deviceState, deviceState ? deviceState->device : VK_NULL_HANDLE,
                                                            "vkCmdBeginRendering");
    if (!orig) {
        orig = ResolveDeviceProc<PFN_vkCmdBeginRendering>(deviceState, deviceState ? deviceState->device : VK_NULL_HANDLE,
                                                           "vkCmdBeginRenderingKHR");
    }
    if (orig) orig(commandBuffer, pRenderingInfo);

    if (!deviceState || !pRenderingInfo) return;
    std::lock_guard<std::mutex> lock(deviceState->gameSignalMutex);
    if (pRenderingInfo->pDepthAttachment && pRenderingInfo->pDepthAttachment->imageView != VK_NULL_HANDLE) {
        auto viewIt = deviceState->gameImageViews.find(pRenderingInfo->pDepthAttachment->imageView);
        if (viewIt != deviceState->gameImageViews.end()) {
            MarkGameImageUsed(deviceState, viewIt->second.image, true, false, VK_IMAGE_LAYOUT_UNDEFINED);
            NoteSelectedHandleHit(deviceState, viewIt->second.image, kHandleHitRendering);
        } else {
            ++deviceState->missImageViewCount;
        }
    }
    for (uint32_t i = 0; i < pRenderingInfo->colorAttachmentCount; ++i) {
        const VkRenderingAttachmentInfo& attachment = pRenderingInfo->pColorAttachments[i];
        if (attachment.imageView == VK_NULL_HANDLE) continue;
        auto viewIt = deviceState->gameImageViews.find(attachment.imageView);
        if (viewIt != deviceState->gameImageViews.end()) {
            MarkGameImageUsed(deviceState, viewIt->second.image, false, true, VK_IMAGE_LAYOUT_UNDEFINED);
            NoteSelectedHandleHit(deviceState, viewIt->second.image, kHandleHitRendering);
        } else {
            ++deviceState->missImageViewCount;
        }
    }
}

void VKAPI_CALL HookCmdPipelineBarrier(VkCommandBuffer commandBuffer, VkPipelineStageFlags srcStageMask,
                                       VkPipelineStageFlags dstStageMask, VkDependencyFlags dependencyFlags,
                                       uint32_t memoryBarrierCount, const VkMemoryBarrier* pMemoryBarriers,
                                       uint32_t bufferMemoryBarrierCount, const VkBufferMemoryBarrier* pBufferMemoryBarriers,
                                       uint32_t imageMemoryBarrierCount, const VkImageMemoryBarrier* pImageMemoryBarriers) {
    DeviceState* deviceState = GetCommandBufferDeviceState(commandBuffer);
    if (!deviceState) {
        for (uint32_t i = 0; i < imageMemoryBarrierCount && !deviceState; ++i) {
            deviceState = BindCommandBufferByImage(commandBuffer, pImageMemoryBarriers[i].image);
        }
    }
    if (deviceState) ++deviceState->pipelineBarrierCount;
    else ++g_cmdBufferDeviceMisses;
    auto orig = ResolveDeviceProc<PFN_vkCmdPipelineBarrier>(deviceState, deviceState ? deviceState->device : VK_NULL_HANDLE,
                                                             "vkCmdPipelineBarrier");
    if (orig) {
        orig(commandBuffer, srcStageMask, dstStageMask, dependencyFlags, memoryBarrierCount, pMemoryBarriers,
             bufferMemoryBarrierCount, pBufferMemoryBarriers, imageMemoryBarrierCount, pImageMemoryBarriers);
    }

    if (!deviceState || !pImageMemoryBarriers) return;
    std::lock_guard<std::mutex> lock(deviceState->gameSignalMutex);
    for (uint32_t i = 0; i < imageMemoryBarrierCount; ++i) {
        auto it = deviceState->gameImages.find(pImageMemoryBarriers[i].image);
        if (it != deviceState->gameImages.end()) {
            it->second.lastLayout = pImageMemoryBarriers[i].newLayout;
            NoteSelectedHandleHit(deviceState, it->first, kHandleHitBarrier);
        } else {
            ++deviceState->missBarrierImageCount;
        }
    }
}

void VKAPI_CALL HookCmdPipelineBarrier2(VkCommandBuffer commandBuffer, const VkDependencyInfo* pDependencyInfo) {
    DeviceState* deviceState = GetCommandBufferDeviceState(commandBuffer);
    if (!deviceState && pDependencyInfo) {
        for (uint32_t i = 0; i < pDependencyInfo->imageMemoryBarrierCount && !deviceState; ++i) {
            deviceState = BindCommandBufferByImage(commandBuffer, pDependencyInfo->pImageMemoryBarriers[i].image);
        }
    }
    if (deviceState) ++deviceState->pipelineBarrierCount;
    else ++g_cmdBufferDeviceMisses;
    auto orig = ResolveDeviceProc<PFN_vkCmdPipelineBarrier2>(deviceState, deviceState ? deviceState->device : VK_NULL_HANDLE,
                                                             "vkCmdPipelineBarrier2");
    if (!orig) {
        orig = ResolveDeviceProc<PFN_vkCmdPipelineBarrier2>(deviceState, deviceState ? deviceState->device : VK_NULL_HANDLE,
                                                            "vkCmdPipelineBarrier2KHR");
    }
    if (orig) orig(commandBuffer, pDependencyInfo);

    if (!deviceState || !pDependencyInfo || !pDependencyInfo->pImageMemoryBarriers) return;
    std::lock_guard<std::mutex> lock(deviceState->gameSignalMutex);
    for (uint32_t i = 0; i < pDependencyInfo->imageMemoryBarrierCount; ++i) {
        auto it = deviceState->gameImages.find(pDependencyInfo->pImageMemoryBarriers[i].image);
        if (it != deviceState->gameImages.end()) {
            it->second.lastLayout = pDependencyInfo->pImageMemoryBarriers[i].newLayout;
            NoteSelectedHandleHit(deviceState, it->first, kHandleHitBarrier);
        } else {
            ++deviceState->missBarrierImageCount;
        }
    }
}

// ============================================================================
// Layer init and trampolines (Stage 3)
// ============================================================================

void InitializeLayer(VkDevice device) {
    // Called from layer init - device already created
    // Find or create device state
    DeviceState* deviceState = FindDeviceStateFromDevice(device);
    if (deviceState) {
        deviceState->nextGDPA = g_nextGDPA;

        deviceState->origCreateSwapchain = reinterpret_cast<PFN_vkCreateSwapchainKHR>(
            g_nextGDPA(device, "vkCreateSwapchainKHR"));
        deviceState->origDestroySwapchain = reinterpret_cast<PFN_vkDestroySwapchainKHR>(
            g_nextGDPA(device, "vkDestroySwapchainKHR"));
        deviceState->origQueuePresent = reinterpret_cast<PFN_vkQueuePresentKHR>(
            g_nextGDPA(device, "vkQueuePresentKHR"));
        deviceState->origAcquireNext = reinterpret_cast<PFN_vkAcquireNextImageKHR>(
            g_nextGDPA(device, "vkAcquireNextImageKHR"));
        deviceState->origCreateImage = reinterpret_cast<PFN_vkCreateImage>(
            g_nextGDPA(device, "vkCreateImage"));
        deviceState->origDestroyImage = reinterpret_cast<PFN_vkDestroyImage>(
            g_nextGDPA(device, "vkDestroyImage"));
        deviceState->origCreateImageView = reinterpret_cast<PFN_vkCreateImageView>(
            g_nextGDPA(device, "vkCreateImageView"));
        deviceState->origDestroyImageView = reinterpret_cast<PFN_vkDestroyImageView>(
            g_nextGDPA(device, "vkDestroyImageView"));
        deviceState->origCreateFramebuffer = reinterpret_cast<PFN_vkCreateFramebuffer>(
            g_nextGDPA(device, "vkCreateFramebuffer"));
        deviceState->origDestroyFramebuffer = reinterpret_cast<PFN_vkDestroyFramebuffer>(
            g_nextGDPA(device, "vkDestroyFramebuffer"));
        deviceState->origCreateRenderPass = reinterpret_cast<PFN_vkCreateRenderPass>(
            g_nextGDPA(device, "vkCreateRenderPass"));
        deviceState->origCreateRenderPass2 = reinterpret_cast<PFN_vkCreateRenderPass2>(
            g_nextGDPA(device, "vkCreateRenderPass2"));
        if (!deviceState->origCreateRenderPass2) {
            deviceState->origCreateRenderPass2 = reinterpret_cast<PFN_vkCreateRenderPass2>(
                g_nextGDPA(device, "vkCreateRenderPass2KHR"));
        }
        deviceState->origAllocateCommandBuffers = reinterpret_cast<PFN_vkAllocateCommandBuffers>(
            g_nextGDPA(device, "vkAllocateCommandBuffers"));
        deviceState->origFreeCommandBuffers = reinterpret_cast<PFN_vkFreeCommandBuffers>(
            g_nextGDPA(device, "vkFreeCommandBuffers"));
        deviceState->origCmdBeginRenderPass = reinterpret_cast<PFN_vkCmdBeginRenderPass>(
            g_nextGDPA(device, "vkCmdBeginRenderPass"));
        deviceState->origCmdBeginRenderPass2 = reinterpret_cast<PFN_vkCmdBeginRenderPass2>(
            g_nextGDPA(device, "vkCmdBeginRenderPass2"));
        if (!deviceState->origCmdBeginRenderPass2) {
            deviceState->origCmdBeginRenderPass2 = reinterpret_cast<PFN_vkCmdBeginRenderPass2>(
                g_nextGDPA(device, "vkCmdBeginRenderPass2KHR"));
        }
        deviceState->origCmdBeginRendering = reinterpret_cast<PFN_vkCmdBeginRendering>(
            g_nextGDPA(device, "vkCmdBeginRendering"));
        deviceState->origCmdPipelineBarrier = reinterpret_cast<PFN_vkCmdPipelineBarrier>(
            g_nextGDPA(device, "vkCmdPipelineBarrier"));
        deviceState->origCmdPipelineBarrier2 = reinterpret_cast<PFN_vkCmdPipelineBarrier2>(
            g_nextGDPA(device, "vkCmdPipelineBarrier2"));
        
#if defined(FFX_SDK_AVAILABLE)
        // FFX unified API is loaded per-instance (ffxLoader), no per-device state copy needed
        // The ffxUpscale state in DeviceState is populated on-demand via CreateFfxContexts
        // No per-device backend initialization required for unified API
#endif
    }
}

// ============================================================================
// Loader link-info helpers (required for v2 layer chaining)
// ============================================================================
static VkLayerInstanceCreateInfo* FindInstanceChainInfo(const VkInstanceCreateInfo* createInfo, VkLayerFunction function) {
    if (!createInfo) return nullptr;
    auto* chainInfo = reinterpret_cast<const VkLayerInstanceCreateInfo*>(createInfo->pNext);
    while (chainInfo) {
        if (chainInfo->sType == VK_STRUCTURE_TYPE_LOADER_INSTANCE_CREATE_INFO &&
            chainInfo->function == function) {
            return const_cast<VkLayerInstanceCreateInfo*>(chainInfo);
        }
        chainInfo = reinterpret_cast<const VkLayerInstanceCreateInfo*>(chainInfo->pNext);
    }
    return nullptr;
}

static VkLayerDeviceCreateInfo* FindDeviceChainInfo(const VkDeviceCreateInfo* createInfo, VkLayerFunction function) {
    if (!createInfo) return nullptr;
    auto* chainInfo = reinterpret_cast<const VkLayerDeviceCreateInfo*>(createInfo->pNext);
    while (chainInfo) {
        if (chainInfo->sType == VK_STRUCTURE_TYPE_LOADER_DEVICE_CREATE_INFO &&
            chainInfo->function == function) {
            return const_cast<VkLayerDeviceCreateInfo*>(chainInfo);
        }
        chainInfo = reinterpret_cast<const VkLayerDeviceCreateInfo*>(chainInfo->pNext);
    }
    return nullptr;
}

// Explicit function pointer casts using address-of (avoids overloaded function issues)
PFN_vkVoidFunction VKAPI_CALL JimmyGetInstanceProcAddr(VkInstance instance, const char* pName) {
    // Intercept instance-level functions
    if (strcmp(pName, "vkCreateInstance") == 0) {
        return reinterpret_cast<PFN_vkVoidFunction>(reinterpret_cast<void*>(&JimmyCreateInstance));
    }
    if (strcmp(pName, "vkCreateDevice") == 0) {
        return reinterpret_cast<PFN_vkVoidFunction>(reinterpret_cast<void*>(&JimmyCreateDevice));
    }
    if (strcmp(pName, "vkGetDeviceProcAddr") == 0) {
        return reinterpret_cast<PFN_vkVoidFunction>(reinterpret_cast<void*>(&JimmyGetDeviceProcAddr));
    }
    
    // Chain to next layer/loader
    return g_nextGIPA ? g_nextGIPA(instance, pName) : nullptr;
}

PFN_vkVoidFunction VKAPI_CALL JimmyGetDeviceProcAddr(VkDevice device, const char* pName) {
    // Intercept device-level functions
    if (strcmp(pName, "vkCreateSwapchainKHR") == 0) {
        return reinterpret_cast<PFN_vkVoidFunction>(reinterpret_cast<void*>(&HookCreateSwapchainKHR));
    }
    if (strcmp(pName, "vkDestroySwapchainKHR") == 0) {
        return reinterpret_cast<PFN_vkVoidFunction>(reinterpret_cast<void*>(&HookDestroySwapchainKHR));
    }
    if (strcmp(pName, "vkQueuePresentKHR") == 0) {
        return reinterpret_cast<PFN_vkVoidFunction>(reinterpret_cast<void*>(&HookQueuePresentKHR));
    }
    if (strcmp(pName, "vkAcquireNextImageKHR") == 0) {
        return reinterpret_cast<PFN_vkVoidFunction>(reinterpret_cast<void*>(&HookAcquireNextImageKHR));
    }
    if (strcmp(pName, "vkCreateImage") == 0) {
        return reinterpret_cast<PFN_vkVoidFunction>(reinterpret_cast<void*>(&HookCreateImage));
    }
    if (strcmp(pName, "vkDestroyImage") == 0) {
        return reinterpret_cast<PFN_vkVoidFunction>(reinterpret_cast<void*>(&HookDestroyImage));
    }
    if (strcmp(pName, "vkCreateImageView") == 0) {
        return reinterpret_cast<PFN_vkVoidFunction>(reinterpret_cast<void*>(&HookCreateImageView));
    }
    if (strcmp(pName, "vkDestroyImageView") == 0) {
        return reinterpret_cast<PFN_vkVoidFunction>(reinterpret_cast<void*>(&HookDestroyImageView));
    }
    if (strcmp(pName, "vkCreateFramebuffer") == 0) {
        return reinterpret_cast<PFN_vkVoidFunction>(reinterpret_cast<void*>(&HookCreateFramebuffer));
    }
    if (strcmp(pName, "vkDestroyFramebuffer") == 0) {
        return reinterpret_cast<PFN_vkVoidFunction>(reinterpret_cast<void*>(&HookDestroyFramebuffer));
    }
    if (strcmp(pName, "vkCreateRenderPass") == 0) {
        return reinterpret_cast<PFN_vkVoidFunction>(reinterpret_cast<void*>(&HookCreateRenderPass));
    }
    if (strcmp(pName, "vkCreateRenderPass2") == 0 || strcmp(pName, "vkCreateRenderPass2KHR") == 0) {
        return reinterpret_cast<PFN_vkVoidFunction>(reinterpret_cast<void*>(&HookCreateRenderPass2));
    }
    if (strcmp(pName, "vkAllocateCommandBuffers") == 0) {
        return reinterpret_cast<PFN_vkVoidFunction>(reinterpret_cast<void*>(&HookAllocateCommandBuffers));
    }
    if (strcmp(pName, "vkFreeCommandBuffers") == 0) {
        return reinterpret_cast<PFN_vkVoidFunction>(reinterpret_cast<void*>(&HookFreeCommandBuffers));
    }
    if (strcmp(pName, "vkCmdBeginRenderPass") == 0) {
        return reinterpret_cast<PFN_vkVoidFunction>(reinterpret_cast<void*>(&HookCmdBeginRenderPass));
    }
    if (strcmp(pName, "vkCmdBeginRenderPass2") == 0 || strcmp(pName, "vkCmdBeginRenderPass2KHR") == 0) {
        return reinterpret_cast<PFN_vkVoidFunction>(reinterpret_cast<void*>(&HookCmdBeginRenderPass2));
    }
    if (strcmp(pName, "vkCmdBeginRendering") == 0 || strcmp(pName, "vkCmdBeginRenderingKHR") == 0) {
        return reinterpret_cast<PFN_vkVoidFunction>(reinterpret_cast<void*>(&HookCmdBeginRendering));
    }
    if (strcmp(pName, "vkCmdPipelineBarrier") == 0 || strcmp(pName, "vkCmdPipelineBarrierKHR") == 0) {
        return reinterpret_cast<PFN_vkVoidFunction>(reinterpret_cast<void*>(&HookCmdPipelineBarrier));
    }
    if (strcmp(pName, "vkCmdPipelineBarrier2") == 0 || strcmp(pName, "vkCmdPipelineBarrier2KHR") == 0) {
        return reinterpret_cast<PFN_vkVoidFunction>(reinterpret_cast<void*>(&HookCmdPipelineBarrier2));
    }
    
    // Chain to next layer/loader
    DeviceState* deviceState = FindDeviceStateFromDevice(device);
    if (deviceState && deviceState->nextGDPA) {
        return deviceState->nextGDPA(device, pName);
    }
    return g_nextGDPA ? g_nextGDPA(device, pName) : nullptr;
}

VkResult VKAPI_CALL JimmyCreateInstance(const VkInstanceCreateInfo* pCreateInfo, const VkAllocationCallbacks* pAllocator, VkInstance* pInstance) {
    // Resolve the next layer/driver through the loader's link info chain.
    auto* chainInfo = FindInstanceChainInfo(pCreateInfo, VK_LAYER_LINK_INFO);
    if (!chainInfo || !chainInfo->u.pLayerInfo) return VK_ERROR_INITIALIZATION_FAILED;

    PFN_vkGetInstanceProcAddr nextGIPA = chainInfo->u.pLayerInfo->pfnNextGetInstanceProcAddr;
    if (!nextGIPA) return VK_ERROR_INITIALIZATION_FAILED;
    PFN_vkCreateInstance nextCreateInstance = reinterpret_cast<PFN_vkCreateInstance>(
        nextGIPA(nullptr, "vkCreateInstance"));
    if (!nextCreateInstance) return VK_ERROR_INITIALIZATION_FAILED;

    // Advance the link so the next layer receives its own chain info.
    chainInfo->u.pLayerInfo = chainInfo->u.pLayerInfo->pNext;

    VkResult result = nextCreateInstance(pCreateInfo, pAllocator, pInstance);
    if (result == VK_SUCCESS && pInstance && *pInstance != VK_NULL_HANDLE) {
        g_nextGIPA = nextGIPA;
        g_nextCreateInstance = nextCreateInstance;

        // Layer logging must be initialized explicitly; otherwise LogMessage only
        // reaches stdout/IDE output instead of jimmy_hooks.log.
        jimmy::InitializeLogging();

        // Create instance state after successful creation
        InstanceStatePtr instanceState = GetOrCreateInstanceState(*pInstance);
        instanceState->instance = *pInstance;
        instanceState->nextGIPA = nextGIPA;
        instanceState->nextCreateDevice = g_nextCreateDevice;
        
        // Initialize IPC server for config updates (once per process)
        InitializeIpcServer(instanceState);
        
        // Load FFX/XeSS modules
#if defined(FFX_SDK_AVAILABLE)
        if (!instanceState->ffxLoader.initialized) {
            InitializeFfxLoader(instanceState.get());
        }
#endif
#if defined(XESS_VK_AVAILABLE)
        if (!instanceState->xessState.initialized) {
            // Prefer a copy placed next to the layer DLL (deploy target), then fall
            // back to the default DLL search path (next to the game executable).
            HMODULE xessModule = nullptr;
            const std::wstring layerDir = jimmy::GetModuleDirectory();
            if (!layerDir.empty()) {
                const std::wstring localPath = layerDir + L"\\xess_vk.dll";
                xessModule = LoadLibraryExW(localPath.c_str(), nullptr,
                                            LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR |
                                            LOAD_LIBRARY_SEARCH_DEFAULT_DIRS);
            }
            if (!xessModule) {
                xessModule = LoadLibraryW(L"xess_vk.dll");
            }
            instanceState->xessState.xessModule = xessModule;
            if (instanceState->xessState.xessModule) {
                instanceState->xessState.xessVKCreateContext = reinterpret_cast<PFN_xessVKCreateContext>(
                    GetProcAddress(instanceState->xessState.xessModule, "xessVKCreateContext"));
                instanceState->xessState.xessVKInit = reinterpret_cast<PFN_xessVKInit>(
                    GetProcAddress(instanceState->xessState.xessModule, "xessVKInit"));
                instanceState->xessState.xessVKExecute = reinterpret_cast<PFN_xessVKExecute>(
                    GetProcAddress(instanceState->xessState.xessModule, "xessVKExecute"));
                instanceState->xessState.xessVKBuildPipelines = reinterpret_cast<PFN_xessVKBuildPipelines>(
                    GetProcAddress(instanceState->xessState.xessModule, "xessVKBuildPipelines"));
                instanceState->xessState.xessDestroyContext = reinterpret_cast<PFN_xessDestroyContext>(
                    GetProcAddress(instanceState->xessState.xessModule, "xessDestroyContext"));
                instanceState->xessState.xessGetInputResolution = reinterpret_cast<PFN_xessGetInputResolution>(
                    GetProcAddress(instanceState->xessState.xessModule, "xessGetInputResolution"));
                instanceState->xessState.xessGetOptimalInputResolution = reinterpret_cast<PFN_xessGetOptimalInputResolution>(
                    GetProcAddress(instanceState->xessState.xessModule, "xessGetOptimalInputResolution"));
                instanceState->xessState.xessGetJitterScale = reinterpret_cast<PFN_xessGetJitterScale>(
                    GetProcAddress(instanceState->xessState.xessModule, "xessGetJitterScale"));
                instanceState->xessState.initialized = true;
                jimmy::LogMessage(jimmy::LogLevel::Info, "XeSS Vulkan module loaded successfully");
            } else {
                jimmy::LogMessage(jimmy::LogLevel::Warning, "XeSS Vulkan module not found (xess_vk.dll)");
            }
        }
#endif
    }
    return result;
}

// Initialize IPC server for config updates (called once per process)
static void InitializeIpcServer(InstanceStatePtr instanceState) {
    bool expected = false;
    if (g_ipcServerInitialized.compare_exchange_strong(expected, true)) {
        g_ipcServer = new jimmy::IPCServer();
        // Capture weak_ptr to avoid use-after-free when InstanceState is destroyed
        std::weak_ptr<InstanceState> weakInstanceState = instanceState;
        g_ipcServer->SetConfigCallback([weakInstanceState](const jimmy::UpscaleConfig& config) {
            if (auto locked = weakInstanceState.lock()) {
                std::lock_guard<std::mutex> lock(locked->configMutex);
                locked->config = config;
                jimmy::LogMessage(jimmy::LogLevel::Info, "IPC: Config updated - mode=%d fg=%d quality=%d xeSSRequireGameMV=%d",
                                  static_cast<int>(config.mode), static_cast<int>(config.frameGen),
                                  static_cast<int>(config.quality), config.xeSSRequireGameMV);
            } else {
                jimmy::LogMessage(jimmy::LogLevel::Warning, "IPC: Config callback ignored - InstanceState destroyed");
            }
        });
        // Config query callback for IPC response (returns current InstanceState config)
        g_ipcServer->SetConfigQueryCallback([weakInstanceState](jimmy::UpscaleConfig& outConfig) {
            if (auto locked = weakInstanceState.lock()) {
                std::lock_guard<std::mutex> lock(locked->configMutex);
                outConfig = locked->config;
            } else {
                // Fallback to global if InstanceState destroyed
                outConfig = jimmy::g_currentConfig;
            }
        });
        if (g_ipcServer->Start()) {
            jimmy::LogMessage(jimmy::LogLevel::Info, "IPC Server started for Vulkan layer");
        } else {
            jimmy::LogMessage(jimmy::LogLevel::Error, "Failed to start IPC Server for Vulkan layer");
        }
    }
}

VkResult VKAPI_CALL JimmyCreateDevice(VkPhysicalDevice physicalDevice, const VkDeviceCreateInfo* pCreateInfo, const VkAllocationCallbacks* pAllocator, VkDevice* pDevice) {
    // Resolve the next layer/driver through the loader's link info chain.
    auto* chainInfo = FindDeviceChainInfo(pCreateInfo, VK_LAYER_LINK_INFO);
    if (!chainInfo || !chainInfo->u.pLayerInfo) return VK_ERROR_INITIALIZATION_FAILED;

    PFN_vkGetInstanceProcAddr nextGIPA = chainInfo->u.pLayerInfo->pfnNextGetInstanceProcAddr;
    PFN_vkGetDeviceProcAddr nextGDPA = chainInfo->u.pLayerInfo->pfnNextGetDeviceProcAddr;
    if (!nextGIPA || !nextGDPA) return VK_ERROR_INITIALIZATION_FAILED;
    PFN_vkCreateDevice nextCreateDevice = reinterpret_cast<PFN_vkCreateDevice>(
        nextGIPA(nullptr, "vkCreateDevice"));
    if (!nextCreateDevice) return VK_ERROR_INITIALIZATION_FAILED;

    // Advance the link so the next layer receives its own chain info.
    chainInfo->u.pLayerInfo = chainInfo->u.pLayerInfo->pNext;

    // Find instance from chain (assumes single instance per process for now)
    InstanceStatePtr instanceState = nullptr;
    {
        std::lock_guard<std::mutex> lock(g_instancesMutex);
        for (auto& [inst, state] : g_instances) {
            instanceState = state;
            break;
        }
    }
    
    VkResult result = nextCreateDevice(physicalDevice, pCreateInfo, pAllocator, pDevice);
    if (result == VK_SUCCESS && pDevice && *pDevice != VK_NULL_HANDLE) {
        g_nextGDPA = nextGDPA;

        // Create device state
        if (instanceState) {
            DeviceState* deviceState = GetOrCreateDeviceState(instanceState, *pDevice);
            deviceState->device = *pDevice;
            deviceState->physicalDevice = physicalDevice;
            deviceState->nextGDPA = nextGDPA;
            g_lastCreatedDevice = *pDevice;

            // Use the first created queue family. Avoids instance-level queries from
            // layer hooks (loader rejects them outside an instance call context).
            if (pCreateInfo->queueCreateInfoCount > 0) {
                deviceState->graphicsQueueFamilyIndex = pCreateInfo->pQueueCreateInfos[0].queueFamilyIndex;
                auto getDeviceQueue = reinterpret_cast<PFN_vkGetDeviceQueue>(
                    nextGDPA(*pDevice, "vkGetDeviceQueue"));
                if (getDeviceQueue) {
                    getDeviceQueue(*pDevice, deviceState->graphicsQueueFamilyIndex, 0, &deviceState->graphicsQueue);
                }
            }

            InitializeLayer(*pDevice);
        }
    }
    return result;
}

// ============================================================================
// Vulkan Layer Entry Points (required by loader)
// ============================================================================

// Layer structs are defined in vk_layer.h from Vulkan SDK
// Modern interface (version 2) uses vkGetInstanceProcAddr/vkGetDeviceProcAddr
// Define layer destroy structs if not in vk_layer.h
struct VkLayerInstanceDestroyInfo {
    VkStructureType sType;
    void* pNext;
    void* pLayerData;
    VkInstance instance;
};

struct VkLayerDeviceDestroyInfo {
    VkStructureType sType;
    void* pNext;
    void* pLayerData;
    VkDevice device;
};

VkResult VKAPI_CALL vkNegotiateLoaderLayerInterfaceVersion(VkNegotiateLayerInterface* pVersionStruct) {
    if (!pVersionStruct) return VK_ERROR_INITIALIZATION_FAILED;
    pVersionStruct->sType = LAYER_NEGOTIATE_INTERFACE_STRUCT;
    pVersionStruct->loaderLayerInterfaceVersion = CURRENT_LOADER_LAYER_INTERFACE_VERSION;
    // Interface version 2 requires the layer to hand its entry points to the loader;
    // without these the loader cannot build the instance/device call chains.
    pVersionStruct->pfnGetInstanceProcAddr = &JimmyGetInstanceProcAddr;
    pVersionStruct->pfnGetDeviceProcAddr = &JimmyGetDeviceProcAddr;
    // Loader uses this for vkGetPhysicalDevice* dispatch through the layer chain.
    pVersionStruct->pfnGetPhysicalDeviceProcAddr = &JimmyGetInstanceProcAddr;
    return VK_SUCCESS;
}

// vkInitializeLayer, vkInitializeLayerDevice, vkLayerDestroyInstance, vkLayerDestroyDevice
// are NOT part of the modern interface (v2). The loader uses vkGetInstanceProcAddr/vkGetDeviceProcAddr instead.
// We keep them as stubs returning VK_ERROR_INITIALIZATION_FAILED in case an old loader calls them.

VkResult VKAPI_CALL vkInitializeLayer(void* pInitializeInfo) {
    return VK_ERROR_INITIALIZATION_FAILED;
}

VkResult VKAPI_CALL vkInitializeLayerDevice(void* pInitializeInfo) {
    return VK_ERROR_INITIALIZATION_FAILED;
}

VkResult VKAPI_CALL vkLayerDestroyInstance(VkLayerInstanceDestroyInfo* pDestroyInfo) {
    if (!pDestroyInfo) return VK_ERROR_INITIALIZATION_FAILED;
    
    VkInstance instance = pDestroyInfo->instance;
    DestroyInstanceState(instance);
    jimmy::LogMessage(jimmy::LogLevel::Info, "vkLayerDestroyInstance: destroyed instance %p", instance);
    return VK_SUCCESS;
}

VkResult VKAPI_CALL vkLayerDestroyDevice(VkLayerDeviceDestroyInfo* pDestroyInfo) {
    if (!pDestroyInfo) return VK_ERROR_INITIALIZATION_FAILED;
    
    VkDevice device = pDestroyInfo->device;
    
    // Find instance state and destroy device state
    DeviceState* deviceState = FindDeviceStateFromDevice(device);
    if (deviceState && deviceState->instanceState) {
        // Find the shared_ptr from g_instances
        std::lock_guard<std::mutex> lock(g_instancesMutex);
        for (auto& [inst, instState] : g_instances) {
            if (instState.get() == deviceState->instanceState) {
                DestroyDeviceState(instState, device);
                break;
            }
        }
    }
    jimmy::LogMessage(jimmy::LogLevel::Info, "vkLayerDestroyDevice: destroyed device %p", device);
    return VK_SUCCESS;
}