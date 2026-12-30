# TEST_PLAN.md

Status: **IMPLEMENTED for the contract/module layer** (74/74 executed and stable 2026-12-27); runtime/DB/client layers pending blockers (recorded per section, honestly).
Required artifact: AGENT.md §15. Normative source: AGENT.md §14.

## 1. Definition of Done gate (§14 — binding)

A feature is complete only when: requirement + evidence documented; every required repo/component implemented; every `NOT_REQUIRED` layer has a technical reason; client UI/assets/packets exist where required; migrations safe/versioned/tested/reversible; server-side authorization and validation enforced; runtime activation verified and accurately reported; panel controls perform real operations; CAP respects tenant isolation; tests pass **with recorded evidence**; install/update/rollback documented and tested; **no placeholder/mock/TODO/fake response/unimplemented branch represented as complete**. Statuses: `RESEARCH → DESIGNED → READY → IN_PROGRESS → IMPLEMENTED → TESTED`, plus `BLOCKED`.

## 2. Current suites (all executed 2026-12-27, command + expected output)

```
cd platform && export PATH=/home/user/.dotnet:$PATH
dotnet test platform.slnx -c Release --nologo
# expect: 135/135 + 49/49 = 184/184 passed (Platform.Tests.dll + Platform.DuckSoup.Tests.dll)
```

### §4c GitHub Actions CI matrix (`.github/workflows/ci-matrix.yml`, added 2026-12-30)

