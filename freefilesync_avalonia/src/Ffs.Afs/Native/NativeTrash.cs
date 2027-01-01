// *****************************************************************************
// * Ported from FreeFileSync (C++) zen/recycler.cpp (zen::moveToRecycleBin on  *
// * gio g_file_trash) implementing the FreeDesktop trash spec in pure C#       *
// * (blueprint §6.5 option 1)                                                  *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0           *
// *****************************************************************************
//
// Port notes (C++ -> C#):
//   The C++ delegates to gio (g_file_trash), which locates the FreeDesktop trash
//   directory, writes the .trashinfo metadata file, and moves the item — as one
//   atomic, locale-aware operation. This port reproduces the observable behavior
//   with System.IO + the FreeDesktop trash spec (https://specifications.freedesktop.org/trash/latest/):
//     * trash root: $XDG_DATA_HOME/Trash, else $HOME/.local/share/Trash.
//     * files/ + info/ are created on demand; a setup failure maps to the C++
//       "Unable to find or create trash directory" case -> RecycleBinUnavailable.
//     * the .trashinfo file is written BEFORE the item is moved (spec ordering).
//     * Path= is percent-escaped (RFC 2396 unreserved + '/' preserved); every
//       other UTF-8 byte becomes %XX. DeletionDate= is local time,
//       yyyy-MM-dd'T'HH:mm:ss (the spec body is normative; the spec's example
//       "20040831T22:32:08" without dashes is a spec typo).
//     * the item is moved into files/ by type: file -> File.Move, folder ->
//       Directory.Move, symlink -> recreated at the destination (readlink target)
//       + the original link removed best-effort.
//   Type mappings: Zstring -> string; gio GError -> .NET exception (.Message as
//   details); bool trashUnavailable -> outcome-based classification (setup vs move).
//
//   Divergences from gio (pragmatic; full fidelity would need GIO/P/Invoke):
//     * Error classification: C++ inspects the G_IO_ERROR domain/code AND matches
//       gio's LOCALIZED message text (a large translated-string table) to decide
//       "trash unavailable" vs plain failure. This port classifies by OUTCOME:
//       trash-dir setup failure -> RecycleBinUnavailable; any other failure ->
//       FileException. The localized-message matching is not reproduced (gap).
//     * Name collisions: gio de-duplicates via O_EXCL-style unique naming.
//       File.Move/Directory.Move throw when the destination exists (gap).
//     * Atomicity: gio's trash is atomic; the symlink path here (create link +
//       unlink original) is not, and a failed move can leave an orphaned
//       .trashinfo behind (no cleanup) (gaps).
//     * Cross-device: the trash dir is normally on the home volume; moving an item
//       from another device is not a rename and is not handled (gap).
//     * Symlink mtime: the recreated link gets a fresh mtime (the C++ moves the
//       link itself, preserving it) (gap).

using System;
using System.Globalization;
using System.IO;
using System.Text;
using Ffs.Afs.Abstract;
using Ffs.Afs.Errors;

namespace Ffs.Afs.Native
{
    internal static class NativeTrash
    {
        //- C++: zen::moveToRecycleBin (zen/recycler.cpp:17) //throw FileError, RecycleBinUnavailable
        internal static void MoveToRecycleBin(string itemPath) //throw FileException, RecycleBinUnavailable
        {
            string filesDir = Path.Combine(GetTrashRoot(), "files");
            string infoDir = Path.Combine(GetTrashRoot(), "info");

            try
            {
                //C++: g_file_trash finds/creates the trash directory; failure => the "trash unavailable" case.
                //.NET's Directory.CreateDirectory creates missing parents + is idempotent when the dir exists.
                Directory.CreateDirectory(filesDir);
                Directory.CreateDirectory(infoDir);
            }
            catch (Exception e)
            {
                //C++: throw RecycleBinUnavailable("The recycle bin is not available for %x.", formatGlibError(...))
                throw new RecycleBinUnavailable("The recycle bin is not available for %x.".Replace("%x", FmtPath.Format(itemPath)),
                                                 e.Message);
            }

            string baseName = FilePath.GetItemName(itemPath);
            string destItem = Path.Combine(filesDir, baseName);
            string destInfo = Path.Combine(infoDir, baseName + ".trashinfo");

            try
            {
                //FreeDesktop trash spec: the .trashinfo metadata file is created BEFORE the item is moved.
                string deletionDate = DateTime.Now.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
                File.WriteAllText(destInfo,
                    "[Trash Info]\nPath=" + PercentEncode(itemPath) + "\nDeletionDate=" + deletionDate + "\n");

                //move the item into files/, dispatching on its type
                switch (NativeFileAccess.GetItemType(itemPath)) //throw FileException
                {
                    case ItemType.File:
                        File.Move(itemPath, destItem); //C++: rename()
                        break;

                    case ItemType.Folder:
                        Directory.Move(itemPath, destItem); //C++: rename()
                        break;

                    case ItemType.Symlink:
                        //GAP: .NET has no "move a symlink preserving its raw target" — the link is recreated at
                        //     the destination (with the target resolved to an absolute path) + the original removed.
                        SymlinkRawContent linkContent = NativeFileAccess.GetSymlinkRawContent(itemPath); //throw FileException
                        File.CreateSymbolicLink(destItem, linkContent.TargetPath); //C++: symlink()
                        try { NativeFileAccess.RemoveSymlinkPlain(itemPath); } //best-effort: unlink() the original
                        catch (FileException) { /*C++: logExtraError*/ }
                        break;
                }
            }
            catch (Exception e)
            {
                //C++: throw FileError("Unable to move %x to the recycle bin.", formatGlibError(...))
                throw new FileException("Unable to move %x to the recycle bin.".Replace("%x", FmtPath.Format(itemPath)),
                                        e.Message);
            }
        }

        //- C++: gio resolves the trash dir via the XDG base-dir spec -----------------------------
        private static string GetTrashRoot()
        {
            //C++: g_file_trash uses $XDG_DATA_HOME/Trash, defaulting to $HOME/.local/share/Trash.
            //GAP: the XDG base-dir spec requires XDG_DATA_HOME to be absolute (a relative value is ignored);
            //     this port uses it as-is (pragmatic).
            string? xdgDataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
            string dataHome = string.IsNullOrEmpty(xdgDataHome)
                ? Path.Combine(Environment.GetEnvironmentVariable("HOME") ?? string.Empty, ".local", "share")
                : xdgDataHome;
            return Path.Combine(dataHome, "Trash");
        }

        //- percent-escaping for the .trashinfo "Path=" (RFC 2396) --------------------------------
        private static string PercentEncode(string path)
        {
            //C++: gio percent-escapes the absolute path. The RFC 2396 unreserved set + '/' are preserved;
            //every other UTF-8 byte is escaped as %XX (so non-ASCII characters survive the round-trip).
            var sb = new StringBuilder();
            foreach (byte b in Encoding.UTF8.GetBytes(path))
            {
                if (b < 128 && IsUnreservedOrSeparator((char)b))
                    sb.Append((char)b);
                else
                    sb.Append('%').Append(b.ToString("X2", CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        private static bool IsUnreservedOrSeparator(char c)
        {
            //RFC 2396 unreserved: ALPHA / DIGIT / mark("-" "_" "." "+" "!" "~" "*" "'" "(" ")"),
            //plus the path separator '/' (kept so "Path=" stays human-readable).
            return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')
                || c == '-' || c == '_' || c == '.' || c == '+' || c == '!' || c == '~'
                || c == '*' || c == '\'' || c == '(' || c == ')' || c == '/';
        }
    }
}