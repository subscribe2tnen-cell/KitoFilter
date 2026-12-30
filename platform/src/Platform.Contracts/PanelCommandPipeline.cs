namespace Platform.Contracts;

/// <summary>
/// Everything one pipeline run produced, for observability and tests. `Notes` carries
/// persistence problems honestly (a failed audit write is never silently dropped).
/// </summary>
public sealed record PanelCommandExecution(
    PanelCommandResult Result,
    AuditEvent Audit,
    ActionRequestSnapshot? LedgerEntry,
    IReadOnlyList<string> Notes);

/// <summary>
/// The seam between panel commands and the real backend (§3.3/§12): every request is
/// structurally validated (PanelCommandPolicy), authorized (injected RBAC decision),
/// recorded in the ActionRequest ledger BEFORE execution, then executed by the injected
/// handler, then audited — including denials and failures. Refuse-to-execute-unrecorded:
/// when the ledger cannot be written the command is rejected instead of executed silently.
/// No handler code, no authorization rule and no SQL lives here — composition only.
/// </summary>
public sealed class PanelCommandPipeline
{
    private readonly IPersistence _persistence;
    private readonly Func<PanelCommandRequest, AuthorizationDecision> _authorize;
    private readonly Func<PanelCommandRequest, CancellationToken, Task<PanelCommandResult>> _execute;
    private readonly Func<DateTimeOffset> _nowUtc;

    public PanelCommandPipeline(
        IPersistence persistence,
        Func<PanelCommandRequest, AuthorizationDecision> authorize,
        Func<PanelCommandRequest, CancellationToken, Task<PanelCommandResult>> execute,
        Func<DateTimeOffset>? nowUtc = null)
    {
        _persistence = persistence ?? throw new ArgumentNullException(nameof(persistence));
        _authorize = authorize ?? throw new ArgumentNullException(nameof(authorize));
        _execute = execute ?? throw new ArgumentNullException(nameof(execute));
        _nowUtc = nowUtc ?? (() => DateTimeOffset.UtcNow);
    }

