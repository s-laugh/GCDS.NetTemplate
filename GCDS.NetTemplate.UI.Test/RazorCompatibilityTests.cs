namespace GCDS.NetTemplate.UI.Test;

[Collection("pw")]
public class RazorCompatibilityTests(PlaywrightFixture fx) : PageTestBase(fx, fx.RazorBaseUrl)
{
    [Theory]
    [InlineData("/")]
    [InlineData("/Internal")]
    [InlineData("/InternalSideNav")]
    public async Task RazorPage_Should_Render_WithoutErrors(string path)
    {
        var response = await Page.GotoAsync(path);

        Assert.NotNull(response);
        Assert.True(response.Ok, $"Failed to load {path}: {response.Status}");
        await WaitForPageReadyAsync();
    }
}
