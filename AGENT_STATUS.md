# AGENT_STATUS.md — handoff for any AI agent continuing this project

> Purpose: read this first, then `AGENT.md` (the binding spec, 4,728 lines — read fully before implementing anything new).
> This file reflects state as of **2026-12-30** after platform milestones `fec698a`/`d0789a9`/`e8fc43b` (audit persistence + 0002; PanelCommandPipeline; registry seeding — suite 184/184), the plugins milestone (real AutoNotice + DatabaseCommands, 0 errors), the §15.15 vendor re-check completion, and the GitHub sync at root `5f3fda7`. Verify live state with the commands in §9 before trusting it.
> Living status table: `reports/IMPLEMENTATION_TRACKER.md` — update it with every milestone you land.

## 1. Mission (one paragraph)

Build a cohesive vSRO 1.188 **Commercial Silkroad Premium Filter Platform** from four foundation repos only: packet-filter runtime (DuckSoup) + plugin ecosystem (plugins) + GameServer/ShardManager integration (vSRO-ServerAddon) + native client UI (SRO_DevKit) + a product-owned Filter DB kept separate from SRO_VT_ACCOUNT/SRO_VT_SHARD/SRO_VT_LOG + per-customer Management Panel + Central Admin Panel + installer/update/diagnostics tooling + native main menu/extra icons/DDJ assets. Feature work is normalized in a 196-row catalog; the §7 stop gate is SATISFIED — implement features end-to-end on unblocked rows, honestly, never faking builds/tests/DB runs.

## 2. Hard rules (violations have already been explicitly rejected once)

1. The four repos are the only foundation; never substitute OpenVSRO or unrelated forks.
2. Full clones only; never push upstream; no credentials/secrets in logs or files.
3. Do not overwrite/delete existing user files; do not invent specs — AGENT.md is the source of truth.
4. Never fake builds/tests/DB executions. Document blockers; keep blocked components Windows-ready.
5. Preserve each repo's own coding style; never force modernization; verify offsets/ABI, never guess.
6. The client NEVER sends SQL. Actions = allowlisted action IDs + validated args, authorized server-side, audited.
7. Original game DB is read-side/additive only; migrations are versioned with rollback; Filter DB separate.
8. All work stays in this persistent workspace; commit milestones to local git branches.
9. OpenVSRO archive (`research/OpenVSRO-native-intelligence`) is reference-only (license unverified) — never build/copy from it; never cite it as EXISTS without re-verification.
10. Vendor SQL names (`vPLUS.*`, `_RefEventRegister`, `_UniqueMatchingAreas`) are behavior examples ONLY — never copy into game DB.

## 3. Environment

- Debian 12 bookworm; 2 vCPU; 3.8 GiB RAM; 20 GiB disk; git 2.39.5; python3 3.11.
- .NET SDK 10.0.405 at `/home/user/.dotnet` — **always `export PATH=/home/user/.dotnet:$PATH` first**. If missing: `curl https://dot.net/v1/dotnet-install.sh | bash -s -- --channel 10.0 --install-dir /home/user/.dotnet`.
- Absent (do NOT attempt to install): cmake, clang, ninja, msbuild, wine, git-lfs.

## 4. Repository state (verify with `git -C <path> log --oneline -1`)

