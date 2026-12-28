using LinkHere.Core;
using Microsoft.Win32;

namespace LinkHere;

/// <summary>Adds and removes the right-click entries (current user only).</summary>
internal static class ShellIntegration
{
    public static void Install(string exe)
    {
        foreach (var k in ShellMenu.Keys(exe))
        {
            using var key = Registry.CurrentUser.CreateSubKey(k.Path);
            foreach (var v in k.Values) key.SetValue(v.Key, v.Value);
        }
    }

    public static void Uninstall(string pickedFile)
    {
        foreach (var r in ShellMenu.RootKeys()) Registry.CurrentUser.DeleteSubKeyTree(r, throwOnMissingSubKey: false);
        // Only the one file this program wrote, and its folder if that is then empty.
        if (File.Exists(pickedFile)) File.Delete(pickedFile);
        var dir = Path.GetDirectoryName(pickedFile);
        if (dir != null && Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
    }
}
