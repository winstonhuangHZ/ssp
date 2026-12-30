using Microsoft.Playwright;

namespace Ssp.Web.Tests.Playwright;

[Collection(PlaywrightCollection.Name)]
public class HomeScopePlaywrightTests
{
    [PlaywrightFact]
    public async Task AClipCanPauseSeekAndChangeScaleWithoutRestarting()
    {
        var baseUrl = Environment.GetEnvironmentVariable(PlaywrightFactAttribute.BaseUrlVariable)!;
        var withDeps = Environment.GetEnvironmentVariable("SSP_PLAYWRIGHT_WITH_DEPS") == "1";
        Assert.Equal(0, Program.Main(withDeps ? ["install", "--with-deps", "chromium"] : ["install", "chromium"]));
        using var playwright = await Microsoft.Playwright.Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        var page = await browser.NewPageAsync(new() { ViewportSize = new() { Width = 390, Height = 844 } });
        await page.GotoAsync(baseUrl);
        var scope = page.Locator("main.app .hear");
        var slider = scope.Locator("input[type=range]");
        await Assertions.Expect(slider).ToBeEnabledAsync(new() { Timeout = 60_000 });

        var pedal = scope.Locator("[data-sound=tremolo]");
        await scope.Locator("[data-loop]").CheckAsync();
        await pedal.ClickAsync();
        await page.WaitForFunctionAsync("() => document.querySelector('.hear input[type=range]').valueAsNumber > 100");
        await pedal.ClickAsync();
        await Assertions.Expect(pedal).ToHaveAttributeAsync("aria-pressed", "false");
        await slider.FillAsync("1250");
        var canvas = scope.Locator(".wave");
        Task<string> Trace() => canvas.EvaluateAsync<string>("c => c.toDataURL()");
        var before = await Trace();
        await scope.Locator("[data-scale=true]").ClickAsync();
        var after = await Trace();
        Assert.NotEqual(before, after);
        await scope.Locator("select").SelectOptionAsync("0.5");
        Assert.NotEqual(after, await Trace());
        Assert.Equal("1250", await slider.InputValueAsync());
        await pedal.ClickAsync();
        await page.WaitForFunctionAsync("() => document.querySelector('.hear input[type=range]').valueAsNumber > 1300");
        await scope.Locator("[data-sound=dry]").ClickAsync();
        await Assertions.Expect(scope.Locator("[data-wet]")).ToBeHiddenAsync();
        await Assertions.Expect(scope.Locator("[aria-pressed=true][data-sound]")).ToHaveCountAsync(1);
    }
}
