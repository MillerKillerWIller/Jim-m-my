cmake_minimum_required(VERSION 3.20)
project(JimMyNativeHooks LANGUAGES C CXX)

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)

# Build configuration - separate Debug/Release output directories
# Global defaults (used if config-specific ones not set)
set(CMAKE_RUNTIME_OUTPUT_DIRECTORY ${CMAKE_BINARY_DIR}/bin)
set(CMAKE_LIBRARY_OUTPUT_DIRECTORY ${CMAKE_BINARY_DIR}/bin)
set(CMAKE_ARCHIVE_OUTPUT_DIRECTORY ${CMAKE_BINARY_DIR}/bin)

# Config-specific: Debug goes to build/bin/Debug, Release to build/bin/Release
set(CMAKE_RUNTIME_OUTPUT_DIRECTORY_DEBUG ${CMAKE_BINARY_DIR}/bin/Debug)
set(CMAKE_RUNTIME_OUTPUT_DIRECTORY_RELEASE ${CMAKE_BINARY_DIR}/bin/Release)
set(CMAKE_LIBRARY_OUTPUT_DIRECTORY_DEBUG ${CMAKE_BINARY_DIR}/bin/Debug)
set(CMAKE_LIBRARY_OUTPUT_DIRECTORY_RELEASE ${CMAKE_BINARY_DIR}/bin/Release)
set(CMAKE_ARCHIVE_OUTPUT_DIRECTORY_DEBUG ${CMAKE_BINARY_DIR}/bin/Debug)
set(CMAKE_ARCHIVE_OUTPUT_DIRECTORY_RELEASE ${CMAKE_BINARY_DIR}/bin/Release)

# Release build settings
set(CMAKE_CXX_FLAGS_RELEASE "/O2 /MT /DNDEBUG")
set(CMAKE_C_FLAGS_RELEASE "/O2 /MT /DNDEBUG")
set(CMAKE_CXX_FLAGS_DEBUG "/MTd /Zi /Ob0 /Od")
set(CMAKE_C_FLAGS_DEBUG "/MTd /Zi /Ob0 /Od")

# Platform target
if(CMAKE_SIZEOF_VOID_P EQUAL 8)
    add_compile_definitions(JIMMY_X64=1)
endif()

# Windows API
add_compile_definitions(WIN32_LEAN_AND_MEAN NOMINMAX _CRT_SECURE_NO_WARNINGS)
add_compile_definitions(_WIN32_WINNT=0x0A00)  # Windows 10

# Include directories
include_directories(${CMAKE_CURRENT_SOURCE_DIR}/include)

# nlohmann/json: vendored copy (third_party/), then env var, then FidelityFX SDK next to the repo.
# Never hardcode an absolute machine path here - the project must build elsewhere.
# The vendored copy is at third_party/nlohmann/json.hpp, so the include dir is third_party/
if(NOT NLOHMANN_JSON_DIR OR NOT EXISTS "${NLOHMANN_JSON_DIR}/nlohmann/json.hpp")
    set(NLOHMANN_JSON_DIR "")
    foreach(_json_candidate
            "${CMAKE_CURRENT_SOURCE_DIR}/third_party"
            "$ENV{NLOHMANN_JSON_DIR}"
            "${CMAKE_CURRENT_SOURCE_DIR}/../FidelityFX-SDK-main/Kits/OpenSource")
        if(EXISTS "${_json_candidate}/nlohmann/json.hpp")
            set(NLOHMANN_JSON_DIR "${_json_candidate}")
            break()
        endif()
    endforeach()
    set(NLOHMANN_JSON_DIR "${NLOHMANN_JSON_DIR}" CACHE PATH "nlohmann/json include root")
endif()
if(NLOHMANN_JSON_DIR)
    include_directories(${NLOHMANN_JSON_DIR})
    message(STATUS "Found nlohmann/json: ${NLOHMANN_JSON_DIR}")
else()
    message(WARNING "nlohmann/json not found - config_parser falls back to defaults")
endif()

# Find Vulkan SDK using modern CMake (FindVulkan.cmake)
# This provides imported targets Vulkan::Vulkan and variables like Vulkan_VERSION
find_package(Vulkan REQUIRED)

# Extract major.minor.0 for api_version (e.g., 1.4.363.1 -> 1.4.0)
if(Vulkan_VERSION)
    string(REGEX MATCH "^([0-9]+\\.[0-9]+)" VULKAN_API_VERSION_MAJOR_MINOR "${Vulkan_VERSION}")
    set(VULKAN_API_VERSION "${VULKAN_API_VERSION_MAJOR_MINOR}.0")