| Job | Runner | What it proves | Honest scope |
|---|---|---|---|
| `platform-tests` | ubuntu-latest, .NET 10 (`actions/setup-dotnet@v4`, `10.0.x`) | restore+build+test `platform.slnx` (expect **184/184**) and plugins baseline build (**0 errors**; NU1902/1903 = B-7) | Same evidence as local §4 runs, in a clean environment (fresh NuGet cache — verified locally with `NUGET_PACKAGES=/tmp` restore) |
| `mssql-migration-check` | ubuntu-latest + `mcr.microsoft.com/mssql/server:2022-latest` container, isolated DB `KitoFilterCi` | **Real** `MigrationRunner` + `SqlMigrationExecutor` apply 0001+0002; journal/checksums verified; 0002 columns + indexes verified via `INFORMATION_SCHEMA`/`sys.indexes`; idempotency (`reapply` → 0); documented 0002 rollback executed + verified (columns + journal row removed, 0001 intact); re-apply loop | **First real migration execution** (B-2 execution half). Isolation asserted live: `sys.databases` must contain zero `SRO_VT_%` — job fails otherwise. Never touches game DBs (AGENT.md §3.2) |
| `native-windows-build` | windows-latest, VS2022 + CMake (`microsoft/setup-msbuild@v2`) | Configure `sro_devkit` (Win32, CPM fetches dxsdk9b/imgui/cxxtest) + build DevKit_DLL/**ProductDLL skeleton** + libs; msbuild `vSRO-ServerAddon.sln`; full logs uploaded as `native-build-logs` artifact | **B-1 attempt recorded honestly**: job FAILS if either build fails (`continue-on-error` only on the build steps + final gate). Known risk recorded up front: devkit presets pin a VS2005 (`vc80env`) toolchain absent on hosted runners; a red result is the true state, not a regression |

Workflow safety: top-level `permissions: contents: read` only; no PATs in workflows/logs (harness takes its connection string from the `FILTERDB_CI_CONNECTION` env var, not argv); `concurrency` groups per ref. Repo settings: Actions enabled (default on public repos); `workflow_dispatch` available on the default branch. **B-3**: licensed vSRO client/server binaries are out of scope for hosted CI — self-hosted runner planned.

**First-run observation (2026-12-30, honest):** run `52796169688` (push) and run `52799607472` (workflow_dispatch) were created for head `65ad466`; all three jobs stayed `queued`/`pending` 30+ minutes without runner assignment. Repo settings verified correct (`actions/permissions` enabled=true, `allowed_actions=all`, workflow `active`, no self-hosted runners required). Suspected account-level hosted-runner restriction (new-account review or $0 spending limit — billing endpoint not readable with the current token scope). No run results exist yet; nothing was faked. Job definitions were pre-verified locally where possible (YAML parse, harness compile, fail-closed behavior).

Local pre-verification performed 2026-12-30: workflow YAML parsed (3 jobs, permissions `{contents: read}`); `SqlMigrationExecutor` + harness compile 0 errors; harness `plan` against unreachable server exits **1** with clean `FAILED:` message (fail-closed, no fake success).

### Platform.Tests — 135 tests (platform @ e8fc43b)
- `RegistrySeedingTests` (5) + B-2 boundary tests (2) — registry-entry parameter mapping (Domain from ID prefix, DIAG fallback, IsEnabled, ActivationMode byte), idempotent insert SQL + column guard, deterministic ordinal seed order; registry + audit saves against an unreachable server return `Succeeded=false` (honest B-2 evidence, no fake success).
- `PanelCommandPipelineTests` (11) — composition seam: success path records the ledger Pending BEFORE the handler and settles Succeeded with the same RequestId; structural/clock-skew/authorization denials audit the quoted reason and create no ledger row; persistence-unavailable and ledger-pre-write-failure refuse execution honestly; handler exceptions become Failed results + Failed/DeadLettered ledger rows; Duplicate replay never overwrites the original row; lost audit writes surface in Notes and the result message (§12 never-silent rule).
- `PersistenceContractTests` (9) — `MigrationContractTests` (real-repo migration discovery incl. rollback pairing; 0002 additivity + game-schema safety on statement text; `FilterDbSchema.AuditRecordColumns` ↔ migration-file drift guard), `AuditPersistenceMappingTests` (13-param audit mapping: ActorType→0001 varchar domain, Category/Outcome→0002 tinyints, `Action` = ActionId ?? `Category/FeatureId`; INSERT column list ⊆ schema contract; SQL-injection sentinel stays in parameters), `ActivationPersistenceMappingTests` (`SettingActivationRecord.ToSnapshot` pending semantics — null pending maps to IMMEDIATE truthfully; pending-apply round-trip into `BuildSettingParameters` shows `PendingActivation` mode → null + `LastApplyResult=applied`).
- `RegistryAndCommandTests` (39) — `IdempotencyKeyTests` (format/uniqueness/prefix rules/oversize rejection), `RegistrySnapshotTests` (version stamp, ordering, duplicate/invalid-ID rejection), `PanelCommandPolicyTests` (structural validation incl. clock-skew bound, audit-trail factory), `ActivationStatePolicyTests` (all 12 §10 RequiredAction strings, apply/pending/failed transitions), `AuditEventTests` (denial reasons mandatory, factories preserve references).
- `PanelAuthorizationTests` — ADMIN-009 RBAC matrix: all 9 customer-scope + 7 central-scope permissions, both tenant-isolation directions, session expiry ordering, mandatory deny reasons.
- `LicensePolicyTests` — ADMIN-016 license state machine (transition matrix incl. terminal states), time-based expiry, usability gate, SHA-256-only key references.
- `PanelAuthorizationTests` — ADMIN-009 RBAC matrix: all 9 customer-scope + 7 central-scope permissions, both tenant-isolation directions, session expiry ordering, mandatory deny reasons.
- `LicensePolicyTests` — ADMIN-016 license state machine (transition matrix incl. terminal states), time-based expiry, usability gate, SHA-256-only key references.
- `ContractsTests` — contract record semantics (`ActionRequestSnapshot` terminal-status/reason rules).
- `MigrationCatalogTests : IDisposable` — migration catalog integrity.
- `MigrationRunnerTests` — migration runner behavior.
- `SqlBatchTests` — SQL batching semantics.

### Platform.DuckSoup.Tests — 49 tests
- `FeatureRegistryTests`, `SettingResolverTests` — registry validation; activation semantics (IMMEDIATE vs deferred, supersede, truthful resolve).
- `ActionRequestTrackerTests` — pipeline: idempotency dedup, authorize/reject, execute, dead-letter at MaxAttempts=3, exception reason preservation.
- `PersistenceWiringTests` — sink write-through wiring (incl. `WhenSavesCompleteAsync` drain).
- `FilterDbPersistenceTests` — static-SQL/parameter builders; **injection-sentinel proof** (caller text never reaches SQL text); snapshot mapping.
- `NullPersistenceTests` — honest default (IsAvailable=false, Skip outcomes).
- `NoticeModuleTests`, `NoticeBroadcastTests` (Tests.cs) — module contract, degraded honesty, action flow.
- `NoticeSchedulerTests`, `GatewayNoticeTests` (NoticeBroadcastAdvancedTests.cs) — scheduler lifecycle/refusal/effective-text, module integration, gateway injection append/recount/passthrough.

## 3. Required test taxonomy per feature (§14) vs current coverage

| Test class | Required by §14 | State |
|---|---|---|
| Unit | ✔ | `IMPLEMENTED`/`TESTED` (74 tests) |
| Integration | ✔ | partial — module/host-service seams tested via fakes; full filter integration needs B-3 staging |
| Database | ✔ | schema/builders tested logically; **live MSSQL migration execution pending B-2** |
| Packet | ✔ | opcode inventory cross-checked statically; live packet behavior pending B-3 |
| Client UI | ✔ | blocked by B-1 (source-level checklist only — NATIVE_UI_WORKFLOW) |
| Permission / negative | ✔ | action-pipeline negative paths covered (reject, unauthorized, dead-letter); RBAC layer not built yet |
| Retry/idempotency | ✔ | tracker tests cover dedup + dead-letter; DB-level idempotency pending B-2 |
| Disconnect/restart | ✔ | scheduler stop covered; filter-restart boundaries need runtime (B-3) |
| Concurrency | ✔ | thread-safety hardening tested where it exists (tracked in-flight saves); GS queue hardening `P` |
| Load | ✔ | not yet (no runtime) — honesty: cannot claim |
| Regression | ✔ | full-suite green gates every commit; flake fixed with predicate assertions (2026-12-27) |

## 4. Rules for claiming results

- Never claim success for a build/test/runtime action/DB migration unless it was actually executed and observed (AGENT.md §16). Test claims cite: suite, count, date, commit.
- Flaky tests are fixed, not retried away (the 2026-12-27 write-through ordering flake was fixed by predicate assertions, not by re-running).
- `TESTED` status requires this file (or the feature row) to carry the executed evidence.

## 4b. Environment baseline re-verification (2026-12-28, exact commands)

```
cd ducksoup && dotnet clean DuckSoup.sln -c Release -v q --nologo && dotnet build DuckSoup.sln -c Release --nologo
#   -> 717 Warning(s) / 0 Error(s)   (exact recorded baseline)
cd plugins && dotnet clean plugins.sln -c Release -v q --nologo && dotnet build plugins.sln -c Release --nologo
#   -> 40 Warning(s) / 0 Error(s)    (exact recorded baseline)
python3 audit/tools/opcode_crosscheck.py
#   -> DS=423 OV=461 matched=177 ds_only=246 ov_only=284
```
Gate re-verification with full evidence: `Documentation/Engineering/REPOSITORY_AUDIT.md` §10.

## 5. Update log

- 2026-12-27: created; suites/counts verified by executed runs (5× stable at 74/74, platform @ 88763d8).
