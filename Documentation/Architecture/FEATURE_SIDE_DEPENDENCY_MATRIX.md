# FEATURE_SIDE_DEPENDENCY_MATRIX.md — dependency matrices (AGENT.md §7, stop gate)

> Baseline 2026-12-27. Companion to `Documentation/Features/FEATURE_CATALOG.md` (196 features). Cell legend (§7): `E` verified existing, `P` partial, `N` new work, `—` not required (reason in Notes), `?` unknown, `B` blocked. Every `E`/`P` carries a citation. Section numbers here are the 8 §7 matrices + the main coverage matrix.

## 1. Main Feature Dependency Matrix — infrastructure coverage (23 dimensions)

| # | Dimension | State | Evidence for E/P | Depends on | Consumer catalog IDs (representative) |
|---|---|---|---|---|---|
| 1 | DuckSoup Core | P | Builds 0 err/717 warn (dotnet 10.0.405, `REPOSITORY_AUDIT.md` §4); deps NetCoreServer 8.0.7/Quartz/JWT/Watson/McMaster.NETCore.Plugins verified | — | NET-001..005, SEC-001..010, DATA-004 |
| 2 | DuckSoup Plugins | P | Builds 0 err/40 warn; IPLimit/ReplaceCaptcha/ClientlessLogin/WebApiPlugin/ExampleEvent exist, AutoNotice/DatabaseCommands are stubs | D | SEC-006/013/018, EVT-017, PLAYER-018 |
| 3 | SRO_DevKit / native client | P | Source-level verified (`docs/audit/SRO_DEVKIT_FULL_REPOSITORY_AUDIT.md`); build BLOCKED B-1 | D | CLIENT-001..015, PLAYER-001..014 |
| 4 | GameServer Addon | P | Source verified (action queue `_ExeGameServer` 1/2/3, INI patches, MIT); build BLOCKED B-1 | — | ITEM-001/002, RULE-001/011/016, ADMIN-007 |
| 5 | ShardManager Addon | P | vcxproj present, audited (`REPOSITORY_AUDIT.md` §3); build blocked B-1 | — | ADMIN-014, AUTO-007 |
| 6 | Original game DB (read) | E | 270 VSRO188 read-side EF entities (`DuckContext`, `DATABASE_AUDIT.md` §2) | D | RULE-*, JOB-*, SOC-*, ADMIN-006 |
| 7 | Original game DB (write) | B | B-2 no MSSQL here; additive-migration policy enforced (`DATABASE_MIGRATIONS.md`) | 7 | AUTO-006, ITEM-001/002 |
| 8 | Product Filter DB | P | Migration 0001 DESIGNED + runner-tested 25/25 (`platform/` @ 974fd41); live execution blocked B-2 | 18 | ADMIN-001/002, RULE-007, DATA-006 |
| 9 | Stored procedures | N | None authored; vendor proc names (e.g. `vPLUS.*`) are behavior examples ONLY, never copied (§15.4 evidence) | 8 | AUTO-006, ITEM-* |
| 10 | Triggers | N | None authored; MaxiGuard "60+ SQL triggers" claim = behavior example only; schema proof gate | 8 | AUTO-006 |
| 11 | Packets | P | Codec E (SilkroadSecurityAPI; 423 opcodes cross-checked, 177 matched); new product opcodes N with collision-check rule (`CLIENT_SERVER_PACKET_FLOW.md` §2.4) | 1 | NET-013, PLAYER-002/012, CLIENT-002 |
| 12 | Native client UI | P | Both UI paths verified (traditional resinfo + NewInterface/2DT, `NATIVE_UI_WORKFLOW.md`); product windows N | 3 | PLAYER-001..014 |
| 13 | Media.pk2 | N | Merge tooling not yet selected/built; example layout verified in `CLIENT_RESOURCES_INVENTORY.md` | 12,14,15 | CLIENT-*, PLAYER-* |
| 14 | TextData | P | Example rows verified (`textuisystem.txt` UIIT_ format); product keys N | — | PLAYER-*, CLIENT-* |
| 15 | DDJ | P | Stock DDJ reuse verified in examples (`sys_button.ddj`, `int_window_`, `com_bg_tile_b.ddj`); new-art generation tooling N | — | CLIENT-001, PLAYER-* |
| 16 | Customer Management Panel | N | Not started; boundaries per AGENT.md §3.3/`CUSTOMER_AND_CENTRAL_PANEL_BOUNDARIES.md` (§15 artifact, to be authored) | 8,18 | ADMIN-*, SEC-* |
| 17 | Central Admin Panel | N | Not started; boundaries per AGENT.md §3.4 | 8,18 | ADMIN-016 |
| 18 | API/control contracts | P | `Platform.Contracts` contracts-v1 E (FeatureId regex, SettingDescriptor/Snapshot, ActionContract, ActivationMode, persistence snapshots, **CMP/CAP panel contracts @ 8e737c1** — suite 118/118) | — | all |
| 19 | SignalR/realtime transport | ? | Decision pending; Watson (HTTP) dep exists in DuckSoup; SignalR not yet referenced in any repo → justified separately when selected | 1,16,17 | ADMIN-005/012/014, SEC-020, NET-009 |
| 20 | Scheduler/automation | P | Quartz verified dep in DuckSoup; ExampleEvent plugin exists; schedule store N | 1,8 | EVT-001, AUTO-001/007 |
| 21 | Analytics/logging | P | `filter.AuditRecord`+2 indexes E (migration 0001); log pipeline N | 8 | DATA-004/005/006, ADMIN-010 |
| 22 | Permissions/audit | P | `ActionRequest` status machine 0–6 + idempotency E (migration 0001); RBAC model N | 8 | ADMIN-007/009/010, SEC-016 |
| 23 | Installer/updater | N | Not started; §15 artifacts `RELEASE_CHECKLIST.md`/`INSTALLER_UPDATER_ROLLBACK.md` are skeleton only | 1,3,16 | DIAG-006/007, NET-002/007 |
| 24 | Tests | P | platform 25/25 E; DuckSoup/plugins baseline builds E; feature-level tests N; VC80 STL tests exist upstream (not runnable here) | all | all |

