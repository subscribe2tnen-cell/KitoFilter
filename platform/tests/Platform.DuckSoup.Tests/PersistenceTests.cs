using API;
using API.Server;
using Platform.Contracts;
using Platform.DuckSoup;
using Platform.Database;
using Platform.Modules.NoticeModule;
using Xunit;

namespace Platform.DuckSoup.Tests;

public sealed class FakePersistence : IPersistence
{
    private readonly object _gate = new();

    public List<(SettingDescriptor Descriptor, SettingSnapshot Snapshot, string ScopeType, string ScopeId)> Settings { get; } = new();
    public List<ActionRequestSnapshot> Actions { get; } = new();
    public List<AuditEvent> Audits { get; } = new();

    public bool IsAvailable => true;

    public Task<PersistenceOutcome> SaveSettingSnapshotAsync(SettingDescriptor descriptor, SettingSnapshot snapshot, string scopeType, string scopeId, CancellationToken cancellationToken)
    {
        lock (_gate) Settings.Add((descriptor, snapshot, scopeType, scopeId));
        return Task.FromResult(PersistenceOutcome.Ok());
    }

    public Task<PersistenceOutcome> SaveActionRequestAsync(ActionRequestSnapshot request, CancellationToken cancellationToken)
    {
        lock (_gate) Actions.Add(request);
        return Task.FromResult(PersistenceOutcome.Ok());
    }

    public Task<PersistenceOutcome> SaveAuditEventAsync(AuditEvent auditEvent, CancellationToken cancellationToken)
    {
        lock (_gate) Audits.Add(auditEvent);
        return Task.FromResult(PersistenceOutcome.Ok());
    }
}

public class NullPersistenceTests
{
    [Fact]
    public void NullPersistence_ReportsUnavailable_AndSkips()
    {
        IPersistence persistence = NullPersistence.Instance;
        Assert.False(persistence.IsAvailable);
        PersistenceOutcome outcome = persistence.SaveActionRequestAsync(
            new ActionRequestSnapshot(Guid.NewGuid(), "k", "A", "p", Array.Empty<string>(), ActionRequestStatus.Pending, 0, DateTimeOffset.UtcNow, null, null),
            CancellationToken.None).GetAwaiter().GetResult();
        Assert.True(outcome.Skipped);
        Assert.False(outcome.Succeeded);
    }
}

public class PersistenceWiringTests
{
    [Fact]
    public void Module_DefaultPersistence_IsNullPersistence()
    {
        var module = new TestModule();
        Assert.False(module.Persistence.IsAvailable);
        module.OnEnable();
        Assert.Null(module.Settings.Sink);
        Assert.Null(module.Actions.Sink);
    }

    [Fact]
    public void Module_WithPersistence_WiresSinks_OnEnable()
    {
        var fake = new FakePersistence();
        var module = new TestModule { Persistence = fake };
        module.OnEnable();
        Assert.Same(fake, module.Settings.Sink);
        Assert.Same(fake, module.Actions.Sink);
    }

    [Fact]
    public async Task SettingChanges_AreWrittenThrough()
    {
        var fake = new FakePersistence();
        var module = new TestModule { Persistence = fake };
        module.OnEnable();

        Assert.True(module.Settings.TrySetValue("AUTO-001", "Interval", "120"));
        await module.Settings.WhenSavesCompleteAsync();

        Assert.NotEmpty(fake.Settings);
        (SettingDescriptor d, SettingSnapshot s, string scopeType, string scopeId) = fake.Settings[^1];
        Assert.Equal("AUTO-001", d.FeatureId);
        Assert.Equal("Interval", d.SettingKey);
        Assert.Equal("120", s.SavedValue);
        Assert.Equal("Global", scopeType);
        Assert.Equal(string.Empty, scopeId);
    }

