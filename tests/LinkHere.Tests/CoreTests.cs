using LinkHere.Core;
using Xunit;

namespace LinkHere.Tests;

public class LinkRulesTests
{
    private static LinkPlace File(string dest = @"D:\Links", string destVol = @"D:\", string fs = "NTFS") =>
        new(@"D:\Docs\report.docx", false, @"D:\", false, dest, destVol, false, fs);

    private static LinkPlace Folder(string src = @"C:\Games\Save", string srcVol = @"C:\", bool srcNet = false, string dest = @"D:\Links", bool destNet = false) =>
        new(src, true, srcVol, srcNet, dest, @"D:\", destNet, "NTFS");

    [Fact]
    public void Hard_links_are_for_files_on_the_same_drive()
    {
        Assert.True(LinkRules.Check(LinkKind.HardLink, File()).Allowed);
        var other = LinkRules.Check(LinkKind.HardLink, File(@"E:\Links", @"E:\"));
        Assert.False(other.Allowed);
        Assert.Contains("same drive", other.Reason);
        var folder = LinkRules.Check(LinkKind.HardLink, Folder());
        Assert.False(folder.Allowed);
        Assert.Contains("only work for files", folder.Reason);
    }

    [Fact]
    public void Same_volume_ignores_case_and_trailing_slash()
    {
        Assert.True(LinkRules.SameVolume(@"c:\", "C:"));
        Assert.True(LinkRules.SameVolume(@"\\NAS\share", @"\\nas\SHARE\"));
        Assert.False(LinkRules.SameVolume(@"C:\", @"D:\"));
    }

    [Fact]
    public void Junctions_are_for_local_folders()
    {
        Assert.True(LinkRules.Check(LinkKind.Junction, Folder()).Allowed);
        Assert.False(LinkRules.Check(LinkKind.Junction, File()).Allowed);
        var net = LinkRules.Check(LinkKind.Junction, Folder(@"\\nas\share\photos", @"\\nas\share\", srcNet: true));
        Assert.False(net.Allowed);
        Assert.Contains("network", net.Reason);
        Assert.False(LinkRules.Check(LinkKind.Junction, Folder(dest: @"\\nas\share\x", destNet: true)).Allowed);
    }

    [Fact]
    public void Symbolic_links_work_for_both_and_mention_developer_mode()
    {
        var f = LinkRules.Check(LinkKind.SymbolicLink, File());
        var d = LinkRules.Check(LinkKind.SymbolicLink, Folder(@"\\nas\share\photos", @"\\nas\share\", srcNet: true));
        Assert.True(f.Allowed);
        Assert.True(d.Allowed);
        Assert.Contains("Developer Mode", f.Reason);
    }

    [Theory]
    [InlineData("FAT32")]
    [InlineData("exFAT")]
    [InlineData("FAT")]
    public void No_links_on_fat_drives(string fs)
    {
        foreach (var v in LinkRules.CheckAll(File(fs: fs)))
        {
            Assert.False(v.Allowed);
            Assert.Contains(fs, v.Reason);
        }
    }

    [Fact]
    public void A_folder_link_inside_its_own_target_is_refused()
    {
        var p = Folder(@"C:\Data", dest: @"C:\Data\Sub");
        Assert.False(LinkRules.Check(LinkKind.SymbolicLink, p).Allowed);
        Assert.False(LinkRules.Check(LinkKind.Junction, p).Allowed);
        // A sibling whose name starts the same is not inside.
        Assert.True(LinkRules.Check(LinkKind.Junction, Folder(@"C:\Data", dest: @"C:\Database")).Allowed);
    }
}

public class LinkNameTests
{
    [Fact]
    public void Uses_the_plain_name_when_free()
    {
        Assert.Equal("report.docx", LinkNames.Pick("report.docx", false, _ => false));
    }

    [Fact]
    public void Adds_link_then_a_number_and_keeps_the_extension()
    {
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "report.docx", "report (link).docx" };
        Assert.Equal("report (link 2).docx", LinkNames.Pick("report.docx", false, taken.Contains));
        taken.Remove("report (link).docx");
        Assert.Equal("REPORT (link).docx", LinkNames.Pick("REPORT.docx", false, n => n.Equals("REPORT.docx", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void Folders_keep_dots_in_the_name()
    {
        Assert.Equal("my.project (link)", LinkNames.Pick("my.project", true, n => n == "my.project"));
    }

    [Fact]
    public void Dot_files_have_no_extension()
    {
        Assert.Equal(".gitignore (link)", LinkNames.Pick(".gitignore", false, n => n == ".gitignore"));
        Assert.Equal("archive.tar (link).gz", LinkNames.Pick("archive.tar.gz", false, n => n == "archive.tar.gz"));
    }

    [Theory]
    [InlineData(@"C:\Users\Sam\Music", "Music")]
    [InlineData(@"C:\Users\Sam\Music\", "Music")]
    [InlineData(@"D:\", "D drive")]
    [InlineData(@"\\nas\share\photos", "photos")]
    public void Name_of_a_path(string path, string name) => Assert.Equal(name, LinkNames.NameOf(path));
}

public class ErrorTests
{
    [Fact]
    public void Privilege_error_explains_developer_mode_and_the_other_kinds()
    {
        var t = Errors.Explain(Errors.PrivilegeNotHeld, LinkKind.SymbolicLink);
        Assert.Contains("Developer Mode", t);
        Assert.Contains("For developers", t);
        Assert.Contains("junction", t);
    }

    [Fact]
    public void Known_and_unknown_codes()
    {
        Assert.Contains("same drive", Errors.Explain(Errors.NotSameDevice, LinkKind.HardLink));
        Assert.Contains("NTFS", Errors.Explain(Errors.InvalidFunction, LinkKind.Junction));
        Assert.Contains("1023", Errors.Explain(Errors.TooManyLinks, LinkKind.HardLink));
        Assert.Contains("Pick it again", Errors.Explain(Errors.PathNotFound, LinkKind.SymbolicLink));
        Assert.Equal("Windows error 9999 while creating the junction.", Errors.Explain(9999, LinkKind.Junction));
    }
}

public class JunctionDataTests
{
    [Fact]
    public void Builds_a_mount_point_buffer_that_reads_back()
    {
        var buf = JunctionData.Build(@"C:\Games\Saves\");
        Assert.Equal(0xA0000003, BitConverter.ToUInt32(buf, 0));
        Assert.Equal(buf.Length - 8, BitConverter.ToUInt16(buf, 4));
        var (sub, print) = JunctionData.Read(buf);
        Assert.Equal(@"\??\C:\Games\Saves", sub);
        Assert.Equal(@"C:\Games\Saves", print);
    }

    [Fact]
    public void Sizes_follow_the_documented_layout()
    {
        // "\??\C:\A" is 8 chars (16 bytes), "C:\A" is 4 chars (8 bytes); each has a 2-byte NUL.
        var buf = JunctionData.Build(@"C:\A");
        Assert.Equal(8 + 8 + 16 + 2 + 8 + 2, buf.Length);
        Assert.Equal(0, BitConverter.ToUInt16(buf, 8));   // substitute offset
        Assert.Equal(16, BitConverter.ToUInt16(buf, 10)); // substitute length
        Assert.Equal(18, BitConverter.ToUInt16(buf, 12)); // print offset
        Assert.Equal(8, BitConverter.ToUInt16(buf, 14));  // print length
    }

    [Fact]
    public void A_drive_root_keeps_its_backslash()
    {
        Assert.Equal(@"D:\", JunctionData.Read(JunctionData.Build(@"D:\")).Print);
    }

    [Theory]
    [InlineData(@"\\nas\share")]
    [InlineData(@"Games\Saves")]
    [InlineData("")]
    public void Refuses_paths_that_are_not_full_local_paths(string p) =>
        Assert.Throws<ArgumentException>(() => JunctionData.Build(p));
}

public class PickedAndCommandLineTests
{
    [Fact]
    public void Picked_round_trips_and_rejects_junk()
    {
        var p = new Picked(@"C:\Data\notes.txt", false, new DateTime(2026, 12, 28, 10, 0, 0, DateTimeKind.Utc));
        Assert.Equal(p, Picked.Parse(p.Serialize()));
        Assert.Equal(p, Picked.Parse(p.Serialize().Replace("\n", "\r\n")));
        Assert.Null(Picked.Parse(""));
        Assert.Null(Picked.Parse("C:\\x\nmaybe\n2026-01-01"));
        Assert.Null(Picked.Parse("C:\\x\nfile\nnot a date"));
    }

    [Fact]
    public void Picked_saves_and_loads_from_a_file()
    {
        var dir = Path.Combine(Path.GetTempPath(), "lh-" + Guid.NewGuid());
        var file = Path.Combine(dir, "picked.txt");
        try
        {
            Assert.Null(Picked.Load(file));
            var p = new Picked(@"C:\Games\Save", true, DateTime.UtcNow);
            Picked.Save(file, p);
            Assert.Equal(p.Path, Picked.Load(file)!.Path);
            Assert.True(Picked.Load(file)!.IsFolder);
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public void Parses_the_menu_commands()
    {
        Assert.Equal(new Options(Mode.Pick, @"C:\a b\c.txt"), CommandLine.Parse(new[] { "--pick", "\"C:\\a b\\c.txt\"" }));
        Assert.Equal(new Options(Mode.Drop, @"D:\", LinkKind.Junction), CommandLine.Parse(new[] { "--drop-junction", "D:" }));
        Assert.Equal(new Options(Mode.Drop, @"D:\x", LinkKind.HardLink), CommandLine.Parse(new[] { "--drop-hardlink", @"D:\x" }));
        Assert.Equal(new Options(Mode.Drop, @"D:\x", LinkKind.SymbolicLink), CommandLine.Parse(new[] { "--DROP-SYMLINK", @"D:\x" }));
        Assert.Equal(Mode.Drop, CommandLine.Parse(new[] { "--drop", @"D:\x" }).Mode);
        Assert.Equal(Mode.Install, CommandLine.Parse(new[] { "--install" }).Mode);
        Assert.Equal(Mode.Uninstall, CommandLine.Parse(new[] { "--uninstall" }).Mode);
        Assert.Equal(Mode.Help, CommandLine.Parse(Array.Empty<string>()).Mode);
        Assert.Equal(Mode.Help, CommandLine.Parse(new[] { "--pick" }).Mode);
        Assert.Equal(Mode.Help, CommandLine.Parse(new[] { "--whatever", "x" }).Mode);
    }

    [Fact]
    public void Menu_keys_are_all_under_the_users_classes_and_removed_by_their_roots()
    {
        var keys = ShellMenu.Keys(@"C:\Tools\link-here\link-here.exe");
        Assert.All(keys, k => Assert.StartsWith(@"Software\Classes\", k.Path));
        Assert.All(keys, k => Assert.Contains(ShellMenu.RootKeys(), r => k.Path.StartsWith(r, StringComparison.Ordinal)));
        Assert.Contains(keys, k => k.Path.EndsWith(@"Background\shell\LinkHere.Drop\shell\2junction\command") && k.Values[""].Contains("\"%V\""));
        Assert.Contains(keys, k => k.Path == @"Software\Classes\*\shell\LinkHere.Pick\command" && k.Values[""] == "\"C:\\Tools\\link-here\\link-here.exe\" --pick \"%1\"");
        Assert.Contains(keys, k => k.Values.ContainsKey("SubCommands"));
    }
}
