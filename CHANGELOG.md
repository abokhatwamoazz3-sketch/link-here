# Changelog

## 0.1.0 (first release)

- Right-click "Pick as link source" on files and folders, and "Drop link here" (symbolic link, junction, hard link) on folders and folder backgrounds, for the current user only.
- Checks before creating: hard links only for files on the same drive, junctions only for local folders, no links on FAT/exFAT, no folder link inside its own target.
- Symbolic links ask Windows for the unprivileged mode (works with Developer Mode); a clear explanation when Windows refuses.
- Never replaces anything: "name (link)", "name (link 2)".
- `--install`, `--uninstall`, and the two .bat files.
