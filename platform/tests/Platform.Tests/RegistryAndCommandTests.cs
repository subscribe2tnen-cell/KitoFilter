using Platform.Contracts;
using Xunit;

namespace Platform.Tests;

/// <summary>
/// Contracts for the versioned Feature Registry, panel commands (idempotency keys),
/// §10 activation-state payloads and §12 audit events. All policy is pure — no host
/// services, no DB — matching the catalog rows' "Unit:" requirements.
/// </summary>
public class IdempotencyKeyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void NewKey_MatchesDocumentedFormat()
    {
        string key = IdempotencyKey.NewKey("notice", Now);
        Assert.Matches(@"^notice-20261228120000-[0-9a-f]{32}$", key);
        Assert.True(IdempotencyKey.IsValid(key));
    }

    [Fact]
    public void NewKey_UniqueWithinSameSecond()
    {
        string a = IdempotencyKey.NewKey("notice", Now);
        string b = IdempotencyKey.NewKey("notice", Now);
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void GeneratedKeys_AlwaysUnderMaxLength()
    {
        string key = IdempotencyKey.NewKey(new string('x', 32), Now); // longest legal prefix
        Assert.True(key.Length <= IdempotencyKey.MaxLength);
        Assert.True(IdempotencyKey.IsValid(key));
        string oversized = key + new string('y', 200);
        Assert.False(IdempotencyKey.IsValid(oversized)); // MaxLength guard rejects oversized keys
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("notice-20261228120000-XYZ")]          // guid part not 32 hex
    [InlineData("notice-20261228120000")]              // missing guid part
    [InlineData("notice-202612-abc")]                  // malformed timestamp
    [InlineData("bad prefix!-20261228120000-0123456789abcdef0123456789abcdef")] // bad prefix chars
    public void InvalidKeys_Rejected(string? key) => Assert.False(IdempotencyKey.IsValid(key));

    [Fact]
    public void GeneratedKey_ThenOversized_Rejected()
    {
        string key = IdempotencyKey.NewKey("notice", Now);
        Assert.True(IdempotencyKey.IsValid(key));
        string oversized = key + new string('y', 200);
        Assert.False(IdempotencyKey.IsValid(oversized));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("bad prefix!")]
    [InlineData("0123456789012345678901234567890123456789")] // 40 chars
    public void NewKey_RejectsBadPrefix(string? prefix)
        => Assert.Throws<ArgumentException>(() => IdempotencyKey.NewKey(prefix!, Now));
}

public class RegistrySnapshotTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);

    private static FeatureRegistryEntry Entry(string featureId, ComponentOwner owner = ComponentOwner.DuckSoupPlugin)
        => new()
        {
            FeatureId = featureId,
            DisplayName = $"Feature {featureId}",
            Owner = owner,
            ActivationMode = ActivationMode.IMMEDIATE,
            Tier = "standard",
            EnabledByDefault = true,
        };

    [Fact]
    public void Create_OrdersById_AndStampsVersion()
    {
        RegistrySnapshot snapshot = RegistrySnapshot.Create(
            new[] { Entry("AUTO-011"), Entry("ADMIN-009"), Entry("SEC-001") }, Now);

        Assert.Equal(ContractVersions.FeatureRegistry, snapshot.ContractVersion);
        Assert.Equal(new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero), snapshot.GeneratedUtc);
        Assert.Equal(new[] { "ADMIN-009", "AUTO-011", "SEC-001" }, snapshot.Entries.Select(e => e.FeatureId));
        Assert.True(snapshot.Validate().Allowed, snapshot.Validate().Reason);
    }

    [Fact]
    public void InvalidFeatureId_Rejected()
    {
        RegistrySnapshot snapshot = RegistrySnapshot.Create(new[] { Entry("AUTO11") }, Now);
        AuthorizationDecision decision = snapshot.Validate();
        Assert.False(decision.Allowed);
        Assert.Contains("invalid FeatureId", decision.Reason);
    }

    [Fact]
    public void DuplicateIds_Rejected()
    {
        RegistrySnapshot snapshot = RegistrySnapshot.Create(new[] { Entry("AUTO-011"), Entry("AUTO-011") }, Now);
        AuthorizationDecision decision = snapshot.Validate();
        Assert.False(decision.Allowed);
        Assert.Contains("duplicate", decision.Reason);
    }

    [Fact]
    public void WrongContractVersion_Rejected()
    {
        RegistrySnapshot snapshot = RegistrySnapshot.Create(new[] { Entry("AUTO-011") }, Now) with
        {
            ContractVersion = "feature-registry-v9",
        };
        Assert.False(snapshot.Validate().Allowed);
    }

    [Fact]
    public void CatalogBacked_EntriesValidate()
    {
        // real catalog IDs from the four domains the product touches first
        RegistrySnapshot snapshot = RegistrySnapshot.Create(
            new[] { Entry("AUTO-011"), Entry("ADMIN-009"), Entry("ADMIN-016", ComponentOwner.CentralAdminPanel), Entry("SEC-001", ComponentOwner.DuckSoupCore) }, Now);
        Assert.True(snapshot.Validate().Allowed, snapshot.Validate().Reason);
    }
}

