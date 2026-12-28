#include "ProductRegistration.h"

#include "KitoEventsWindow.h"

#include <BSLib/Debug.h>

// Registration sequence for product-owned client objects. The canonical upstream example
// is DevKit_DLL/src/DllMain.cpp: hooks first (Setup()), then RegisterObject for every new
// GFX-dyncreate class, then (guarded by CONFIG_* switches) OverrideObject for existing
// classes with a VERIFIED vtable address. Product rules (strategy §4):
//   - no OverrideObject without a line-verified address + filled FIXTURE on that class;
//   - no hook beyond the audited ones (guide icons 0x0065c6f0, packet-handler registry
//     0x0084c9bf) without a new audit entry;
//   - every registration must map to a catalog row with a real handler plan.

void RegisterProductInterfaces()
{
    BS_DEBUG("> " __FUNCTION__);

    // New product windows — dyncreate classes (AGENT.md §8 native UI, first-class):
    RegisterObject(&GFX_RUNTIME_CLASS(CIFKitoEvents));

    // TODO(CLIENT rows): Main Menu "Events" entry + extra/side icons are wired by extending
    // the guide-icon insertion point — CAlramGuideMgrWnd::CreateGuideIcon, hooked at
    // 0x0065c6f0 in DevKit_DLL/src/Util.cpp (placeHook(0x0065c6f0,
    // addr_from_this(&CAlramGuideMgrWnd::CreateGuideIcon))). The product DLL must either
    // reuse that hook chain or place its own — decision recorded in
    // PRODUCTDLL_REGISTRATION_NOTES.md §3 before any icon code lands.

    // TODO(SEC/NET rows): authenticated client→filter action packets use the packet-handler
    // registry at 0x0084c9bf (CNetProcessIn::RegisterPacketHandlers — line-verified,
    // SRO_DEVKIT_SOURCE_CODE_MAP §2.1). Opcode space MUST pass the collision check
    // (audit/tools/opcode_crosscheck.py) before any new opcode is composed.

    // NOTE: no OverrideObject registrations yet — product has no verified vtable address
    // for any client class it would override, and guessing is forbidden (§11.1).
}
