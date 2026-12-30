# COMMERCIAL_FILTER_RESEARCH_SOURCES.md

> Required by `AGENT.md` §15 (research deliverables) and §4.7 (commercial feature research audit).
> Purpose: register every research source, what exactly was obtained from it, retrieval date, and confidence.
> **Rules carried over from `AGENT.md`:** research sources are *not* development sources; the four foundation repositories (§2) are the only implementation base. Never copy proprietary code/assets. Confidence labels are mandatory; `UNKNOWN` where no evidence exists.

Maintained by: platform workspace audit (`/home/user/workspace`).
Last updated: **2026-12-27 (UTC)**.

---

## 1. Evidence confidence taxonomy

| Label | Meaning |
|---|---|
| `SOURCE_EXTRACTED` | Data extracted from actual source code of the named repository by a documented tool/audit; verified against the checkout at the recorded commit. |
| `VENDOR_DOCUMENTED` | Listed in an official vendor feature page/product documentation (per AGENT.md §15.1). |
| `VENDOR_CLAIM` | Vendor statement in its own sales/announcement material; not independently demonstrated. |
| `COMMUNITY_LISTING` | Third-party marketplace/sale post claim; unverified. |
| `HISTORICAL` | Old or retired listing; feature discovery only, no current-availability proof. |
| `SECURITY_SERVICE` | External/hosted infrastructure capability, not a native gameplay feature. |
| `REFERENCE_DERIVED` | Derived from a *different* codebase (e.g. OpenVSRO) describing the same vSRO protocol/version; must be re-verified against our foundation repos and real target binaries before any `EXISTS` claim. |
| `PENDING_RECHECK` | Source listed by AGENT.md §15.18 but not yet re-opened/verified in this session (§15.15 gate). |
| `UNVERIFIED` | Insufficient evidence. |

---

## 2. Development foundation (not research sources — listed for separation)

Per `AGENT.md` §2 these four repositories are the implementation base. Their audit lives in
[`Documentation/Engineering/REPOSITORY_AUDIT.md`](../Engineering/REPOSITORY_AUDIT.md).

| Repo | Remote | Checkout (2026-12-27) |
|---|---|---|
| DuckSoup Core | https://github.com/ducksoup-sro/ducksoup.git | `main` @ `0919317d39cf3ebcd5fef087ed1338996a148e9d` |
| DuckSoup Plugins | https://github.com/ducksoup-sro/plugins.git | `main` @ `c4fd1421cec368813f552788732e4be1f2f7fe3f` |
| SRO_DevKit | https://gitlab.com/florian0/sro_devkit.git | `devel` @ `3766fcfb85a02b03c653964bf698bfd7a7cbc6be` |
| vSRO-ServerAddon | https://github.com/JellyBitz/vSRO-ServerAddon.git | `master` @ `5474aa69f0d9812633e73c2be49fb0a71ae7ca52` |

OpenVSRO is **not** in this list. Anything from OpenVSRO is research input only (§3.1).

---

## 3. Source register

### 3.1 OpenVSRO `docs/native-intelligence` reference archive — *registered 2026-12-27*

| Field | Value |
|---|---|
| Source URL | https://github.com/meyoten24-dotcom/OpenVSRO/tree/master/docs/native-intelligence |
| Retrieved commit | `47fe999f7e005a5ecfa2508ed51416668094a131` (branch `master`) |
| Retrieval date | 2026-12-27 (UTC) |
| Retrieval method | `git clone --depth 1 --filter=blob:none --sparse` + `git sparse-checkout set docs/native-intelligence` |
| Local copy | `/home/user/workspace/research/OpenVSRO-native-intelligence/` (57 files incl. `PROVENANCE.md`) |
| License status | **UNVERIFIED** — sparse checkout excluded repo-root `LICENSE`; treated as view-only reference until reviewed |
| Classification | `REFERENCE_ONLY` (AGENT.md §2: OpenVSRO must not be used as the product foundation) |
| Confidence of its content | `SOURCE_EXTRACTED` *for the OpenVSRO codebase itself*; `REFERENCE_DERIVED` when applied to our vSRO 1.188 target |

**What was obtained (exact inventory):**

