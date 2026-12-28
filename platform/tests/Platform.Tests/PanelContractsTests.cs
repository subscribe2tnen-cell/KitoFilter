using Platform.Contracts;
using Xunit;

namespace Platform.Tests;

/// <summary>
/// ADMIN-009 (RBAC matrix) + ADMIN-016 (license checks) contract tests — the unit tests
/// the catalog rows require. Pure policy: no host services, no DB (B-2 not needed here).
/// </summary>
public class PanelAuthorizationTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);

    private static OperatorPrincipal TenantOperator(PanelPermission perms, string tenant = "cust-1")
        => new("op-1", tenant, perms, Now.AddHours(1));

    private static OperatorPrincipal CentralOperator(PanelPermission perms)
        => new("op-central", null, perms, Now.AddHours(1));

    // ---- ADMIN-009: RBAC matrix ----

    [Theory]
    [InlineData(PanelPermission.FeatureConfigRead)]
    [InlineData(PanelPermission.FeatureConfigWrite)]
    [InlineData(PanelPermission.RuntimeStateRead)]
    [InlineData(PanelPermission.HealthRead)]
    [InlineData(PanelPermission.EventScheduleManage)]
    [InlineData(PanelPermission.PlayerAdmin)]
    [InlineData(PanelPermission.NoticeSend)]
    [InlineData(PanelPermission.AuditRead)]
    [InlineData(PanelPermission.AssetStatusRead)]
    public void CustomerScope_PermissionHeld_AndSameTenant_Allows(PanelPermission permission)
    {
        AuthorizationDecision decision = PanelAuthorization.Decide(TenantOperator(permission), permission, "cust-1", Now);
        Assert.True(decision.Allowed, decision.Reason);
    }

    [Theory]
    [InlineData(PanelPermission.CentralCustomerManage)]
    [InlineData(PanelPermission.CentralLicenseIssue)]
    [InlineData(PanelPermission.CentralLicenseRevoke)]
    [InlineData(PanelPermission.CentralReleaseRollout)]
    [InlineData(PanelPermission.CentralTenantHealthRead)]
    [InlineData(PanelPermission.CentralOperatorManage)]
    [InlineData(PanelPermission.SensitiveActionApproval)]
    public void CentralScope_PermissionHeld_ByCentralOperator_Allows(PanelPermission permission)
    {
        AuthorizationDecision decision = PanelAuthorization.Decide(CentralOperator(permission), permission, "cust-1", Now);
        Assert.True(decision.Allowed, decision.Reason);
    }

    [Fact]
    public void CrossTenant_CustomerOperator_Denied()
    {
        AuthorizationDecision decision = PanelAuthorization.Decide(
            TenantOperator(PanelPermission.FeatureConfigWrite, "cust-1"), PanelPermission.FeatureConfigWrite, "cust-2", Now);
        Assert.False(decision.Allowed);
        Assert.Contains("cross-tenant", decision.Reason); // mandatory reason (§12 auditability)
    }

    [Fact]
    public void TenantOperator_UsingCentralPermission_Denied()
    {
        AuthorizationDecision decision = PanelAuthorization.Decide(
            TenantOperator(PanelPermission.CentralLicenseIssue), PanelPermission.CentralLicenseIssue, "cust-1", Now);
        Assert.False(decision.Allowed);
        Assert.Contains("central-scope", decision.Reason);
    }

    [Fact]
    public void CentralOperator_UsingCustomerScopePermission_Denied()
    {
        AuthorizationDecision decision = PanelAuthorization.Decide(
            CentralOperator(PanelPermission.PlayerAdmin), PanelPermission.PlayerAdmin, "cust-1", Now);
        Assert.False(decision.Allowed);
        Assert.Contains("central operator", decision.Reason);
    }

    [Fact]
    public void MissingPermission_Denied_WithReason()
    {
        AuthorizationDecision decision = PanelAuthorization.Decide(
            TenantOperator(PanelPermission.FeatureConfigRead), PanelPermission.FeatureConfigWrite, "cust-1", Now);
        Assert.False(decision.Allowed);
        Assert.Contains("not held", decision.Reason);
    }

    [Fact]
    public void ExpiredSession_Denied_EvenWithPermission()
    {
        var expired = new OperatorPrincipal("op-1", "cust-1", PanelPermission.FeatureConfigWrite, Now.AddSeconds(-1));
        AuthorizationDecision decision = PanelAuthorization.Decide(expired, PanelPermission.FeatureConfigWrite, "cust-1", Now);
        Assert.False(decision.Allowed);
        Assert.Contains("expired", decision.Reason); // expiry checked before permissions
    }

    [Fact]
    public void NoPrincipal_OrNoTarget_Denied()
    {
        Assert.False(PanelAuthorization.Decide(null, PanelPermission.AuditRead, "cust-1", Now).Allowed);
        Assert.False(PanelAuthorization.Decide(TenantOperator(PanelPermission.AuditRead), PanelPermission.AuditRead, "", Now).Allowed);
    }

    [Fact]
    public void IsCentralPermission_ClassifiesBothScopes()
    {
        Assert.True(PanelAuthorization.IsCentralPermission(PanelPermission.CentralLicenseIssue));
        Assert.True(PanelAuthorization.IsCentralPermission(PanelPermission.SensitiveActionApproval));
        Assert.False(PanelAuthorization.IsCentralPermission(PanelPermission.FeatureConfigWrite));
        Assert.False(PanelAuthorization.IsCentralPermission(PanelPermission.None));
    }
}