## 2. Matrix 1 — Feature dependency graph (layered; arrows = "required by")

```
L0 platform base:  contracts-v1 (E) · MigrationFramework (E) · 0001 (DESIGNED)
      ↓
L1 shared infra:   NET-012 state machine · DATA-004 logging · DATA-006 audit · DIAG-001 health
                   AUTO-004 queue · RULE-019 scope engine · ADMIN-009 RBAC · ADMIN-010 audit UI
      ↓
L2 policy/filter:  SEC-001..005,007..010,015..020 · NET-004..008 · RULE-005..019 · JOB-011
      ↓
L3 domain engines: EVT-001 scheduler → EVT-002..018 · ITEM-001..004 delivery/idempotency
                   → ITEM-005..020 · SOC-009 fortress · DATA-001..010
      ↓
L4 client surfaces: NET-013 action channel → CLIENT-001/002 → PLAYER-001..014, CLIENT-003..015
      ↓
L5 panels/ops:     ADMIN-001..016 (CMP/CAP) ← NET-009 transport · DIAG-006/007 installer
      ↓
L6 release:        CLIENT-016 build hygiene → installer/updater → per-customer rollout
```
Hard dependencies called out in catalog rows: every `MP`/`CA`-marked row depends on L5; every `CL` row depends on B-1 resolution (build) and L4; every live-execution row on B-2/B-3 resolution.

## 3. Matrix 2 — Shared infrastructure matrix

