namespace LinkHere.Core;

public enum Mode { Help, Install, Uninstall, Pick, Drop }

public sealed record Options(Mode Mode, string? Path = null, LinkKind? Kind = null);

public static class CommandLine
{
    public static Options Parse(IReadOnlyList<string> args)
    {
        if (args.Count == 0) return new(Mode.Help);
        var path = args.Count > 1 ? Clean(args[1]) : null;
        return args[0].Trim().ToLowerInvariant() switch
        {
            "--install" => new(Mode.Install),
            "--uninstall" => new(Mode.Uninstall),
            "--pick" when path != null => new(Mode.Pick, path),
            "--drop-symlink" when path != null => new(Mode.Drop, path, LinkKind.SymbolicLink),
            "--drop-junction" when path != null => new(Mode.Drop, path, LinkKind.Junction),
            "--drop-hardlink" when path != null => new(Mode.Drop, path, LinkKind.HardLink),
            "--drop" when path != null => new(Mode.Drop, path),
            _ => new(Mode.Help),
        };
    }

    /// <summary>Explorer passes "C:\" for a drive as "C:\" or with a stray quote; %V on a drive background can be "C:".</summary>
    private static string Clean(string a)
    {
        var p = a.Trim().Trim('"');
        if (p.Length == 2 && p[1] == ':') p += "\\";
        return p;
    }

    public const string HelpText =
        "link-here.exe --install                 add the right-click entries (your user only)\n" +
        "link-here.exe --uninstall               remove them and the remembered pick\n" +
        "link-here.exe --pick <file or folder>   remember what the link should point to\n" +
        "link-here.exe --drop <folder>           ask which kind of link to make in <folder>\n" +
        "link-here.exe --drop-symlink <folder>   make a symbolic link in <folder>\n" +
        "link-here.exe --drop-junction <folder>  make a junction in <folder>\n" +
        "link-here.exe --drop-hardlink <folder>  make a hard link in <folder>";
}

/// <summary>
/// The right-click entries, all under HKEY_CURRENT_USER\Software\Classes, so no administrator
/// rights are needed and --uninstall removes exactly these keys.
/// </summary>
public static class ShellMenu
{
    public const string PickVerb = "LinkHere.Pick";
    public const string DropVerb = "LinkHere.Drop";
    public const string PickLabel = "Pick as link source";
    public const string DropLabel = "Drop link here";

    public sealed record Key(string Path, IReadOnlyDictionary<string, string> Values);

    public static IReadOnlyList<Key> Keys(string exe)
    {
        var q = "\"" + exe + "\"";
        var keys = new List<Key>();
        void Add(string path, params (string Name, string Value)[] values) =>
            keys.Add(new Key(path, values.ToDictionary(v => v.Name, v => v.Value)));

        const string root = @"Software\Classes\";
        // Pick: on any file and on any folder.
        foreach (var target in new[] { @"*\shell\", @"Directory\shell\" })
        {
            Add(root + target + PickVerb, ("MUIVerb", PickLabel), ("Icon", q));
            Add(root + target + PickVerb + @"\command", ("", q + " --pick \"%1\""));
        }
        // Drop: on a folder's empty background (%V) and on a folder itself (%1), as a submenu.
        foreach (var (target, arg) in new[] { (@"Directory\Background\shell\", "%V"), (@"Directory\shell\", "%1") })
        {
            var b = root + target + DropVerb;
            Add(b, ("MUIVerb", DropLabel), ("Icon", q), ("SubCommands", ""));
            Add(b + @"\shell\1symlink", ("MUIVerb", "Symbolic link"));
            Add(b + @"\shell\1symlink\command", ("", q + " --drop-symlink \"" + arg + "\""));
            Add(b + @"\shell\2junction", ("MUIVerb", "Junction (folders)"));
            Add(b + @"\shell\2junction\command", ("", q + " --drop-junction \"" + arg + "\""));
            Add(b + @"\shell\3hardlink", ("MUIVerb", "Hard link (files, same drive)"));
            Add(b + @"\shell\3hardlink\command", ("", q + " --drop-hardlink \"" + arg + "\""));
        }
        return keys;
    }

    /// <summary>The top keys to delete on uninstall (each with everything under it).</summary>
    public static IReadOnlyList<string> RootKeys() => new[]
    {
        @"Software\Classes\*\shell\" + PickVerb,
        @"Software\Classes\Directory\shell\" + PickVerb,
        @"Software\Classes\Directory\Background\shell\" + DropVerb,
        @"Software\Classes\Directory\shell\" + DropVerb,
    };
}