| Path | Branch @ HEAD | Remote (provenance) | Notes |
|---|---|---|---|
| `workspace/ducksoup` | main @ 0919317 | https://github.com/ducksoup-sro/ducksoup.git | net10.0 filter core; 5 projects; v2.2.0-RELEASE; DBAD; baseline build 0 err / 717 warn |
| `workspace/plugins` | main @ c4fd142 | https://github.com/ducksoup-sro/plugins.git | IPLimit/ReplaceCaptcha/ClientlessLogin/WebApiPlugin/ExampleEvent real; AutoNotice + DatabaseCommands = empty stubs; pins legacy NuGet (2.4.0/2.3.0/2.2.2 = B-4 drift, intentionally untouched) |
| `workspace/vSRO-ServerAddon` | master @ 5474aa6 | https://github.com/JellyBitz/vSRO-ServerAddon.git | tags 1.0.0.0–1.0.5.0; GameServer/ShardManager/ClientPatch vcxproj (Win32); `_ExeGameServer` action queue (1=add item, 2=gold delta, 3=Hwan level); MIT |
| `workspace/sro_devkit` | devel @ 3766fcf **+ ProductDLL skeleton (intentionally dirty: `M source/CMakeLists.txt`, `?? source/ProductDLL/`)** | https://gitlab.com/florian0/sro_devkit.git | CMake+CPM (dxsdk9b-minimal, imgui v1.67); Wine+VS2005 CI; ~30 hard-coded 1.188 addresses (see `docs/audit/SRO_DEVKIT_FULL_REPOSITORY_AUDIT.md`) |
| `workspace/platform` | main @ **e8fc43b** (10 commits, clean) | git history local-only (NEVER push); working tree published inside KitoFilter | contracts + migration framework + Filter DB bridge + AUTO-011 + CMP/CAP panel contracts + registry/command/activation/audit contracts + audit persistence + migration 0002 + `PanelCommandPipeline` seam + registry seeding (`SaveRegistrySnapshotAsync`, mode-aware idempotent inserts); **184/184 tests** |
| `workspace/research/OpenVSRO-native-intelligence` | 47fe999f | sparse-cloned from github.com/meyoten24-dotcom/OpenVSRO | 56-file reference archive + `PROVENANCE.md`; B-5 |
| root workspace (this repo) | main @ **(see git log; > 993df1e + 3c016a3)** | `subscribe2tnen-cell/KitoFilter.git` — **PUSHED** (full project trees @ 3c016a3, 2026-12-28) | GitHub export now includes real project trees + vendored/ + Documentation/; no upstream histories, no OpenVSRO content (B-5) |

## 5. What is DONE (do not redo)