else()
    set(VULKAN_API_VERSION "1.3.0")  # fallback
endif()
message(STATUS "Found Vulkan SDK: ${Vulkan_INCLUDE_DIRS}")
message(STATUS "Vulkan SDK version: ${Vulkan_VERSION}")
message(STATUS "Vulkan API version for layer manifest: ${VULKAN_API_VERSION}")

# Set include directories from FindVulkan
include_directories(${Vulkan_INCLUDE_DIRS})

# Find glslangValidator for shader compilation
find_program(GLSLANG_VALIDATOR glslangValidator
    PATHS $ENV{VULKAN_SDK}/Bin
    NO_DEFAULT_PATH
)
if(GLSLANG_VALIDATOR)
    message(STATUS "Found glslangValidator: ${GLSLANG_VALIDATOR}")
else()
    message(WARNING "glslangValidator not found - shaders will not be compiled")
endif()

# Find MinHook: vendored copy first, then MINHOOK_DIR
if(EXISTS "${CMAKE_CURRENT_SOURCE_DIR}/third_party/minhook-1.3.4/include/MinHook.h")
    set(MINHOOK_ROOT "${CMAKE_CURRENT_SOURCE_DIR}/third_party/minhook-1.3.4")
elseif(EXISTS "$ENV{MINHOOK_DIR}/include/MinHook.h")
    set(MINHOOK_ROOT "$ENV{MINHOOK_DIR}")
endif()

if(MINHOOK_ROOT)
    message(STATUS "Using MinHook: ${MINHOOK_ROOT}")
    add_library(minhook STATIC
        ${MINHOOK_ROOT}/src/buffer.c
        ${MINHOOK_ROOT}/src/hook.c
        ${MINHOOK_ROOT}/src/trampoline.c
        ${MINHOOK_ROOT}/src/hde/hde64.c
        ${MINHOOK_ROOT}/src/hde/hde32.c
    )
    target_include_directories(minhook PUBLIC ${MINHOOK_ROOT}/include)
    set_target_properties(minhook PROPERTIES C_STANDARD 99)
else()
    message(WARNING "MinHook not found (third_party or MINHOOK_DIR) - D3D11 hook will not be built")
endif()

# Find XeSS SDK (D3D11): env var first, then SDK folders next to the repo
if(NOT XESS_SDK_DIR OR NOT EXISTS "${XESS_SDK_DIR}/inc/xess/xess_d3d11.h")
    set(XESS_SDK_DIR "")
    foreach(_xess_candidate
            "$ENV{XESS_SDK_DIR}"
            "${CMAKE_CURRENT_SOURCE_DIR}/../xess-main-SDK"
            "${CMAKE_CURRENT_SOURCE_DIR}/../XeSS_SDK_3.0.2")
        if(EXISTS "${_xess_candidate}/inc/xess/xess_d3d11.h")
            set(XESS_SDK_DIR "${_xess_candidate}")
            break()
        endif()
    endforeach()
    set(XESS_SDK_DIR "${XESS_SDK_DIR}" CACHE PATH "Intel XeSS SDK path")
endif()
if(EXISTS "${XESS_SDK_DIR}/inc/xess/xess_d3d11.h")
    include_directories("${XESS_SDK_DIR}/inc")
    message(STATUS "Found XeSS SDK: ${XESS_SDK_DIR}")
    set(XESS_DX11_FOUND TRUE)
else()
    message(WARNING "XeSS SDK not found at ${XESS_SDK_DIR} - XeSS D3D11 support disabled")
    set(XESS_DX11_FOUND FALSE)
endif()

# Find XeSS SDK (Vulkan): separate detection for Vulkan headers/libs
if(NOT XESS_VK_SDK_DIR OR NOT EXISTS "${XESS_VK_SDK_DIR}/inc/xess/xess_vk.h")
    set(XESS_VK_SDK_DIR "")
    foreach(_xess_vk_candidate
            "$ENV{XESS_VK_SDK_DIR}"
            "$ENV{XESS_SDK_DIR}"
            "${CMAKE_CURRENT_SOURCE_DIR}/../xess-main-SDK"
            "${CMAKE_CURRENT_SOURCE_DIR}/../XeSS_SDK_3.0.2")
        if(EXISTS "${_xess_vk_candidate}/inc/xess/xess_vk.h")
            set(XESS_VK_SDK_DIR "${_xess_vk_candidate}")
            break()
        endif()
    endforeach()
    set(XESS_VK_SDK_DIR "${XESS_VK_SDK_DIR}" CACHE PATH "Intel XeSS Vulkan SDK path")
