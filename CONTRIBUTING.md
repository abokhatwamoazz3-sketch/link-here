# Contributing to link-here

The goal: **make the right kind of link in two right-clicks, explain every refusal, and never replace a file.**

- Rules go in `LinkHere.Core` (no Windows calls) with a test: `LinkRules` (what is allowed, with a reason a person understands), `LinkNames` (never overwrite), `Errors` (Win32 codes to plain words), `JunctionData` (the reparse buffer), `ShellMenu` (registry keys).
- `src/LinkHere` holds only the Windows calls and the messages.
- The program writes only the menu keys under `HKCU\Software\Classes` and `%LOCALAPPDATA%\link-here\picked.txt`. Anything new it writes must also be removed by `--uninstall`.
- It never deletes or replaces user files. The only thing it ever removes is an empty folder it just made for a junction that failed.

Before a pull request:

```
dotnet test
dotnet build -c Release
```

Say whether you tried it on real Windows, which build, and whether Developer Mode was on.
