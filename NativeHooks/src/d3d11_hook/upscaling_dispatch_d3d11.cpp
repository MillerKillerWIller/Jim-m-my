#include "jimmy_common.h"
#include <d3dcompiler.h>

#pragma comment(lib, "d3dcompiler.lib")

namespace jimmy {

// CAS (Contrast Adaptive Sharpening) compute shader - ported from AMD FidelityFX CAS / Magpie
// Simple single-pass sharpening for present-time post-processing
static const char* g_casComputeShader = R"(
#define CAS_BETTER_DIAGONALS

#define min3(x, y, z) min(x, min(y, z))
#define max3(x, y, z) max(x, max(y, z))

Texture2D<float4> g_input : register(t0);
RWTexture2D<float4> g_output : register(u0);
SamplerState g_sampler : register(s0);

cbuffer CasConstants : register(b0) {
    float g_sharpness;      // 0.0 - 1.0
    float2 g_inputSize;     // input texture size
    float2 g_outputSize;    // output texture size
    float2 g_invOutputSize; // 1.0 / output size
};

[numthreads(16, 16, 1)]
void main(uint3 dtid : SV_DispatchThreadID) {
    if (dtid.x >= g_outputSize.x || dtid.y >= g_outputSize.y) return;

    float2 uv = (float2(dtid.xy) + 0.5) * g_invOutputSize;
    float2 inputPt = uv * g_inputSize;

    // Load 3x3 neighborhood for CAS
    float3 src[3][3];
    for (int y = -1; y <= 1; y++) {
        for (int x = -1; x <= 1; x++) {
            int2 pos = int2(inputPt) + int2(x, y);
            pos = clamp(pos, 0, int2(g_inputSize) - 1);
            src[y+1][x+1] = g_input.Load(int3(pos, 0)).rgb;
        }
    }

    // Soft min and max
    float3 a = src[0][0], b = src[0][1], c = src[0][2];
    float3 d = src[1][0], e = src[1][1], f = src[1][2];
    float3 g = src[2][0], h = src[2][1], i = src[2][2];

    float3 mnf = min3(min3(b, d, e), c, f);
    float3 mxf = max3(max3(b, d, e), c, f);
    float3 mng = min3(min3(c, e, f), b, h);
    float3 mxg = max3(max3(c, e, f), b, h);

#ifdef CAS_BETTER_DIAGONALS
    float3 mnf2 = min3(min3(mnf, a, g), d, h);
    float3 mng2 = min3(min3(mng, a, g), b, c);
    mnf += mnf2; mng += mng2;
    float3 mxf2 = max3(max3(mxf, a, g), d, h);
    float3 mxg2 = max3(max3(mxg, a, g), b, c);
    mxf += mxf2; mxg += mxg2;
#endif

    float3 rcpMxf = rcp(mxf);
    float3 rcpMxg = rcp(mxg);

    float3 ampf = saturate(min(mnf, 1.0 - mxf) * rcpMxf);
    float3 ampg = saturate(min(mng, 1.0 - mxg) * rcpMxg);

    ampf = sqrt(ampf);
    ampg = sqrt(ampg);

    float3 wf = ampf * (-rcp(lerp(8.0, 5.0, g_sharpness)));
    float3 wg = ampg * (-rcp(lerp(8.0, 5.0, g_sharpness)));

    float3 rcpWeight = rcp(1.0 + 4.0 * wg);

    float3 result = (b * wg + d * wg + f * wg + h * wg + e) * rcpWeight;

    g_output[dtid.xy] = float4(saturate(result), 1.0);
}
)";

// CAS shader resources
struct CasResources {
    ID3D11ComputeShader* shader = nullptr;
    ID3D11Buffer* constantBuffer = nullptr;
    ID3D11SamplerState* sampler = nullptr;
    bool initialized = false;
};

static CasResources g_casResources;

void CleanupCasResources() {
    if (g_casResources.shader) { g_casResources.shader->Release(); g_casResources.shader = nullptr; }
    if (g_casResources.constantBuffer) { g_casResources.constantBuffer->Release(); g_casResources.constantBuffer = nullptr; }
    if (g_casResources.sampler) { g_casResources.sampler->Release(); g_casResources.sampler = nullptr; }
    g_casResources.initialized = false;
}

