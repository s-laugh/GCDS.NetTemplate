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
/// <remarks>
/// The app's Program runs twice: once for the TestServer host that WebApplicationFactory
/// requires, and once for the Kestrel host the browser uses. <see cref="WebApplicationFactory{TEntryPoint}.Services"/>
/// and <c>CreateClient()</c> point at the TestServer copy, not the app the browser talks to.
/// .NET 10 replaces this workaround with the built-in <c>UseKestrel()</c>.
/// </remarks>
/// <typeparam name="TEntryPoint">Any type from the app's assembly.</typeparam>
public sealed class KestrelAppFactory<TEntryPoint> : WebApplicationFactory<TEntryPoint>
    where TEntryPoint : class
{
    private IHost? _kestrelHost;

    /// <summary>Starts the app (once) and returns the address it listens on.</summary>
    public Uri Start()
    {
        // Accessing Server builds both hosts on first use.
        _ = Server;
        return ClientOptions.BaseAddress;
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        // WebApplicationFactory requires the host it gets back to use TestServer, so build that one first.
        var testHost = builder.Build();
        try
        {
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
        catch
        {
            _kestrelHost?.Dispose();
            _kestrelHost = null;
            testHost.Dispose();
            throw;
        }
    }

    public override async ValueTask DisposeAsync()
    {
        if (_kestrelHost is { } host)
        {
            _kestrelHost = null;
            try
            {
                await host.StopAsync();
            }
            finally
            {
                host.Dispose();
            }
        }
        await base.DisposeAsync();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && _kestrelHost is { } host)
        {
            _kestrelHost = null;
            try
            {
                host.StopAsync().GetAwaiter().GetResult();
            }
            finally
            {
                host.Dispose();
            }
        }
        base.Dispose(disposing);
    }
}