1. **AGENT.md read end-to-end** (all 4,728 lines). Gates honored.
2. **Audits**: `Documentation/Engineering/REPOSITORY_AUDIT.md` (blockers B-1…B-7), `Documentation/Database/DATABASE_AUDIT.md` (270 VSRO188 read-side EF entities; write-on-read `DatabaseHelper.GetSettingOrDefault`), `Documentation/Architecture/CLIENT_SERVER_PACKET_FLOW.md` (opcode cross-check + §2.4 client ID composition: `id | 0x7000 REQ / 0xB000 ACK`), `Documentation/Research/FEATURE_COVERAGE_GAP_ANALYSIS.md`.
3. **§21 SRO_DevKit audit**: 7 deliverables in `docs/audit/` + `docs/architecture/` (full audit, source map with line-verified patch table §2.1, client-resources inventory (8 files, all traced), native UI workflow (traditional + 2DT paths), build/toolchain (B-1 exact), integration strategy, feature↔resource matrix). Deepening pass: message-map internals (`SOURCE_CODE_MAP` §7), branch/history survey + risk signals (`FULL_REPOSITORY_AUDIT` §10).
4. **§6 Feature Catalog**: `Documentation/Features/FEATURE_CATALOG.md` — **196 features** (SEC 20 · NET 14 · RULE 20 · JOB 12 · SOC 12 · ITEM 20 · EVT 18 · PLAYER 18 · CLIENT 16 · ADMIN 16 · AUTO 12 · DATA 10 · DIAG 8), IDs verified unique, per-row evidence/sides/activation/tests; legal/proof gates encoded on rows ITEM-010, EVT-010/011 (gambling-like), SEC-014 (VM/proxy), ITEM-013 (custom scrolls), AUTO-006 (DB triggers).
5. **§7 Dependency Matrices**: `Documentation/Architecture/FEATURE_SIDE_DEPENDENCY_MATRIX.md` — 23-dimension coverage matrix + all 8 companion matrices with E/P/N/—/?/B + citations. **Stop gate: SATISFIED.**
6. **Vendor research**: `Documentation/Research/COMMERCIAL_FILTER_RESEARCH_SOURCES.md` — §3.2 re-check table: MaxiGuard/VSROPlus/vSroMax VENDOR_DOCUMENTED/CLAIM dated 2026-12-27; X9/SROFort/Umbrella/wFilter/Venom7x/2025-bundle/SROProt still `PENDING_RECHECK`.
7. **Milestone 1** (`platform` @ 974fd41): `Platform.Contracts` contracts-v1 (`ActivationMode` 12 values, `ComponentOwner`, `FeatureDomain`, `FeatureId` regex, `SettingDescriptor/SettingSnapshot`, `ActionContract`, `ActionRequestStatus`); `Platform.Database` fail-closed migration framework (GO-split + SHA-256 journal); migration `0001_initial_filter_db.sql` + rollback; registry `Documentation/Database/DATABASE_MIGRATIONS.md` (0001 = DESIGNED).
8. **Milestone 2** (`platform` @ 2ec616e): `src/Platform.DuckSoup/` — `FeatureModuleBase` (implements DuckSoup `IPlugin` exactly), `FeatureRegistry`, `SettingResolver` (truthful snapshot semantics), `ActionRequestTracker` (status machine, idempotency dedupe, retry→dead-letter), `PlatformModuleCommand`; `src/Modules/NoticeModule/` (AUTO-011/EVT-017 v1 — broadcast deferred, logged honestly); `feed/` + `nuget.config` local NuGet feed (DuckSoup.* 2.2.0-RELEASE packed from audited checkout → **B-4 resolved for product modules**); deploy instructions in `platform/README.md`.
9. **Milestone 3** (`platform` @ a6db36d): **Filter DB persistence bridge** — `IPersistence`/`PersistenceOutcome`/`ActionRequestSnapshot` in Platform.Contracts; `FilterDbPersistence` (Platform.Database, static parameterized SQL into `filter.FeatureDefinition/SettingDefinition/SettingValue/ActionRequest`; **compile-verified only until B-2**; pure SQL builders unit-tested with an injection-sentinel check); `SettingResolver`/`ActionRequestTracker` write-through sinks (failures logged, never hidden) with `WhenSavesCompleteAsync()` drain; `FeatureModuleBase.Persistence` (default `NullPersistence` → honest volatile-state logging). **NoticeModule v2** — REAL broadcast: `ISharedObjects.AgentSessions` + `session.SendNotice()` (`SERVER_CHAT_UPDATE`, ChatType.Notice), operator command `notice <text>` through authorize→execute; degraded mode fails honestly without host services. Suite: **67/67** (25 + 42).
10. **Milestone 4** (`platform` @ 88763d8): **AUTO-011 completed** — scheduled interval broadcast (`NoticeScheduler`: `PeriodicTimer` loop, interval/text re-read via providers every use, refuses `<=0` intervals honestly, tick failures logged without killing the loop; start on host-services, deterministic stop in `OnDisposing`) and gateway **login-screen notice injection** (`RegisterModuleHandler<SERVER_GATEWAY_NOTICE_RESPONSE>` — the proven server→client module-handler path used by core DataHandler and IPLimit; appends effective `NoticeText` + re-counts; no text = untouched passthrough). One broadcast dispatch (`DispatchBroadcastAsync`) now serves scheduler + NOTICE-SEND actions + operator command — tests caught the split-path bug before it shipped. Suite: **74/74** (25 + 49); NoticeModule nupkg → 0.1.0-alpha2.
11a. **Gate re-verification executed live 2026-12-28** (user-directed): all §16 stop-gate items re-run by execution — 74/74 tests, DuckSoup clean rebuild **0 err/717 warn** (exact baseline), plugins **0 err/40 warn**, opcode cross-check `DS=423 OV=461 matched=177 ds_only=246 ov_only=284`, catalog 196 unique IDs, 8 companion matrices + SATISFIED gate, §15 23/23, clones clean. **OpenVSRO finding**: archive untouched (57 files; PROVENANCE.md sha256 prefix `91df3f6011256eec`) but its sparse-clone `.git` is absent — provenance now by fingerprint; re-pin requires re-clone. Physical report: `Documentation/Engineering/REPOSITORY_AUDIT.md` §10.
11b. **Milestone 11** (`platform` @ e8fc43b): **registry seeding** — `FeatureDefinitionRegistryInsertSql` (IF-NOT-EXISTS, carries catalog feature-level `ActivationMode` + `EnabledByDefault`; setting-scope default-11 SQL untouched; Tier/Owner are not 0001 columns — not invented, additive-migration candidate), `BuildRegistryEntryParameters` (Domain from ID prefix, DIAG fallback), `SaveRegistrySnapshotAsync` (single transaction, honest Fail); 7 tests incl. **two B-2 boundary tests** proving registry + audit saves report `Succeeded=false` against an unreachable server (no fake success). Suite → **184/184** (4× stable).