1. **`13-PACKET-CATALOG.md` + `inventory/opcodes_gm_smc.json`** — 461 named opcodes extracted from OpenVSRO client/server source, each with symbol name(s), source file(s), and semantics notes. Includes gameplay-relevant symbols used in our cross-check (e.g. `0x7034 OPCODE_ITEM_OPERATION`, `0x70B1 OPCODE_STALL_OPEN`, `0x7081 OPCODE_EXCHANGE_REQUEST`, `0x7150 OPCODE_REINFORCE`, `0x705A OPCODE_TELEPORT`, `0x7060 OPCODE_PARTY_CREATE`, `0x70EA OPCODE_GUIDE_SHOWN_MASK`, `0x7074 OPCODE_ITEM_ACTION`).
2. **`09-DATABASE-OBJECT-CATALOG.md`** — source-verified DB object totals for the vSRO server family: 9 certification tables (`Module`, `Content`, `Division`, `Farm`, `FarmContent`, `Shard`, `ServerMachine`, `ServerBody`, `ServerCord`), 114 shard reference tables (`_Ref*` extracted via `RefRecords.cpp`), 59 instance tables, 122 stored procedures, 59 direct-queried tables.
3. **`11-SOURCE-DB-MAPPING.md`** — C++ ODBC call-sites → DB objects mapping; `database/SQL-SCRIPTS-AUDIT.md` — audit of the repo's own SQL fix scripts.
4. **`25-FEATURE-CATALOG.md`** — 46-row verified feature catalog (`CORE-*`, `SERVER-*`, `CHAR-*`, `ITEM-*`, `COMBAT-*`, `AI-*`, `NPC-*`, `QUEST-*`, `EVENT-*`, `SOCIAL-*`, `ECON-*`, `GM-*`, `CLIENT-*`, `SMC-*`) with per-row source files, DB objects, and packets.
5. **`inventory/server_handlers.json`** — handler inventory per server component (CertificationServer, GlobalManager, GatewayServer, DownloadServer, FarmManager, MachineManager, AgentServer, SR_ShardManager, SR_GameServer, ServerFramework).
6. **`18-GM-CONSOLE-AND-COMMANDS.md`** + `inventory/smc_gm_audit.json` — 35 in-game GM command handlers; GM/SMC permission objects (`_SecurityDescriptionGroupAssign`, `_PrivilegedIP`).
7. **`15-CLIENT-UI-ARCHITECTURE.md`** / **`16-CLIENT-RESOURCE-SYSTEM.md`** — 423 `CIF*`/`NIF*` client UI classes, `CGWndBase` framework, PK2 VFS + 53 `Data/` binary/text readers, `resinfo/if*.txt` interface definitions.
8. **`19–23 SMC docs` + `flows/05-SMC-SERVER-CONTROL-AND-SHARD-RELAY.md`** — native SMC architecture/protocol/plugin model. Relevant to AGENT.md §3.5 (inspect SMC for compatibility only — never fork/embed).
9. **`flows/01-LOGIN-AND-WORLD-ENTRY.md`, `flows/02-NPC-SHOP-BUY-AND-ITEM-PERSISTENCE.md`** — end-to-end login/world-entry and NPC-shop persistence flows with packet-level steps.
10. **`05/06/08/12/14/17/26/27/29/30/31/32/33` docs** — server/client/DB/network architecture notes, gameplay systems, AI/NPC, dependency matrix, native extension points, future blueprints, live-configuration capabilities, incomplete/legacy systems, unknowns, implementation guidelines.

**Immediate usage (already applied):**

- Opcode cross-check vs DuckSoup PacketLibrary → **177/423 DuckSoup-declared opcodes match the catalog**, with semantic naming aligned on key gameplay spot-checks; 284 catalog opcodes not declared in DuckSoup (forwarded by default — extension surface, not necessarily defects). Method and data: `/home/user/workspace/audit/tools/opcode_crosscheck.py`, results `/home/user/workspace/audit/opcode_crosscheck_2026-12-27.json`, discussion in [`Documentation/Architecture/CLIENT_SERVER_PACKET_FLOW.md`](../Architecture/CLIENT_SERVER_PACKET_FLOW.md).
- Reference DB schema baseline for [`Documentation/Database/DATABASE_AUDIT.md`](../Database/DATABASE_AUDIT.md) (labeled `REFERENCE_DERIVED`, **unverified against a live customer DB**).
- Reference feature/dependency baseline for [`Documentation/Research/FEATURE_COVERAGE_GAP_ANALYSIS.md`](FEATURE_COVERAGE_GAP_ANALYSIS.md).

**Mandatory caveats when citing this archive:**

