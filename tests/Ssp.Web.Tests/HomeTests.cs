using System.Text.Json;
using System.Text.RegularExpressions;
using Bunit;
using Ssp.DocsGen;
using Ssp.Web.Library;
using Ssp.Web.Pages;

namespace Ssp.Web.Tests;

/// <summary>The landing page says what ssp does, plays it, and each of its links and files is real.</summary>
public partial class HomeTests : BunitContext
{
    static readonly string Wwwroot = Path.Combine(RepoPaths.Root, "src", "Ssp.Web", "wwwroot");

    [Fact]
    public void EachFirstLineSaysWhatSspIs()
    {
        const string What = "free and open source guitar pedal builder";
        string Read(params string[] path) => File.ReadAllText(Path.Combine([RepoPaths.Root, .. path]));
        var index = Read("src", "Ssp.Web", "wwwroot", "index.html");

        Assert.StartsWith(What, Render<Home>().Find("h1").TextContent.Replace((char)0xA0, ' '), StringComparison.OrdinalIgnoreCase);
        Assert.Contains(What, Title().Match(index).Value);
        Assert.All(Description().Matches(index), d => Assert.StartsWith(What, d.Groups[1].Value, StringComparison.OrdinalIgnoreCase));
        foreach (var opening in new[] { Read("README.md"), Read("docs", "index.md"), Read("src", "Ssp.Web", "wwwroot", "llms.txt") })
            Assert.Contains(What, opening.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)[1]);
    }

    [Fact]
    public void TheThreeWaysToBuildEachHaveAStart()
    {
        var ways = Render<Home>().FindAll(".ways-to-build li");

        Assert.Equal(["Draw It", "Write It", "Ask an Agent"], ways.Select(w => w.QuerySelector("h3")!.TextContent));
        Assert.Equal(["editor", "docs/index.html#install", "docs/cli.html#ssp-mcp"], ways.Select(w => w.QuerySelector("a")!.GetAttribute("href")));
    }

    [Fact]
    public void EveryLinkIntoADocumentGoesToAHeadingThatIsThere()
    {
        var site = Directory.CreateTempSubdirectory("ssp-home-");
        try
        {
            DocsGenerator.Generate(RepoPaths.Root, Path.Combine(site.FullName, "docs"));
            var links = Render<Home>().FindAll("a[href^='docs/']").Select(a => a.GetAttribute("href")!.Split('#')).ToList();

            Assert.NotEmpty(links);
            Assert.All(links, l =>
            {
                var html = File.ReadAllText(Path.Combine(site.FullName, l[0]));
                if (l.Length > 1) Assert.Contains($"id=\"{l[1]}\"", html);
            });
        }
        finally { site.Delete(true); }
    }

    [GeneratedRegex("<title>[^<]*</title>")]
    private static partial Regex Title();

    [GeneratedRegex("(?:name|property)=\"(?:og:|twitter:)?description\" content=\"([^\"]*)\"")]
    private static partial Regex Description();

    [Fact]
    public void HomeLinksToEditorAndGallery()
    {
        var hrefs = Render<Home>().FindAll("a").Select(a => a.GetAttribute("href")).ToList();

        Assert.Contains("editor", hrefs);
        Assert.Contains("gallery", hrefs);
    }

    [Fact]
    public void EveryCircuitItLinksToIsInTheLibrary()
    {
        var names = Render<Home>().FindAll("a[href^='editor#']").Select(a => a.GetAttribute("href")!["editor#".Length..]).ToList();

        Assert.True(names.Count >= 6, $"{names.Count} links to a circuit");
        Assert.All(names, n => Assert.NotNull(CircuitLibrary.Named(n)));
    }

    [Fact]
    public void EachSoundHasAudioAScaleAndALineAboutIt()
    {
        var page = Render<Home>();
        var sounds = page.FindAll("button[data-sound]").Select(b => b.GetAttribute("data-sound")!).ToList();

        Assert.Equal(["dry", "boost", "overdrive", "distortion", "fuzz", "compressor", "eq", "gate",
            "wah", "swell", "tremolo", "phaser"], sounds);
        Assert.Equal(sounds, page.FindAll("[data-about]").Select(p => p.GetAttribute("data-about")));
        using var levels = JsonDocument.Parse(File.ReadAllText(Path.Combine(Wwwroot, "demo", "levels.json")));
        Assert.Equal(sounds.Order(), levels.RootElement.EnumerateObject().Select(p => p.Name).Order());
        foreach (var sound in sounds)
        {
            Assert.True(new FileInfo(Path.Combine(Wwwroot, "demo", sound + ".mp3")).Length > 10_000, $"{sound}.mp3");
            var gain = levels.RootElement.GetProperty(sound).GetDouble();
            Assert.True(double.IsFinite(gain) && gain > 0, $"Invalid listening gain for {sound}");
            if (sound != "dry") Assert.Single(page.FindAll($"[data-about='{sound}'] a[href^='editor#']"));
        }
    }

    [Fact]
    public void ScopeIsAvailableBeforeAndAfterTheAppStarts()
    {
        var index = File.ReadAllText(Path.Combine(Wwwroot, "index.html"));
        var home = Render<Home>();
        var section = home.Find(".hear");
        Assert.NotNull(section.QuerySelector("canvas[role=img][aria-label]"));
        Assert.NotNull(section.QuerySelector("input[type=range][aria-label]"));
        Assert.NotNull(section.QuerySelector("button[data-scale]"));
        Assert.NotNull(section.QuerySelector("select[aria-label] option[value='0.5']"));
        var source = File.ReadAllText(Path.Combine(RepoPaths.Root, "src", "Ssp.Web", "Pages", "Home.razor"));
        static string Scope(string html)
        {
            var start = html.IndexOf("<section class=\"hear\"", StringComparison.Ordinal);
            return Regex.Replace(html[start..html.IndexOf("</section>", start, StringComparison.Ordinal)], @"\s+", " ");
        }
        Assert.Equal(Scope(source), Scope(index));
    }

    [Fact]
    public void EveryPictureIsInWwwroot()
    {
        var pictures = Render<Home>().FindAll("img").Select(i => i.GetAttribute("src")!).ToList();

        Assert.NotEmpty(pictures);
        Assert.All(pictures, p => Assert.True(File.Exists(Path.Combine(Wwwroot, p)), p));
    }
}