11c. **Milestone 10** (`platform` @ d0789a9): **PanelCommandPipeline** — the §3.3/§12 composition seam: structural validation (`PanelCommandPolicy`, incl. clock skew) → injected RBAC authorization → `ActionRequest` ledger row written **before** handler execution (refuse-to-execute-unrecorded when persistence is unavailable or the pre-write fails) → handler → settlement (`Accepted`→`Succeeded`, `Rejected`→`Rejected`, `Failed`/throw→`Failed`+`DeadLetterReason`, `Duplicate`→original ledger row never overwritten) → `AuditEvent` persisted for every path including denials; lost audit writes surface in Notes **and** the result message (never silent). 11 tests → **177/177** (4× stable). `IPersistence` gained `SaveAuditEventAsync` (additive; NullPersistence honest Skip).

11d. **Milestone 9** (`platform` @ fec698a): **audit persistence + additive migration 0002** — `AuditActorType` (Operator/Plugin/System/GameServer/Client, mirrors 0001 varchar domain) added to `AuditEvent` (validated); `FilterDbSchema` versioned schema contract (filter-schema-v2) = single source of object/column names; `AuditEventInsertSql` + `BuildAuditEventParameters` (ActorType→varchar, Category/Outcome→byte, `Action` = ActionId ?? `Category/FeatureId` composite) + `SaveAuditEventAsync` (transactional, parameterized, honest `Fail`); `migrations/0002_add_audit_record_context.sql` + rollback — **ADDITIVE only** (6 columns + 2 indexes on `filter.AuditRecord`, defaults backfill existing rows; never touches `SRO_VT_ACCOUNT/SHARD/LOG`); `PersistenceContractTests` (9 tests): real-migration discovery incl. rollbacks, 0002 additivity + game-schema safety (statement text — comments may document the never-touch list), schema-contract drift guard, full parameter mapping, injection sentinel (`'; DROP TABLE` stays in parameters), `SettingActivationRecord`→snapshot→params pending-apply round-trip. Tests +9 → **166/166** (4× stable).

11e. **Plugins milestone** (`workspace/plugins` @ working tree, commit pending root sync): **AutoNotice + DatabaseCommands stubs replaced with real implementations** — AutoNotice: real `PeriodicTimer` broadcast loop to `ISharedObjects.AgentSessions` via `session.SendNotice` (SERVER_CHAT_UPDATE/Notice), settings persisted through the verified write-on-read `DatabaseHelper.GetSettingOrDefault` + own `GlobalSetting` rows (`AutoNotice.IntervalSeconds`/`AutoNotice.NoticeText`), `autonotice` console command (status/start/stop/text/interval; interval apply requires plugin reload — logged honestly, no silent hot-swap); DatabaseCommands: read-only admin console `dbsettings`/`dbservices`/`dbusers` over `Context.DuckSoup` only, `DbGuard` honest refusal when no DB configured, **secrets never read/displayed** (§12), LINQ-only (no raw SQL), `Take(≤100)` caps. Both carry `deploy/plugin.json` (`MainLibrary` + `AutoStart`) copied to bin root via `Link` metadata — same solution-target discovery, **no parallel loader, no discovery change**. Build: `dotnet build plugins.sln -c Release` = **0 errors / 40 warnings** (all pre-existing: CS8618/CS8602 in IPLimit+ClientlessLogin, NU1902/NU1903 = B-7; new code contributes zero). Compile-verified only — no DuckSoup host runtime here (B-3/B-1): live load-behavior untested. **License note:** `plugins/` has **no in-tree LICENSE file** (DUCKSOUP-LICENSE applies by convention) — flagged for B-6 review.