public class PanelCommandPolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);

    private static PanelCommandRequest ValidRequest => new()
    {
        CommandId = Guid.NewGuid(),
        IdempotencyKey = IdempotencyKey.NewKey("notice", Now),
        IssuedUtc = Now,
        OperatorId = "op-1",
        OperatorTenantId = "cust-1",
        TargetTenantId = "cust-1",
        FeatureId = "AUTO-011",
        ActionId = "NOTICE-SEND",
        Args = new[] { "hello" },
    };

    [Fact]
    public void ValidRequest_Accepted()
    {
        AuthorizationDecision decision = PanelCommandPolicy.Validate(ValidRequest, Now);
        Assert.True(decision.Allowed, decision.Reason);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-key")]
    public void BadIdempotencyKey_Rejected(string key)
    {
        AuthorizationDecision decision = PanelCommandPolicy.Validate(ValidRequest with { IdempotencyKey = key }, Now);
        Assert.False(decision.Allowed);
        Assert.Contains("idempotency", decision.Reason);
    }

    [Fact]
    public void MissingTenant_Rejected()
    {
        AuthorizationDecision decision = PanelCommandPolicy.Validate(ValidRequest with { TargetTenantId = "" }, Now);
        Assert.False(decision.Allowed);
        Assert.Contains("TargetTenantId", decision.Reason);
    }

    [Fact]
    public void EmptyCommandId_Rejected()
    {
        AuthorizationDecision decision = PanelCommandPolicy.Validate(ValidRequest with { CommandId = Guid.Empty }, Now);
        Assert.False(decision.Allowed);
        Assert.Contains("CommandId", decision.Reason);
    }

    [Fact]
    public void BadFeatureId_OrEmptyAction_Rejected()
    {
        Assert.False(PanelCommandPolicy.Validate(ValidRequest with { FeatureId = "AUTO11" }, Now).Allowed);
        Assert.False(PanelCommandPolicy.Validate(ValidRequest with { ActionId = "  " }, Now).Allowed);
    }

    [Fact]
    public void IssuedTooFarInFuture_Rejected()
    {
        AuthorizationDecision decision = PanelCommandPolicy.Validate(
            ValidRequest with { IssuedUtc = Now.AddMinutes(10) }, Now);
        Assert.False(decision.Allowed);
        Assert.Contains("clock skew", decision.Reason);
    }

    [Fact]
    public void SmallFutureSkew_Accepted()
    {
        AuthorizationDecision decision = PanelCommandPolicy.Validate(
            ValidRequest with { IssuedUtc = Now.AddMinutes(2) }, Now);
        Assert.True(decision.Allowed, decision.Reason);
    }

    [Fact]
    public void BlankArgument_Rejected()
    {
        AuthorizationDecision decision = PanelCommandPolicy.Validate(
            ValidRequest with { Args = new[] { "ok", " " } }, Now);
        Assert.False(decision.Allowed);
        Assert.Contains("blank argument", decision.Reason);
    }

    [Fact]
    public void EmptyArgs_Allowed()
    {
        AuthorizationDecision decision = PanelCommandPolicy.Validate(ValidRequest with { Args = Array.Empty<string>() }, Now);
        Assert.True(decision.Allowed, decision.Reason);
    }

    [Fact]
    public void AuditTrail_FromCommandResult_PreservesReferences()
    {
        PanelCommandRequest request = ValidRequest;
        var result = new PanelCommandResult
        {
            CommandId = request.CommandId,
            Status = PanelCommandStatus.Accepted,
            Message = "accepted for execution",
            ActionRequestId = "act-0123456789abcdef0123456789abcdef",
        };

        AuditEvent audit = AuditEvent.FromCommandResult(request, result, Now);
        Assert.Equal(AuditCategory.PanelCommand, audit.Category);
        Assert.Equal(AuditOutcome.Allowed, audit.Outcome);
        Assert.Equal(request.IdempotencyKey, audit.IdempotencyKey);
        Assert.Equal(request.TargetTenantId, audit.TargetTenantId);
        Assert.Equal(request.ActionId, audit.ActionId);
        Assert.True(audit.Validate().Allowed, audit.Validate().Reason);
    }
}

