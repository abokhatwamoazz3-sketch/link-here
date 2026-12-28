namespace LinkHere.Core;

public enum LinkKind
{
    /// <summary>Works for files and folders, on the same or another drive, even a network path.
    /// Needs Developer Mode or administrator rights.</summary>
    SymbolicLink,
    /// <summary>Folders only, to a folder on a local drive. No special rights needed.</summary>
    Junction,
    /// <summary>Files only, on the same drive. No special rights needed. Both names are the same file.</summary>
    HardLink,
}

/// <summary>What the app found out about the picked item and the folder to put the link in.</summary>
public sealed record LinkPlace(
    string SourcePath,
    bool SourceIsFolder,
    string SourceVolume,      // volume root, e.g. "C:\" or "\\server\share\"
    bool SourceIsNetwork,
    string DestFolder,
    string DestVolume,
    bool DestIsNetwork,
    string DestFileSystem);   // "NTFS", "ReFS", "FAT32", "exFAT", ... or "" when unknown

public sealed record Verdict(LinkKind Kind, bool Allowed, string Reason);

public static class LinkRules
{
    public static string Label(LinkKind k) => k switch
    {
        LinkKind.SymbolicLink => "symbolic link",
        LinkKind.Junction => "junction",
        LinkKind.HardLink => "hard link",
        _ => k.ToString(),
    };

    private static bool NoReparsePoints(string fs) =>
        fs.StartsWith("FAT", StringComparison.OrdinalIgnoreCase) || fs.Equals("exFAT", StringComparison.OrdinalIgnoreCase);

    public static bool SameVolume(string a, string b) =>
        string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);

    private static string Normalize(string v) => v.Replace('/', '\\').TrimEnd('\\') + "\\";

    /// <summary>Whether a link of this kind can be made, and if not, why, in plain words.</summary>
    public static Verdict Check(LinkKind kind, LinkPlace p)
    {
        if (NoReparsePoints(p.DestFileSystem))
            return new(kind, false, $"The drive you are putting the link on uses {p.DestFileSystem}, which has no links of any kind. Links need an NTFS drive (most internal drives are NTFS; USB sticks often are not).");

        if (IsInside(p.DestFolder, p.SourcePath) && p.SourceIsFolder && kind != LinkKind.HardLink)
            return new(kind, false, "The link would go inside the folder it points to, which makes a loop. Pick a folder outside it.");

        switch (kind)
        {
            case LinkKind.HardLink:
                if (p.SourceIsFolder)
                    return new(kind, false, "Hard links only work for files, not folders. Use a junction or a symbolic link for a folder.");
                if (!SameVolume(p.SourceVolume, p.DestVolume))
                    return new(kind, false, $"Hard links only work on the same drive. The file is on {p.SourceVolume} and this folder is on {p.DestVolume}. Use a symbolic link instead.");
                return new(kind, true, "Both names will be the same file: editing one changes the other, and the file stays until every name is deleted.");

            case LinkKind.Junction:
                if (!p.SourceIsFolder)
                    return new(kind, false, "Junctions only work for folders. Use a hard link or a symbolic link for a file.");
                if (p.SourceIsNetwork)
                    return new(kind, false, "Junctions cannot point to a network folder. Use a symbolic link instead.");
                if (p.DestIsNetwork)
                    return new(kind, false, "A junction cannot be created on a network folder.");
                return new(kind, true, "Opening the junction opens the real folder. Deleting the junction leaves the real folder alone.");

            default:
                return new(kind, true, "Works for files and folders, on any drive. Windows needs Developer Mode turned on, or this run as administrator, to create one.");
        }
    }

    public static IReadOnlyList<Verdict> CheckAll(LinkPlace p) =>
        new[] { LinkKind.SymbolicLink, LinkKind.Junction, LinkKind.HardLink }.Select(k => Check(k, p)).ToList();

    /// <summary>True when child is the same as parent or anywhere below it.</summary>
    public static bool IsInside(string child, string parent)
    {
        var c = Normalize(child);
        var pr = Normalize(parent);
        return c.StartsWith(pr, StringComparison.OrdinalIgnoreCase);
    }
}