11f. **Milestone 7** (`platform` @ 6db6895): **versioned Feature Registry + Command/Idempotency/Activation-State/Audit contracts** — `RegistryAndCommandContracts.cs`: `ContractVersions` stamps; `IdempotencyKey` (`{prefix}-{yyyyMMddHHmmss}-{guid:N}` ≤128, format-validated — same shape as NoticeModule operator keys); `FeatureRegistryEntry`/`RegistrySnapshot.Create` (sorted, dedup, `Validate()` → decision); `PanelCommandRequest/Result/Status` + `PanelCommandPolicy.Validate` (structural; authorization stays in `PanelAuthorization`; 5-min clock-skew bound); `SettingActivationRecord` mirroring `filter.SettingValue` columns + `ActivationStatePolicy` (RequiredAction for all 12 §10 modes; `Apply` refuses non-pending; `MarkFailed` honest); `AuditEvent`/`AuditCategory`/`AuditOutcome` with `FromDecision`/`FromCommandResult`. Tests +39 → **157/157** (4× stable).
11g. **Milestone 8** (root repo, 2026-12-28): **SRO_DevKit ProductDLL skeleton** (handoff item 6) — `sro_devkit/source/ProductDLL/` (8 files: CMake target `KitoFilter_ProductDLL` mirroring DevKit_DLL linkage, DllMain→`RegisterProductInterfaces()`, `CIFKitoEvents` window per the example-verified IFflorian0 pattern, product-owned ABI fixture with `static_assert`, version/contract stamps) + 1-line upstream change (`add_subdirectory(ProductDLL)`); registration notes in `docs/architecture/PRODUCTDLL_REGISTRATION_NOTES.md` (hook points 0x0065c6f0 guide icons + 0x0084c9bf packet registry, resource pipeline plan, **B-1 stated plainly: never compiled, never loaded**). `.clang-format` is authority (UseTab: Never, width 4) — product code uses spaces even though upstream examples use tabs. `sro_devkit` clone now intentionally dirty.
12. **Push to GitHub executed 2026-12-27** (`platform` @ 8e737c1): **CMP/CAP boundary contracts** (handoff item 5; ADMIN-009 + ADMIN-016) — `PanelContracts.cs`: `PanelPermission` (9 CMP + 7 CAP), `OperatorPrincipal`, `PanelAuthorization.Decide` (one policy path for panels AND backends: principal→session→permission→tenant isolation; both isolation directions enforced; injectable clock), `LicenseEntitlement` state machine (Revoked/Expired terminal, time-based expiry), `LicensePolicy`, `LicenseKeyReference` (SHA-256 only, raw key never retained). Tests +44 → **118/118** (3× stable). Panel frontends remain RESEARCH.
12. **Push to GitHub executed 2026-12-27** (superseded by 12b below): root repo `main @ 993df1e` pushed to `subscribe2tnen-cell/KitoFilter.git` (branch created, ls-remote verified `993df1e`). User-pasted fine-grained PAT used via temporary credentials file — **file deleted + helper unset after push; user must revoke the token (it remains in the chat transcript)**. Note: any commit made after 993df1e (e.g. this status sync) is local-only until a future push with fresh credentials.
12b. **Full project trees uploaded 2026-12-28 (user-directed)**: content commit `3c016a3` adds the five working trees at their real paths (`ducksoup/` @ 0919317, `plugins/` @ c4fd142, `vSRO-ServerAddon/` @ 5474aa6, `sro_devkit/` @ 3766fcf, `platform/` @ 88763d8) — tracked-file snapshots only (no `.git` histories, bin/obj/.vs/TestResults excluded, ~1,767 files / ~130k lines added); vendored/platform refreshed 2ec616e→88763d8. `.gitignore` policy change: five dirs un-excluded; `/research/` STILL excluded (B-5). Local clones untouched (verified 0-dirty + HEADs after re-attach). Licensing published as-is: DBAD ×2, MIT ×1, plugins no-license flagged. Platform git history remains local-only (never pushed).
13. **Milestone 5** (root repo @ 8035b9f): **all 16 missing §15 artifacts written** — Documentation tree complete: `Research/COMMERCIAL_FILTER_FEATURE_COMPARISON.md` (product×family matrix, §15.1 confidence labels, PENDING_RECHECK queue explicit); `Architecture/{PRODUCT_ARCHITECTURE, NATIVE_CLIENT_UI_ARCHITECTURE, WEB_INTERFACE_INTEGRATION (RESEARCH — §9 investigation grep-evidenced as not started), RUNTIME_CONFIGURATION_ACTIVATION (enum 0–11 + migration-0001 columns + implemented resolver semantics), CUSTOMER_AND_CENTRAL_PANEL_BOUNDARIES}`; `Engineering/{CODING_STANDARDS, REPOSITORY_STYLE_AUDIT (style files probed live per repo), SILKROAD_NATIVE_COMPATIBILITY_RULES, SRO_DEVKIT_EXTENSION_RULES, DUCKSOUP_EXTENSION_RULES (verified paths/symbols), DUCKSOUP_PLUGIN_DEVELOPMENT_RULES, SERVER_ADDON_DEVELOPMENT_RULES}`; `Testing/TEST_PLAN.md` (74/74 evidence + §14 taxonomy table); `Release/{RELEASE_CHECKLIST (blocker-gated preconditions), INSTALLER_UPDATER_ROLLBACK (normative NOT-IMPLEMENTED list)}`. Every doc cites exact paths/symbols/SQL/packet IDs/commits; no invented evidence.
11. **Opcode cross-check**: `audit/tools/opcode_crosscheck.py` → `audit/opcode_crosscheck_2026-12-27.json` (DuckSoup 423 / catalog 461 / matched 177). Run it before assigning ANY new opcode.