| Infrastructure | State | Evidence | Consumed by |
|---|---|---|---|
| FeatureId validation + domains (contracts-v1) | E | `platform/src/Platform.Contracts/Contracts.cs` regex `^(SEC\|NET\|...) - \d{3,}$`; 13 prefixes = §15.13 | catalog, panels, all features |
| Setting pipeline (Saved/Effective/PendingActivation/LastApplyResult) | E (designed) | migration 0001 `filter.SettingValue`; `SettingSnapshot.IsEffective` contract; AGENT.md §10 | ADMIN-001/002/015, RULE-007 |
| ActionRequest lifecycle (Pending→Authorized→Executing→Succeeded/Failed/Rejected/DeadLettered) | E (designed) | migration 0001 status CHECK 0–6 + UNIQUE IdempotencyKey | ITEM-001/002, ADMIN-007/008, AUTO-004, DIAG-008 |
| Audit pipeline | E (designed) | `filter.AuditRecord` + 2 indexes | SEC-020, ADMIN-010, DATA-006, EVT-018 |
| Migration framework (fail-closed journal, SHA-256 checksums, rollback) | E | `platform/src/Platform.Database/{MigrationFramework,SqlServerMigrationExecutor}.cs`; 25/25 tests; B-2 for live run | 0001+, all DB work |
| Opcode registry + collision check | P | cross-check tool `audit/tools/opcode_crosscheck.py` + JSON; §2.4 composition rule | NET-013, PLAYER-002/012, CLIENT-002 |
| Region/scope resolver | N | VSRO188 world/region entities (read-side E) as source data | RULE-005/019, EVT-014, SEC-008 |
| Cooldown store | N | over SettingValue | RULE-007..009 |
| Scheduler | P | Quartz dep E; store N | EVT-001, AUTO-001/007/010 |
| Hook registry | N | verified hook targets where applicable (DevKit `Util.cpp`; ServerAddon actions) | AUTO-003, ITEM-020 |
| Policy/ban store | N | F tables planned | SEC-006/015 |
| Customer/license store | P | `filter.Customer`, `filter.LicenseRef` (SHA-256 hash only); **contract layer E @ platform 8e737c1**: `CustomerInstallation`, `LicenseEntitlement` state machine (Revoked/Expired terminal), `LicensePolicy.CheckUsable`, `LicenseKeyReference.FromKey` | ADMIN-016, SEC-017 |
| Realtime transport | ? | decision pending (NET-009) | ADMIN-005/012/014, SEC-020 |
| RBAC | P | JWT dep E in DuckSoup; **contract layer E @ platform 8e737c1**: `PanelPermission` (16 perms), `OperatorPrincipal`, `PanelAuthorization.Decide` (tenant isolation + session expiry, injectable clock; 44 tests) | ADMIN-009, SEC-016 |
| Config versioning/rollback | N | over SettingDefinition/Value | ADMIN-003 |
| Installer/updater | N | §15 Release skeletons | DIAG-006/007 |
| Test harness | P | xUnit 25/25 E; VSRO fixtures N | all |

## 4. Matrix 3 — Build/runtime dependency matrix

| Buildable unit | Toolchain | Deps | Status here | Output | Runtime activation |
|---|---|---|---|---|---|
| DuckSoup core (`DuckSoup.sln`) | dotnet 10.0.405 | NetCoreServer/Quartz/Watson/JWT/McMaster | E build 0 err/717 warn | service exe | FR (filter restart) |
| Plugins (`plugins.sln`) | dotnet 10.0.405 | NuGet DuckSoup.API 2.4.0-RELEASE | E build 0 err/40 warn; **B-4 drift vs core 2.2.0** | plugin DLLs | FR |
| platform (`platform.slnx` — **not `.sln`**) | dotnet 10.0.405 | none external | E build 0/0; **25/25 tests** | contracts+DB libs | DM |
| DevKit_DLL | VS2005 VC80 x86 /MT (Wine CI) | dxsdk9b-minimal v1 (SHA256-pinned), imgui v1.67 | **B blocked** (B-1) | injectable DLL | UPD |
| ServerAddon GS/SM/ClientPatch | MSVC Win32 vcxproj | — | **B blocked** (B-1) | GS/SM addons | GR/SM |
| CMP / CAP | — (new) | contracts-v1 | N | web apps | INF |
| Installer/updater | — (new) | — | N | installer | INF |

## 5. Matrix 4 — DevKit capability matrix (evidence: §21 audit docs)

