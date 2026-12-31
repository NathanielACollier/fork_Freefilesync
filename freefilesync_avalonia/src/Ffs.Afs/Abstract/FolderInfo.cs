// *****************************************************************************
// * Ported from FreeFileSync (C++) afs/abstract.h                            *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes: C++ nested "AbstractFileSystem::FolderInfo" -> top-level readonly
// record struct.

namespace Ffs.Afs.Abstract
{
    public readonly record struct FolderInfo(
        string ItemName,
        bool IsFollowedSymlink)
    {
    }
}