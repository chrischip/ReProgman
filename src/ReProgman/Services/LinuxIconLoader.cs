using Avalonia.Media.Imaging;
using ReProgman.Model;

namespace ReProgman.Services;

/// <summary>
/// Linux: the icon comes from the .desktop entry's Icon key, resolved to a PNG in
/// the user's icon theme by <see cref="FreedesktopIconLookup"/>.
/// </summary>
public static class LinuxIconLoader
{
    private static readonly Lazy<FreedesktopIconLookup> Lookup = new(Create);

    public static Bitmap? GetLargeIcon(string path)
    {
        if (!path.EndsWith(".desktop", StringComparison.Ordinal))
        {
            return null;
        }

        var file = DesktopEntry.ReadIcon(path) is { } icon ? Lookup.Value.FindPng(icon) : null;
        if (file is null)
        {
            return null;
        }

        try
        {
            return new Bitmap(file);
        }
        catch (Exception)
        {
            // A broken PNG falls back to the group art like a missing icon does.
            return null;
        }
    }

    private static FreedesktopIconLookup Create()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var dataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME") is { Length: > 0 } dh
            ? dh
            : Path.Combine(home, ".local", "share");
        var dataDirs = (Environment.GetEnvironmentVariable("XDG_DATA_DIRS") is { Length: > 0 } dd
                ? dd
                : "/usr/local/share:/usr/share")
            .Split(':', StringSplitOptions.RemoveEmptyEntries);
        var configHome = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME") is { Length: > 0 } ch
            ? ch
            : Path.Combine(home, ".config");

        var iconDirs = new[] { Path.Combine(home, ".icons"), Path.Combine(dataHome, "icons") }
            .Concat(dataDirs.Select(d => Path.Combine(d, "icons")))
            .ToArray();
        var pixmapDirs = dataDirs.Select(d => Path.Combine(d, "pixmaps")).ToArray();

        return new FreedesktopIconLookup(iconDirs, pixmapDirs, FreedesktopIconLookup.ReadPreferredThemes(configHome));
    }
}
