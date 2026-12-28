namespace LinkHere.Core;

public static class LinkNames
{
    /// <summary>
    /// The name for the new link inside destFolder: the source's own name when that is free,
    /// else "name (link).ext", "name (link 2).ext" and so on. An existing name is never replaced.
    /// </summary>
    public static string Pick(string sourceName, bool isFolder, Func<string, bool> exists)
    {
        if (!exists(sourceName)) return sourceName;
        var (stem, ext) = isFolder ? (sourceName, "") : Split(sourceName);
        for (var n = 1; n < 10_000; n++)
        {
            var candidate = stem + (n == 1 ? " (link)" : $" (link {n})") + ext;
            if (!exists(candidate)) return candidate;
        }
        throw new IOException("Could not find a free name for the link.");
    }

    private static (string Stem, string Ext) Split(string name)
    {
        var dot = name.LastIndexOf('.');
        // ".gitignore" has no extension; "archive.tar.gz" keeps ".gz" like Explorer does.
        return dot <= 0 ? (name, "") : (name[..dot], name[dot..]);
    }

    /// <summary>The last part of a path, also for "C:\" (gives "C") and paths with a trailing slash.</summary>
    public static string NameOf(string path)
    {
        var t = path.Replace('/', '\\').TrimEnd('\\');
        var i = t.LastIndexOf('\\');
        var name = i >= 0 ? t[(i + 1)..] : t;
        return name.EndsWith(':') ? name.TrimEnd(':') + " drive" : name;
    }
}
