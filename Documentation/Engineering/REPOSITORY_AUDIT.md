# REPOSITORY_AUDIT.md

> Required by `AGENT.md` §4.1 (repository and build audit) and §23.2 (workspace baseline).
> Audit date: **2026-12-27 (UTC)**. Workspace: `/home/user/workspace` (persistent).
> Evidence policy: every claim below cites the checkout path, command, or observed output. Nothing marked `EXISTS` is inferred from README text alone.

---

## 1. Cloud environment (verified)

| Item | Value |
|---|---|
| OS | Debian GNU/Linux 12 (bookworm), kernel 6.1.190+, x86_64 |
| CPU / RAM / Disk | 2 vCPU / 3.8 GiB RAM / 20 GiB free on `/` |
| Git | 2.39.5 (`git lfs` **absent**; no LFS pointers present in any checkout — verified via `git check-attr filter` = 0 hits) |
| Compilers | GCC/G++ 12.2.0; **MSVC absent**; **Clang absent**; CMake/Ninja absent (not yet needed — see §7 blockers) |
| .NET SDK | **10.0.405** installed at `/home/user/.dotnet` via `dot.net/v1/dotnet-install.sh` (needed by DuckSoup/plugins; `net10.0` per csproj files) |
| Other | Python 3.11.18, Node v22.23.5, OpenJDK 21 (not relevant to the four repos) |

## 2. Repository state (all cloned with full history; no submodules; no LFS)

| Repo | Remote | Branch @ commit | Files | Size | License (checkout text) |
|---|---|---|---|---|---|
| `ducksoup/` | https://github.com/ducksoup-sro/ducksoup.git | `main` @ `0919317d39cf3ebcd5fef087ed1338996a148e9d` | 956 | 5.3 MB | DBAD (`LICENSE.txt`) |
| `plugins/` | https://github.com/ducksoup-sro/plugins.git | `main` @ `c4fd1421cec368813f552788732e4be1f2f7fe3f` | 60 | 428 KB | inherits DuckSoup project docs (no separate LICENSE file — **flag for review**) |
| `sro_devkit/` | https://gitlab.com/florian0/sro_devkit.git | `devel` @ `3766fcfb85a02b03c653964bf698bfd7a7cbc6be` | 628 | 6.9 MB | DBAD (`LICENSE.txt`) |
| `vSRO-ServerAddon/` | https://github.com/JellyBitz/vSRO-ServerAddon.git | `master` @ `5474aa69f0d9812633e73c2be49fb0a71ae7ca52` | 69 | 656 KB | MIT (© 2021 Engels Quintero) |
| `research/OpenVSRO-native-intelligence/` | OpenVSRO `docs/native-intelligence` @ `47fe999f` (sparse) | — | 57 | 7.2 MB | **UNVERIFIED — reference only** |

Branch/tag fetch: all remotes fetched with `git fetch --all --tags`. Tags: ducksoup 4, vSRO-ServerAddon 6 (1.0.0.0–1.0.5.0), plugins 0, sro_devkit 0 (but ~28 feature/fix branches on GitLab). Working trees clean at audit time (`git status --porcelain` = 0 in all four).

**Commercial-redistribution note (AGENT.md §12):** DuckSoup + SRO_DevKit are DBAD ("don't be a dick" — includes clause 1b: no selling the unmodified original with no work done; clause 2: if you become rich through modifications/services, share the love). vSRO-ServerAddon is permissive MIT. **No commercial release before this legal review is completed** — recorded as an open gate, not a blocker for development work.

## 3. DuckSoup Core — build audit (BUILT ✓)