1. The archive audits the **OpenVSRO fork** (its own status page references audited commit `26961b4d`; our fetch is `47fe999f`). It is evidence about the vSRO protocol/schema family, **not** evidence about DuckSoup/DevKit/ServerAddon behavior. Any `EXISTS`/`PARTIAL` claim in the Feature Catalog must cite *our* foundation repos; archive citations may only support `REFERENCE_DERIVED` expectations.
2. The archive's own audit marks Windows MSVC build + live SQL Server verification as `BLOCKED` — consistent with our toolchain blockers in `REPOSITORY_AUDIT.md`.
3. No code, asset, or SQL object may be copied from the archive into product deliverables without the upstream license review (currently `UNVERIFIED`).
4. Vendor procedure names (e.g. from any commercial doc) must never be planted into the original game DB (AGENT.md §15.3 closing rule) — same policy applied to this archive.

### 3.2 Commercial vendor references — re-check status

AGENT.md §15.15 re-check **completed 2026-12-30** for all registered rows except SROProt (thread body unreachable — honest `NOT_RETRIEVED`). Web verification only — full page-by-page settings enumeration (§15.3 I) still outstanding.

| Vendor | Primary URL | Class | Status (2026-12-27) | Exact information obtained on re-check |
|---|---|---|---|---|
| MaxiGuard | https://www.maxiguard.org/docs-site/?lang=en | Integrated filter/platform | **`VENDOR_DOCUMENTED`** (retrieved live 2026-12-27) | Site confirms: vSRO 1.188; "300+ panel settings", "35+ dedicated setting pages", "60+ SQL triggers", "See all 62 features"; EN/TR docs. Layer model: **C**lient (windows/HUD/QoL without client edits), **G**ameServer-side rules via SQL (caps/limits/alchemy/events/live commands), **F**ilter (events/notices/SQL-trigger calls), **P**anel (live updates, settings import/export). Named showcase systems: CTF (level limits, rewards, live match timer), Fortress War tools (kill counter, heart DPS, tax limits, hidden names), Event Register window, Title Manager & custom titles, Achievements (SQL-driven), Combat HUD extras (mob HP %, unique target, AFK bubbles, item comparison), Global chat (colored, item links, clickable URLs, level limits), Conditionals (if-this-then-that, live), SQL triggers & commands (60+ triggers, **two command queues**). Panel claims "without client edits" — needs client-side verification against our native-integration architecture. |
| VSROPlus | https://www.vsroplus.com/ | Integrated filter/platform | **`VENDOR_DOCUMENTED`** (retrieved live 2026-12-27) | Home page confirms: guards in front of the server (DDoS, packet floods, known exploits; firewall allow-listing only Vsroplus IPs), **Instant commands** (give items/gold/silk, teleport, revive, spawn/remove monster, change titles and name colors — live while online), **Events** (event timers, timed uniques, linked schedules, timed notices), **Live view** (online players, logs, from desk or phone), web panel + Discord support. Supplementary historical: elitepvpers Guard v3 listing (2021-08-19) documents changelog culture (v3.2.4: revive procedure, dynamic suits system by teams, monsters PvP teaming, per-character stall-name colors, IP-limit proxy hardening, unique race restrictions) and vendor SQL object naming (`vPLUS.*` procedures, `SRO_VT_SYSTEM._UniqueMatchingAreas`, `_UniqueMatches`, `_RefEventRegister`, `_RefGame_World`, `_RefInstance_World_Region`) — **behavior-hook examples only; never copy vendor procedure names into the original game DB** (AGENT.md §15.3). |
| vSroMax | https://sroway.com/threads/vsromax-filter-protection-management-events-and-custom-systems-vsro-1-188.1334/ | Integrated filter/platform | **`VENDOR_CLAIM`** (retrieved live 2026-12-27, thread dated 2026-09-15) | Listing confirms: vSRO 1.188 only, monthly rental, self-install or vendor install, Discord support. Protection scope: protected public listeners for Gateway/Download/Agent, proxy redirection replacing service addresses, packet validation (malformed/unexpected/disallowed), opcode blocking + limits on sensitive requests, exploit-pattern protection. Manager scope: DB configuration pages (items/rewards/worlds/restrictions), events & schedules (availability/rules/times/regions/registration/rewards), world & region settings. Events: automatic competitive/survival/defense/activity events with participation rules, event world/arena assignment, teleport + safe return handling, rewards/notices, DB-schedule driven activation. |
| X9 Filter Guard | https://www.x9filter.online/2026/06/vsro-control-panel-x9filter.html | Integrated filter/platform | **`VENDOR_DOCUMENTED`** (retrieved live 2026-12-30) | X9 Filter Control Panel = desktop admin app (Avalonia UI, dark theme), **30+ configuration tabs**, auto-save + instant apply, live DB table editing (DataGrid grids, bulk ops), JSON config-file editors. Tab groups: Security & Protection (5: DDoS Security [IP filtering/conn limits/rate limiting], Protection [allow/deny lists], X9 Security settings, Guard Config, Ban Management [PC-limit bans + DDoS IP bans]); Events & Systems (7: Survival Event, GM Killer Event, Survival Rewards rank-based, Achievements, Lucky Wheel, Player Chest, Daily Reward & Global Prize); Shop (3: Dynamic Shop multi-table [Titles/Colors/Icons/NameTags/CustomTitle], X9 NPC Shop, Bank Shop); Rankings (3: Rank Unique kill points, Rank PVP, Rank Honor); Server Config 12+ (Connection/SQL+modules+login, Limits [delays/in-game/PC], Bot Deletion policies, Silk Per Hour, Teleport, Fortress/Job/Guild Ranking, Discord RPC, Logger). Panel is DB+config driven; no client-edit claims visible on page. |
| SROFort | https://srofort.com/ | `SECURITY_SERVICE` | **`VENDOR_DOCUMENTED`** (retrieved live 2026-12-30) | Hosted-filter model: **filter runs on vendor machines, game programs + SQL stay on customer machine** (SROFort connects to customer SQL with revocable credentials — explicit trust-boundary statement). Pricing $10/month start; largest plan 9,999 players. **3 filters: Gateway, Agent, Download** (module layout matches our ServerType model). Protection claims: exploit packets refused before GameServer (forged add-on packets, dead opcodes, broken handshakes); per-opcode allow/deny + **per-opcode cooldown**; flood limits (connections per address, packets/second per session, repeat offenders blocked); bans by account/address/device; player-side login PIN + device lock; VM/bot-program login detection surfaced for operator decision. 4-step onboarding (connect SQL → set filter ports → point client/launcher → run). Help center documented. |
| Umbrella Guard | elitepvpers 5378454 | `COMMUNITY_LISTING` | **`VENDOR_CLAIM`** (listing verified via forum index 2026-12-30; thread body fetch 403) | elitepvpers Silkroad Online Trading index confirms live listing: **"[Selling] Umbrella Guard | vSRO 188 Advanced Filter | Lifetime License | 30+ Auto Events"** — author `thetamebewolf`, posted 2026-09-20, last activity 2026-10-28, 0 replies / 348 views. Claims visible from title: vSRO 1.188 target, advanced filter, lifetime-license pricing model, 30+ automated events. Thread-body detail (event list, panel scope) not retrievable this session (elitepvpers blocks non-browser thread fetches). |
| wFilter v3 | elitepvpers 5245250 | `HISTORICAL` | **`VENDOR_CLAIM`** (thread located + retrieved via search 2026-12-30; listing dated 2024-08-10) | "wFilter v3 full source code | vsro 188 version" by `$WeGs` (2024-08-10): **full source sale** — wFilter v3 (C# / .NET 8), gameserver lib (C++), client lib (C++); author previously rented it remotely via a custom panel, **no longer maintained/rented** (lifetime-license users only); "doesn't have that much features but stable". Feature claims visible: Login Control, regions per Hardware ID, job NPC spawn enable, PK min level. Support: 1 month; PayPal/Skrill/Transfer/Wise/Binance. Historical lineage: 2018 `[Release] wFilter` thread (epvp 4549157) — free vs 25$/month premium split. |
| Venom7x | elitepvpers 4928566 | `HISTORICAL` | **`VENDOR_CLAIM`** (thread located + retrieved via search 2026-12-30; listing dated 2021-07-15) | "vSRO Gui & Filter & GS Addon Selling" by `Venom7x` (2021-07-15, re-posted after bug fixes): filter + **GameServer addon** split — filter features: Grant Name (without Guild Master; needs GS addon), Title Manager, Survival Arena Kill Counter (region-login activated), Hide Name Regions (GS addon; names+pets+titles), Auto PvP Regions (GS addon), Colored Global (7 colors, item IDs from filter config). GS-addon features claimed: live item, grantname bypass, live SP, live title, region PvP switching, live skill, LiveStat, DPS meter, live gold. Contact via Discord. Behavior-hook examples only — **vendor procedure/feature names never copied into the original game DB** (AGENT.md §15.3). |
| 2025 vSRO source bundle | elitepvpers 5312563 | `COMMUNITY_LISTING` | **`VENDOR_CLAIM`** (thread located + retrieved via search 2026-12-30; listing dated 2025-08-05) | "[Vsro] Full sources" by `hero200hh` (2025-08-05), claims permission from `bimbum`: **full source sale** — vSRO 188 with Devkit + Modules + Filter + auto-login. Claimed feature sweep (client+filter+GS): macro bot, pet filter, auto alchemy, auto login, instant actions (live give gold/skill/exp/item), emoji chat, character lock, map icon drawing, inventory auto-sort, register window at login screen, party-matching data + icons, tooltip expansion, gold commas, monster level display, animated loading screen, auto magic pop, 4-page inventory, live DPS meter, full menu (killer animation, auto stats/skills, char rank, daily reward, event schedule, title manager, market, unique log), live chest, item chat linking, silk stall, grant name custom, jackpot, guild logs, macro icon indicator, old trijob integrated. Breadth example of the commoditized feature floor our catalog must exceed. |
| SROProt | elitepvpers 3806202 | `HISTORICAL` | **`NOT_RETRIEVED`** (attempted live 2026-12-30 — honest outcome) | Thread body not retrievable: no search index hit for thread ID 3806202 and elitepvpers thread pages block non-browser fetches (403). ID preserved; class `HISTORICAL` unchanged; no facts recorded — nothing invented. Contextual note from adjacent sources: pushedx's SilkroadSecurity API/proxy guides are the foundation the whole vSRO filter ecosystem cites (SilkroadSecurityAPI is itself a package dependency of our plugins tree). |
| VSROPlus Guard v3 listing | elitepvpers 4938357 | supplementary historical | **retrieved 2026-12-27** (via search) | changelog + SQL naming facts recorded above |

> Note: AGENT.md §15.15(9) names `COMMERCIAL_FILTER_EVIDENCE.md` while §15 names `COMMERCIAL_FILTER_RESEARCH_SOURCES.md`. This file is the single research-source register (per the §15 required-artifact list) to avoid duplicate trees; the §15.15(9) evidence items (exact URL, source date, retrieval date, confidence) are recorded here per source.

### 3.3 Protocol documentation references — known, not yet pulled

| Source | Role | Status |
|---|---|---|
| SilkroadDoc — https://github.com/DummkopfOfHachtenduden/SilkroadDoc/ | Public packet structure documentation; referenced by DuckSoup source comments (e.g. `SERVER_GATEWAY_LOGIN_RESPONSE.cs` header links) | **`VERIFIED_LIVE`** (2026-12-30) — repo live; README states content moved to the Silkroad Developing Wiki; all formats/packets analyzed from **vSRO 1.188** (exact target match); authored by DummkopfOfHachtenduden (DaxterSoul). Cite with DuckSoup source comments. |
| pushedx SilkroadSecurityAPI (elitepvpers release) | Origin of `SilkroadSecurityAPI` project inside ducksoup repo | historical credit (see ducksoup README) |

---

## 4. Source-usage policy (binding for all agents)

1. Foundation repos only for implementation (AGENT.md §2/§16); research sources never compiled/linked into product deliverables.
2. Every cross-source claim must carry its confidence label and retrieval date.
3. `REFERENCE_DERIVED` data is a hypothesis until verified against the checkout (source path + symbol) or the live target (binary/DB/client).
4. License review precedes any copy/redistribution; unresolved → escalate, do not assume (AGENT.md §12, §21.7).
5. Excluded: cracked/redistributed packages, proprietary internals, gambling-style reward mechanics without design review (AGENT.md §15.17).

## 5. Update log

| Date | Change |
|---|---|
| 2026-12-27 | File created. OpenVSRO `docs/native-intelligence` archive registered (commit `47fe999f`, 57 files) with full provenance and usage rules; vendor register carried from AGENT.md §15.18 as `PENDING_RECHECK`; protocol doc references registered. |
| 2026-12-27 | §15.15 re-check (partial): MaxiGuard, VSROPlus, vSroMax verified live with dated facts (VENDOR_DOCUMENTED / VENDOR_CLAIM); VSROPlus Guard v3 historical listing retrieved; X9/SROFort/Umbrella/wFilter/Venom7x/source-bundle/SROProt remain `PENDING_RECHECK`. |
| 2026-12-30 | §15.15 re-check **completed for all remaining rows**: X9 + SROFort `VENDOR_DOCUMENTED` (sites retrieved live); Umbrella/wFilter/Venom7x/2025-bundle `VENDOR_CLAIM` (elitepvpers listings retrieved with dated facts); SilkroadDoc `VERIFIED_LIVE`; SROProt honestly `NOT_RETRIEVED` (thread 403-blocked, no facts invented). All vendor claims remain research-only (§15.3: vendor names never planted into original game DB). |
