using System.Runtime.InteropServices;
using System.Text;
using LinkHere.Core;
using Microsoft.Win32.SafeHandles;

namespace LinkHere;

internal sealed class LinkFailed : Exception
{
    public int Code { get; }
    public LinkFailed(int code, LinkKind kind) : base(Errors.Explain(code, kind)) => Code = code;
}

/// <summary>The Windows calls that make links and find out about drives.</summary>
internal static class Links
{
    private const int SYMBOLIC_LINK_FLAG_DIRECTORY = 0x1;
    private const int SYMBOLIC_LINK_FLAG_ALLOW_UNPRIVILEGED_CREATE = 0x2;
    private const uint GENERIC_WRITE = 0x40000000, OPEN_EXISTING = 3;
    private const uint FILE_FLAG_OPEN_REPARSE_POINT = 0x00200000, FILE_FLAG_BACKUP_SEMANTICS = 0x02000000;
    private const uint FSCTL_SET_REPARSE_POINT = 0x000900A4;
    private const uint DRIVE_REMOTE = 4;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern byte CreateSymbolicLinkW(string link, string target, int flags);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CreateHardLinkW(string newName, string existing, IntPtr security);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool DeviceIoControl(SafeFileHandle h, uint code, byte[] inBuf, int inSize, IntPtr outBuf, int outSize, out int returned, IntPtr overlapped);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetVolumePathNameW(string path, StringBuilder volume, int size);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetVolumeInformationW(string root, StringBuilder? name, int nameSize, out uint serial, out uint maxComponent, out uint flags, StringBuilder fs, int fsSize);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern uint GetDriveTypeW(string root);

    public static string VolumeOf(string path)
    {
        var sb = new StringBuilder(1024);
        return GetVolumePathNameW(path, sb, sb.Capacity) ? sb.ToString() : Path.GetPathRoot(path) ?? path;
    }

    public static string FileSystemOf(string volume)
    {
        var fs = new StringBuilder(64);
        return GetVolumeInformationW(volume, null, 0, out _, out _, out _, fs, fs.Capacity) ? fs.ToString() : "";
    }

    public static bool IsNetwork(string path, string volume) =>
        path.StartsWith(@"\\", StringComparison.Ordinal) || GetDriveTypeW(volume) == DRIVE_REMOTE;

    public static LinkPlace Describe(Picked source, string destFolder)
    {
        var sv = VolumeOf(source.Path);
        var dv = VolumeOf(destFolder);
        return new LinkPlace(source.Path, source.IsFolder, sv, IsNetwork(source.Path, sv), destFolder, dv, IsNetwork(destFolder, dv), FileSystemOf(dv));
    }

    public static void Create(LinkKind kind, string linkPath, string target, bool targetIsFolder)
    {
        switch (kind)
        {
            case LinkKind.HardLink:
                if (!CreateHardLinkW(linkPath, target, IntPtr.Zero)) throw new LinkFailed(Marshal.GetLastWin32Error(), kind);
                break;
            case LinkKind.Junction:
                CreateJunction(linkPath, target);
                break;
            default:
                var flags = (targetIsFolder ? SYMBOLIC_LINK_FLAG_DIRECTORY : 0) | SYMBOLIC_LINK_FLAG_ALLOW_UNPRIVILEGED_CREATE;
                if (CreateSymbolicLinkW(linkPath, target, flags) != 0) return;
                var err = Marshal.GetLastWin32Error();
                // Windows before 10 build 14972 does not know the unprivileged flag and says "invalid parameter".
                if (err == Errors.InvalidParameter && CreateSymbolicLinkW(linkPath, target, flags & ~SYMBOLIC_LINK_FLAG_ALLOW_UNPRIVILEGED_CREATE) != 0) return;
                throw new LinkFailed(err == Errors.InvalidParameter ? Marshal.GetLastWin32Error() : err, kind);
        }
    }

    private static void CreateJunction(string linkPath, string target)
    {
        var data = JunctionData.Build(Path.GetFullPath(target));
        Directory.CreateDirectory(linkPath);
        var ok = false;
        try
        {
            using var h = CreateFileW(linkPath, GENERIC_WRITE, 0, IntPtr.Zero, OPEN_EXISTING, FILE_FLAG_OPEN_REPARSE_POINT | FILE_FLAG_BACKUP_SEMANTICS, IntPtr.Zero);
            if (h.IsInvalid) throw new LinkFailed(Marshal.GetLastWin32Error(), LinkKind.Junction);
            if (!DeviceIoControl(h, FSCTL_SET_REPARSE_POINT, data, data.Length, IntPtr.Zero, 0, out _, IntPtr.Zero))
                throw new LinkFailed(Marshal.GetLastWin32Error(), LinkKind.Junction);
            ok = true;
        }
        finally
        {
            // Leave nothing behind when it did not work: the folder is still empty and plain.
            if (!ok)
            {
                try { Directory.Delete(linkPath); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }
    }

}