| Capability | Mechanism (verified) | Evidence | State | Usable for |
|---|---|---|---|---|
| Traditional windows | CIFMainFrame+CIRMManager (`LoadFromFile`/`CreateInterfaceSection`/`GetResObj` thunk 0x008B51F0) | NATIVE_UI_WORKFLOW §Path A | E | PLAYER-001..014, CLIENT-002 |
| NewInterface/2DT windows | CNIFMainFrame + ONG_SRO_INTERFACE_PARSE (0x8065) + InstantiateDimensional (0x00469140); 2DT header embeds class name | NATIVE_UI_WORKFLOW §Path B | E mechanism / ? grammar | CLIENT-013, future NIF features |
| Message maps | GFX_MSGMAP chain, BSSig u10/u12/u16/u38, ONG_COMMAND | SOURCE_CODE_MAP §7 | E | all client features |
| DYNCREATE registration | RegisterObject → InstallRuntimeClasses → client 0x00B9C9C0 | FULL_REPOSITORY_AUDIT §2 | E | all new windows |
| Class override | OverrideObject<T, vtable> (6 verified addresses) | DllMain.cpp | E | presentation features |
| Side/guide icons | placeHook 0x0065c6f0 CreateGuideIcon | Util.cpp line-verified | E | CLIENT-001 (AGENT.md §8) |
| D3D9 pipeline hooks | vftableHook 0x00E0963C slots 17/26/20 | Util.cpp | E | overlays/presentation |
| Input/WndProc | replaceAddr 0x00831337+4 | Util.cpp | E | CLIENT-002+ |
| Client packet send | NEWMSG/SENDMSG + IsOpcodeSupported; mempool 0x00EECD98 | MsgStreamBuffer.h | E | NET-013 |
| Packet-handler interception | RegisterPacketHandlers 0x0084c9bf/0x00898656/0x008a4876 | SOURCE_CODE_MAP §2.1 | E | custom S2C data feeds |
| Autopotion timers | CGInterface vtable 0x00db95a4 slots 5/10 | Util.cpp | E | CLIENT-003 |
| Window position persistence | Save/LoadGWndsPostionData hooks | devel 2025-07 | E | CLIENT-015 |
| Old EXP underbar | CNIFUnderMenuBar + CONFIG_OLD_UNDERBAR + 2DT/DDJ | CLIENT_RESOURCES_INVENTORY | E | CLIENT-013 |
| Auto-login dev helper | QuickStart + Setting/CPSQuickStart.ini (disabled default) | QuickStart.h | E (dev) | DIAG-002 |
| Dev ImGui tools | 16 windows; CONFIG_IMGUI; exclusion rework dcc6d0a | imgui_windows | E (dev) | DIAG-002/003, CLIENT-016 |
| ABI fixtures | BEGIN_FIXTURE/ENSURE_SIZE/ENSURE_OFFSET/RUN_FIXTURE | AbiTest.h + class FIXTUREs | E | **mandatory for product classes** |
| Build | Wine+VS2005 CI; dxsdk9b-minimal; imgui 1.67 | BUILD_AND_TOOLCHAIN | B (B-1 here) | — |

## 6. Matrix 5 — Packet and message-flow matrix

| Opcode | DS class (matched) | DevKit name | Verified use | Feature consumers | New-work status |
|---|---|---|---|---|---|
| 0x7010/0xB010 | CLIENT_OPERATOR_COMMAND / SERVER_OnB010 | SR_SPECIAL_COMMAND_REQ/ACK | operator command path | ADMIN-007, PLAYER-012 | E (collision-free baseline) |
| 0x7025/0xB025 | CLIENT_CHAT_REQUEST / SERVER_CHAT_RESPONSE | SR_CHAT_REQ/ACK | chat | SEC-019, PLAYER-015/016 | E |
| 0x7034 | inventory op | — | inventory ops | ITEM-014/016, CLIENT-007 | E |
| 0x705A | teleport | — | teleport | RULE-010/011 | E |
| 0x7060 | party | — | party ops | SOC-001..004 | E |
| 0x7074 | item action | — | item actions | ITEM-* | E |
| 0x7081 | exchange | — | exchange | RULE-013, ITEM-005/019 | E |
| 0x70B1 | stall create | — | stalls | RULE-013, ITEM-005/006 | E |
| 0x7150 | alchemy | — | alchemy | ITEM-011/012 | E |
| 0x70EA | guide mask | — | guide visibility | CLIENT-001 | E |
| 0x2322 | IBUV | — | captcha | SEC-017/018 | E |
| NEW: action channel (id+args) | to be assigned per §2.4 rule (`0x7xxx` REQ + typed classes) | — | client→filter actions | NET-013, PLAYER-002/012, CLIENT-002 | N; collision check PENDING before assignment |
| NEW: schedule feed S2C | to be assigned | — | event schedule data | PLAYER-001/002 | N; same gate |

## 7. Matrix 6 — Database object dependency matrix

| Object | DB | State | Evidence | Consumers |
|---|---|---|---|---|
| `platform.__SchemaMigration` journal | F | E (designed) | migration 0001 + runner tests | all F work |
| `filter.FeatureDefinition/FeatureRuntimeState` | F | E (designed) | 0001 | ADMIN-001/002 |
| `filter.SettingDefinition/SettingValue` | F | E (designed) | 0001 | ADMIN-003/015, RULE-007 |
| `filter.AuditRecord` (+2 idx) | F | E (designed) | 0001 | DATA-006, ADMIN-010 |
| `filter.ActionRequest` | F | E (designed) | 0001 | ITEM-001/002, AUTO-004 |
| `filter.PluginMetadata/Customer/LicenseRef` | F | E (designed) | 0001 | ADMIN-016 |
| Ban/policy/schedule/cooldown/achievement stores | F | N | planned migrations (additive, rollback-paired) | SEC-015, EVT-001, RULE-007, PLAYER-006 |
| VSRO188 read-side entities (270) | G | E | DuckContext (`DATABASE_AUDIT.md` §2) | RULE/JOB/SOC/ADMIN read paths |
| `_ExeGameServer` action queue | G | E | ServerAddon (actions 1/2/3 verified) | ITEM-001/002, ADMIN-007 |
| Vendor SQL objects (`vPLUS.*`, `_RefEventRegister`, …) | G | — | **NOT_REQUIRED: vendor-owned names are behavior examples only; never created/copied** (AGENT.md §15.4 note) | — |
| Stored procedures / triggers (product) | G/F | N | gated by AUTO-006 proof (schema+tx semantics) | AUTO-006 |

