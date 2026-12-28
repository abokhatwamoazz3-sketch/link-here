# link-here

**Make symbolic links, junctions and hard links from the right-click menu.** Right-click a file or folder and pick **Pick as link source**. Then right-click inside the folder where the link should go and pick **Drop link here** > **Symbolic link**, **Junction** or **Hard link**. No command prompt, no `mklink`.

This answers [PowerToys issue #2527](https://github.com/microsoft/PowerToys/issues/2527) ("Create symlinks from the context menu"), open since 2020.

## Download

Get `link-here-windows.zip` from the [latest release](https://github.com/abokhatwamoazz3-sketch/link-here/releases/latest) and unzip it somewhere it can stay (the menu runs the program from there). Double-click `Add-Right-Click-Menu.bat` once. Nothing to install: .NET is built into the .exe. `Start.bat` shows the help, and `Remove-Right-Click-Menu.bat` takes the menu entries off again.

On Windows 11 the entries are under **Show more options** (or hold Shift while right-clicking).

## Which kind to pick

| Kind | Files | Folders | Other drive or network | Special rights |
|---|---|---|---|---|
| **Symbolic link** | yes | yes | yes | Developer Mode or administrator |
| **Junction** | no | yes | another local drive, not a network folder | none |
| **Hard link** | yes | no | no, same drive only | none |

- A **junction** is the easy choice for folders: it works without any setting. Deleting the junction leaves the real folder alone.
- A **hard link** is a second name for the same file. Editing one changes the other, and the file stays until every name is deleted.
- A **symbolic link** works for anything, anywhere, but Windows only lets you create one with **Developer Mode** on (Settings > System > For developers) or as administrator. link-here asks Windows for the no-administrator version, so with Developer Mode on it just works. Without it, link-here tells you exactly that, and suggests a junction or hard link instead.

link-here checks before it tries: hard links across drives or for folders, junctions to network folders, links on FAT32 or exFAT drives (no links possible) and a folder link placed inside its own target (a loop) are refused with the reason.

**It never replaces anything.** If the name is taken, the link is called `name (link)`, then `name (link 2)`, and so on, keeping the file extension.

## What it writes

- The right-click entries: four keys under `HKEY_CURRENT_USER\Software\Classes` (your user only, no administrator rights needed).
- `%LOCALAPPDATA%\link-here\picked.txt`: the path you picked, so the second right-click knows it.

`Remove-Right-Click-Menu.bat` (or `link-here.exe --uninstall`) removes both. Links you made stay.

## Limits

- **Not tried on real Windows yet.** The rules, names and the junction data are tested, and GitHub Actions builds it on Windows, but nobody has right-clicked it on a real PC. Please [open an issue](../../issues) with what happens.
- It makes absolute links (the full path of the target). Relative symbolic links are a [good first issue](docs/GOOD_FIRST_ISSUES.md).
- One item at a time: pick one file or folder, drop one link.
- It shows a small message after each step. There is no tray icon and nothing runs in the background.

## Command line

```
link-here.exe --install | --uninstall
link-here.exe --pick <file or folder>
link-here.exe --drop <folder>            asks which kind
link-here.exe --drop-symlink <folder>
link-here.exe --drop-junction <folder>
link-here.exe --drop-hardlink <folder>
```

## Build

```
dotnet test
dotnet publish src/LinkHere/LinkHere.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## Project layout

```
src/LinkHere.Core/   no Windows calls: which kinds are allowed and why, link names, error messages, junction data, menu keys
src/LinkHere/        the Windows app: CreateSymbolicLink, CreateHardLink, the junction reparse point, registry, messages
tests/               xUnit tests for Core
```

## License

MIT. See [LICENSE](LICENSE).
