// Vulkan Layer Manifest Generator
// Writes the implicit-layer manifest JSON (loader-layer interface v2, type GLOBAL).

#include "jimmy_common.h"
#include <fstream>

namespace jimmy {

bool GenerateLayerManifest(const char* outputPath) {
    std::ofstream file(outputPath);
    if (!file.is_open()) {
        LogMessage(LogLevel::Error, "Failed to open manifest file for writing: %s", outputPath);
        return false;
    }

    file << R"({
  "file_format_version": "1.1.2",
  "layer": {
    "name": "VK_LAYER_JIMMY_UPSCALING",
    "type": "GLOBAL",
    "library_path": "./jimmy_vulkan_layer.dll",
    "api_version": "1.3.0",
    "implementation_version": "1",
    "description": "Jim-My Upscaling Layer - FSR/XeSS Integration",
    "disable_environment": {
      "JIMMY_UPSCALING_DISABLED": "1"
    }
  }
}
)";

    file.close();
    LogMessage(LogLevel::Info, "Generated Vulkan layer manifest: %s", outputPath);
    return true;
}

} // namespace jimmy

// Main function for standalone execution
int main(int argc, char* argv[]) {
    const char* outputPath = (argc > 1) ? argv[1] : "jimmy_vulkan_layer.json";
    return jimmy::GenerateLayerManifest(outputPath) ? 0 : 1;
}
