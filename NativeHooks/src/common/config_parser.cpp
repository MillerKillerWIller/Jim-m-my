#include "jimmy_common.h"
#include <fstream>
#include <nlohmann/json.hpp>

namespace jimmy {

bool LoadConfigFromFile(const wchar_t* path, UpscaleConfig& outConfig) {
    if (!path || !FileExists(path)) {
        return false;
    }

    try {
        std::ifstream file(path); // MSVC accepts wide paths
        if (!file.is_open()) return false;

        nlohmann::json j;
        file >> j;

        UpscaleConfig config;
        config.mode = static_cast<UpscaleConfig::Mode>(j.value("mode", 0u));
        config.frameGen = static_cast<UpscaleConfig::FrameGenMode>(j.value("frameGen", 0u));
        config.quality = static_cast<UpscaleConfig::Quality>(j.value("quality", 2u));
        config.sharpness = j.value("sharpness", 0.0f);
        config.enableHDR = j.value("enableHDR", false);
        config.customResolutionScale = j.value("customResolutionScale", 1.0f);
        outConfig = config;
        return true;
    }
    catch (...) {
        return false;
    }
}

bool SaveConfigToFile(const wchar_t* path, const UpscaleConfig& config) {
    if (!path) return false;

    try {
        nlohmann::json j = {
            {"mode", static_cast<uint32_t>(config.mode)},
            {"frameGen", static_cast<uint32_t>(config.frameGen)},
            {"quality", static_cast<uint32_t>(config.quality)},
            {"sharpness", config.sharpness},
            {"enableHDR", config.enableHDR},
            {"customResolutionScale", config.customResolutionScale},
        };

        std::ofstream file(path);
        if (!file.is_open()) return false;

        file << j.dump(2) << std::endl;
        return true;
    }
    catch (...) {
        return false;
    }
}

std::wstring GetModuleDirectory() {
    // Resolve the module that contains this code instead of the host executable:
    // hooks and layers must log next to their own DLL, not into the game's directory.
    HMODULE module = nullptr;
    if (!GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT,
                            reinterpret_cast<LPCWSTR>(&GetModuleDirectory), &module) || !module) {
        return std::wstring();
    }

    wchar_t path[MAX_PATH];
    DWORD len = GetModuleFileNameW(module, path, MAX_PATH);
    if (len == 0 || len >= MAX_PATH) {
        return std::wstring();
    }

    std::wstring dir(path, len);
    size_t pos = dir.find_last_of(L"\\/");
    if (pos != std::wstring::npos) {
        dir = dir.substr(0, pos);
    }
    return dir;
}

std::wstring GetConfigPath() {
    // Config is written by the managed UI into %LOCALAPPDATA%\Jim-m-my (see UpscalingManager).
    wchar_t buffer[MAX_PATH];
    DWORD len = GetEnvironmentVariableW(L"LOCALAPPDATA", buffer, MAX_PATH);
    if (len > 0 && len < MAX_PATH) {
        return std::wstring(buffer) + L"\\Jim-m-my\\upscale_config.json";
    }
    return GetModuleDirectory() + L"\\upscale_config.json";
}

bool FileExists(const wchar_t* path) {
    if (!path) return false;
    DWORD attrs = GetFileAttributesW(path);
    return attrs != INVALID_FILE_ATTRIBUTES && !(attrs & FILE_ATTRIBUTE_DIRECTORY);
}

} // namespace jimmy
