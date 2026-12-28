using System.Security.Cryptography;
using System.Text;

namespace Platform.Contracts;

// CMP/CAP boundary contracts (contracts-v1 extension). AGENT.md §3.3/§3.4 define the two
// panels as separate trust domains; §12 mandates RBAC, tenant isolation, least privilege,
// audit and "secrets must not be logged". Catalog rows: ADMIN-009 (RBAC & sessions —
// unit: RBAC matrix), ADMIN-016 (customer/license/release mgmt — unit: license checks,
// SHA-256 key hash only). These are CONTRACTS + policy, not panel implementations:
// both panel frontends remain RESEARCH (see Documentation/Architecture/CUSTOMER_AND_
// CENTRAL_PANEL_BOUNDARIES.md). Tests: Platform.Tests/PanelContractsTests.cs.

/// <summary>
/// Panel operation permissions, split by trust domain (AGENT.md §3.3 vs §3.4).
/// Central* and SensitiveActionApproval are CAP-only and may only be held/exercised by
/// operators without a tenant scope; every other permission is customer-scope (CMP) and
/// is enforced per-target-tenant to guarantee tenant isolation (§12).
/// </summary>
[Flags]
public enum PanelPermission : long
{
    // Management Panel (customer scope, §3.3)
    None = 0,
    FeatureConfigRead = 1L << 0,
    FeatureConfigWrite = 1L << 1,
    RuntimeStateRead = 1L << 2,
    HealthRead = 1L << 3,
    EventScheduleManage = 1L << 4,
    PlayerAdmin = 1L << 5,
    NoticeSend = 1L << 6,
    AuditRead = 1L << 7,
    AssetStatusRead = 1L << 8,

    // Central Admin Panel (product-owner scope, §3.4)
    CentralCustomerManage = 1L << 9,
    CentralLicenseIssue = 1L << 10,
    CentralLicenseRevoke = 1L << 11,
    CentralReleaseRollout = 1L << 12,
    CentralTenantHealthRead = 1L << 13,
    CentralOperatorManage = 1L << 14,
    SensitiveActionApproval = 1L << 15,
}

/// <summary>The operator identity carried by panel/backend sessions. TenantId == null means
/// product-owner (central) scope. SessionExpiresUtc enforces ADMIN-009 session expiry.</summary>
public sealed record OperatorPrincipal(
    string OperatorId,
    string? TenantId,
    PanelPermission Permissions,
    DateTimeOffset SessionExpiresUtc);

/// <summary>Decision with a mandatory reason — denials are never silent (§12 auditability).</summary>
public sealed record AuthorizationDecision(bool Allowed, string Reason)
{
    public static AuthorizationDecision Allow(string reason) => new(true, reason);
    public static AuthorizationDecision Deny(string reason) => new(false, reason);
}

/// <summary>
/// Stateless authorization policy shared by both panels and every backend they call.
/// One code path so a panel control and a direct backend call cannot diverge (§3.3:
/// every control invokes a real backend operation, through the same checks).
/// </summary>
public static class PanelAuthorization
{
    /// <summary>Central-scope (CAP-only) permissions: require a tenant-less operator.</summary>
    public static bool IsCentralPermission(PanelPermission permission)
        => permission is PanelPermission.CentralCustomerManage
            or PanelPermission.CentralLicenseIssue
            or PanelPermission.CentralLicenseRevoke
            or PanelPermission.CentralReleaseRollout
            or PanelPermission.CentralTenantHealthRead
            or PanelPermission.CentralOperatorManage
            or PanelPermission.SensitiveActionApproval;

    /// <summary>
    /// Full decision pipeline: principal present → session valid → permission held →
    /// scope/tenant isolation. Order is deliberate: a forged permission flag on an
    /// expired session still denies (expiry checked before permissions). nowUtc is
    /// injectable so backends and tests share one deterministic code path.
    /// </summary>
    public static AuthorizationDecision Decide(
        OperatorPrincipal? principal, PanelPermission required, string targetTenantId, DateTimeOffset? nowUtc = null)
    {
        DateTimeOffset at = nowUtc ?? DateTimeOffset.UtcNow;

        if (string.IsNullOrWhiteSpace(targetTenantId))
            return AuthorizationDecision.Deny("target tenant not specified");

        if (principal is null)
            return AuthorizationDecision.Deny("no authenticated principal");

        if (principal.SessionExpiresUtc <= at)
            return AuthorizationDecision.Deny($"session expired at {principal.SessionExpiresUtc:O}");

        if (required == PanelPermission.None)
            return AuthorizationDecision.Deny("no permission requested");

        if ((principal.Permissions & required) != required)
            return AuthorizationDecision.Deny($"permission {required} not held");

        if (IsCentralPermission(required))
        {
            if (principal.TenantId is not null)
                return AuthorizationDecision.Deny("central-scope permission exercised by tenant-scoped operator");
            return AuthorizationDecision.Allow($"central permission {required} for tenant {targetTenantId}");
        }

        // Customer scope (CMP): the operator's tenant must match the target tenant exactly.
        if (principal.TenantId is null)
            return AuthorizationDecision.Deny("customer-scope permission exercised by central operator — use central permissions");
        if (!string.Equals(principal.TenantId, targetTenantId, StringComparison.Ordinal))
            return AuthorizationDecision.Deny($"cross-tenant access denied ({principal.TenantId} → {targetTenantId})");

        return AuthorizationDecision.Allow($"customer permission {required} within tenant {targetTenantId}");
    }
}