public class ActivationStatePolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);

    private static SettingActivationRecord Record(
        ActivationMode? pending = null,
        string saved = "120",
        string? effective = "300")
        => new()
        {
            FeatureId = "AUTO-011",
            SettingKey = "NoticeIntervalSeconds",
            ScopeType = "Global",
            ScopeId = string.Empty,
            SavedValue = saved,
            EffectiveValue = effective,
            PendingActivation = pending,
        };

    [Fact]
    public void RequiredAction_CoversAllTwelveModes()
    {
        var modes = Enum.GetValues<ActivationMode>();
        Assert.Equal(12, modes.Length);
        foreach (ActivationMode mode in modes)
        {
            string action = ActivationStatePolicy.RequiredAction(mode);
            Assert.False(string.IsNullOrWhiteSpace(action));
            Assert.NotEqual($"unknown activation mode {(int)mode}", action);
        }
    }

    [Fact]
    public void Immediate_IsNeverPending()
    {
        // IMMEDIATE values are effective at set time — PendingActivation stays null by contract
        Assert.False(ActivationStatePolicy.IsPending(Record(pending: null)));
        Assert.True(ActivationStatePolicy.IsPending(Record(pending: ActivationMode.FILTER_RESTART)));
    }

    [Fact]
    public void Apply_WithoutPending_IsRefused_WithReason()
    {
        (SettingActivationRecord? applied, AuthorizationDecision decision) =
            ActivationStatePolicy.Apply(Record(pending: null), Now);

        Assert.Null(applied);
        Assert.False(decision.Allowed);
        Assert.Contains("no pending apply", decision.Reason);
    }

    [Fact]
    public void Apply_WithPending_MarksAppliedAndClearsPending()
    {
        (SettingActivationRecord? applied, AuthorizationDecision decision) =
            ActivationStatePolicy.Apply(Record(pending: ActivationMode.NEXT_LOGIN, saved: "120", effective: "300"), Now);

        Assert.True(decision.Allowed, decision.Reason);
        Assert.NotNull(applied);
        Assert.Equal("120", applied!.EffectiveValue);
        Assert.Null(applied.PendingActivation);
        Assert.Equal("applied", applied.LastApplyResult);
        Assert.Equal(Now, applied.LastApplyUtc);
        Assert.Contains("NEXT_LOGIN", decision.Reason);
    }

    [Fact]
    public void MarkFailed_RecordsReason_HonestFailure()
    {
        SettingActivationRecord failed = ActivationStatePolicy.MarkFailed(
            Record(pending: ActivationMode.DATABASE_MIGRATION), "migration 0002 not applied", Now);

        Assert.Equal("failed: migration 0002 not applied", failed.LastApplyResult);
        Assert.NotNull(failed.PendingActivation); // still pending — failure did not fake success
    }
}

public class AuditEventTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void FromDecision_DenialsCarryReason()
    {
        var principal = new OperatorPrincipal("op-1", "cust-1", PanelPermission.FeatureConfigWrite, Now.AddMinutes(5));
        var denied = AuthorizationDecision.Deny("cross-tenant access denied (cust-1 → cust-2)");

        AuditEvent audit = AuditEvent.FromDecision(denied, AuditCategory.SettingChange, principal, "cust-2", Now, "AUTO-011", "NOTICE-SEND");

        Assert.Equal(AuditOutcome.Denied, audit.Outcome);
        Assert.Equal("cust-1", audit.ActorTenantId);
        Assert.Equal("cust-2", audit.TargetTenantId);
        Assert.Equal("AUTO-011", audit.FeatureId);
        Assert.Contains("cross-tenant", audit.Detail);
        Assert.True(audit.Validate().Allowed, audit.Validate().Reason);
    }

    [Fact]
    public void Validate_RejectsEmptyDetail_OrMissingActor()
    {
        var empty = new AuditEvent
        {
            EventId = Guid.NewGuid(), EventUtc = Now, Category = AuditCategory.System,
            Outcome = AuditOutcome.Executed, ActorType = AuditActorType.System, ActorOperatorId = "op-1", Detail = "",
        };
        Assert.False(empty.Validate().Allowed);

        var noActor = empty with { Detail = "ok", ActorOperatorId = "" };
        Assert.False(noActor.Validate().Allowed);
    }

    [Fact]
    public void ValidEvent_Passes()
    {
        var evt = new AuditEvent
        {
            EventId = Guid.NewGuid(), EventUtc = Now, Category = AuditCategory.GatewayNotice,
            Outcome = AuditOutcome.Executed, ActorType = AuditActorType.Plugin, ActorOperatorId = "system", Detail = "notice injected (total=2)",
        };
        Assert.True(evt.Validate().Allowed, evt.Validate().Reason);
        Assert.NotEqual(Guid.Empty, evt.EventId);
    }
}