    [Fact]
    public async Task ActionTransitions_AreWrittenThrough()
    {
        var fake = new FakePersistence();
        var module = new TestModule { Persistence = fake };
        module.OnEnable();

        ActionRequestRecord record = module.Actions.Submit("p-key", "TEST-OP", new[] { "a" });
        module.Actions.TryAuthorize(record.Id);
        await module.Actions.TryExecuteAsync(record.Id, CancellationToken.None);
        await module.Actions.WhenSavesCompleteAsync();

        Assert.True(record.Status == ActionRequestStatus.Succeeded,
            $"status={record.Status} contracts={module.Actions.ContractCount} handlerSet={module.Actions.Handler is not null} " +
            $"tracked={module.Actions.All.Count} savedActions={fake.Actions.Count} found={module.Actions.Find(record.Id) is not null}");
        Assert.True(fake.Actions.Count >= 3); // submit + authorize + succeeded (write-through order is nondeterministic)
        Assert.Contains(fake.Actions, a => a.Status == ActionRequestStatus.Succeeded && a.ActionId == "TEST-OP");
        Assert.Contains(fake.Actions, a => a.Status == ActionRequestStatus.Pending);
        ActionRequestSnapshot succeeded = fake.Actions.Last(a => a.Status == ActionRequestStatus.Succeeded);
        Assert.Contains("a", succeeded.Args);
        Assert.False(string.IsNullOrWhiteSpace(succeeded.PrincipalId));
    }
}

public class FilterDbPersistenceTests
{
    private const string InjectionSentinel = "'; DROP TABLE filter.SettingValue;--";

    [Fact]
    public void SettingParameters_NeverEmbedValuesIntoSqlText()
    {
        var descriptor = new SettingDescriptor
        {
            SettingKey = "NoticeText", FeatureId = "AUTO-011", ValueType = "string",
            DefaultValue = InjectionSentinel, ActivationMode = ActivationMode.IMMEDIATE, Owner = ComponentOwner.DuckSoupPlugin,
        };
        var snapshot = new SettingSnapshot { SettingKey = "NoticeText", SavedValue = InjectionSentinel, EffectiveValue = InjectionSentinel };

        List<(string Name, object? Value)> parameters = FilterDbPersistence.BuildSettingParameters(descriptor, snapshot, "Global", "");
        string sql = FilterDbPersistence.SettingValueUpdateSql + FilterDbPersistence.SettingDefinitionInsertSql + FilterDbPersistence.FeatureInsertSql;

        Assert.DoesNotContain(InjectionSentinel, sql);
        Assert.Contains(parameters, p => p.Name == "@SavedValue" && Equals(p.Value, InjectionSentinel));
        Assert.Contains("filter.SettingDefinition", sql);
        Assert.Contains("filter.FeatureDefinition", sql);
    }

    [Fact]
    public void ActionParameters_NeverEmbedValuesIntoSqlText()
    {
        var request = new ActionRequestSnapshot(
            Guid.NewGuid(), "key-1", "NOTICE-SEND", "console",
            new[] { InjectionSentinel }, ActionRequestStatus.Succeeded, 1,
            DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, null);

        List<(string Name, object? Value)> parameters = FilterDbPersistence.BuildActionParameters(request);
        string sql = FilterDbPersistence.ActionRequestInsertSql + FilterDbPersistence.ActionRequestUpdateSql;

        Assert.DoesNotContain(InjectionSentinel, sql);
        Assert.Contains(parameters, p => p.Name == "@Payload" && ((string)p.Value!).Contains("DROP TABLE"));
        Assert.Contains(parameters, p => p.Name == "@Status" && Equals(p.Value, (byte)ActionRequestStatus.Succeeded));
        Assert.Contains("filter.ActionRequest", sql);
    }

    [Fact]
    public void PendingActivation_ImmediateMapsToNull()
    {
        var descriptor = new SettingDescriptor
        {
            SettingKey = "K", FeatureId = "AUTO-011", ValueType = "string", DefaultValue = "d",
            ActivationMode = ActivationMode.IMMEDIATE, Owner = ComponentOwner.DuckSoupPlugin,
        };
        var snapshot = new SettingSnapshot { SettingKey = "K", SavedValue = "d", EffectiveValue = "d", PendingActivation = ActivationMode.IMMEDIATE };
        List<(string Name, object? Value)> parameters = FilterDbPersistence.BuildSettingParameters(descriptor, snapshot, "Global", "");
        Assert.Contains(parameters, p => p.Name == "@PendingActivation" && p.Value is null);
    }