    public async Task<PanelCommandExecution> ExecuteAsync(PanelCommandRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        List<string> notes = new();
        DateTimeOffset now = _nowUtc();

        // 1. structural validation (shape, idempotency-key format, clock skew, blank args)
        AuthorizationDecision structural = PanelCommandPolicy.Validate(request, now);
        if (!structural.Allowed)
        {
            return await DeniedAsync(request, structural.Reason, notes, cancellationToken);
        }

        // 2. authorization (RBAC lives outside this class)
        AuthorizationDecision authorization = _authorize(request);
        if (!authorization.Allowed)
        {
            return await DeniedAsync(request, authorization.Reason, notes, cancellationToken);
        }

        // 3. refuse-to-execute-unrecorded: the ledger row must exist before any handler runs
        if (!_persistence.IsAvailable)
        {
            const string reason = "persistence unavailable — refusing to execute unrecorded panel commands (§12)";
            return await DeniedAsync(request, reason, notes, cancellationToken, outcome: AuditOutcome.Failed);
        }

        DateTimeOffset created = now;
        var pending = new ActionRequestSnapshot(
            Guid.NewGuid(), request.IdempotencyKey, request.ActionId, request.OperatorId,
            request.Args.ToArray(), ActionRequestStatus.Pending, 0, created, null, null);

        PersistenceOutcome ledgerWrite = await _persistence.SaveActionRequestAsync(pending, cancellationToken);
        if (!ledgerWrite.Succeeded)
        {
            string reason = $"ledger write failed: {ledgerWrite.Error} — command not executed (refuse-to-execute-unrecorded)";
            return await DeniedAsync(request, reason, notes, cancellationToken, outcome: AuditOutcome.Failed);
        }

        // 4. execute the real handler
        PanelCommandResult result;
        ActionRequestSnapshot finalLedger;
        try
        {
            result = await _execute(request, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            result = new PanelCommandResult
            {
                CommandId = request.CommandId,
                Status = PanelCommandStatus.Failed,
                Message = $"handler threw: {ex.Message}",
            };
        }

        // 5. settle the ledger + audit according to the handler outcome
        switch (result.Status)
        {
            case PanelCommandStatus.Accepted:
                finalLedger = pending with { Status = ActionRequestStatus.Succeeded, ProcessedAtUtc = _nowUtc() };
                break;
            case PanelCommandStatus.Rejected:
                finalLedger = pending with { Status = ActionRequestStatus.Rejected, ProcessedAtUtc = _nowUtc(), DeadLetterReason = result.Message };
                break;
            case PanelCommandStatus.Duplicate:
                // idempotent replay — the original ledger row already tells the story; do not overwrite
                return new PanelCommandExecution(
                    WithActionRequestId(result, pending),
                    BuildAudit(request, now, AuditOutcome.Executed, $"duplicate replay suppressed: {result.Message}"),
                    null,
                    notes);
            case PanelCommandStatus.Failed:
            default:
                finalLedger = pending with { Status = ActionRequestStatus.Failed, ProcessedAtUtc = _nowUtc(), DeadLetterReason = result.Message };
                break;
        }

        if (result.Status == PanelCommandStatus.Accepted && result.ActionRequestId is null)
        {
            result = result with { ActionRequestId = pending.RequestId.ToString() };
        }

        PersistenceOutcome settle = await _persistence.SaveActionRequestAsync(finalLedger, cancellationToken);
        if (!settle.Succeeded)
        {
            string note = $"ledger final write failed: {settle.Error}";
            notes.Add(note);
            result = result with { Message = $"{result.Message}; {note}" };
        }

        AuditOutcome auditOutcome = result.Status switch
        {
            PanelCommandStatus.Accepted => AuditOutcome.Executed,
            PanelCommandStatus.Rejected => AuditOutcome.Denied,
            PanelCommandStatus.Duplicate => AuditOutcome.Executed,
            _ => AuditOutcome.Failed,
        };

        AuditEvent audit = BuildAudit(request, now, auditOutcome, result.Message);
        IReadOnlyList<string> auditNotes = await SaveAuditAsync(audit, cancellationToken);
        notes.AddRange(auditNotes);
        if (auditNotes.Count > 0)
        {
            // §12: a lost audit row is never silent — the operator sees it in the result too
            result = result with { Message = $"{result.Message}; {auditNotes[0]}" };
        }
        return new PanelCommandExecution(result, audit, finalLedger, notes);
    }

    private async Task<PanelCommandExecution> DeniedAsync(
        PanelCommandRequest request, string reason, List<string> notes, CancellationToken cancellationToken, AuditOutcome outcome = AuditOutcome.Denied)
    {
        AuditEvent audit = BuildAudit(request, _nowUtc(), outcome, reason);
        IReadOnlyList<string> auditNotes = await SaveAuditAsync(audit, cancellationToken);
        notes.AddRange(auditNotes);
        string message = auditNotes.Count > 0 ? $"{reason}; {auditNotes[0]}" : reason;

        var result = new PanelCommandResult
        {
            CommandId = request.CommandId,
            Status = PanelCommandStatus.Rejected,
            Message = message,
        };
        return new PanelCommandExecution(result, audit, null, notes);
    }

    private static PanelCommandResult WithActionRequestId(PanelCommandResult result, ActionRequestSnapshot pending)
        => result.ActionRequestId is null ? result with { ActionRequestId = pending.RequestId.ToString() } : result;

    private async Task<IReadOnlyList<string>> SaveAuditAsync(AuditEvent audit, CancellationToken cancellationToken)
    {
        PersistenceOutcome outcome = await _persistence.SaveAuditEventAsync(audit, cancellationToken);
        return outcome.Succeeded ? Array.Empty<string>() : new[] { $"audit write failed: {outcome.Error}" };
    }

    private static AuditEvent BuildAudit(PanelCommandRequest request, DateTimeOffset nowUtc, AuditOutcome outcome, string detail)
        => new()
        {
            EventId = Guid.NewGuid(),
            EventUtc = nowUtc,
            Category = AuditCategory.PanelCommand,
            Outcome = outcome,
            ActorType = AuditActorType.Operator,
            ActorOperatorId = request.OperatorId,
            ActorTenantId = request.OperatorTenantId,
            TargetTenantId = request.TargetTenantId,
            FeatureId = request.FeatureId,
            ActionId = request.ActionId,
            IdempotencyKey = request.IdempotencyKey,
            Detail = detail,
        };
}
