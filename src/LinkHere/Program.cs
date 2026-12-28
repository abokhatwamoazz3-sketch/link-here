using LinkHere.Core;

namespace LinkHere;

internal static class Program
{
    private const string Title = "link-here";

    [STAThread]
    private static int Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var exe = Environment.ProcessPath ?? Application.ExecutablePath;
        var pickedFile = Picked.DefaultFile();
        var o = CommandLine.Parse(args);
        try
        {
            switch (o.Mode)
            {
                case Mode.Install:
                    ShellIntegration.Install(exe);
                    Info("Added to the right-click menu:\n\n" +
                         "1. Right-click a file or folder > \"Pick as link source\".\n" +
                         "2. Right-click inside the folder where the link should go (or on that folder) > \"Drop link here\" > pick the kind.\n\n" +
                         "On Windows 11 these are under \"Show more options\" (or Shift+right-click).\n\n" +
                         "Keep link-here.exe where it is now: the menu runs it from this folder.");
                    return 0;
                case Mode.Uninstall:
                    ShellIntegration.Uninstall(pickedFile);
                    Info("The right-click entries are removed. Links you made stay as they are. You can delete the program folder now.");
                    return 0;
                case Mode.Pick:
                    return DoPick(o.Path!, pickedFile);
                case Mode.Drop:
                    return DoDrop(o.Path!, o.Kind, pickedFile);
                default:
                    Info(CommandLine.HelpText);
                    return 0;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Error(e.Message);
            return 1;
        }
    }

    private static int DoPick(string path, string pickedFile)
    {
        var isFolder = Directory.Exists(path);
        if (!isFolder && !File.Exists(path)) { Error($"{path} does not exist."); return 1; }
        Picked.Save(pickedFile, new Picked(Path.GetFullPath(path), isFolder, DateTime.UtcNow));
        Info($"Picked {(isFolder ? "folder" : "file")}:\n{path}\n\nNow right-click inside the folder where the link should go and choose \"Drop link here\".");
        return 0;
    }

    private static int DoDrop(string destFolder, LinkKind? kind, string pickedFile)
    {
        var picked = Picked.Load(pickedFile);
        if (picked == null) { Info("Nothing is picked yet. First right-click the file or folder the link should point to and choose \"Pick as link source\"."); return 1; }
        var exists = picked.IsFolder ? Directory.Exists(picked.Path) : File.Exists(picked.Path);
        if (!exists) { Error($"The picked {(picked.IsFolder ? "folder" : "file")} is gone or was moved:\n{picked.Path}\n\nPick it again."); return 1; }
        if (!Directory.Exists(destFolder)) { Error($"{destFolder} is not a folder."); return 1; }

        var place = Links.Describe(picked, destFolder);
        if (kind == null)
        {
            using var f = new ChooseKindForm(picked, destFolder, LinkRules.CheckAll(place));
            if (f.ShowDialog() != DialogResult.OK || f.Chosen == null) return 0;
            kind = f.Chosen;
        }

        var verdict = LinkRules.Check(kind.Value, place);
        if (!verdict.Allowed) { Error($"Cannot make a {LinkRules.Label(kind.Value)} here.\n\n{verdict.Reason}"); return 1; }

        var name = LinkNames.Pick(LinkNames.NameOf(picked.Path), picked.IsFolder,
            n => File.Exists(Path.Combine(destFolder, n)) || Directory.Exists(Path.Combine(destFolder, n)));
        var linkPath = Path.Combine(destFolder, name);
        try
        {
            Links.Create(kind.Value, linkPath, picked.Path, picked.IsFolder);
        }
        catch (LinkFailed e)
        {
            Error($"The {LinkRules.Label(kind.Value)} was not made.\n\n{e.Message}");
            return 1;
        }
        Info($"Made a {LinkRules.Label(kind.Value)}:\n{linkPath}\n\npointing to:\n{picked.Path}\n\n{verdict.Reason}");
        return 0;
    }

    private static void Info(string text) => MessageBox.Show(text, Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
    private static void Error(string text) => MessageBox.Show(text, Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
}