    [Fact]
    public void PendingActivation_FilterRestartMapsTo6()
    {
        var descriptor = new SettingDescriptor
        {
            SettingKey = "K", FeatureId = "AUTO-011", ValueType = "string", DefaultValue = "d",
            ActivationMode = ActivationMode.IMMEDIATE, Owner = ComponentOwner.DuckSoupPlugin,
        };
        var snapshot = new SettingSnapshot { SettingKey = "K", SavedValue = "d", EffectiveValue = null, PendingActivation = ActivationMode.FILTER_RESTART };
        List<(string Name, object? Value)> parameters = FilterDbPersistence.BuildSettingParameters(descriptor, snapshot, "Global", "");
        Assert.Contains(parameters, p => p.Name == "@PendingActivation" && Equals(p.Value, (byte)6));
    }

    [Fact]
    public void ToSnapshot_DeadLetterReason_OnlyWhenDeadLettered()
    {
        var tracker = new ActionRequestTracker();
        tracker.TryRegisterContract(new ActionContract
        {
            ActionId = "TEST-OP", FeatureId = "AUTO-001", MinArgs = 0, MaxArgs = 2,
            Executor = ComponentOwner.DuckSoupPlugin, ActivationMode = ActivationMode.IMMEDIATE,
        });
        tracker.Handler = (_, _) => Task.FromResult(false);

        ActionRequestRecord record = tracker.Submit("dl-key", "TEST-OP", Array.Empty<string>());
        tracker.TryAuthorize(record.Id);
        for (int i = 0; i < 3; i++)
            tracker.TryExecuteAsync(record.Id, CancellationToken.None).GetAwaiter().GetResult();

        Assert.Equal(ActionRequestStatus.DeadLettered, record.Status);
        ActionRequestSnapshot snapshot = record.ToSnapshot("console");
        Assert.Equal(ActionRequestStatus.DeadLettered, snapshot.Status);
        Assert.NotNull(snapshot.DeadLetterReason);
        Assert.Equal(3, snapshot.RetryCount);
    }
}

public class NoticeBroadcastTests
{
    [Fact]
    public void Notice_WithoutHostServices_FailsHonestly()
    {
        var module = new NoticeModule();
        module.OnEnable();
        Assert.Null(module.BroadcastImplementation);

        ActionRequestRecord record = module.Actions.Submit("n1", "NOTICE-SEND", new[] { "hello" });
        module.Actions.TryAuthorize(record.Id);
        Assert.False(module.Actions.TryExecuteAsync(record.Id, CancellationToken.None).GetAwaiter().GetResult());
        Assert.Equal(ActionRequestStatus.Failed, record.Status);
    }

    [Fact]
    public void Notice_WithBroadcast_DeliversAndSucceeds()
    {
        var module = new NoticeModule();
        module.OnEnable();
        int calls = 0;
        string? sent = null;
        module.BroadcastImplementation = text => { calls++; sent = text; return Task.FromResult(2); };

        ActionRequestRecord record = module.Actions.Submit("n2", "NOTICE-SEND", new[] { "hello", "world" });
        module.Actions.TryAuthorize(record.Id);
        Assert.True(module.Actions.TryExecuteAsync(record.Id, CancellationToken.None).GetAwaiter().GetResult());

        Assert.Equal(1, calls);
        Assert.Equal("hello world", sent);
        Assert.Equal(ActionRequestStatus.Succeeded, record.Status);
    }

    [Fact]
    public void Notice_CommandRegistration_IncludesNoticeCommand()
    {
        var module = new NoticeModule();
        module.OnEnable();
        List<API.Command.Command> commands = module.RegisterCommands();
        Assert.Equal(2, commands.Count);
        Assert.Contains(commands, c => c.GetName() == "platform");
        Assert.Contains(commands, c => c.GetName() == "notice");
    }
}
