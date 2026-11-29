using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ShowCaller.Core.Control;
using ShowCaller.Core.Engine;

namespace ShowCaller.Core.Web;

/// <summary>
/// Vista web na rede: cada departamento abre http://IP:porta/d/&lt;departamento&gt; no tablet ou telemóvel.
/// Só lê snapshots imutáveis — não toca no modelo da UI.
/// </summary>
public sealed class WebServer : IAsyncDisposable
{
    private WebApplication? _app;
    private readonly SnapshotHub _hub;
    private static readonly string ViewHtml = LoadResource("ShowCaller.Core.Web.view.html");
    private static readonly string IndexHtml = LoadResource("ShowCaller.Core.Web.index.html");

    public WebServer(SnapshotHub hub) => _hub = hub;

    public int Port { get; private set; }
    public bool IsRunning => _app is not null;
    public string? LastError { get; private set; }

    /// <summary>Permite GO/BACK a partir do browser (ex.: tablet do diretor de cena).</summary>
    public bool AllowRemoteControl { get; set; }
    public event Action<RemoteAction>? Command;

    public async Task<bool> StartAsync(int port, IPAddress? bind = null)
    {
        await StopAsync().ConfigureAwait(false);
        try
        {
            var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
            {
                ContentRootPath = AppContext.BaseDirectory,
            });
            builder.Logging.ClearProviders();
            builder.WebHost.ConfigureKestrel(k =>
            {
                if (bind is null || bind.Equals(IPAddress.Any)) k.ListenAnyIP(port);
                else { k.Listen(bind, port); k.ListenLocalhost(port); }
            });
            builder.Services.ConfigureHttpJsonOptions(o =>
                o.SerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase);

            var app = builder.Build();
            app.MapGet("/", () => Results.Content(IndexHtml, "text/html; charset=utf-8"));
            app.MapGet("/d/{key}", (string key) => Results.Content(ViewHtml, "text/html; charset=utf-8"));
            app.MapGet("/api/departments", () => Results.Json(_hub.Departments));
            app.MapGet("/api/state/{key}", (string key, HttpContext ctx) =>
            {
                ctx.Response.Headers.CacheControl = "no-store";
                return Results.Json(new { snapshot = _hub.Get(key), labels = _hub.Labels, control = AllowRemoteControl });
            });
            app.MapPost("/api/cmd/{cmd}", (string cmd) =>
            {
                if (!AllowRemoteControl) return Results.StatusCode(403);
                RemoteAction? a = cmd.ToLowerInvariant() switch
                {
                    "go" => new RemoteAction(RemoteCommand.Go, Source: "Web"),
                    "back" => new RemoteAction(RemoteCommand.Back, Source: "Web"),
                    _ => null,
                };
                if (a is null) return Results.NotFound();
                Command?.Invoke(a);
                return Results.Ok();
            });

            await app.StartAsync().ConfigureAwait(false);
            _app = app;
            Port = port;
            LastError = null;
            return true;
        }
        catch (Exception ex)
        {
            LastError = ex.GetBaseException().Message;
            _app = null;
            return false;
        }
    }

    public async Task StopAsync()
    {
        var app = _app;
        _app = null;
        if (app is null) return;
        try { using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(2)); await app.StopAsync(cts.Token).ConfigureAwait(false); } catch { }
        try { await app.DisposeAsync().ConfigureAwait(false); } catch { }
    }

    public async ValueTask DisposeAsync() => await StopAsync();

    /// <summary>Endereços IPv4 desta máquina para mostrar ao utilizador.</summary>
    public static List<(string Interface, string Address)> LocalAddresses()
    {
        var list = new List<(string, string)>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    if (ua.Address.AddressFamily == AddressFamily.InterNetwork)
                        list.Add((ni.Name, ua.Address.ToString()));
            }
        }
        catch { }
        return list;
    }

    private static string LoadResource(string name)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        if (s is null) return "<h1>SHOWCALLER</h1>";
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }
}
