# TEST_PLAN.md

Status: **IMPLEMENTED for the contract/module layer** (74/74 executed and stable 2026-12-27); runtime/DB/client layers pending blockers (recorded per section, honestly).
Required artifact: AGENT.md §15. Normative source: AGENT.md §14.

## 1. Definition of Done gate (§14 — binding)

A feature is complete only when: requirement + evidence documented; every required repo/component implemented; every `NOT_REQUIRED` layer has a technical reason; client UI/assets/packets exist where required; migrations safe/versioned/tested/reversible; server-side authorization and validation enforced; runtime activation verified and accurately reported; panel controls perform real operations; CAP respects tenant isolation; tests pass **with recorded evidence**; install/update/rollback documented and tested; **no placeholder/mock/TODO/fake response/unimplemented branch represented as complete**. Statuses: `RESEARCH → DESIGNED → READY → IN_PROGRESS → IMPLEMENTED → TESTED`, plus `BLOCKED`.

## 2. Current suites (all executed 2026-12-27, command + expected output)

```
cd platform && export PATH=/home/user/.dotnet:$PATH
dotnet test platform.slnx -c Release --nologo
# expect: 69/69 + 49/49 = 118/118 passed  (Platform.Tests.dll + Platform.DuckSoup.Tests.dll)
```

### Platform.Tests — 69 tests (platform @ 8e737c1)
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

## 5. Update log

- 2026-12-27: created; suites/counts verified by executed runs (5× stable at 74/74, platform @ 88763d8).
