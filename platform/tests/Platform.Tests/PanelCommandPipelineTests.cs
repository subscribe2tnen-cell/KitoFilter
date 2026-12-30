using Platform.Contracts;
using Xunit;

namespace Platform.Tests;

/// <summary>
/// PanelCommandPipeline composition tests (§3.3/§12): structural validation, authorization,
/// refuse-to-execute-unrecorded, ledger-before-execution, honest settlement and audit of
/// denials/failures. All persistence behavior is exercised through a recording fake —
/// live SQL behavior stays behind B-2 as documented in PersistenceContractTests.
/// </summary>
public class PanelCommandPipelineTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

    private sealed class RecordingPersistence : IPersistence
    {
        public bool Available { get; set; } = true;
        public PersistenceOutcome NextLedgerOutcome { get; set; } = PersistenceOutcome.Ok();
        public PersistenceOutcome NextAuditOutcome { get; set; } = PersistenceOutcome.Ok();
        public List<ActionRequestSnapshot> Ledger { get; } = new();
        public List<AuditEvent> Audits { get; } = new();
        public int LedgerWrites;
        public int AuditWrites;

        public bool IsAvailable => Available;

        public Task<PersistenceOutcome> SaveSettingSnapshotAsync(SettingDescriptor d, SettingSnapshot s, string st, string si, CancellationToken ct)
            => Task.FromResult(PersistenceOutcome.Ok());

        public Task<PersistenceOutcome> SaveActionRequestAsync(ActionRequestSnapshot request, CancellationToken ct)
        {
            LedgerWrites++;
            Ledger.Add(request);
            return Task.FromResult(NextLedgerOutcome);
        }

        public Task<PersistenceOutcome> SaveAuditEventAsync(AuditEvent auditEvent, CancellationToken ct)
        {
            AuditWrites++;
            Audits.Add(auditEvent);
            return Task.FromResult(NextAuditOutcome);
        }
    }

    private static PanelCommandRequest ValidRequest(
        DateTimeOffset? issuedUtc = null,
        string featureId = "AUTO-011",
        string actionId = "NOTICE-SEND",
        IReadOnlyList<string>? args = null)
        => new()
        {
            CommandId = Guid.NewGuid(),
            IdempotencyKey = IdempotencyKey.NewKey("notice", Now),
            IssuedUtc = issuedUtc ?? Now,
            OperatorId = "op-1",
            OperatorTenantId = "cust-1",
            TargetTenantId = "cust-1",
            FeatureId = featureId,
            ActionId = actionId,
            Args = args ?? new[] { "hello" },
        };

    private static (PanelCommandPipeline Pipeline, RecordingPersistence Persistence, Func<int> HandlerCalls) MakePipeline(
        RecordingPersistence persistence,
        AuthorizationDecision? decision = null,
        Func<Task<PanelCommandResult>>? handler = null)
    {
        int calls = 0;
        var pipeline = new PanelCommandPipeline(
            persistence,
            _ => decision ?? AuthorizationDecision.Allow("authorized"),
            (_, _) => { calls++; return handler?.Invoke() ?? Task.FromResult(new PanelCommandResult { CommandId = Guid.NewGuid(), Status = PanelCommandStatus.Accepted, Message = "done" }); },
            () => Now);
        return (pipeline, persistence, () => calls);
    }

    private static PanelCommandResult HandlerResult(PanelCommandStatus status, string message)
        => new() { CommandId = Guid.NewGuid(), Status = status, Message = message };

    [Fact]
    public async Task Success_Path_Records_Ledger_Before_And_After_Execution()
    {
        RecordingPersistence persistence = new();
        (PanelCommandPipeline pipeline, _, Func<int> calls) = MakePipeline(persistence,
            handler: () => Task.FromResult(HandlerResult(PanelCommandStatus.Accepted, "notice sent")));

        PanelCommandRequest request = ValidRequest();
        PanelCommandExecution execution = await pipeline.ExecuteAsync(request);

        Assert.Equal(1, calls());
        Assert.Equal(2, persistence.LedgerWrites);                    // pre-execution + settlement
        Assert.Equal(ActionRequestStatus.Pending, persistence.Ledger[0].Status);   // recorded BEFORE handler ran
        Assert.Equal(ActionRequestStatus.Succeeded, execution.LedgerEntry!.Status);
        Assert.NotNull(execution.LedgerEntry.ProcessedAtUtc);
        Assert.Equal(persistence.Ledger[0].RequestId, execution.LedgerEntry.RequestId); // same ledger row settled
        Assert.Equal(PanelCommandStatus.Accepted, execution.Result.Status);
        Assert.Equal(execution.LedgerEntry.RequestId.ToString(), execution.Result.ActionRequestId);
        Assert.Equal(AuditOutcome.Executed, execution.Audit.Outcome);
        Assert.Equal(AuditActorType.Operator, execution.Audit.ActorType);
        Assert.Equal(request.IdempotencyKey, execution.Audit.IdempotencyKey);
        Assert.Single(persistence.Audits);
        Assert.Empty(execution.Notes);
    }

    [Fact]
    public async Task Structural_Denial_Audits_And_Never_Creates_Ledger()
    {
        RecordingPersistence persistence = new();
        (PanelCommandPipeline pipeline, _, Func<int> calls) = MakePipeline(persistence);

        PanelCommandRequest request = ValidRequest(args: new[] { "", "x" });   // blank argument
        PanelCommandExecution execution = await pipeline.ExecuteAsync(request);

        Assert.Equal(0, calls());
        Assert.Equal(0, persistence.LedgerWrites);                    // denied commands create no ledger row
        Assert.Equal(PanelCommandStatus.Rejected, execution.Result.Status);
        Assert.Contains("blank argument", execution.Result.Message);
        Assert.Equal(AuditOutcome.Denied, execution.Audit.Outcome);
        Assert.Equal("blank argument", execution.Audit.Detail);       // reason quoted, never bare denial
        Assert.Null(execution.LedgerEntry);
    }

    [Fact]
    public async Task Clock_Skew_Denial_Rejects_Future_IssuedUtc()
    {
        RecordingPersistence persistence = new();
        (PanelCommandPipeline pipeline, _, _) = MakePipeline(persistence);

        PanelCommandExecution execution = await pipeline.ExecuteAsync(ValidRequest(issuedUtc: Now.AddMinutes(10)));

        Assert.Equal(PanelCommandStatus.Rejected, execution.Result.Status);
        Assert.Equal(AuditOutcome.Denied, execution.Audit.Outcome);
        Assert.Contains("clock skew", execution.Result.Message);
    }

    [Fact]
    public async Task Authorization_Denial_Audits_Reason_And_Never_Executes()
    {
        RecordingPersistence persistence = new();
        (PanelCommandPipeline pipeline, _, Func<int> calls) = MakePipeline(persistence,
            decision: AuthorizationDecision.Deny("operator lacks NOTICE-SEND permission"));

        PanelCommandExecution execution = await pipeline.ExecuteAsync(ValidRequest());

        Assert.Equal(0, calls());
        Assert.Equal(0, persistence.LedgerWrites);
        Assert.Equal(AuditOutcome.Denied, execution.Audit.Outcome);
        Assert.Equal("operator lacks NOTICE-SEND permission", execution.Audit.Detail);
        Assert.Single(persistence.Audits);
    }

    [Fact]
    public async Task Persistence_Unavailable_Refuses_To_Execute()
    {
        RecordingPersistence persistence = new() { Available = false };
        (PanelCommandPipeline pipeline, _, Func<int> calls) = MakePipeline(persistence);

        PanelCommandExecution execution = await pipeline.ExecuteAsync(ValidRequest());

        Assert.Equal(0, calls());
        Assert.Equal(PanelCommandStatus.Rejected, execution.Result.Status);
        Assert.Contains("persistence unavailable", execution.Result.Message);
        Assert.Contains("refusing to execute", execution.Result.Message);
        Assert.Equal(AuditOutcome.Failed, execution.Audit.Outcome);
    }

    [Fact]
    public async Task Ledger_PreWrite_Failure_Refuses_Execution()
    {
        RecordingPersistence persistence = new() { NextLedgerOutcome = PersistenceOutcome.Fail("deadlock victim") };
        (PanelCommandPipeline pipeline, _, Func<int> calls) = MakePipeline(persistence);

        PanelCommandExecution execution = await pipeline.ExecuteAsync(ValidRequest());

        Assert.Equal(0, calls());
        Assert.Equal(PanelCommandStatus.Rejected, execution.Result.Status);
        Assert.Contains("ledger write failed: deadlock victim", execution.Result.Message);
        Assert.Equal(AuditOutcome.Failed, execution.Audit.Outcome);
        Assert.Contains("refuse-to-execute-unrecorded", execution.Audit.Detail);
    }

    [Fact]
    public async Task Handler_Exception_Becomes_Honest_Failed_Result_And_Failed_Ledger()
    {
        RecordingPersistence persistence = new();
        (PanelCommandPipeline pipeline, _, _) = MakePipeline(persistence,
            handler: () => throw new InvalidOperationException("gateway socket closed"));

        PanelCommandExecution execution = await pipeline.ExecuteAsync(ValidRequest());

        Assert.Equal(PanelCommandStatus.Failed, execution.Result.Status);
        Assert.Contains("gateway socket closed", execution.Result.Message);
        Assert.Equal(ActionRequestStatus.Failed, execution.LedgerEntry!.Status);
        Assert.Contains("gateway socket closed", execution.LedgerEntry.DeadLetterReason);
        Assert.NotNull(execution.LedgerEntry.ProcessedAtUtc);
        Assert.Equal(AuditOutcome.Failed, execution.Audit.Outcome);
    }

    [Fact]
    public async Task Handler_Rejection_Settles_Ledger_As_Rejected_And_Audits_Denied()
    {
        RecordingPersistence persistence = new();
        (PanelCommandPipeline pipeline, _, _) = MakePipeline(persistence,
            handler: () => Task.FromResult(HandlerResult(PanelCommandStatus.Rejected, "feature disabled")));

        PanelCommandExecution execution = await pipeline.ExecuteAsync(ValidRequest());

        Assert.Equal(PanelCommandStatus.Rejected, execution.Result.Status);
        Assert.Equal(ActionRequestStatus.Rejected, execution.LedgerEntry!.Status);
        Assert.Equal("feature disabled", execution.LedgerEntry.DeadLetterReason);
        Assert.Equal(AuditOutcome.Denied, execution.Audit.Outcome);
        Assert.Equal("feature disabled", execution.Audit.Detail);
    }

    [Fact]
    public async Task Duplicate_Replay_Does_Not_Overwrite_Original_Ledger_Row()
    {
        RecordingPersistence persistence = new();
        (PanelCommandPipeline pipeline, _, Func<int> calls) = MakePipeline(persistence,
            handler: () => Task.FromResult(HandlerResult(PanelCommandStatus.Duplicate, "already processed")));

        PanelCommandExecution execution = await pipeline.ExecuteAsync(ValidRequest());

        Assert.Equal(1, calls());
        Assert.Equal(1, persistence.LedgerWrites);                    // only the pre-execution write; no overwrite
        Assert.Equal(ActionRequestStatus.Pending, persistence.Ledger[0].Status);
        Assert.Equal(AuditOutcome.Executed, execution.Audit.Outcome);
        Assert.Contains("duplicate replay suppressed", execution.Audit.Detail);
    }

    [Fact]
    public async Task Audit_Write_Failure_Is_Reported_In_Notes_And_Result()
    {
        RecordingPersistence persistence = new() { NextAuditOutcome = PersistenceOutcome.Fail("audit table locked") };
        (PanelCommandPipeline pipeline, _, _) = MakePipeline(persistence,
            handler: () => Task.FromResult(HandlerResult(PanelCommandStatus.Accepted, "done")));

        PanelCommandExecution execution = await pipeline.ExecuteAsync(ValidRequest());

        Assert.Equal(PanelCommandStatus.Accepted, execution.Result.Status);   // execution still honest...
        Assert.Contains("audit write failed: audit table locked", execution.Result.Message); // ...but the audit loss is stated
        Assert.Contains(execution.Notes, n => n.Contains("audit write failed"));
        Assert.Equal(AuditOutcome.Executed, execution.Audit.Outcome);
    }

    [Fact]
    public async Task Null_Request_Throws()
    {
        RecordingPersistence persistence = new();
        (PanelCommandPipeline pipeline, _, _) = MakePipeline(persistence);
        await Assert.ThrowsAsync<ArgumentNullException>(() => pipeline.ExecuteAsync(null!));
    }
}
