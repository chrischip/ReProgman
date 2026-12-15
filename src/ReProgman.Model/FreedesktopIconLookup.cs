using System.Text.RegularExpressions;

namespace ReProgman.Model;

/// <summary>
/// Linux: resolves a .desktop Icon value to a PNG file, following the freedesktop
/// icon theme layout (current theme, the themes it inherits, then hicolor, then
/// the pixmaps folders). SVG icons are skipped because Avalonia cannot decode
/// them without an extra dependency; the caller falls back to the group art.
/// </summary>
public sealed partial class FreedesktopIconLookup(
    IReadOnlyList<string> iconBaseDirs,
    IReadOnlyList<string> pixmapDirs,
    IReadOnlyList<string> preferredThemes)
{
    private const string FallbackTheme = "hicolor";

    // Theme name -> (icon name -> candidate files with their nominal size).
    private readonly Dictionary<string, Dictionary<string, List<(string Path, int Size)>>> _indexes =
        new(StringComparer.Ordinal);

    private IReadOnlyList<string>? _themeChain;

    public string? FindPng(string icon, int size = 32)
    {
        if (string.IsNullOrWhiteSpace(icon))
        {
            return null;
        }

        if (Path.IsPathRooted(icon))
        {
            return icon.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && File.Exists(icon) ? icon : null;
        }

        // Some entries carry a file extension in Icon=, which the spec tolerates.
        var name = icon.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? icon[..^4] : icon;

        foreach (var theme in ThemeChain())
        {
            if (Index(theme).TryGetValue(name, out var candidates))
            {
                return candidates.MinBy(c => Math.Abs(c.Size - size)).Path;
            }
        }

        return pixmapDirs
            .Select(dir => Path.Combine(dir, name + ".png"))
            .FirstOrDefault(File.Exists);
    }

    /// <summary>
    /// The icon theme the user picked, in the order the desktops store it:
    /// LXQt (lxqt.conf), then GTK 3 (settings.ini), then KDE (kdeglobals).
    /// </summary>
    public static IReadOnlyList<string> ReadPreferredThemes(string configHome)
    {
        var sources = new (string File, string Key)[]
        {
            (Path.Combine(configHome, "lxqt", "lxqt.conf"), "icon_theme"),
            (Path.Combine(configHome, "gtk-3.0", "settings.ini"), "gtk-icon-theme-name"),
            (Path.Combine(configHome, "kdeglobals"), "Theme"),
        };

        var themes = new List<string>();
        foreach (var (file, key) in sources)
        {
            var value = ReadKey(file, key);
            if (value is { Length: > 0 } && !themes.Contains(value, StringComparer.Ordinal))
            {
                themes.Add(value);
            }
        }

        return themes;
    }

    private IReadOnlyList<string> ThemeChain()
    {
        if (_themeChain is not null)
        {
            return _themeChain;
        }

        var chain = new List<string>();
        var pending = new Queue<string>(preferredThemes);
        while (pending.TryDequeue(out var theme))
        {
            if (theme == FallbackTheme || chain.Contains(theme, StringComparer.Ordinal))
            {
                continue;
            }

            chain.Add(theme);
            foreach (var parent in ReadInherits(theme))
            {
                pending.Enqueue(parent);
            }
        }

        // hicolor is the spec's mandatory last resort, whatever a theme inherits.
        chain.Add(FallbackTheme);
        return _themeChain = chain;
    }

    private IEnumerable<string> ReadInherits(string theme)
    {
        foreach (var dir in iconBaseDirs)
        {
            var inherits = ReadKey(Path.Combine(dir, theme, "index.theme"), "Inherits");
            if (inherits is not null)
            {
                return inherits.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            }
        }

        return [];
    }

    private Dictionary<string, List<(string Path, int Size)>> Index(string theme)
    {
        if (_indexes.TryGetValue(theme, out var index))
        {
            return index;
        }

        // One walk per theme instead of probing every size directory per icon.
        index = new Dictionary<string, List<(string Path, int Size)>>(StringComparer.Ordinal);
        foreach (var dir in iconBaseDirs)
        {
            var root = Path.Combine(dir, theme);
            if (!Directory.Exists(root))
            {
                continue;
            }

            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(root, "*.png", new EnumerationOptions
                {
                    RecurseSubdirectories = true,
                    IgnoreInaccessible = true,
                }).ToList();
            }
            catch (IOException)
            {
                continue;
            }

            foreach (var file in files)
            {
                var size = SizeOf(Path.GetRelativePath(root, file));
                if (size is null)
                {
                    continue;
                }

                var name = Path.GetFileNameWithoutExtension(file);
                if (!index.TryGetValue(name, out var list))
                {
                    index[name] = list = [];
                }

                list.Add((file, size.Value));
            }
        }

        _indexes[theme] = index;
        return index;
    }

    /// <summary>The nominal size from a directory such as "48x48/apps" or "base/32/apps".</summary>
    private static int? SizeOf(string relativePath)
    {
        foreach (var segment in relativePath.Split(Path.DirectorySeparatorChar))
        {
            var match = SizeSegment().Match(segment);
            if (match.Success)
            {
                return int.Parse(match.Groups[1].Value);
            }
        }

        return null;
    }

    private static string? ReadKey(string file, string key)
    {
        if (!File.Exists(file))
        {
            return null;
        }

        try
        {
            foreach (var line in File.ReadLines(file))
            {
                var eq = line.IndexOf('=');
                if (eq > 0 && line[..eq].Trim() == key)
                {
                    return line[(eq + 1)..].Trim();
                }
            }
        }
        catch (IOException)
        {
        }

        return null;
    }

    [GeneratedRegex(@"^(\d+)(?:x\1)?(?:@\d+x?)?$")]
    private static partial Regex SizeSegment();
}
