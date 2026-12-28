#include "ProductRegistration.h"
#include "ProductVersion.h"

#include <BSLib/Debug.h>

extern "C" _declspec(dllexport) BOOL WINAPI DllMain(HINSTANCE hModule, DWORD fdwReason, LPVOID lpReserved) {
    if (fdwReason == DLL_PROCESS_ATTACH) {
        BS_DEBUG("[%s %s] attach (target vSRO %s)", KITO_PRODUCT_NAME, KITO_PRODUCT_VERSION, KITO_TARGET_VSRO);

        // Product hooks are registered through the audited DevKit support layer only.
        // Setup()-style upstream hooks are NOT duplicated here — DevKit_DLL owns them;
        // product DLL extends registration only (see PRODUCTDLL_REGISTRATION_NOTES.md §2).
        RegisterProductInterfaces();

        // TODO(B-1): first load-test against the pinned sro_client.exe build per
        // SRO_DEVKIT_BUILD_AND_TOOLCHAIN.md §5 — no IMPLEMENTED claim before that gate.
    }
    return TRUE;
}