## 6. Blockers (documented — do NOT retry in this sandbox)

| ID | Blocker | Consequence |
|---|---|---|
| B-1 | No MSVC / Wine+VS2005 | DevKit_DLL and ServerAddon cannot compile here; source-level work only; repro plan in `docs/audit/SRO_DEVKIT_BUILD_AND_TOOLCHAIN.md` §5 |
| B-2 | No MSSQL / customer DBs | Migration 0001 not executed; DuckSoup core won't start (plugin live-load unverifiable); Filter DB persistence bridge design-only |
| B-3 | No client/server binaries | No runtime packet/ABI verification, no client UI E2E |
| B-4 | PARTIAL | Product modules on local feed (fixed); legacy plugins keep historical pins |
| B-5 | OpenVSRO license unverified | Reference-only archive |
| B-6 | DBAD commercial-redistribution review (ducksoup, sro_devkit) | Legal gate before shipping |
| B-7 | Vulnerable transitive `System.Security.Cryptography.Pkcs` 9.0.4 | NU1902/NU1903 warnings during restore are EXPECTED — not build errors |

## 7. Next unblocked steps (prioritized — pick top-down)

1. ~~Filter DB persistence bridge~~ **DONE** (Milestone 3, `a6db36d`): `IPersistence` seam live; inject `FilterDbPersistence` on the staging host when B-2 clears — no code change expected beyond construction.
2. ~~NoticeModule broadcast~~ **DONE** (Milestones 3+4): in-game broadcast via `SendNotice`, scheduler broadcast (`NoticeIntervalSeconds`), gateway login-screen injection (0xA104 passthrough), operator command — AUTO-011 is code-complete at the filter layer; live-client verification waits for B-3. Note: gateway injection only fires when an upstream gateway emits `SERVER_GATEWAY_NOTICE_RESPONSE` (proxy mode); in a pure fake-server setup nothing triggers it — verify at staging.
3. ~~The 16 remaining §15 documents~~ **DONE** (Milestone 5, 2026-12-27): all 23 §15 artifacts present and verified (presence-loop check passed). Remaining doc upkeep: 7 `PENDING_RECHECK` vendor rows (RESEARCH_SOURCES §3.2), §15.3-I full settings enumeration, WEB_INTERFACE_INTEGRATION §4 investigation (needs B-2/B-3 inputs).
4. **Vendor re-checks** for the 7 remaining products (§15.15; web_search + dated rows into `COMMERCIAL_FILTER_RESEARCH_SOURCES.md` §3.2).
5. ~~CMP/CAP API contract design~~ **DONE** (Milestone 6, `8e737c1`): RBAC + tenant-isolation + license contracts live with 44 tests. Remaining: wire `PanelAuthorization` into the WebApiPlugin backend when panels begin; persisted `filter.Customer`/license rows need B-2.
6. ~~DevKit ProductDLL skeleton~~ **DONE** (Milestone 8, `docs/architecture/PRODUCTDLL_REGISTRATION_NOTES.md`): source-level only — first build/load on B-1 staging; client-class ABI fixtures get filled when features actually touch those classes.
7. **Real implementations for the two plugin stubs** (`plugins/AutoNotice`, `plugins/DatabaseCommands` — currently empty) following the IPLimit reference style.

