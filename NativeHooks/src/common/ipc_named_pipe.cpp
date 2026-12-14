#include "jimmy_common.h"
#include <winbase.h>

namespace jimmy {

// Global configuration shared between Vulkan layer and IPC server (fallback for D3D11 hook)
UpscaleConfig g_currentConfig;

// IPCServer implementation
IPCServer::IPCServer() : m_running(false) {}

IPCServer::~IPCServer() {
    Stop();
}

bool IPCServer::Start() {
    if (m_running.load()) return true;
    
    m_running.store(true);
    m_threadHandle = CreateThread(
        nullptr, 0, ServerThreadProc, this, 0, nullptr
    );
    
    if (!m_threadHandle) {
        m_running.store(false);
        LogMessage(LogLevel::Error, "Failed to create IPC server thread");
        return false;
    }
    
    LogMessage(LogLevel::Info, "IPC Server started on pipe: %s", IPC_PIPE_NAME);
    return true;
}

void IPCServer::Stop() {
    if (!m_running.exchange(false)) return;
    
    // Signal thread to exit by creating a dummy connection
    HANDLE hPipe = CreateFileW(
        L"\\\\.\\pipe\\jimmy_upscaling_ipc",
        GENERIC_READ | GENERIC_WRITE,
        0, nullptr, OPEN_EXISTING, 0, nullptr
    );
    if (hPipe != INVALID_HANDLE_VALUE) {
        CloseHandle(hPipe);
    }
    
    if (m_threadHandle) {
        WaitForSingleObject(m_threadHandle, 5000);
        CloseHandle(m_threadHandle);
        m_threadHandle = nullptr;
    }
    
    LogMessage(LogLevel::Info, "IPC Server stopped");
}

void IPCServer::SetConfigCallback(ConfigCallback cb) {
    m_configCallback = std::move(cb);
}

void IPCServer::SetConfigQueryCallback(ConfigQueryCallback cb) {
    m_configQueryCallback = std::move(cb);
}

DWORD WINAPI IPCServer::ServerThreadProc(LPVOID lpParameter) {
    IPCServer* server = static_cast<IPCServer*>(lpParameter);
    
    while (server->m_running.load()) {
        HANDLE hPipe = CreateNamedPipeW(
            L"\\\\.\\pipe\\jimmy_upscaling_ipc",
            PIPE_ACCESS_DUPLEX | FILE_FLAG_OVERLAPPED,
            PIPE_TYPE_MESSAGE | PIPE_READMODE_MESSAGE | PIPE_WAIT,
            PIPE_UNLIMITED_INSTANCES,
            4096, 4096, 5000, nullptr
        );
        
        if (hPipe == INVALID_HANDLE_VALUE) {
            jimmy::LogMessage(jimmy::LogLevel::Error, "CreateNamedPipe failed: %lu", GetLastError());
            Sleep(1000);
            continue;
        }
        
        // Wait for connection
        BOOL connected = ConnectNamedPipe(hPipe, nullptr) ? TRUE : (GetLastError() == ERROR_PIPE_CONNECTED);
        
        if (connected) {
            server->ProcessClient(hPipe);
        } else {
            CloseHandle(hPipe);
        }
    }
    
    return 0;
}

void IPCServer::ProcessClient(HANDLE hPipe) {
    char buffer[4096];
    DWORD bytesRead = 0;
    
    // Read message header first
    IPCMessage msg;
    BOOL result = ReadFile(hPipe, &msg, sizeof(IPCMessage), &bytesRead, nullptr);
    
    if (result && bytesRead == sizeof(IPCMessage)) {
        if (msg.type == IPCMessage::Type::ConfigUpdate && m_configCallback) {
            m_configCallback(msg.config);
        }
        
        // Send response - query current config via callback or fallback to global
        IPCMessage response;
        response.type = IPCMessage::Type::StatusResponse;
        if (m_configQueryCallback) {
            m_configQueryCallback(response.config);
        } else {
            response.config = g_currentConfig; // Fallback to global (D3D11 hook)
        }
        DWORD bytesWritten = 0;
        WriteFile(hPipe, &response, sizeof(IPCMessage), &bytesWritten, nullptr);
    }
    
    FlushFileBuffers(hPipe);
    DisconnectNamedPipe(hPipe);
    CloseHandle(hPipe);
}

// IPCClient implementation
IPCClient::IPCClient() : m_pipeHandle(INVALID_HANDLE_VALUE), m_connected(false) {}

IPCClient::~IPCClient() {
    Disconnect();
}

bool IPCClient::Connect(uint32_t timeoutMs) {
    if (m_connected) return true;
    
    DWORD startTime = GetTickCount();
    
    while (GetTickCount() - startTime < timeoutMs) {
        m_pipeHandle = CreateFileW(
            L"\\\\.\\pipe\\jimmy_upscaling_ipc",
            GENERIC_READ | GENERIC_WRITE,
            0, nullptr, OPEN_EXISTING, 0, nullptr
        );
        
        if (m_pipeHandle != INVALID_HANDLE_VALUE) {
            m_connected = true;
            LogMessage(LogLevel::Info, "Connected to IPC server");
            return true;
        }
        
        DWORD err = GetLastError();
        if (err != ERROR_PIPE_BUSY && err != ERROR_FILE_NOT_FOUND) {
            LogMessage(LogLevel::Error, "CreateFile failed: %lu", err);
            return false;
        }
        
        // Wait for pipe to become available
        if (err == ERROR_PIPE_BUSY) {
            if (!WaitNamedPipeW(L"\\\\.\\pipe\\jimmy_upscaling_ipc", 1000)) {
                Sleep(100);
            }
        } else {
            Sleep(100);
        }
    }
    
    LogMessage(LogLevel::Error, "IPC connection timeout after %u ms", timeoutMs);
    return false;
}

void IPCClient::Disconnect() {
    if (m_pipeHandle != INVALID_HANDLE_VALUE) {
        CloseHandle(m_pipeHandle);
        m_pipeHandle = INVALID_HANDLE_VALUE;
        m_connected = false;
    }
}

bool IPCClient::SendConfig(const UpscaleConfig& config) {
    if (!m_connected || m_pipeHandle == INVALID_HANDLE_VALUE) return false;
    
    IPCMessage msg;
    msg.type = IPCMessage::Type::ConfigUpdate;
    msg.config = config;
    msg.processId = GetCurrentProcessId();
    
    DWORD bytesWritten = 0;
    BOOL result = WriteFile(m_pipeHandle, &msg, sizeof(IPCMessage), &bytesWritten, nullptr);
    
    if (!result || bytesWritten != sizeof(IPCMessage)) {
        LogMessage(LogLevel::Error, "Failed to send config: %lu", GetLastError());
        return false;
    }
    
    // Read response
    IPCMessage response;
    DWORD bytesRead = 0;
    if (!ReadFile(m_pipeHandle, &response, sizeof(IPCMessage), &bytesRead, nullptr) ||
        bytesRead != sizeof(IPCMessage)) {
        LogMessage(LogLevel::Warning, "No response from server");
        return false;
    }
    
    return true;
}

bool IPCClient::SendShutdown() {
    if (!m_connected || m_pipeHandle == INVALID_HANDLE_VALUE) return false;
    
    IPCMessage msg;
    msg.type = IPCMessage::Type::Shutdown;
    msg.processId = GetCurrentProcessId();
    
    DWORD bytesWritten = 0;
    return WriteFile(m_pipeHandle, &msg, sizeof(IPCMessage), &bytesWritten, nullptr);
}

bool IPCClient::QueryStatus(UpscaleConfig& outConfig) {
    if (!m_connected || m_pipeHandle == INVALID_HANDLE_VALUE) return false;
    
    IPCMessage msg;
    msg.type = IPCMessage::Type::StatusQuery;
    msg.processId = GetCurrentProcessId();
    
    DWORD bytesWritten = 0;
    if (!WriteFile(m_pipeHandle, &msg, sizeof(IPCMessage), &bytesWritten, nullptr)) {
        return false;
    }
    
    IPCMessage response;
    DWORD bytesRead = 0;
    if (!ReadFile(m_pipeHandle, &response, sizeof(IPCMessage), &bytesRead, nullptr) ||
        bytesRead != sizeof(IPCMessage)) {
        return false;
    }
    
    if (response.type == IPCMessage::Type::StatusResponse) {
        outConfig = response.config;
        return true;
    }
    
    return false;
}

} // namespace jimmy