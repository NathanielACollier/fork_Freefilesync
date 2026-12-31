// *****************************************************************************
// * Ported from FreeFileSync (C++) afs/abstract.h                            *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes: C++ nested "AbstractFileSystem::SymlinkInfo" -> top-level
// readonly record struct; time_t -> long (epoch seconds).

namespace Ffs.Afs.Abstract
{
    public readonly record struct SymlinkInfo(
        string ItemName,
        long ModTime)
    {
    }
}