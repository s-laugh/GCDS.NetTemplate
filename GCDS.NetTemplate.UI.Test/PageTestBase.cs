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
    protected PlaywrightFixture Fixture { get; } = fixture;
    protected IBrowserContext Context { get; private set; } = default!;
    protected IPage Page { get; private set; } = default!;

    public static TheoryData<string> SupportedCultures => ["en-CA", "fr-CA"];

    /// <summary>Viewports axe runs at: desktop, and the 320 CSS px reflow width from WCAG 1.4.10.</summary>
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

    /// <summary>
    /// Waits until fonts are loaded and every GCDS component, including ones nested in
    /// shadow roots, is defined and hydrated. More reliable than waiting for network idle.
    /// </summary>
    protected async Task WaitForPageReadyAsync()
    {
        await Page.WaitForLoadStateAsync(LoadState.Load);
        try
        {
            await Page.WaitForFunctionAsync($"() => document.fonts.status === 'loaded' && ({UnreadyComponentsScript}).length === 0");
        }
        catch (TimeoutException exception)
        {
            var unready = await Page.EvaluateAsync<string[]>(UnreadyComponentsScript);
            throw new TimeoutException(
                $"GCDS components never became ready on {Page.Url}: {string.Join(", ", unready.Distinct())}", exception);
        }
    }

    private const string UnreadyComponentsScript = """
        (() => {
            const unready = [];
            const visit = root => root.querySelectorAll('*').forEach(element => {
                if (element.localName.startsWith('gcds-')
                    && !(customElements.get(element.localName) && element.classList.contains('hydrated'))) {
                    unready.push(element.localName);
                }
                if (element.shadowRoot) visit(element.shadowRoot);
            });
            visit(document);
            return unready;
        })()
        """;

    /// <summary>Runs axe on the current page at each of the <see cref="Viewports"/>.</summary>
    protected async Task AssertAccessibleAsync()
    {
        var failures = new StringBuilder();
        foreach (var (name, width, height) in Viewports)
        {
            await Page.SetViewportSizeAsync(width, height);
            await WaitForPageReadyAsync();

            var result = await Page.RunAxe();
            if (result.Violations.Length > 0)
                failures.Append(FormatViolations(name, result));
        }

        Assert.True(failures.Length == 0, $"Accessibility violations found at {Page.Url}:{failures}");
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
