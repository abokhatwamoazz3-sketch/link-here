using System.Text;

namespace LinkHere.Core;

/// <summary>
/// Builds the REPARSE_DATA_BUFFER that turns an empty folder into a junction
/// (FSCTL_SET_REPARSE_POINT with IO_REPARSE_TAG_MOUNT_POINT). Layout from the Windows
/// documentation of REPARSE_DATA_BUFFER, MountPointReparseBuffer:
///   ULONG  ReparseTag; USHORT ReparseDataLength; USHORT Reserved;
///   USHORT SubstituteNameOffset, SubstituteNameLength, PrintNameOffset, PrintNameLength;
///   WCHAR  PathBuffer[] = substitute name, NUL, print name, NUL.
/// Offsets and lengths are in bytes, lengths without the NUL.
/// </summary>
public static class JunctionData
{
    public const uint MountPointTag = 0xA0000003;
    private const int HeaderSize = 8;     // tag + data length + reserved
    private const int MountHeaderSize = 8; // four USHORTs

    /// <summary>target must be an absolute local path such as C:\Data\Photos.</summary>
    public static byte[] Build(string target)
    {
        if (!IsLocalAbsolute(target)) throw new ArgumentException("A junction needs a full local path such as C:\\Folder.", nameof(target));
        var print = target.TrimEnd('\\');
        if (print.Length == 2) print += "\\"; // "C:" -> "C:\"
        var substitute = @"\??\" + print;
        var sub = Encoding.Unicode.GetBytes(substitute);
        var prn = Encoding.Unicode.GetBytes(print);
        var pathBytes = sub.Length + 2 + prn.Length + 2;
        var dataLength = MountHeaderSize + pathBytes;
        if (dataLength > ushort.MaxValue || HeaderSize + dataLength > 16 * 1024) throw new ArgumentException("The path is too long for a junction.", nameof(target));

        var buf = new byte[HeaderSize + dataLength];
        var w = new BinaryWriter(new MemoryStream(buf), Encoding.Unicode);
        w.Write(MountPointTag);
        w.Write((ushort)dataLength);
        w.Write((ushort)0);
        w.Write((ushort)0);                       // substitute offset
        w.Write((ushort)sub.Length);              // substitute length
        w.Write((ushort)(sub.Length + 2));        // print offset
        w.Write((ushort)prn.Length);              // print length
        w.Write(sub); w.Write((ushort)0);
        w.Write(prn); w.Write((ushort)0);
        w.Flush();
        return buf;
    }

    public static bool IsLocalAbsolute(string p) =>
        p.Length >= 2 && char.IsAsciiLetter(p[0]) && p[1] == ':' && (p.Length == 2 || p[2] == '\\');

    /// <summary>Reads the target back out of a buffer made by Build (used by the tests).</summary>
    public static (string Substitute, string Print) Read(byte[] buf)
    {
        var r = new BinaryReader(new MemoryStream(buf));
        if (r.ReadUInt32() != MountPointTag) throw new InvalidDataException("Not a junction.");
        r.ReadUInt16(); r.ReadUInt16();
        int so = r.ReadUInt16(), sl = r.ReadUInt16(), po = r.ReadUInt16(), pl = r.ReadUInt16();
        var start = HeaderSize + MountHeaderSize;
        return (Encoding.Unicode.GetString(buf, start + so, sl), Encoding.Unicode.GetString(buf, start + po, pl));
    }
}