## 8. Matrix 7 — Client UI/resource matrix (client-facing features only)

| Feature | Window/path | resinfo | ginterface/ps | DDJ | TextData | PK2 merge | Status |
|---|---|---|---|---|---|---|---|
| PLAYER-001/002 events | CIFEvents (traditional) | new `resinfo/ifdsevents.txt` | ID ≥1339 | stock reuse | UIIT_PAG/STT_DSEVENTS | yes | N |
| CLIENT-001 main menu/side icons | CreateGuideIcon hook | icon entries | entries | **3-state DDJ per icon (new art)** | tooltips | yes | N (DDJ tooling owed) |
| CLIENT-013 old underbar | CNIFUnderMenuBar | — (2DT) | — | `ub_new_mainbar2.ddj`/`ub_window_02.ddj` (E) | existing | yes | E example |
| PLAYER-003 PIN flow | dialogs | new | entry | stock | UIIT_* | yes | N |
| PLAYER-004 titles | title manager window | new | entry | stock | UIIT_* | yes | N |
| PLAYER-009 chest claim | chest window | new | entry | stock | UIIT_* | yes | N |
| PLAYER-010 rankings/DPS | data windows | new | entry | stock | UIIT_* | yes | N |
| PLAYER-015/016 chat enhancements | chat render hooks | — | — | DJ for emoji if used | UIIT_* | partial | N |
| CLIENT-011 login/loading | ps*.txt screens | ps entries | ps | new art (optional) | — | yes | N |
| Reference examples | CIFflorian0/CNIFKyuubi09 | `resinfo/ifflorian0.txt` E | E (ID 1338) | stock E | 2 rows E | E | E (examples) |

## 9. Matrix 8 — Customer/Central Panel screen-to-feature matrix

| Panel | Screen | Features served | Status |
|---|---|---|---|
| CMP | Dashboard / runtime truth | ADMIN-001, DIAG-001 | N |
| CMP | Security (bans, limits, review) | SEC-006/015/019/020 | N |
| CMP | Feature config (saved vs effective) | ADMIN-002/003/015 | N |
| CMP | Events (CRUD + live) | ADMIN-004, EVT-001..018 | N |
| CMP | Items/economy ops | ITEM-001..009, ADMIN-008 | N |
| CMP | Monitoring (sessions/health) | ADMIN-005/012, DIAG-005 | N |
| CMP | Audit & reports | ADMIN-010/011, DATA-007..010 | N |
| CAP | Customers & licenses | ADMIN-016 | N |
| CAP | Releases & rollout | DIAG-006/007, CLIENT-016 | N |
| CAP | Global audit | ADMIN-010/013 | N |
| Panels | Auth/RBAC shell | ADMIN-009 | N |

## 10. Consistency checks and gate statement

1. Every catalog row's required sides trace to a matrix row above; every matrix row cites evidence for E/P; `—` cells carry reasons (vendor SQL objects; pure-filter rows without client surface).
2. Blocked items are confined to: B-1 (client/GS builds), B-2 (live DB execution), B-3 (binaries), B-4 (NuGet drift), B-6 (DBAD redistribution review). No matrix cell is claimed working without evidence.
3. The 8 §7 matrices are all present: dependency graph (§2), shared infrastructure (§3), build/runtime (§4), DevKit capability (§5), packet/message-flow (§6), database object (§7), client UI/resource (§8), panel screen-to-feature (§9).
4. **Stop-gate status**: repository audits ✓; DB/packet/client/assets audits ✓; Feature Catalog ✓ (196 rows); matrices ✓; feasibility review = encoded in per-row gates; migration/rollback plan ✓ (`DATABASE_MIGRATIONS.md`); build/test plan ✓ (`BUILD_AND_TOOLCHAIN.md` §5, tracker). Feature coding may proceed on rows whose sides are unblocked (filter/plugins/platform/contracts); client/GS-live rows remain gated on B-1/B-2/B-3.
