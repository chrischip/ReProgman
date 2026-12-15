namespace ReProgman.Model;

/// <summary>
/// Linux: builds groups from freedesktop .desktop files (the same entries the
/// desktop's application menu shows). Each entry goes to the group of its main
/// category; file managers, terminals and the settings centre go to "Main",
/// mirroring the default group of the original Program Manager.
/// </summary>
public static class DesktopEntryScanner
{
    private static readonly (string Category, string Group)[] CategoryGroups =
    [
        ("Game", "Games"),
        ("Development", "Programming"),
        ("Office", "Office"),
        ("Graphics", "Graphics"),
        ("AudioVideo", "Multimedia"),
        ("Audio", "Multimedia"),
        ("Video", "Multimedia"),
        ("Network", "Internet"),
        ("Education", "Education"),
        ("Science", "Education"),
        ("Settings", "Preferences"),
        ("System", "System Tools"),
        ("Utility", "Accessories"),
    ];

    private static readonly string[] MainCategories = ["FileManager", "TerminalEmulator"];
    private static readonly string[] MainIds = ["lxqt-config.desktop"];

    public static IReadOnlyList<ProgramGroup> Scan(IEnumerable<string> roots, string mainGroupName) =>
        Scan(roots, mainGroupName, CurrentDesktops());

    /// <param name="desktops">The running desktop's names (XDG_CURRENT_DESKTOP), for OnlyShowIn / NotShowIn.</param>
    public static IReadOnlyList<ProgramGroup> Scan(IEnumerable<string> roots, string mainGroupName, IReadOnlyList<string> desktops)
    {
        // Desktop file id -> entry. The first root wins, so per-user entries
        // override (or hide) the system-wide ones, as the menu spec requires.
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var groups = new Dictionary<string, Dictionary<string, ProgramItem>>(StringComparer.OrdinalIgnoreCase);

        foreach (var root in roots)
        {
            if (!Directory.Exists(root))
            {
                continue;
            }

            foreach (var file in Directory.EnumerateFiles(root, "*.desktop", SearchOption.AllDirectories))
            {
                var id = Path.GetRelativePath(root, file).Replace('/', '-');
                if (!seen.Add(id))
                {
                    continue;
                }

                var entry = DesktopEntry.TryRead(file);
                if (entry is null || !entry.IsVisibleIn(desktops))
                {
                    continue;
                }

                var group = PickGroup(id, entry.Categories, mainGroupName);
                if (!groups.TryGetValue(group, out var items))
                {
                    items = new Dictionary<string, ProgramItem>(StringComparer.OrdinalIgnoreCase);
                    groups[group] = items;
                }

                items.TryAdd(entry.Name, new ProgramItem(entry.Name, file));
            }
        }

        return groups
            .OrderBy(g => !string.Equals(g.Key, mainGroupName, StringComparison.OrdinalIgnoreCase))
            .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => new ProgramGroup(
                g.Key,
                g.Value.Values.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToArray()))
            .ToArray();
    }

    private static IReadOnlyList<string> CurrentDesktops() =>
        (Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? string.Empty)
            .Split(':', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string PickGroup(string id, IReadOnlyList<string> categories, string mainGroupName)
    {
        if (MainIds.Contains(id) || categories.Any(c => MainCategories.Contains(c)))
        {
            return mainGroupName;
        }

        foreach (var (category, group) in CategoryGroups)
        {
            if (categories.Contains(category))
            {
                return group;
            }
        }

        return "Other";
    }
}

/// <summary>The few keys of a [Desktop Entry] section that Program Manager needs.</summary>
public sealed class DesktopEntry
{
    public required string Name { get; init; }
    public string? Icon { get; init; }
    public IReadOnlyList<string> Categories { get; init; } = [];
    public bool IsApplication { get; init; }
    public bool IsHidden { get; init; }
    public IReadOnlyList<string> OnlyShowIn { get; init; } = [];
    public IReadOnlyList<string> NotShowIn { get; init; } = [];

    public bool IsVisibleIn(IReadOnlyList<string> desktops) =>
        IsApplication
        && !IsHidden
        && (OnlyShowIn.Count == 0 || OnlyShowIn.Intersect(desktops, StringComparer.OrdinalIgnoreCase).Any())
        && !NotShowIn.Intersect(desktops, StringComparer.OrdinalIgnoreCase).Any();

    public static DesktopEntry? TryRead(string path)
    {
        try
        {
            var keys = ReadMainSection(path);
            if (!keys.TryGetValue("Name", out var name) || name.Length == 0)
            {
                return null;
            }

            return new DesktopEntry
            {
                Name = name,
                Icon = keys.GetValueOrDefault("Icon"),
                Categories = SplitList(keys.GetValueOrDefault("Categories")),
                IsApplication = keys.GetValueOrDefault("Type") == "Application",
                IsHidden = IsTrue(keys, "NoDisplay") || IsTrue(keys, "Hidden"),
                OnlyShowIn = SplitList(keys.GetValueOrDefault("OnlyShowIn")),
                NotShowIn = SplitList(keys.GetValueOrDefault("NotShowIn")),
            };
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static string? ReadIcon(string path) => TryRead(path)?.Icon;

    private static Dictionary<string, string> ReadMainSection(string path)
    {
        var keys = new Dictionary<string, string>(StringComparer.Ordinal);
        var inMain = false;
        foreach (var raw in File.ReadLines(path))
        {
            var line = raw.Trim();
            if (line.StartsWith('['))
            {
                if (inMain)
                {
                    break;
                }

                inMain = line == "[Desktop Entry]";
                continue;
            }

            if (!inMain || line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            var eq = line.IndexOf('=');
            if (eq > 0)
            {
                keys.TryAdd(line[..eq].Trim(), line[(eq + 1)..].Trim());
            }
        }

        return keys;
    }

    private static bool IsTrue(Dictionary<string, string> keys, string key) =>
        string.Equals(keys.GetValueOrDefault(key), "true", StringComparison.OrdinalIgnoreCase);

    private static IReadOnlyList<string> SplitList(string? value) =>
        value?.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
}

/// <summary>Runs the scanner that fits the running operating system.</summary>
public static class ProgramScan
{
    public static IReadOnlyList<ProgramGroup> Run(IEnumerable<string> roots, string mainGroupName) =>
        OperatingSystem.IsLinux()
            ? DesktopEntryScanner.Scan(roots, mainGroupName)
            : new StartMenuScanner(AppEntrySources.ForCurrentPlatform()).Scan(roots, mainGroupName);
}
