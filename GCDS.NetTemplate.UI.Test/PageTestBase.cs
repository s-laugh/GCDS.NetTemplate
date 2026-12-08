using System.Collections.Concurrent;
using System.Text;
using Deque.AxeCore.Commons;
using Deque.AxeCore.Playwright;
using GCDS.NetTemplate.Core;
using Microsoft.Playwright;

namespace GCDS.NetTemplate.UI.Test;

/// <summary>
/// Gives each test a fresh browser context, so cookies such as the culture cookie
/// don't leak between tests, and provides shared page and accessibility helpers.
/// </summary>
public abstract class PageTestBase(PlaywrightFixture fixture, Uri baseUrl) : IAsyncLifetime
{
    private readonly ConcurrentQueue<string> _failedRequests = new();

    protected PlaywrightFixture Fixture { get; } = fixture;
    protected IBrowserContext Context { get; private set; } = default!;
    protected IPage Page { get; private set; } = default!;

    public static IEnumerable<string> SupportedCultures => CultureManager.SupportedCultures.Select(c => c.Name);

    /// <summary>
    /// Viewports each page is checked at: desktop, and the 320 CSS px width that
    /// WCAG 1.4.10 (Reflow) requires content to fit without horizontal scrolling.
    /// </summary>
    public static readonly (string Name, int Width, int Height)[] Viewports =
    [
        ("Desktop 1200x800", 1200, 800),
        ("Small 320x256", 320, 256),
    ];

    public virtual async Task InitializeAsync()
    {
        Context = await Fixture.Browser.NewContextAsync(new()
        {
            BaseURL = baseUrl.ToString(),
            ViewportSize = new() { Width = Viewports[0].Width, Height = Viewports[0].Height },
        });
        Context.SetDefaultTimeout(15_000);

        // Record broken resources (CSS, scripts, icons, CDN files) so a page can't pass axe while half-styled.
        Context.Response += (_, response) =>
        {
            if (response.Status >= 400)
                _failedRequests.Enqueue($"{response.Status} {response.Url}");
        };
        Context.RequestFailed += (_, request) =>
        {
            // Reloading for the next viewport cancels in-flight requests; that isn't a broken resource.
            if (request.Failure != "net::ERR_ABORTED")
                _failedRequests.Enqueue($"{request.Failure} {request.Url}");
        };

        Page = await Context.NewPageAsync();
    }

    public virtual async Task DisposeAsync()
    {
        if (Context != null)
            await Context.CloseAsync();
    }

    /// <summary>Adds the template culture query string parameter to <paramref name="path"/>.</summary>
    protected static string WithCulture(string path, string culture)
        => $"{path}{(path.Contains('?') ? '&' : '?')}{CommonConstants.QUERYSTRING_CULTURE_KEY}={culture}";

    /// <summary>Navigates to <paramref name="path"/> and asserts the response was successful.</summary>
    protected async Task<IResponse> GotoOkAsync(string path)
    {
        var response = await Page.GotoAsync(path);
        Assert.NotNull(response);
        Assert.True(response.Ok, $"Failed to load {path}: {response.Status}");
        return response;
    }

    /// <summary>
    /// Waits until fonts are loaded and every GCDS component, including ones nested in
    /// shadow roots, is defined and hydrated. More reliable than waiting for network idle.
    /// Fails if the page has no GCDS components, e.g. because the template layout wasn't applied.
    /// </summary>
    protected async Task WaitForPageReadyAsync()
    {
        // Already satisfied after GotoAsync/ReloadAsync; kept for tests that navigate by clicking.
        await Page.WaitForLoadStateAsync(LoadState.Load);
        try
        {
            await Page.WaitForFunctionAsync(
                $"() => document.fonts.status === 'loaded' && ({ComponentStatusScript}).Unready.length === 0");
        }
        catch (TimeoutException exception)
        {
            var status = await Page.EvaluateAsync<ComponentStatus>(ComponentStatusScript).WaitAsync(TimeSpan.FromSeconds(5));
            throw new TimeoutException(
                $"GCDS components never became ready on {Page.Url}: {string.Join(", ", status.Unready.Distinct())}", exception);
        }

        var total = (await Page.EvaluateAsync<ComponentStatus>(ComponentStatusScript)).Total;
        Assert.True(total > 0, $"No GCDS components found on {Page.Url}; was the template layout applied?");
    }

    private sealed class ComponentStatus
    {
        public int Total { get; set; }
        public string[] Unready { get; set; } = [];
    }

    private const string ComponentStatusScript = """
        (() => {
            let total = 0;
            const unready = [];
            const visit = root => root.querySelectorAll('*').forEach(element => {
                if (element.localName.startsWith('gcds-')) {
                    total++;
                    if (!(customElements.get(element.localName) && element.classList.contains('hydrated')))
                        unready.push(element.localName);
                }
                if (element.shadowRoot) visit(element.shadowRoot);
            });
            visit(document);
            return { Total: total, Unready: unready };
        })()
        """;

    /// <summary>
    /// Checks the current page at each of the <see cref="Viewports"/>: axe finds no violations,
    /// nothing scrolls horizontally, and every resource the page requested loaded.
    /// The page is reloaded at each further viewport, so components see that width on first load.
    /// </summary>
    protected async Task AssertAccessibleAsync()
    {
        var failures = new StringBuilder();
        for (var i = 0; i < Viewports.Length; i++)
        {
            var (name, width, height) = Viewports[i];
            if (i > 0)
            {
                await Page.SetViewportSizeAsync(width, height);
                await Page.ReloadAsync();
            }
            await WaitForPageReadyAsync();

            var result = await Page.RunAxe();
            if (result.Violations.Length > 0)
                failures.Append(FormatViolations(name, result));

            var scrollWidth = await Page.EvaluateAsync<int>("() => document.documentElement.scrollWidth");
            if (scrollWidth > width)
                failures.AppendLine().AppendLine($"[{name}]").AppendLine(
                    $"- reflow: page is {scrollWidth}px wide and scrolls horizontally (WCAG 1.4.10)");
        }

        if (!_failedRequests.IsEmpty)
            failures.AppendLine().AppendLine("[Failed requests]").AppendJoin(Environment.NewLine, _failedRequests.Select(r => $"- {r}"));

        Assert.True(failures.Length == 0, $"Accessibility check failed at {Page.Url}:{failures}");
    }

    private static string FormatViolations(string viewport, AxeResult result)
    {
        var sb = new StringBuilder().AppendLine().AppendLine($"[{viewport}]");
        foreach (var violation in result.Violations)
        {
            sb.AppendLine($"- {violation.Id} ({violation.Impact}): {violation.Help} -> {violation.HelpUrl}");
            foreach (var node in violation.Nodes)
                sb.AppendLine($"    {node.Target}: {node.Html}");
        }
        return sb.ToString();
    }
}