## 8. Gotchas (learned the hard way — trust these)

- .NET 10 solutions here are **`platform.slnx`** (XML format). Building "platform.sln" fails MSB1009. Always `dotnet test platform.slnx -c Release`.
- **Workspace has both `Documentation/` and an empty stray lowercase `documentation/` dir.** The real §15 tree is `Documentation/` (capital D). Ignore/never populate `documentation/`; do not "clean it up" without asking — user files are protected.
- Workspace also has a `docs/` tree (lowercase) for §21 DevKit deliverables — distinct from `Documentation/` (§15). Both are intentional.
- `build/` is an empty scratch dir (build logs were never persisted there).
- `Platform.Contracts.ActivationMode` members are **SCREAMING_CASE** (`IMMEDIATE`, `FILTER_RESTART`, `NEXT_LOGIN`, …).
- DuckSoup's `ServerType` enum lives in namespace **`API`** (`API/Globals.cs`), not `API.Server`.
- DuckSoup plugin API facts: `IPlugin` = Name/Version/Author/ServerType + `OnEnable()/OnServerStart(IAsyncServer)/RegisterCommands()/IDisposable`; plugins load from `plugins/<Name>/plugin.json` (`{"MainLibrary": "...", "AutoStart": true}`); typed packet hooks via `IServerManager.RegisterModuleHandler<T>(ServerType, Func<T,ISession,Task<Packet>>)`; commands dispatch on `args[0]` with `ExecuteHelpCommand()` fallback; core output style is Serilog `Log.Information`.
- `get_process_output` `wait_timeout` max is 180 (600 rejected). Use `wait_for: "log"` + `wait_pattern` for dev servers.
- bash stdout truncates ~15KB per call — read big files with `read_file` or `sed` ranges; **verify file copies with `ls`** (one `cp` silently failed once).
- `audit/opcode_crosscheck_2026-12-27.json` + `research/.../inventory/opcodes_gm_smc.json`: `enum_opcodes` is a dict keyed `"0X%04X"` hex strings (not a list).
- DuckSoup facts for feature modules: `ISession` lives in **`PacketLibrary.Handler`**; send notices via `API.Extensions.SessionExtension.SendNotice(this ISession, string)` (→ `SERVER_CHAT_UPDATE.of(ChatType.Notice, …)`); enumerate sessions via `ISharedObjects.{Download,Gateway,Agent}Sessions` (`ServiceFactory.Load<ISharedObjects>`); typed packets: `SERVER_GATEWAY_NOTICE_RESPONSE` = 0xA104, `CLIENT_GATEWAY_NOTICE_REQUEST` = 0x6104.
- **`ProjectReference` compiles against the ref assembly, and ref assemblies strip `internal` members** — a test calling an internal static helper via a ProjectReference gets CS0117 even though the implementation is right there (cost half an hour). Make such helpers `public` or disable ref-assembly production for that project.
- `PacketLibrary` static factories can return the base type: `SERVER_GATEWAY_NOTICE_RESPONSE.of(Notice)` returns `Packet`, not the concrete class — construct directly or cast.
- Fire-and-forget write-through saves complete in **nondeterministic order** — never assert "last element" ordering in tests; use predicates (`fake.Actions[^1]` cost an hour).
- `Assert.Contains(expectedSubstring, actualString)` — argument order matters; reversed order silently asserts nonsense.
- Internal test hooks need `[assembly: InternalsVisibleTo("Platform.DuckSoup.Tests")]` (src/Platform.DuckSoup/AssemblyInfo.cs).
- GitHub push auth: fine-grained PAT pasted in chat (2026-12-27) → temp `/home/user/.git-credentials` → `credential.helper store` → push → **file deleted + helper unset**. Tokens in chat transcripts must be revoked by the user; never store tokens in workspace files.
- Git identity: commit with `git -c user.name="platform-agent" -c user.email="agent@localhost" commit ...` (matches existing platform history).
- Expect NU1902/NU1903 restore warnings (B-7) — harmless, tracked.
- Statuses/honesty: feature statuses only move RESEARCH→DESIGNED→READY→IN_PROGRESS→IMPLEMENTED→TESTED with real evidence per side (§15.16: a visible control alone is not completion).

