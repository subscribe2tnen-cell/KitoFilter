using API;
using API.Command;
using API.Database;
using DuckDbContext = API.Database.Context.DuckSoup;
using API.Extensions;
using API.Plugin;
using API.Server;
using API.ServiceFactory;
using API.Database.DuckSoup;
using Microsoft.EntityFrameworkCore;
using Serilog;

namespace AutoNotice;

/// <summary>
/// Reference auto-notice broadcaster (plugins-repo implementation following the IPLimit
/// style; the product-grade version lives in platform/src/Modules/NoticeModule as AUTO-011).
/// Real PeriodicTimer broadcast to every AgentSession via SendNotice (SERVER_CHAT_UPDATE,
/// ChatType.Notice). Settings persist in the filter's own GlobalSetting table via the
/// verified write-on-read helper — original game databases are never touched (AGENT.md §3.2).
/// Honest semantics (§10): text changes apply on the NEXT tick (IMMEDIATE-like); interval
/// changes need a plugin reload (FILTER_RESTART-like — logged, never hot-swapped silently).
/// </summary>
public class AutoNotice : IPlugin
{
    private IServerManager _serverManager { get; set; } = null!;
    private ISharedObjects _sharedObjects { get; set; } = null!;
    private CancellationTokenSource? _cts;
    private Task? _loop;
    private int _intervalSeconds;
    private string _text = string.Empty;
    private long _deliveredTotal;
    private long _failedTotal;

    public void OnEnable()
    {
        _serverManager = ServiceFactory.Load<IServerManager>(typeof(IServerManager));
        _sharedObjects = ServiceFactory.Load<ISharedObjects>(typeof(ISharedObjects));

        _intervalSeconds = int.Parse(DatabaseHelper.GetSettingOrDefault("AutoNotice.IntervalSeconds", "300"));
        _text = DatabaseHelper.GetSettingOrDefault("AutoNotice.NoticeText", string.Empty);

        if (_intervalSeconds <= 0)
        {
            Log.Information("[AutoNotice] scheduler disabled: IntervalSeconds={0} (<=0 means no periodic broadcast)", _intervalSeconds);
            return;
        }

        StartLoop();
    }

    public void OnServerStart(IFakeServer server)
    {
    }

    private void StartLoop()
    {
        if (_cts is not null) return;

        _cts = new CancellationTokenSource();
        _loop = Task.Run(() => RunLoopAsync(_cts.Token));
        Log.Information("[AutoNotice] scheduler started: broadcast every {0}s", _intervalSeconds);
    }

    private void StopLoop()
    {
        if (_cts is null) return;

        _cts.Cancel();
        try
        {
            _loop?.GetAwaiter().GetResult(); // deterministic teardown inside Dispose
        }
        catch
        {
            // loop ends via cancellation; a second cancellation is benign
        }

        _cts.Dispose();
        _cts = null;
        _loop = null;
        Log.Information("[AutoNotice] scheduler stopped");
    }

