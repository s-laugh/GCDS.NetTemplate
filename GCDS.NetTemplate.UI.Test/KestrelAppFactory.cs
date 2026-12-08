using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace GCDS.NetTemplate.UI.Test;

/// <summary>
/// Runs a sanity app's real Program on a free loopback port, so a browser can reach it.
/// WebApplicationFactory alone only serves the in-memory TestServer.
/// </summary>
/// <typeparam name="TEntryPoint">Any type from the app's assembly.</typeparam>
public sealed class KestrelAppFactory<TEntryPoint> : WebApplicationFactory<TEntryPoint>
    where TEntryPoint : class
{
    private IHost? _kestrelHost;

    public Uri BaseAddress
    {
        get
        {
            // Accessing Server builds the hosts on first use.
            _ = Server;
            return ClientOptions.BaseAddress;
        }
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        // WebApplicationFactory requires the host it gets back to use TestServer, so build that one first.
        var testHost = builder.Build();

        // Port 0 lets Kestrel pick a free port, which avoids clashes with running apps or parallel runs.
        builder.ConfigureWebHost(webHost => webHost.UseKestrel().UseUrls("http://127.0.0.1:0"));
        _kestrelHost = builder.Build();
        _kestrelHost.Start();

        var address = _kestrelHost.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        ClientOptions.BaseAddress = new Uri(address);

        testHost.Start();
        return testHost;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _kestrelHost?.Dispose();
            _kestrelHost = null;
        }
    }
}
