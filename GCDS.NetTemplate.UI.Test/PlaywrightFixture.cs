using Microsoft.Playwright;
using MvcEntryPoint = GCDS.NetTemplate.MVC.Sanity.Controllers.HomeController;
using RazorEntryPoint = GCDS.NetTemplate.Razor.Sanity.Pages.IndexModel;

namespace GCDS.NetTemplate.UI.Test;

[CollectionDefinition("pw")]
public class PlaywrightCollection : ICollectionFixture<PlaywrightFixture> { }

/// <summary>
/// Starts both sanity apps and one shared browser for the test collection.
/// Each test opens its own browser context (see <see cref="PageTestBase"/>).
/// </summary>
public class PlaywrightFixture : IAsyncLifetime
{
    private readonly KestrelAppFactory<MvcEntryPoint> _mvcApp = new();
    private readonly KestrelAppFactory<RazorEntryPoint> _razorApp = new();

    public IPlaywright PW { get; private set; } = default!;
    public IBrowser Browser { get; private set; } = default!;
    public Uri MvcBaseUrl { get; private set; } = default!;
    public Uri RazorBaseUrl { get; private set; } = default!;

    public async Task InitializeAsync()
    {
        MvcBaseUrl = _mvcApp.Start();
        RazorBaseUrl = _razorApp.Start();

        PW = await Playwright.CreateAsync();
        Browser = await PW.Chromium.LaunchAsync(new() { Headless = true });
    }

    public async Task DisposeAsync()
    {
        // Run every step even if an earlier one throws (e.g. after a browser crash), then report the failures.
        var errors = new List<Exception>();
        async Task Run(Func<Task> step)
        {
            try { await step(); }
            catch (Exception exception) { errors.Add(exception); }
        }

        await Run(async () => { if (Browser != null) await Browser.CloseAsync(); });
        await Run(() => { PW?.Dispose(); return Task.CompletedTask; });
        await Run(() => _mvcApp.DisposeAsync().AsTask());
        await Run(() => _razorApp.DisposeAsync().AsTask());

        if (errors.Count > 0)
            throw new AggregateException("Playwright fixture teardown failed", errors);
    }
}