    private async Task RunLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            using PeriodicTimer timer = new(TimeSpan.FromSeconds(_intervalSeconds));
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                try
                {
                    await BroadcastOnceAsync(cancellationToken);
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "[AutoNotice] broadcast tick failed — loop continues");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // normal shutdown path
        }
    }

    private async Task BroadcastOnceAsync(CancellationToken cancellationToken)
    {
        string text = _text;
        if (string.IsNullOrWhiteSpace(text))
        {
            Log.Information("[AutoNotice] tick skipped: NoticeText empty — nothing sent, nothing pretended");
            return;
        }

        int delivered = 0;
        int failed = 0;
        foreach (var session in _sharedObjects.AgentSessions)
        {
            try
            {
                await session.SendNotice(text);
                delivered++;
            }
            catch (Exception ex)
            {
                failed++;
                Log.Error(ex, "[AutoNotice] notice delivery to session failed");
            }
        }

        Interlocked.Add(ref _deliveredTotal, delivered);
        Interlocked.Add(ref _failedTotal, failed);
        Log.Information("[AutoNotice] broadcast delivered={0} failed={1} online={2} totals(d/f)={3}/{4}",
            delivered, failed, _sharedObjects.AgentSessions.Count, Interlocked.Read(ref _deliveredTotal), Interlocked.Read(ref _failedTotal));
    }

    public List<Command> RegisterCommands()
    {
        return new List<Command> { new AutoNoticeCommand(this) };
    }

    /// <summary>Current interval (seconds) as loaded at enable time; 0 = disabled.</summary>
    public int IntervalSeconds => _intervalSeconds;

    /// <summary>Current notice text (may be empty — ticks skip honestly).</summary>
    public string NoticeText => _text;

    public void TryStart()
    {
        if (_intervalSeconds <= 0)
        {
            Log.Information("[AutoNotice] start refused: IntervalSeconds={0} (<=0) — set an interval first", _intervalSeconds);
            return;
        }

        StartLoop();
    }

    public void TryStop() => StopLoop();

    public void SetNoticeText(string text)
    {
        _text = text;

        using DuckDbContext context = new();
        GlobalSetting? setting = context.GlobalSettings.FirstOrDefault(o => o.key == "AutoNotice.NoticeText");
        if (setting is null)
        {
            context.GlobalSettings.Add(new GlobalSetting { key = "AutoNotice.NoticeText", value = text });
        }
        else
        {
            setting.value = text;
        }

        context.SaveChanges();
    }

    public void Dispose()
    {
        StopLoop();
    }

    public string Name => "AutoNotice";
    public string Version => "1.1.0";
    public string Author => "KitoFilter platform-agent";
    public ServerType ServerType => ServerType.GatewayServer;
}

/// <summary>
/// Operator console command "autonotice": status | start | stop | text &lt;text&gt; | interval &lt;n&gt;.
/// Console operators are the trust source (same level as DuckSoup core admin commands);
/// every change is logged. Interval changes persist and need a plugin reload to apply —
/// the command says so instead of pretending live-apply (AGENT.md §10).
/// </summary>
public class AutoNoticeCommand : Command
{
    private readonly AutoNotice _plugin;

    public AutoNoticeCommand(AutoNotice plugin)
        : base("autonotice", "autonotice <status|start|stop|text <text>|interval <seconds>>", "Auto-notice scheduler control (reference plugin)")
    {
        _plugin = plugin;
    }

    public override void Execute(string[]? args)
    {
        string sub = args is { Length: > 0 } ? args[0].ToLowerInvariant() : "status";

        switch (sub)
        {
            case "status":
                Log.Information("[AutoNotice] status: text-set={0} interval={1}s totals(d/f) unavailable-in-command",
                    !string.IsNullOrWhiteSpace(_plugin.NoticeText), _plugin.IntervalSeconds);
                break;

            case "start":
                _plugin.TryStart();
                break;

            case "stop":
                _plugin.TryStop();
                break;

            case "text" when args is { Length: >= 2 }:
                string text = string.Join(' ', args[1..]);
                _plugin.SetNoticeText(text);
                Log.Information("[AutoNotice] text updated ({0} chars) — applies on the next tick", text.Length);
                break;

            case "interval" when args is { Length: 2 } && int.TryParse(args[1], out int seconds):
                SetInterval(seconds);
                break;

            default:
                Log.Information("[AutoNotice] usage: autonotice <status|start|stop|text <text>|interval <seconds>>");
                break;
        }
    }

    private void SetInterval(int seconds)
    {
        if (seconds <= 0)
        {
            Log.Information("[AutoNotice] interval must be >0 (got {0}) — scheduler stays disabled at 0", seconds);
            return;
        }

        using DuckDbContext context = new();
        GlobalSetting? setting = context.GlobalSettings.FirstOrDefault(o => o.key == "AutoNotice.IntervalSeconds");
        if (setting is null)
        {
            context.GlobalSettings.Add(new GlobalSetting { key = "AutoNotice.IntervalSeconds", value = seconds.ToString() });
        }
        else
        {
            setting.value = seconds.ToString();
        }

        context.SaveChanges();
        Log.Information("[AutoNotice] interval persisted: {0}s — plugin reload required to apply (honest: no silent hot-swap)", seconds);
    }
}