public class LicensePolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);

    private static LicenseEntitlement License(
        LicenseStatus status = LicenseStatus.Draft,
        DateTimeOffset? expires = null,
        string customer = "cust-1",
        string installation = "inst-1")
        => new(Guid.NewGuid(), customer, installation, "tier-standard", status, null, Now.AddDays(-1),
            status == LicenseStatus.Draft ? null : Now.AddDays(-1), expires);

    // ---- ADMIN-016: license state machine ----

    [Theory]
    [InlineData(LicenseStatus.Draft, LicenseStatus.Active, true)]     // activate
    [InlineData(LicenseStatus.Active, LicenseStatus.Suspended, true)] // suspend
    [InlineData(LicenseStatus.Suspended, LicenseStatus.Active, true)] // resume
    [InlineData(LicenseStatus.Active, LicenseStatus.Revoked, true)]   // revoke
    [InlineData(LicenseStatus.Suspended, LicenseStatus.Revoked, true)]
    [InlineData(LicenseStatus.Draft, LicenseStatus.Suspended, false)]
    [InlineData(LicenseStatus.Draft, LicenseStatus.Revoked, false)]
    [InlineData(LicenseStatus.Active, LicenseStatus.Expired, false)]  // expiry is not manual
    [InlineData(LicenseStatus.Revoked, LicenseStatus.Active, false)]  // terminal
    [InlineData(LicenseStatus.Expired, LicenseStatus.Active, false)]  // terminal
    public void Transition_Matrix_MatchesPolicy(LicenseStatus from, LicenseStatus to, bool expected)
        => Assert.Equal(expected, LicensePolicy.CanTransition(from, to));

    [Fact]
    public void PastExpiry_EvaluatesExpired_WithoutManualStep()
    {
        LicenseEntitlement license = License(LicenseStatus.Active, expires: Now.AddDays(-1));
        Assert.Equal(LicenseStatus.Expired, LicensePolicy.Evaluate(license, Now));
    }

    [Fact]
    public void FutureExpiry_KeepsStoredStatus()
    {
        LicenseEntitlement license = License(LicenseStatus.Suspended, expires: Now.AddDays(30));
        Assert.Equal(LicenseStatus.Suspended, LicensePolicy.Evaluate(license, Now));
    }

    [Fact]
    public void TerminalStates_NeverUnexpired()
    {
        LicenseEntitlement revoked = License(LicenseStatus.Revoked);
        LicenseEntitlement expired = License(LicenseStatus.Expired);
        Assert.Equal(LicenseStatus.Revoked, LicensePolicy.Evaluate(revoked, Now));
        Assert.Equal(LicenseStatus.Expired, LicensePolicy.Evaluate(expired, Now));
    }

    [Fact]
    public void NoExpiryDate_NeverAutoExpires()
    {
        LicenseEntitlement license = License(LicenseStatus.Active, expires: null);
        Assert.Equal(LicenseStatus.Active, LicensePolicy.Evaluate(license, Now.AddYears(5)));
    }

    // ---- usability gate ----

    [Fact]
    public void Usable_ActiveLicense_OnBoundInstallation()
    {
        AuthorizationDecision decision = LicensePolicy.CheckUsable(License(LicenseStatus.Active), "cust-1", "inst-1", Now);
        Assert.True(decision.Allowed, decision.Reason);
    }

    [Fact]
    public void Unusable_WrongInstallation()
    {
        AuthorizationDecision decision = LicensePolicy.CheckUsable(License(LicenseStatus.Active), "cust-9", "inst-9", Now);
        Assert.False(decision.Allowed);
        Assert.Contains("different installation", decision.Reason);
    }

    [Fact]
    public void Unusable_SuspendedOrExpired()
    {
        Assert.False(LicensePolicy.CheckUsable(License(LicenseStatus.Suspended), "cust-1", "inst-1", Now).Allowed);
        Assert.False(LicensePolicy.CheckUsable(
            License(LicenseStatus.Active, expires: Now.AddDays(-2)), "cust-1", "inst-1", Now).Allowed);
    }

    // ---- key handling: SHA-256 hash only (ADMIN-016) ----

    [Fact]
    public void FromKey_NeverCarriesTheRawKey()
    {
        const string raw = "KITO-TEST-KEY-0001";
        LicenseKeyReference reference = LicenseKeyReference.FromKey(raw);

        Assert.NotEqual(raw, reference.KeyHashSha256);                 // hash, not the key
        Assert.DoesNotContain(raw, reference.KeyHashSha256, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(64, reference.KeyHashSha256.Length);              // SHA-256 hex
        Assert.Equal("0001", reference.KeyLast4);
    }

    [Fact]
    public void FromKey_Deterministic_AndSaltsNotRequiredForRef()
    {
        Assert.Equal(
            LicenseKeyReference.FromKey("KITO-TEST-KEY-0002").KeyHashSha256,
            LicenseKeyReference.FromKey("KITO-TEST-KEY-0002").KeyHashSha256);
    }

    [Theory]
    [InlineData("")]
    [InlineData("short")]
    public void FromKey_RejectsInvalidKeys(string raw)
        => Assert.Throws<ArgumentException>(() => LicenseKeyReference.FromKey(raw));
}
