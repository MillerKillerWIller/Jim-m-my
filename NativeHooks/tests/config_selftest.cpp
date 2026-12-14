// Selbsttest: JSON-Konfiguration schreiben/lesen (config_parser).
// Absichtlich kein Testframework - explizite Checks, ein Exitcode.
// (Kein assert(): Release-Builds definieren NDEBUG, dann waere der Test leer.)
#include "jimmy_common.h"
#include <cstdio>
#include <cstdlib>

int main() {
    wchar_t tempPath[MAX_PATH] = {};
    GetTempPathW(MAX_PATH, tempPath);
    std::wstring path = std::wstring(tempPath) + L"jimmy_upscale_config_selftest.json";

    jimmy::UpscaleConfig written;
    written.mode = jimmy::UpscaleConfig::Mode::FSR3;
    written.frameGen = jimmy::UpscaleConfig::FrameGenMode::FSR3;
    written.quality = jimmy::UpscaleConfig::Quality::UltraPerformance;
    written.sharpness = 0.65f;
    written.enableHDR = true;
    written.customResolutionScale = 0.77f;

    if (!jimmy::SaveConfigToFile(path.c_str(), written)) {
        std::printf("FAIL: SaveConfigToFile (%ls)\n", path.c_str());
        return EXIT_FAILURE;
    }

    if (!jimmy::FileExists(path.c_str())) {
        std::printf("FAIL: Datei wurde nicht geschrieben (%ls)\n", path.c_str());
        return EXIT_FAILURE;
    }

    jimmy::UpscaleConfig read;
    if (!jimmy::LoadConfigFromFile(path.c_str(), read)) {
        std::printf("FAIL: LoadConfigFromFile (%ls)\n", path.c_str());
        return EXIT_FAILURE;
    }

    const bool ok = read.mode == written.mode &&
                    read.frameGen == written.frameGen &&
                    read.quality == written.quality &&
                    read.sharpness == written.sharpness &&
                    read.enableHDR == written.enableHDR &&
                    read.customResolutionScale == written.customResolutionScale;

    _wremove(path.c_str());

    if (!ok) {
        std::printf("FAIL: Roundtrip weicht ab (mode=%d fg=%d q=%d sharpness=%.2f hdr=%d scale=%.2f)\n",
                    static_cast<int>(read.mode), static_cast<int>(read.frameGen),
                    static_cast<int>(read.quality), read.sharpness,
                    static_cast<int>(read.enableHDR), read.customResolutionScale);
        return EXIT_FAILURE;
    }

    std::printf("OK: config_parser Roundtrip\n");
    return EXIT_SUCCESS;
}
