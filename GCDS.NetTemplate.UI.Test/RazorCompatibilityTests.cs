namespace GCDS.NetTemplate.UI.Test;

/// <summary>
/// Checks the template works with Razor Pages as well as MVC. Languages are covered by
/// <see cref="AccessibilityTests"/>, which renders the same layouts through MVC.
/// </summary>
[Collection("pw")]
public class RazorCompatibilityTests(PlaywrightFixture fx) : PageTestBase(fx, fx.RazorBaseUrl)
{
    [Theory]
    [InlineData("/")]
    [InlineData("/Internal")]
    [InlineData("/InternalSideNav")]
    public async Task RazorPage_Should_Render_And_Pass_Accessibility_Check(string path)
    {
        var response = await Page.GotoAsync(path);

        Assert.NotNull(response);
        Assert.True(response.Ok, $"Failed to load {path}: {response.Status}");
        await AssertAccessibleAsync();
    }
}