endif()
if(EXISTS "${XESS_VK_SDK_DIR}/inc/xess/xess_vk.h")
    include_directories("${XESS_VK_SDK_DIR}/inc")
    message(STATUS "Found XeSS Vulkan SDK: ${XESS_VK_SDK_DIR}")
    set(XESS_VK_FOUND TRUE)
    add_compile_definitions(XESS_VK_AVAILABLE=1)
else()
    message(WARNING "XeSS Vulkan SDK not found at ${XESS_VK_SDK_DIR} - XeSS Vulkan support disabled")
    set(XESS_VK_FOUND FALSE)
endif()

# Find FidelityFX SDK 2.4.0: env var first, then SDK folders next to the repo
# SDK 2.4.0 uses unified API headers at Kits/FidelityFX/api/include, Kits/FidelityFX/upscalers/include, etc.
if(NOT FFX_SDK_DIR OR NOT EXISTS "${FFX_SDK_DIR}/Kits/FidelityFX/api/include/ffx_api.h")
    set(FFX_SDK_DIR "")
    foreach(_ffx_candidate
            "$ENV{FFX_SDK_DIR}"
            "${CMAKE_CURRENT_SOURCE_DIR}/../FidelityFX-SDK-2.4.0"
            "${CMAKE_CURRENT_SOURCE_DIR}/../FidelityFX-SDK-main")
        if(EXISTS "${_ffx_candidate}/Kits/FidelityFX/api/include/ffx_api.h")
            set(FFX_SDK_DIR "${_ffx_candidate}")
            break()
        endif()
    endforeach()
    set(FFX_SDK_DIR "${FFX_SDK_DIR}" CACHE PATH "AMD FidelityFX SDK 2.4.0 path")
endif()
if(EXISTS "${FFX_SDK_DIR}/Kits/FidelityFX/api/include/ffx_api.h")
    message(STATUS "Found FidelityFX SDK 2.4.0: ${FFX_SDK_DIR}")
    set(FFX_SDK_FOUND TRUE)
    add_compile_definitions(FFX_SDK_AVAILABLE=1)
else()
    message(WARNING "FidelityFX SDK 2.4.0 not found at ${FFX_SDK_DIR} - FSR 2/3 support will use fallback shaders")
    set(FFX_SDK_FOUND FALSE)
endif()

# Shader compilation - SPIR-V shaders are config-independent, go to common shaders dir
function(add_shader_spirv target shader_src)
    if(GLSLANG_VALIDATOR)
        get_filename_component(shader_name ${shader_src} NAME_WE)
        set(spirv_path ${CMAKE_CURRENT_BINARY_DIR}/bin/shaders/${shader_name}.spv)
        
        add_custom_command(
            OUTPUT ${spirv_path}
            COMMAND ${GLSLANG_VALIDATOR}
                -V ${shader_src}
                -o ${spirv_path}
                --target-env vulkan1.3
            COMMENT "Compiling shader ${shader_src} to SPIR-V"
            DEPENDS ${shader_src}
        )
        
        # Add SPIR-V file to target sources
        target_sources(${target} PRIVATE ${spirv_path})
        
        # Ensure shader is compiled before target
        add_dependencies(${target} ${shader_name}_spirv)
        add_custom_target(${shader_name}_spirv DEPENDS ${spirv_path})
    else()
        message(WARNING "glslangValidator not found, skipping shader compilation for ${target}")
    endif()
endfunction()

# Source files
set(VULKAN_LAYER_SOURCES
    src/vulkan_layer/jimmy_vulkan_layer.cpp
    src/vulkan_layer/jimmy_vulkan_layer.def
    src/vulkan_layer/vk_layer_hooks.cpp
)

# Manifest generator tool (standalone, not part of layer DLL)
set(MANIFEST_GENERATOR_SOURCES
    src/vulkan_layer/vk_layer_manifest.cpp
)

set(D3D11_HOOK_SOURCES
    src/d3d11_hook/d3d11_hook.cpp
    src/d3d11_hook/upscaling_dispatch_d3d11.cpp
)

set(COMMON_SOURCES
    src/common/ipc_named_pipe.cpp
    src/common/config_parser.cpp
    src/common/logging.cpp
)

