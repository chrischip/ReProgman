using ReProgman.Model;

namespace ReProgman.Model.Tests;

public sealed class DesktopEntryScannerTests : IDisposable
{
    private readonly string _base;
    private readonly string _user;
    private readonly string _system;

    public DesktopEntryScannerTests()
    {
        _base = Path.Combine(Path.GetTempPath(), "ReProgmanTest_" + Guid.NewGuid().ToString("N"));
        _user = Path.Combine(_base, "user");
        _system = Path.Combine(_base, "system");
        Directory.CreateDirectory(_user);
        Directory.CreateDirectory(_system);
    }

    public void Dispose()
    {
        if (Directory.Exists(_base))
        {
            Directory.Delete(_base, recursive: true);
        }
    }

    private static void Write(string root, string id, string body)
    {
        var path = Path.Combine(root, id);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "[Desktop Entry]\nType=Application\n" + body);
    }

    private IReadOnlyList<ProgramGroup> Scan(params string[] desktops) =>
        DesktopEntryScanner.Scan([_user, _system], "Main", desktops.Length == 0 ? ["LXQt"] : desktops);

    [Fact]
    public void Scan_GroupsEntriesByMainCategory()
    {
        Write(_system, "calc.desktop", "Name=Calculator\nCategories=Utility;\n");
        Write(_system, "mines.desktop", "Name=Mines\nCategories=Game;LogicGame;\n");

        var groups = Scan();

        Assert.Equal(["Accessories", "Games"], groups.Select(g => g.Name));
        Assert.Equal("Calculator", Assert.Single(groups[0].Items).Name);
    }

    [Fact]
    public void Scan_FileManagersAndTerminalsGoToMainFirst()
    {
        Write(_system, "files.desktop", "Name=Files\nCategories=System;FileManager;\n");
        Write(_system, "term.desktop", "Name=Terminal\nCategories=System;TerminalEmulator;\n");
        Write(_system, "calc.desktop", "Name=Calculator\nCategories=Utility;\n");

        var groups = Scan();

        Assert.Equal("Main", groups[0].Name);
        Assert.Equal(["Files", "Terminal"], groups[0].Items.Select(i => i.Name));
    }

    [Fact]
    public void Scan_UnknownCategoryGoesToOther()
    {
        Write(_system, "odd.desktop", "Name=Odd\nCategories=Something;\n");

        Assert.Equal("Other", Assert.Single(Scan()).Name);
    }

    [Fact]
    public void Scan_SkipsHiddenAndNonApplicationEntries()
    {
        Write(_system, "nodisplay.desktop", "Name=A\nNoDisplay=true\nCategories=Utility;\n");
        Write(_system, "hidden.desktop", "Name=B\nHidden=true\nCategories=Utility;\n");
        File.WriteAllText(Path.Combine(_system, "link.desktop"), "[Desktop Entry]\nType=Link\nName=C\nURL=https://example.com\n");
        Write(_system, "shown.desktop", "Name=D\nCategories=Utility;\n");

        Assert.Equal("D", Assert.Single(Assert.Single(Scan()).Items).Name);
    }

    [Fact]
    public void Scan_HonoursOnlyShowInAndNotShowIn()
    {
        Write(_system, "kde.desktop", "Name=KdeOnly\nOnlyShowIn=KDE;\nCategories=Utility;\n");
        Write(_system, "notlxqt.desktop", "Name=NotLxqt\nNotShowIn=LXQt;\nCategories=Utility;\n");
        Write(_system, "lxqt.desktop", "Name=LxqtOnly\nOnlyShowIn=LXQt;\nCategories=Utility;\n");

        Assert.Equal("LxqtOnly", Assert.Single(Assert.Single(Scan("LXQt")).Items).Name);
    }

    [Fact]
    public void Scan_UserEntryOverridesSystemEntryWithTheSameId()
    {
        Write(_system, "calc.desktop", "Name=Calculator\nCategories=Utility;\n");
        Write(_user, "calc.desktop", "Name=Calculator\nNoDisplay=true\nCategories=Utility;\n");
        Write(_system, "edit.desktop", "Name=Editor\nCategories=Utility;\n");

        Assert.Equal("Editor", Assert.Single(Assert.Single(Scan()).Items).Name);
    }

    [Fact]
    public void Scan_ItemPathIsTheDesktopFile()
    {
        Write(_system, "calc.desktop", "Name=Calculator\nCategories=Utility;\n");

        var item = Assert.Single(Assert.Single(Scan()).Items);

        Assert.Equal(Path.Combine(_system, "calc.desktop"), item.Path);
    }

    [Fact]
    public void TryRead_UsesUnlocalizedKeysOfTheMainSectionOnly()
    {
        var path = Path.Combine(_system, "app.desktop");
        File.WriteAllText(path,
            "# comment\n[Desktop Entry]\nName[de]=Rechner\nName=Calculator\nIcon=accessories-calculator\n" +
            "Type=Application\n\n[Desktop Action New]\nName=New Window\nIcon=other\n");

        var entry = DesktopEntry.TryRead(path);

        Assert.NotNull(entry);
        Assert.Equal("Calculator", entry.Name);
        Assert.Equal("accessories-calculator", entry.Icon);
    }
}
