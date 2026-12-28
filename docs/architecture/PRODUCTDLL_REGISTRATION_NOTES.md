# PRODUCTDLL_REGISTRATION_NOTES.md

> Companion to the `source/ProductDLL/` skeleton (created 2026-12-28, commit-recorded in
> the workspace repo). Sources of truth: `docs/architecture/DEVKIT_INTEGRATION_STRATEGY.md`
> (§3 in-tree decision), `docs/audit/SRO_DEVKIT_*` (verified patterns), AGENT.md §8/§11/§21.
> Status: **source-level skeleton only — B-1 (no MSVC/VS2005+Wine toolchain) means this
> target has never been compiled or loaded. No build/load claim is made anywhere.**

## 1. What was added to `sro_devkit/` (devel @ 3766fcf)

| File | Purpose |
|---|---|
| `source/ProductDLL/CMakeLists.txt` | New target `KitoFilter_ProductDLL` (SHARED), links the same libs as `DevKit_DLL` (BSLib, SROInterfaceLIB, ClientLib, MathHelpers, support, winmm); dev-only ImGui sources behind `CONFIG_IMGUI` reserved |
| `source/ProductDLL/src/ProductDLL.cpp` | `DllMain` → `RegisterProductInterfaces()`; logs product version + 1.188 target |
| `source/ProductDLL/src/ProductRegistration.cpp/.h` | Registration sequence: `RegisterObject(&GFX_RUNTIME_CLASS(CIFKitoEvents))`; documented (not implemented) extension points for guide icons + packet handlers |
| `source/ProductDLL/src/KitoEventsWindow.h/.cpp` | First product window (`CIFKitoEvents : CIFMainFrame`) mirroring the example-verified `IFflorian0` pattern: `GFX_IMPLEMENT_DYNCREATE`, message map (`ONG_COMMAND`/`ONG_CREATE`/`ONG_VISIBLE_CHANGE`), `m_IRM.LoadFromFile` + `CreateInterfaceSection("Create", this)` |
| `source/ProductDLL/src/ProductAbiFixtures.h` | FIXTURE discipline started on a **product-owned** struct (`ProductActionHeader`, `static_assert` size 12). Client-class fixtures get filled from the audited layout when actually touched — never guessed (§11.1) |
| `source/ProductDLL/src/ProductVersion.h` | Version macros (`0.1.0-alpha1`), `1.188` target pin, contract-version stamps shared with Platform.Contracts |
| `source/CMakeLists.txt` | **One upstream line changed**: `add_subdirectory(ProductDLL)` appended — the only modification to an upstream file; the rest of the checkout is untouched |

Clone state after this work: `sro_devkit` is intentionally dirty (`M source/CMakeLists.txt`, `?? source/ProductDLL/`). Upstream stays the source of truth; nothing is pushed upstream (AGENT.md §7).

## 2. Interface registration sequence (as implemented / as planned)

1. **Now (implemented in skeleton)**: `DllMain(DLL_PROCESS_ATTACH)` → `RegisterProductInterfaces()` → `RegisterObject(&GFX_RUNTIME_CLASS(CIFKitoEvents))`. New GFX-dyncreate classes register exactly like `DevKit_DLL/src/DllMain.cpp` does for `CIFflorian0`/`CNIFKyuubi09`.
2. **Guide icons (planned; AGENT.md §8)**: extend the audited insertion point `CAlramGuideMgrWnd::CreateGuideIcon` — hooked by upstream at **0x0065c6f0** (`DevKit_DLL/src/Util.cpp`: `placeHook(0x0065c6f0, addr_from_this(&CAlramGuideMgrWnd::CreateGuideIcon))`). Product decision (reuse the chain vs place its own hook) must be recorded here **before** icon code lands. Icon visibility conditions and actions are product-owned; DevKit supplies the native surface only.
3. **Authenticated action packets (planned)**: packet-handler registry at **0x0084c9bf** (`CNetProcessIn::RegisterPacketHandlers`, line-verified in `SRO_DEVKIT_SOURCE_CODE_MAP.md` §2.1). Opcode composition per `CLIENT_SERVER_PACKET_FLOW.md` §2.4: client-originated `(id | 0x7000)` REQ / `(id | 0xB000)` ACK. Every new opcode passes `audit/tools/opcode_crosscheck.py` **before** composition.
4. **Overrides (not started)**: `OverrideObject<T, vtable>()` requires a line-verified vtable address **and** a filled FIXTURE (`ENSURE_SIZE`/`ENSURE_OFFSET`) on that class — upstream's `DllMain` shows the pattern with verified addresses (e.g. `CIFChatOptionBoard, 0x00eec128`); the product has none yet and guessing is forbidden. All overrides stay behind `CONFIG_*` switches when they come.

## 3. Resource pipeline (planned, strategy §5.3)

- Product resources live under `client-resources/product/<feature>/` following the verified example layout; the window code loads `resinfo\kito_events.txt`.
- Merge into a **copy** of Media.pk2 + ginterface/TextData merge — the original pk2 is never touched (AGENT.md §4.6/§12). PK2 tooling is selected/built when the first real window ships; until then there is nothing to merge.
- Visual states (normal/hover/pressed), DDJ icon assets and TextData entries are tracked per feature in `FEATURE_TO_CLIENT_RESOURCE_MATRIX.md` rows.

## 4. ABI/toolchain honesty (B-1)

- Canonical build commands exist (`SRO_DEVKIT_BUILD_AND_TOOLCHAIN.md` §2) but **cannot run here**: no cmake, no MSVC, no VS2005+Wine. The skeleton's CMake syntax mirrors `DevKit_DLL/CMakeLists.txt` line-for-line, but **no compiler has accepted it** — the first build happens on B-1 staging and will be reported with real output.
- `ProductActionHeader`'s `static_assert(sizeof == 12)` is compile-time-verifiable only on a real toolchain; it is a fixture, not a verified fact.
- Include sets mirror the audited examples (`IFMainFrame.h` chain + `BSLib/Debug.h` + `support/hook.h`); include resolution is verified at first build.
- Release gating: no client feature passes `IMPLEMENTED` until load-tested in the pinned client (strategy §4.5) — the client build hash goes into the release compatibility matrix at that point.

## 5. Contract alignment with Platform.Contracts

- `ProductVersion.h` stamps the contract families (`feature-registry-v1`, `panel-command-v1`, `audit-event-v1`) that `platform/src/Platform.Contracts/RegistryAndCommandContracts.cs` defines — wire formats and these stamps must move together (bump both sides on breaking changes).
- The client sends **authenticated action identifiers + validated arguments only** — never SQL (AGENT.md §8/§12); server-side authorization runs through `PanelAuthorization`/action pipeline with audit events (`AuditEvent`).

## 6. Licensing

- The skeleton inherits the DevKit tree's license regime (DBAD, `LICENSE.txt`); commercial-redistribution review remains open (blocker B-6). No new third-party dependencies were introduced by the skeleton.

## 7. Update log

- 2026-12-28: skeleton created (8 files + 1-line upstream CMake hook-up); registration sequence, hook addresses, resource plan and B-1 honesty recorded. No compile executed (B-1).
