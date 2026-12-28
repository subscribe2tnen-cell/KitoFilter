# KitoFilter ProductDLL — product-owned client integration target.
# Mirrors source/DevKit_DLL/CMakeLists.txt (same libs, SHARED, in-tree per
# docs/architecture/DEVKIT_INTEGRATION_STRATEGY.md §3 decision).
# STATUS: source-level skeleton (2026-12-28). B-1: no MSVC/VS2005+Wine toolchain in the
# audit environment — this target has NEVER been compiled. Do not claim a build.

add_library(KitoFilter_ProductDLL SHARED)
target_sources(KitoFilter_ProductDLL PRIVATE
        src/ProductDLL.cpp
        src/ProductRegistration.cpp
        src/KitoEventsWindow.cpp
)

target_link_libraries(KitoFilter_ProductDLL
        BSLib
        SROInterfaceLIB
        ClientLib
        MathHelpers
        support
        winmm
)

# Dev-only tooling follows the DevKit_DLL pattern when product debug windows appear:
# if (CONFIG_IMGUI)
#     target_sources(KitoFilter_ProductDLL PRIVATE src/imgui_windows/ProductInspector.cpp)
# endif ()