- Solution `DuckSoup.sln`: `DuckSoup` (exe), `API`, `Database`, `PacketLibrary`, `SilkroadSecurityAPI` — all `net10.0`, `LangVersion=latestmajor`, `Nullable=enable`, version `2.2.0-RELEASE`.
- Key deps: EF Core **10.0.0-preview** + SqlServer provider, `McMaster.NETCore.Plugins 2.0.0` (plugin loader), `NetCoreServer 8.0.7` (transport), `Quartz 3.14` (scheduler), `Watson 6.3.10` (webserver), `Serilog`, `JWT 11`, `Newtonsoft.Json 13`, `LanguageExt 4.4.9`.
- Baseline build (observed 2026-12-27): `dotnet build DuckSoup.sln -c Release` → **0 errors, 717 warnings**; exit 0. Warnings are mostly nullable (`CS86xx`), obsolete-API (`CS0618` on `ISession.Get*Security`), and **NU1902/NU1903: vulnerable transitive `System.Security.Cryptography.Pkcs 9.0.4`** (moderate + high advisories GHSA-2fmv-rv2c-59x7 / GHSA-846f-f764-76mx) — recorded as security follow-up.
- Runtime architecture (verified from source): `Program.cs` constructs `SettingsManager, DatabaseManager, SharedObjects, UserService, AuthService, PartyManager, ServerManager, WebserverManager, CommandManager, PluginManager, EventManager` and starts the command loop. Plugin contract `API/Plugin/IPlugin.cs`: `Name/Version/Author/ServerType`, `OnEnable()`, `OnServerStart(IAsyncServer)`, `RegisterCommands()`, `IDisposable`; commands grouped via `InternalPluginCommand` in `DuckSoup/Library/Plugins/PluginManager.cs`.
- **Version drift finding:** `plugins/*/*.csproj` reference **published NuGet** `DuckSoup.API 2.4.0-RELEASE`, `DuckSoup.Database 2.3.0-RELEASE`, `DuckSoup.PacketLibrary 2.2.2-RELEASE` — all newer than the core checkout (2.2.0). The plugins build against the NuGet feed, so local API changes require publishing or a local package override. Recorded as an integration constraint for any core extension work.
- README claims `.NET 10/C# 14` and Linux support; csproj confirms `net10.0` → README-consistent (`AGENT.md` §2.1 "actual checkout is authoritative" satisfied).

## 4. DuckSoup Plugins — build audit (BUILT ✓)

- 8 projects, all `net10.0`: AutoNotice, ClientlessLogin, DatabaseCommands, ExampleEvent, ExampleWebPlugin, IPLimit, ReplaceCaptcha, Web/WebAPI (WebApiPlugin).
- Baseline build (observed): `dotnet build plugins.sln -c Release` → **0 errors, 40 warnings**; exit 0.
- Reality check against AGENT.md §2.1 expectations: `AutoNotice` and `DatabaseCommands` are **empty stub classes** (e.g. `plugins/AutoNotice/AutoNotice.cs` = empty class) — `MISSING` implementations behind real projects; IPLimit is a real handler plugin (IP counting + disconnect on `SERVER_GATEWAY_LOGIN_RESPONSE`); ExampleWebPlugin/WebApiPlugin implement real web routes (`/api/v1/web/*` with auth, rate limiting, audit log, CORS in core DB per `Web/WebAPI/README.md`); ClientlessLogin implements a real clientless gateway/agent client; ExampleEvent implements the event lifecycle contract.

## 5. SRO_DevKit — audit (build BLOCKED in this environment)

