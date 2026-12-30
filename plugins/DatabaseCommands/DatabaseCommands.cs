using API;
using API.Command;
using API.Database;
using DuckDbContext = API.Database.Context.DuckSoup;
using API.Plugin;
using API.Server;
using Database;
using API.Database.DuckSoup;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace DatabaseCommands;

/// <summary>
/// Read-only operator console over the filter's own DB (Context.DuckSoup — GlobalSetting,
/// Service, User tables). ADMIN console only: no game-database access, no raw SQL, no
/// client-facing surface (AGENT.md §3.2/§3.5/§12). Password hashes/salts are NEVER read
/// or displayed (§12: secrets must not be logged). Every query is LINQ (parameterized);
/// when no DB is configured the commands report that honestly instead of failing loudly.
/// </summary>
/// <summary>Shared honest guard: commands refuse with a logged reason when no filter DB is configured.</summary>
internal static class DbGuard
{
    internal static bool Configured => DuckContext.ConnectionStrings.ContainsKey(typeof(DuckDbContext));

    internal static bool Guard()
    {
        if (Configured) return true;
        Log.Warning("[DatabaseCommands] no filter DB configured — command refused honestly (nothing read)");
        return false;
    }
}

public class DatabaseCommands : IPlugin
{
    public void OnEnable()
    {
        Log.Information("[DatabaseCommands] read-only admin commands registered: dbsettings, dbservices, dbusers (DB configured: {0})", DbGuard.Configured);
    }

    public void OnServerStart(IFakeServer server)
    {
    }

    public List<Command> RegisterCommands()
    {
        return new List<Command> { new DbSettingsCommand(), new DbServicesCommand(), new DbUsersCommand() };
    }

    public void Dispose()
    {
    }

    public string Name => "DatabaseCommands";
    public string Version => "1.1.0";
    public string Author => "KitoFilter platform-agent";
    public ServerType ServerType => ServerType.None;
}

/// <summary>"dbsettings [prefix]" — list GlobalSetting rows (the filter's own settings store).</summary>
public class DbSettingsCommand : Command
{
    public DbSettingsCommand()
        : base("dbsettings", "dbsettings [prefix]", "List filter GlobalSetting entries (read-only)")
    {
    }

    public override void Execute(string[]? args)
    {
        if (!DbGuard.Guard()) return;

        string? prefix = args is { Length: > 0 } ? args[0] : null;

        using DuckDbContext context = new();
        var query = context.GlobalSettings.AsQueryable();
        if (!string.IsNullOrWhiteSpace(prefix))
        {
            query = query.Where(s => s.key.StartsWith(prefix));
        }

        List<GlobalSetting> rows = query.OrderBy(s => s.key).Take(100).ToList();
        Log.Information("[DatabaseCommands] GlobalSetting rows ({0} shown):", rows.Count);
        foreach (GlobalSetting row in rows)
        {
            string value = row.value?.Length > 60 ? row.value[..60] + "…" : row.value ?? "";
            Log.Information("  {0} = {1}", row.key, value);
        }
    }
}

/// <summary>"dbservices" — list configured filter services (topology view, read-only).</summary>
public class DbServicesCommand : Command
{
    public DbServicesCommand()
        : base("dbservices", "dbservices", "List configured filter services (read-only)")
    {
    }

    public override void Execute(string[]? args)
    {
        if (!DbGuard.Guard()) return;

        using DuckDbContext context = new();
        List<Service> rows = context.Services.OrderBy(s => s.ServiceId).Take(50).ToList();
        Log.Information("[DatabaseCommands] Service rows ({0}):", rows.Count);
        foreach (Service row in rows)
        {
            Log.Information("  #{0} {1} type={2} bind={3} remote={4} autoStart={5}",
                row.ServiceId, row.Name, row.ServerType, row.BindPort, row.RemotePort, row.AutoStart);
        }
    }
}

/// <summary>"dbusers" — list operator accounts (identity only — no password material, §12).</summary>
public class DbUsersCommand : Command
{
    public DbUsersCommand()
        : base("dbusers", "dbusers", "List operator accounts: username + role only (secrets never displayed)")
    {
    }

    public override void Execute(string[]? args)
    {
        if (!DbGuard.Guard()) return;

        using DuckDbContext context = new();
        List<User> rows = context.Users.OrderBy(u => u.username).Take(100).ToList();
        Log.Information("[DatabaseCommands] User accounts ({0}) — username/role only:", rows.Count);
        foreach (User row in rows)
        {
            Log.Information("  {0} role={1}", row.username, row.Role);
        }
    }
}