# Vulkan Layer DLL
if(Vulkan_FOUND)
    # FidelityFX SDK 2.4.0 uses loader DLL (dynamic loading), no static library linking needed
    # We'll copy the loader + effect DLLs to the output directory at build time
    if(FFX_SDK_FOUND)
        set(FFX_SIGNEDBIN_DIR "${FFX_SDK_DIR}/Kits/FidelityFX/signedbin")
        if(EXISTS "${FFX_SIGNEDBIN_DIR}/amd_fidelityfx_loader_vk.dll"
            AND EXISTS "${FFX_SIGNEDBIN_DIR}/amd_fidelityfx_upscaler_vk.dll")
            set(FFX_DLLS_FOUND TRUE)
            message(STATUS "Found FidelityFX SDK 2.4.0 runtime DLLs: ${FFX_SIGNEDBIN_DIR}")
        else()
            message(WARNING "FidelityFX SDK 2.4.0 runtime DLLs not found in ${FFX_SIGNEDBIN_DIR}")
            set(FFX_DLLS_FOUND FALSE)
        endif()
    else()
        set(FFX_DLLS_FOUND FALSE)
    endif()

    # Find XeSS Vulkan libraries (unchanged)
    if(XESS_VK_FOUND)
        find_library(XESS_VK_LIBRARY xess_vk
            PATHS "${XESS_VK_SDK_DIR}/lib" "${XESS_VK_SDK_DIR}/build/lib" "${XESS_VK_SDK_DIR}/lib/x64"
            NO_DEFAULT_PATH
        )
        if(XESS_VK_LIBRARY)
            message(STATUS "Found XeSS Vulkan library: ${XESS_VK_LIBRARY}")
            set(XESS_VK_LIBS_FOUND TRUE)
        else()
            message(WARNING "XeSS Vulkan library not found - XeSS Vulkan support disabled")
            set(XESS_VK_LIBS_FOUND FALSE)
        endif()
    else()
        set(XESS_VK_LIBS_FOUND FALSE)
    endif()

    add_library(jimmy_vulkan_layer SHARED ${VULKAN_LAYER_SOURCES} ${COMMON_SOURCES})
    target_link_libraries(jimmy_vulkan_layer
        ${CMAKE_DL_LIBS}
        Vulkan::Vulkan
    )
    
    # FidelityFX SDK 2.4.0 unified API include directories
    if(FFX_SDK_FOUND)
        target_include_directories(jimmy_vulkan_layer PRIVATE
            "${FFX_SDK_DIR}/Kits/FidelityFX/api/include"
            "${FFX_SDK_DIR}/Kits/FidelityFX/api/include/vk"
            "${FFX_SDK_DIR}/Kits/FidelityFX/upscalers/include"
            "${FFX_SDK_DIR}/Kits/FidelityFX/framegeneration/include"
            "${FFX_SDK_DIR}/Kits/FidelityFX/framegeneration/include/vk"
        )
        message(STATUS "Added FidelityFX SDK 2.4.0 include directories")
    endif()
    
    # Link XeSS Vulkan libraries if available
    if(XESS_VK_LIBS_FOUND)
        target_link_libraries(jimmy_vulkan_layer
            ${XESS_VK_LIBRARY}
        )
        target_include_directories(jimmy_vulkan_layer PRIVATE "${XESS_VK_SDK_DIR}/inc")
        message(STATUS "Linked XeSS Vulkan SDK library to Vulkan layer")
    endif()
    
    # Copy FidelityFX SDK 2.4.0 runtime DLLs to output directory (dynamic loading)
    if(FFX_DLLS_FOUND)
        add_custom_command(
            TARGET jimmy_vulkan_layer POST_BUILD
            COMMAND ${CMAKE_COMMAND} -E copy_if_different
                "${FFX_SIGNEDBIN_DIR}/amd_fidelityfx_loader_vk.dll"
                $<TARGET_FILE_DIR:jimmy_vulkan_layer>/amd_fidelityfx_loader_vk.dll
            COMMAND ${CMAKE_COMMAND} -E copy_if_different
                "${FFX_SIGNEDBIN_DIR}/amd_fidelityfx_upscaler_vk.dll"
                $<TARGET_FILE_DIR:jimmy_vulkan_layer>/amd_fidelityfx_upscaler_vk.dll
            COMMAND ${CMAKE_COMMAND} -E copy_if_different
                "${FFX_SIGNEDBIN_DIR}/amd_fidelityfx_framegeneration_vk.dll"
                $<TARGET_FILE_DIR:jimmy_vulkan_layer>/amd_fidelityfx_framegeneration_vk.dll
            COMMENT "Copying FidelityFX SDK 2.4.0 Vulkan DLLs to output directory"
        )
        message(STATUS "Configured FidelityFX SDK 2.4.0 DLL copy to output directory")
    endif()
    
    set_target_properties(jimmy_vulkan_layer PROPERTIES
        OUTPUT_NAME "jimmy_vulkan_layer"
        SUFFIX ".dll"
        PREFIX ""
        LINKER_LANGUAGE CXX
        WINDOWS_EXPORT_ALL_SYMBOLS ON
    )
    
    # Compile shaders to SPIR-V (fallback when SDK not available)
    add_shader_spirv(jimmy_vulkan_layer ${CMAKE_CURRENT_SOURCE_DIR}/src/vulkan_layer/fsr_upscale.comp)
    add_shader_spirv(jimmy_vulkan_layer ${CMAKE_CURRENT_SOURCE_DIR}/src/vulkan_layer/fsr3_framegen.comp)
    add_shader_spirv(jimmy_vulkan_layer ${CMAKE_CURRENT_SOURCE_DIR}/src/vulkan_layer/xess_upscale.comp)
    
    # Generate layer manifest JSON with dynamic api_version
    configure_file(
        ${CMAKE_CURRENT_SOURCE_DIR}/layer_manifest.json.in
        ${CMAKE_CURRENT_BINARY_DIR}/bin/jimmy_vulkan_layer.json
        @ONLY
    )
    add_custom_target(vulkan_layer_manifest DEPENDS ${CMAKE_CURRENT_BINARY_DIR}/bin/jimmy_vulkan_layer.json)
    add_dependencies(jimmy_vulkan_layer vulkan_layer_manifest)

    # Manifest generator tool (standalone executable for manual manifest generation)
    add_executable(jimmy_manifest_generator ${MANIFEST_GENERATOR_SOURCES} ${COMMON_SOURCES})
    target_link_libraries(jimmy_manifest_generator PRIVATE ${CMAKE_DL_LIBS})
    set_target_properties(jimmy_manifest_generator PROPERTIES
        OUTPUT_NAME "jimmy_manifest_generator"
        SUFFIX ".exe"
        PREFIX ""
    )