- Framework layout: `source/libs/{JMX_Library/{BSLib,GFX/{GFX3DFunction,FM,GFXMainFrame},SROInterfaceLib},ClientNet,ClientLib,NavMesh,SimpleViewer,MathHelpers,TypeId}` + `source/DevKit_DLL` (incl. imgui tool windows + examples `IFflorian0`, `NIFKyuubi09`) + `source/support` + `source/tests`.
- Toolchain (verified from repo, not assumed): CMake ≥3.19 via `CMakePresets.json` (presets `default`, `no-imgui`); CPM downloads `dxsdk9b-minimal` (DirectX 9 headers/libs) and `imgui v1.67`; **CI (`.gitlab-ci.yml`) builds inside Docker with Wine + Visual Studio 2005** (`xvfb-run wine cmd /c helpers/ninja-build.cmd`); `cmake/DevKit.cmake` enforces static CRT (`/MD`→`/MT`) and reads MSVC env `INCLUDE`. Official getting-started docs target VS2005 explicitly.
- Code style: `.clang-format` (LLVM-based, checked in), `CONTRIBUTING.md`, `docs/code-style.md` present — must be honored before any DevKit edit (AGENT.md §11.2).
- `client-resources/` inventory (complete, 8 files): `feature/quickstart/CPSQuickStart.ini`; `feature/old_underbar/Media/interface/underbar/{ub_new_mainbar2.ddj, ub_window_02.ddj}` + `Media/res_ui/nifundermenubar.2dt`; `examples/nifkyuubi09/Media/res_ui/nifkyuubi09.2dt`; `examples/ifflorian0/Media/resinfo/{ifflorian0.txt, ginterface.txt}` + `server_dep/silkroad/textdata/textuisystem.txt`. Detailed §21 audit deliverables (`docs/audit/SRO_DEVKIT_*.md`) remain **pending** their dedicated deep pass.
- **Blocker (exact):** no Windows/MSVC/Wine/VS2005 toolchain in this Linux sandbox. Per repo docs the supported build is VS2005 ×86 targeting the original client binary; a MinGW/GCC build would violate the MSVC ABI compatibility requirement (AGENT.md §11.1 — do not fake compatibility). DevKit work continues source-level (class maps, resource workflow, style-compliant code) with build verification deferred to a compatible Windows environment.

## 6. vSRO-ServerAddon — audit (build BLOCKED in this environment)

- Three MSVC projects (`Win32` platform): `vSRO-GameServer`, `vSRO-ShardManager`, `vSRO-ClientPatch` (solution `vSRO-ServerAddon.sln`).
- Verified capabilities (from source): INI-configured memory patches (`InitPatchValues` — level caps, stall price limit, party/PK/penalty levels, job/guild/academy/alchemy params, CTF/BA event rewards, agent capacity, exploit fixes) via `AppManager::Initialize` (`vSRO-GameServer/AppManager.cpp`); **action queue** `SRO_VT_SHARD.dbo._ExeGameServer` polled by `DatabaseFetchThread` (README + `AppManager.h`); unique spawn/kill hooks (`OnUniqueSpawnMsg/OnUniqueKilledMsg`, `m_dbUniqueLog` → `SRO_VT_SHARDLOG`); ODBC via `Database/SQLConnection|SQLCommand`; ASM edition offsets documented in `README.CLIENT.md` (v1.188 addresses).
- **Blocker (exact):** MSVC/Windows required (vcxproj + x86 injection into SR_GameServer/SR_ShardManager via Stud_PE). No fake build performed.
- Security note: `_ExeGameServer` executes by char name + action id with arbitrary params; AGENT.md §2.1/§12 require auditing concurrency/idempotency and putting authorization in front of any panel-driven use.

## 7. Blockers register

| # | Blocker | Affected work | Class |
|---|---|---|---|
| B-1 | No Windows/MSVC/VS2005+Wine toolchain | SRO_DevKit, vSRO-ServerAddon builds | Environmental |
| B-2 | No live MSSQL Server / customer DBs (`SRO_VT_*`) | DB verification, migration testing | Environmental |
| B-3 | No original game client / server binaries (vSRO 1.188) | Runtime packet/client verification | Environmental |
| B-4 | Plugins consume newer published NuGet than core checkout | Local core API changes don't flow to plugins automatically | Technical/Process — PARTIALLY RESOLVED 2026-12-27: product modules (platform/src/*) restore DuckSoup.* 2.2.0-RELEASE from `platform/feed` (packed from the audited checkout); legacy plugins keep their historical pins untouched |
| B-5 | OpenVSRO archive license unverified | Any copy/redistribution from research archive | Legal |
| B-6 | DBAD license commercial-redistribution review pending | Release/packaging | Legal |
| B-7 | Vulnerable transitive dependency `System.Security.Cryptography.Pkcs 9.0.4` | DuckSoup security posture | Security |

