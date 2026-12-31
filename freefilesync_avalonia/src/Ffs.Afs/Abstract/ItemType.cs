// *****************************************************************************
// * Ported from FreeFileSync (C++) afs/abstract.h                            *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes: C++ "enum class ItemType : unsigned char { file, folder, symlink }"
// -> PascalCase members; the underlying type (byte) and member order are stable
// because the values get serialized. (C++ lowercase members -> C# PascalCase.)

namespace Ffs.Afs.Abstract
{
    public enum ItemType : byte
    {
        File,
        Folder,
        Symlink,
    }
}