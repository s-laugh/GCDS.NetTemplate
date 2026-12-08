namespace GCDS.NetTemplate.UI.Test;

[Collection("pw")]
public class AccessibilityTests(PlaywrightFixture fx) : PageTestBase(fx, fx.MvcBaseUrl)
{
    public static readonly string[] Paths =
    [
        "/Home/Index",
        "/Home/Home",
        "/Home/SideNav",
        "/Home/Internal",
        "/Home/AltInternal",
        "/Home/InternalSideNav",
        "/Home/InternalSideNav?variant=true",
        "/Home/AltInternalSideNav",
    ];

    public static TheoryData<string, string> PathsAndCultures()
    {
        var data = new TheoryData<string, string>();
        foreach (var path in Paths)
            foreach (var culture in SupportedCultures)
                data.Add(path, culture);
        return data;
    }

    [Theory]
    [MemberData(nameof(PathsAndCultures))]
    public async Task Page_Should_Pass_Accessibility_Check(string path, string culture)
    {
        var response = await Page.GotoAsync(WithCulture(path, culture));

        Assert.NotNull(response);
        Assert.True(response.Ok, $"Failed to load {path}: {response.Status}");
        Assert.Equal(culture[..2], await Page.Locator("html").GetAttributeAsync("lang"));
        await AssertAccessibleAsync();
    }
}