## 9. Verification commands (run before trusting §4/§5)

```bash
export PATH=/home/user/.dotnet:$PATH
cd /home/user/workspace/platform && dotnet test platform.slnx -c Release   # expect: 135/135 + 49/49 = 184/184 passed
git -C /home/user/workspace/platform log --oneline -3                      # expect: e8fc43b, d0789a9, fec698a
git -C /home/user/workspace/ducksoup status --short                        # expect: clean (all clones clean EXCEPT sro_devkit: ProductDLL skeleton by design)
cd /home/user/workspace/ducksoup && dotnet build DuckSoup.sln -c Release   # expect: 0 errors (717 warnings is the recorded baseline)
python3 /home/user/workspace/audit/tools/opcode_crosscheck.py              # standalone; prints one-line summary "DS=423 OV=461 matched=177 ds_only=246 ov_only=284" (JSON only via --json OUT)
```

## 10. Key file map

| Path | What it is |
|---|---|
| `AGENT.md` | Binding spec (4,728 lines) — read fully before new work |
| `reports/IMPLEMENTATION_TRACKER.md` | Living status table — update every milestone |
| `Documentation/Features/FEATURE_CATALOG.md` | 196-feature catalog (§6 deliverable) |
| `Documentation/Architecture/FEATURE_SIDE_DEPENDENCY_MATRIX.md` | Matrices (§7 deliverable) + stop-gate statement |
| `Documentation/Research/COMMERCIAL_FILTER_RESEARCH_SOURCES.md` | Vendor register + re-check table §3.2 |
| `Documentation/Engineering/REPOSITORY_AUDIT.md` | Blockers B-1…B-7 with evidence |
| `Documentation/Database/{DATABASE_AUDIT,DATABASE_MIGRATIONS}.md` | DB landscape; migration registry (0001 = DESIGNED) |
| `docs/audit/SRO_DEVKIT_*.md`, `docs/architecture/{DEVKIT_INTEGRATION_STRATEGY,FEATURE_TO_CLIENT_RESOURCE_MATRIX}.md` | §21 deliverables |
| `platform/src/Platform.Contracts/Contracts.cs` | contracts-v1 (single source of feature/action/setting types) |
| `platform/src/Platform.DuckSoup/` | plugin-lifecycle wiring (FeatureModuleBase et al.) |
| `platform/src/Modules/NoticeModule/` | first product feature module + `deploy/plugin.json` |
| `platform/feed/` + `platform/nuget.config` | local NuGet feed (2.2.0-RELEASE + contracts 0.1.0-alpha1) |
| `platform/migrations/0001_initial_filter_db.sql` (+ `.rollback.sql`) | Filter DB schema (DESIGNED, not executed) |
| `audit/tools/opcode_crosscheck.py` + `audit/opcode_crosscheck_2026-12-27.json` | reproducible opcode audit |
| `Documentation/Architecture/CLIENT_SERVER_PACKET_FLOW.md` §2.4 | client opcode composition + new-packet rules |