bool InitializeCasResources(ID3D11Device* device) {
    CleanupCasResources();

    // Compile CAS compute shader
    ID3DBlob* shaderBlob = nullptr;
    ID3DBlob* errorBlob = nullptr;
    HRESULT hr = D3DCompile(
        g_casComputeShader, strlen(g_casComputeShader),
        nullptr, nullptr, nullptr,
        "main", "cs_5_0",
        D3DCOMPILE_ENABLE_STRICTNESS | D3DCOMPILE_OPTIMIZATION_LEVEL3,
        0, &shaderBlob, &errorBlob
    );

    if (FAILED(hr)) {
        if (errorBlob) {
            LogMessage(LogLevel::Error, "CAS shader compile error: %s", (char*)errorBlob->GetBufferPointer());
            errorBlob->Release();
        }
        return false;
    }

    hr = device->CreateComputeShader(shaderBlob->GetBufferPointer(), shaderBlob->GetBufferSize(), nullptr, &g_casResources.shader);
    shaderBlob->Release();
    if (FAILED(hr)) {
        LogMessage(LogLevel::Error, "CAS CreateComputeShader failed: 0x%08X", hr);
        return false;
    }

    // Constant buffer
    D3D11_BUFFER_DESC cbDesc = {};
    cbDesc.ByteWidth = sizeof(float) * 6; // sharpness, inputSize.xy, outputSize.xy, invOutputSize.xy
    cbDesc.Usage = D3D11_USAGE_DYNAMIC;
    cbDesc.BindFlags = D3D11_BIND_CONSTANT_BUFFER;
    cbDesc.CPUAccessFlags = D3D11_CPU_ACCESS_WRITE;
    hr = device->CreateBuffer(&cbDesc, nullptr, &g_casResources.constantBuffer);
    if (FAILED(hr)) {
        LogMessage(LogLevel::Error, "CAS CreateConstantBuffer failed: 0x%08X", hr);
        CleanupCasResources();
        return false;
    }

    // Sampler (point filtering for exact pixel access)
    D3D11_SAMPLER_DESC sampDesc = {};
    sampDesc.Filter = D3D11_FILTER_MIN_MAG_MIP_POINT;
    sampDesc.AddressU = D3D11_TEXTURE_ADDRESS_CLAMP;
    sampDesc.AddressV = D3D11_TEXTURE_ADDRESS_CLAMP;
    sampDesc.AddressW = D3D11_TEXTURE_ADDRESS_CLAMP;
    hr = device->CreateSamplerState(&sampDesc, &g_casResources.sampler);
    if (FAILED(hr)) {
        LogMessage(LogLevel::Error, "CAS CreateSamplerState failed: 0x%08X", hr);
        CleanupCasResources();
        return false;
    }

    g_casResources.initialized = true;
    LogMessage(LogLevel::Info, "CAS compute shader initialized successfully");
    return true;
}

void DispatchCas(ID3D11DeviceContext* context, ID3D11ShaderResourceView* inputSRV,
                 ID3D11UnorderedAccessView* outputUAV,
                 uint32_t inputWidth, uint32_t inputHeight,
                 uint32_t outputWidth, uint32_t outputHeight,
                 float sharpness) {
    if (!g_casResources.initialized) return;

    // Update constant buffer
    struct CasCB {
        float sharpness;
        float inputWidth; float inputHeight;
        float outputWidth; float outputHeight;
        float invOutputWidth; float invOutputHeight;
    } cbData = {
        sharpness,
        float(inputWidth), float(inputHeight),
        float(outputWidth), float(outputHeight),
        1.0f / float(outputWidth), 1.0f / float(outputHeight)
    };

    D3D11_MAPPED_SUBRESOURCE mapped;
    if (SUCCEEDED(context->Map(g_casResources.constantBuffer, 0, D3D11_MAP_WRITE_DISCARD, 0, &mapped))) {
        memcpy(mapped.pData, &cbData, sizeof(cbData));
        context->Unmap(g_casResources.constantBuffer, 0);
    }

    // Set resources
    context->CSSetShaderResources(0, 1, &inputSRV);
    context->CSSetUnorderedAccessViews(0, 1, &outputUAV, nullptr);
    context->CSSetSamplers(0, 1, &g_casResources.sampler);
    context->CSSetConstantBuffers(0, 1, &g_casResources.constantBuffer);
    context->CSSetShader(g_casResources.shader, nullptr, 0);

    // Dispatch
    uint32_t groupsX = (outputWidth + 15) / 16;
    uint32_t groupsY = (outputHeight + 15) / 16;
    context->Dispatch(groupsX, groupsY, 1);

    // Unbind
    ID3D11ShaderResourceView* nullSRV = nullptr;
    ID3D11UnorderedAccessView* nullUAV = nullptr;
    context->CSSetShaderResources(0, 1, &nullSRV);
    context->CSSetUnorderedAccessViews(0, 1, &nullUAV, nullptr);
    context->CSSetShader(nullptr, nullptr, 0);
}

// Called from the Present/Present1 hook.
void DispatchUpscalingD3D11(IDXGISwapChain* swapChain, const UpscaleConfig& config) {
    static std::atomic<bool> loggedOnce{false};
    if (loggedOnce.exchange(true)) return;

    DXGI_SWAP_CHAIN_DESC desc = {};
    if (swapChain && SUCCEEDED(swapChain->GetDesc(&desc))) {
        LogMessage(LogLevel::Info,
                   "D3D11: Present intercepted at %ux%u (mode=%d) - no present-time upscaling pass",
                   desc.BufferDesc.Width, desc.BufferDesc.Height, static_cast<int>(config.mode));
    } else {
        LogMessage(LogLevel::Info, "D3D11: Present intercepted (mode=%d) - no present-time upscaling pass",
                   static_cast<int>(config.mode));
    }
}

} // namespace jimmy
