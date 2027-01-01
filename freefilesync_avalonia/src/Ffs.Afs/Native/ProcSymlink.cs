// *****************************************************************************
// * Ported from FreeFileSync (C++) zen/file_access.h                          *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes (C++ -> C#): C++ "enum class ProcSymlink { asLink, follow }"
// -> PascalCase members; the underlying order is preserved (asLink = 0,
// follow = 1). Controls whether a symlink-aware operation acts on the link
// itself (lstat/lchown/utimensat with AT_SYMLINK_NOFOLLOW) or on its target.

namespace Ffs.Afs.Native
{
    public enum ProcSymlink
    {
        AsLink, //operate on the symbolic link itself
        Follow, //operate on the symbolic link's target
    }
}