endif()

# D3D11 Hook DLL
if(MINHOOK_ROOT)
    add_library(jimmy_d3d11_hook SHARED ${D3D11_HOOK_SOURCES} ${COMMON_SOURCES})
    target_link_libraries(jimmy_d3d11_hook
        minhook
        d3d11.lib
        dxgi.lib
    )
    
    # Add XeSS D3D11 support if available
    if(XESS_DX11_FOUND)
        target_include_directories(jimmy_d3d11_hook PRIVATE ${XESS_SDK_DIR}/inc)
        target_link_libraries(jimmy_d3d11_hook
            ${XESS_SDK_DIR}/lib/libxess_dx11.lib
        )
        # Copy XeSS D3D11 DLL to output directory
        add_custom_command(
            TARGET jimmy_d3d11_hook POST_BUILD
            COMMAND ${CMAKE_COMMAND} -E copy_if_different
                "${XESS_SDK_DIR}/bin/libxess_dx11.dll"
                $<TARGET_FILE_DIR:jimmy_d3d11_hook>/libxess_dx11.dll
            COMMENT "Copying libxess_dx11.dll to output directory"
        )
    endif()
    
    set_target_properties(jimmy_d3d11_hook PROPERTIES
        OUTPUT_NAME "jimmy_d3d11_hook"
        SUFFIX ".dll"
        PREFIX ""
    )
endif()

# Self test: config roundtrip (run: build/bin/jimmy_config_selftest.exe)
add_executable(jimmy_config_selftest tests/config_selftest.cpp src/common/config_parser.cpp)
target_link_libraries(jimmy_config_selftest PRIVATE ${CMAKE_DL_LIBS})

# Smoke test: D3D11 hook DLL laden + Hooks installieren (braucht jimmy_d3d11_hook.dll)
if(MINHOOK_ROOT)
    add_executable(jimmy_d3d11_hook_smoketest tests/d3d11_hook_smoketest.cpp)
    target_link_libraries(jimmy_d3d11_hook_smoketest PRIVATE d3d11.lib dxgi.lib)
    add_dependencies(jimmy_d3d11_hook_smoketest jimmy_d3d11_hook)
endif()

# Install targets
if(TARGET jimmy_vulkan_layer)
    install(TARGETS jimmy_vulkan_layer
        RUNTIME DESTINATION bin
    )
    install(FILES ${CMAKE_CURRENT_BINARY_DIR}/bin/jimmy_vulkan_layer.json
        DESTINATION bin
    )
endif()
if(TARGET jimmy_d3d11_hook)
    install(TARGETS jimmy_d3d11_hook
        RUNTIME DESTINATION bin
    )
endif()