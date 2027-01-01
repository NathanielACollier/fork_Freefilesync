// *****************************************************************************
// * Ported from FreeFileSync (C++) zen/symlink_target.h                      *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes (C++ -> C#): C++ "struct SymlinkRawContent { Zstring targetPath; }"
// -> readonly record struct; Zstring -> string. The raw (unresolved) target of a
// symbolic link, exactly as stored on disk (readlink semantics).

namespace Ffs.Afs.Native
{
    public readonly record struct SymlinkRawContent(string TargetPath)
    {
    }
}