/// <summary>Lifecycle of a customer installation (ADMIN-016; CAP owns registration, §3.4).</summary>
public enum CustomerStatus : byte
{
    Pending = 0,
    Approved = 1,
    Suspended = 2,
    Terminated = 3,
}

/// <summary>Registered customer installation identity (no secrets; identifiers only).</summary>
public sealed record CustomerInstallation(
    string CustomerId,
    string InstallationId,
    string DisplayName,
    DateTimeOffset RegisteredUtc,
    CustomerStatus Status = CustomerStatus.Pending);

/// <summary>Lifecycle of a license (ADMIN-016). Revoked and Expired are terminal.</summary>
public enum LicenseStatus : byte
{
    Draft = 0,
    Active = 1,
    Suspended = 2,
    Revoked = 3,
    Expired = 4,
}

/// <summary>
/// License reference — SHA-256 hash of the key plus last four characters for support
/// display. The raw key is never stored, logged, or carried in this contract (ADMIN-016:
/// "SHA-256 key hash only"; §12: "secrets must not be hard-coded or logged").
/// </summary>
public sealed record LicenseKeyReference(string KeyHashSha256, string KeyLast4)
{
    /// <summary>Derives the reference from a raw key; the raw value is not retained.</summary>
    public static LicenseKeyReference FromKey(string rawKey)
    {
        if (string.IsNullOrWhiteSpace(rawKey) || rawKey.Length < 8)
            throw new ArgumentException("license key must be at least 8 characters", nameof(rawKey));

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(rawKey));
        string hex = Convert.ToHexString(hash);
        return new LicenseKeyReference(hex, rawKey[^4..]);
    }
}

/// <summary>Entitlement binding one license to one customer installation + feature tier.</summary>
public sealed record LicenseEntitlement(
    Guid LicenseId,
    string CustomerId,
    string InstallationId,
    string FeatureTier,
    LicenseStatus Status,
    string? DeviceBinding,
    DateTimeOffset IssuedUtc,
    DateTimeOffset? ActivatedUtc,
    DateTimeOffset? ExpiresUtc);

/// <summary>
/// License state machine + checks (unit-tested policy; the CAP backend applies the same
/// rules before any persistence). Terminal states: Revoked, Expired.
/// </summary>
public static class LicensePolicy
{
    /// <summary>Allowed manual transitions. Expiry is not manual — see Evaluate.</summary>
    public static bool CanTransition(LicenseStatus from, LicenseStatus to) => (from, to) switch
    {
        (LicenseStatus.Draft, LicenseStatus.Active) => true,        // activate
        (LicenseStatus.Active, LicenseStatus.Suspended) => true,    // suspend
        (LicenseStatus.Suspended, LicenseStatus.Active) => true,    // resume
        (LicenseStatus.Active, LicenseStatus.Revoked) => true,      // revoke
        (LicenseStatus.Suspended, LicenseStatus.Revoked) => true,   // revoke while suspended
        _ => false,                                                  // includes everything out of Revoked/Expired
    };

    /// <summary>
    /// Evaluates the effective status at nowUtc: a non-terminal license past ExpiresUtc
    /// reports Expired (time-based, no manual step needed); otherwise the stored status.
    /// </summary>
    public static LicenseStatus Evaluate(LicenseEntitlement license, DateTimeOffset nowUtc)
    {
        if (license.Status is LicenseStatus.Revoked or LicenseStatus.Expired)
            return license.Status;

        if (license.ExpiresUtc is { } expires && nowUtc > expires)
            return LicenseStatus.Expired;

        return license.Status;
    }

    /// <summary>Combined gate for entitlement use: installation binding + effective status.</summary>
    public static AuthorizationDecision CheckUsable(LicenseEntitlement license, string customerId, string installationId, DateTimeOffset nowUtc)
    {
        if (!string.Equals(license.CustomerId, customerId, StringComparison.Ordinal)
            || !string.Equals(license.InstallationId, installationId, StringComparison.Ordinal))
            return AuthorizationDecision.Deny("license bound to a different installation");

        LicenseStatus effective = Evaluate(license, nowUtc);
        return effective == LicenseStatus.Active
            ? AuthorizationDecision.Allow($"license {license.LicenseId} active for {customerId}/{installationId}")
            : AuthorizationDecision.Deny($"license {license.LicenseId} not usable: {effective}");
    }
}
