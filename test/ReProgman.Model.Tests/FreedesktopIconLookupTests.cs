using ReProgman.Model;

namespace ReProgman.Model.Tests;

public sealed class FreedesktopIconLookupTests : IDisposable
{
    private readonly string _base;
    private readonly string _icons;
    private readonly string _pixmaps;

    public FreedesktopIconLookupTests()
    {
        _base = Path.Combine(Path.GetTempPath(), "ReProgmanTest_" + Guid.NewGuid().ToString("N"));
        _icons = Path.Combine(_base, "icons");
        _pixmaps = Path.Combine(_base, "pixmaps");
        Directory.CreateDirectory(_icons);
        Directory.CreateDirectory(_pixmaps);
    }

    public void Dispose()
    {
        if (Directory.Exists(_base))
        {
            Directory.Delete(_base, recursive: true);
        }
    }

    private string Touch(params string[] parts)
    {
        var path = Path.Combine(parts);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, []);
        return path;
    }

    private FreedesktopIconLookup Lookup(params string[] themes) => new([_icons], [_pixmaps], themes);

    [Fact]
    public void FindPng_PrefersTheCurrentThemeOverHicolor()
    {
        Touch(_icons, "hicolor", "32x32", "apps", "calc.png");
        var themed = Touch(_icons, "oxygen", "base", "32x32", "apps", "calc.png");

        Assert.Equal(themed, Lookup("oxygen").FindPng("calc"));
    }

    [Fact]
    public void FindPng_FallsBackToHicolorThenPixmaps()
    {
        var hicolor = Touch(_icons, "hicolor", "48x48", "apps", "calc.png");
        var pixmap = Touch(_pixmaps, "mines.png");

        var lookup = Lookup("oxygen");

        Assert.Equal(hicolor, lookup.FindPng("calc"));
        Assert.Equal(pixmap, lookup.FindPng("mines"));
    }

    [Fact]
    public void FindPng_PicksTheSizeClosestToTheRequestedOne()
    {
        Touch(_icons, "hicolor", "16x16", "apps", "calc.png");
        var near = Touch(_icons, "hicolor", "48x48", "apps", "calc.png");
        Touch(_icons, "hicolor", "256x256", "apps", "calc.png");

        Assert.Equal(near, Lookup().FindPng("calc", 32));
    }

    [Fact]
    public void FindPng_FollowsInheritedThemes()
    {
        File.WriteAllText(Touch(_icons, "child", "index.theme"), "[Icon Theme]\nName=Child\nInherits=parent\n");
        var inherited = Touch(_icons, "parent", "32", "apps", "calc.png");

        Assert.Equal(inherited, Lookup("child").FindPng("calc"));
    }

    [Fact]
    public void FindPng_IgnoresSvgOnlyIcons()
    {
        Touch(_icons, "hicolor", "scalable", "apps", "calc.svg");

        Assert.Null(Lookup().FindPng("calc"));
    }

    [Fact]
    public void FindPng_ReturnsAnAbsolutePngPathAsIs()
    {
        var file = Touch(_base, "custom", "app.png");

        Assert.Equal(file, Lookup().FindPng(file));
        Assert.Null(Lookup().FindPng(Path.Combine(_base, "missing.png")));
    }

    [Fact]
    public void ReadPreferredThemes_ReadsLxqtThenGtkSettings()
    {
        var config = Path.Combine(_base, "config");
        File.WriteAllText(Touch(config, "lxqt", "lxqt.conf"), "[General]\nicon_theme=oxygen\n");
        File.WriteAllText(Touch(config, "gtk-3.0", "settings.ini"), "[Settings]\ngtk-icon-theme-name = Papirus\n");

        Assert.Equal(["oxygen", "Papirus"], FreedesktopIconLookup.ReadPreferredThemes(config));
    }
}