## 8. Research inputs classification

- `research/OpenVSRO-native-intelligence/` — `REFERENCE_ONLY`; registered with full provenance in [`Documentation/Research/COMMERCIAL_FILTER_RESEARCH_SOURCES.md`](../Research/COMMERCIAL_FILTER_RESEARCH_SOURCES.md) §3.1. Used so far for: opcode cross-check (see `CLIENT_SERVER_PACKET_FLOW.md` §2) and reference DB schema (`DATABASE_AUDIT.md` §4). Never built, never copied into product code.

## 9. Next audit steps (tracked)

- [x] Deep SRO_DevKit §21 audit deliverables (`docs/audit/SRO_DEVKIT_*.md`, `docs/architecture/DEVKIT_INTEGRATION_STRATEGY.md`) — completed 2026-12-27 (7 documents, deepening pass included).
- [ ] Live-source verification pass of `_ExeGameServer` polling loop (thread, interval, transaction scope, error handling) in `AppManager.cpp` (partially read; to be completed with the §21/§4.2 passes).
- [ ] NuGet audit + fix for B-7.
- [x] B-4 package flow decided: product-owned local feed (`platform/feed`, nuget.config) for product modules; legacy plugin pins left as-is (documented drift).
- [ ] Staging environment for B-1/B-2/B-3 (Windows VM spec + MSSQL + client/server binaries) — request/identify inputs.

## 10. Gate re-verification (executed live, 2026-12-28)

The §16 stop-gate (audits + catalog + matrices complete before feature coding) was **re-verified by execution**, not by assertion. All commands and counts below were run in this environment on 2026-12-28:

| Gate item | Method | Result |
|---|---|---|
| Platform build/tests | `dotnet test platform/platform.slnx -c Release` | **74/74 PASS** (25 + 49) @ platform 88763d8 |
| DuckSoup core baseline | clean rebuild `DuckSoup.sln -c Release` | **0 errors / 717 warnings** (exact baseline match) |
| Plugins baseline | clean rebuild `plugins.sln -c Release` | **0 errors / 40 warnings** (exact baseline match) |
| Opcode collision audit | `audit/tools/opcode_crosscheck.py` | `DS=423 OV=461 matched=177 ds_only=246 ov_only=284` (matches recorded run) |
| Clone integrity | `git status --porcelain` ×5 | all clean @ pinned HEADs (0919317 / c4fd142 / 5474aa6 / 3766fcf / 88763d8) |
| §6 Feature Catalog | unique-ID count from table rows | **196 unique IDs** (13 domains) |
| §7 Matrices | `FEATURE_SIDE_DEPENDENCY_MATRIX.md` sections | main 23-dimension matrix + **all 8 companion matrices** present; stop gate SATISFIED (2026-12-27 baseline) |
| §15 artifacts | presence loop | **23/23 present** |
| Migration registry | `DATABASE_MIGRATIONS.md` + `platform/migrations/` | 0001 + rollback present (B-2: not executed) |
| Blockers | §6 of `AGENT_STATUS.md`, rows above | B-1…B-7 current; B-4 PARTIALLY RESOLVED; others unchanged |

**OpenVSRO handling (per directive "do not modify OpenVSRO")**: the archive at `research/OpenVSRO-native-intelligence/` received **zero writes** from this session. Finding recorded honestly: its sparse-clone `.git` directory is **absent** (git commands resolve to the parent workspace repo), so provenance is maintained by fingerprint, not git: **57 files**, `PROVENANCE.md` SHA-256 prefix `91df3f6011256eec`. The archive stays out of the GitHub export (`.gitignore` `/research/`, B-5). Re-establishing a verifiable git pin requires re-cloning (network) — flagged as a follow-up, not silently assumed.

