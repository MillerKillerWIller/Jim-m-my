#include "jimmy_common.h"
#include <cstdio>
#include <cstdarg>
#include <ctime>
#include <fstream>
#include <filesystem>

namespace jimmy {

static std::ofstream g_logFile;
static std::mutex g_logMutex;
static LogLevel g_minLogLevel = LogLevel::Info;
static bool g_loggingInitialized = false;

void InitializeLogging() {
    {
        std::lock_guard<std::mutex> lock(g_logMutex);
        if (g_loggingInitialized) return;
        g_logFile.open(GetModuleDirectory() + L"\\jimmy_hooks.log", std::ios::app | std::ios::out);
        g_loggingInitialized = true;
    }
    // Nicht unter dem Log-Mutex loggen: LogMessage lockt denselben Mutex.
    LogMessage(LogLevel::Info, "=== JimMy Hooks Logging Started ===");
}

void ShutdownLogging() {
    {
        std::lock_guard<std::mutex> lock(g_logMutex);
        if (!g_logFile.is_open()) return;
        g_logFile << "=== JimMy Hooks Logging Ended ===" << std::endl;
        g_logFile.close();
        g_loggingInitialized = false;
    }
}

void LogMessage(LogLevel level, const char* format, ...) {
    if (level < g_minLogLevel) return;
    
    std::lock_guard<std::mutex> lock(g_logMutex);
    
    // Timestamp
    char timeStr[64];
    time_t now = time(nullptr);
    struct tm tm;
    localtime_s(&tm, &now);
    strftime(timeStr, sizeof(timeStr), "%Y-%m-%d %H:%M:%S", &tm);
    
    // Format message
    char message[1024];
    va_list args;
    va_start(args, format);
    vsnprintf_s(message, sizeof(message), _TRUNCATE, format, args);
    va_end(args);
    
    // Log level prefix
    const char* levelStr[] = {"DEBUG", "INFO", "WARN", "ERROR"};
    
    // Output to console (debug)
    printf("[%s] [%s] %s\n", timeStr, levelStr[static_cast<int>(level)], message);
    
    // Output to file
    if (g_logFile.is_open()) {
        g_logFile << "[" << timeStr << "] [" << levelStr[static_cast<int>(level)] << "] " << message << "\n";
        g_logFile.flush();
    }
}

} // namespace jimmy