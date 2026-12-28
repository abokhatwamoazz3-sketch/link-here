namespace LinkHere.Core;

/// <summary>Turns Win32 error codes from creating a link into something a person can act on.</summary>
public static class Errors
{
    public const int AccessDenied = 5, InvalidFunction = 1, FileNotFound = 2, PathNotFound = 3,
        NotSameDevice = 17, NotSupported = 50, InvalidParameter = 87, AlreadyExists = 183, FileExists = 80,
        DirNotEmpty = 145, TooManyLinks = 1142, PrivilegeNotHeld = 1314, NotAReparsePoint = 4390;

    public static string Explain(int code, LinkKind kind) => code switch
    {
        PrivilegeNotHeld =>
            "Windows only lets you create symbolic links with Developer Mode on, or as administrator.\n\n" +
            "To turn on Developer Mode: Settings > System > For developers (on Windows 10: Update & Security > For developers) > Developer Mode.\n\n" +
            "Or use a junction (folders) or a hard link (files on the same drive), which need neither.",
        AccessDenied => "Windows refused access to this folder. Try a folder you own, such as one in your user folder, or run as administrator.",
        NotSameDevice => "Hard links only work on the same drive. Use a symbolic link instead.",
        InvalidFunction or NotSupported => $"This drive does not support a {LinkRules.Label(kind)}. Links need an NTFS drive.",
        FileNotFound or PathNotFound => "The item you picked is gone or was moved. Pick it again.",
        AlreadyExists or FileExists => "Something with that name appeared in the folder at the same moment. Try again.",
        DirNotEmpty => "The new junction folder was not empty, so it was left alone.",
        TooManyLinks => "This file already has the most hard links NTFS allows (1023).",
        _ => $"Windows error {code} while creating the {LinkRules.Label(kind)}.",
    };
}
