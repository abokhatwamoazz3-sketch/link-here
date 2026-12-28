namespace LinkHere.Core;

/// <summary>
/// The item picked with "Pick as link source", kept in a small text file between the two
/// right-clicks: first line the path, second line "folder" or "file", third the time picked (UTC, round-trip format).
/// </summary>
public sealed record Picked(string Path, bool IsFolder, DateTime PickedUtc)
{
    public static string DefaultFile() => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "link-here", "picked.txt");

    public string Serialize() => string.Join("\n", Path, IsFolder ? "folder" : "file", PickedUtc.ToString("O"));

    public static Picked? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var lines = text.Replace("\r", "").Split('\n');
        if (lines.Length < 3 || string.IsNullOrWhiteSpace(lines[0])) return null;
        if (lines[1] is not ("folder" or "file")) return null;
        if (!DateTime.TryParse(lines[2], null, System.Globalization.DateTimeStyles.RoundtripKind, out var t)) return null;
        return new Picked(lines[0], lines[1] == "folder", t.ToUniversalTime());
    }

    public static void Save(string file, Picked p)
    {
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!);
        File.WriteAllText(file, p.Serialize());
    }

    public static Picked? Load(string file) => File.Exists(file) ? Parse(File.ReadAllText(file)) : null;
}
