// *****************************************************************************
// * Ported from FreeFileSync (C++) afs/abstract.h                            *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes: C++ nested "AbstractFileSystem::StreamAttributes" -> top-level
// readonly record struct; time_t -> long (epoch seconds); uint64_t -> ulong;
// FingerPrint ("using FingerPrint = uint64_t; AfsDevice-dependent persistent
// unique ID") -> ulong.

namespace Ffs.Afs.Abstract
{
    public readonly record struct StreamAttributes(
        long ModTime, //number of seconds since Jan. 1st 1970 GMT
        ulong FileSize,
        ulong FilePrint) //optional
    {
    }
}