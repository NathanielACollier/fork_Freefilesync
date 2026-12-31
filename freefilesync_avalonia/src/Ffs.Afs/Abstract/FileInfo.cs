// *****************************************************************************
// * Ported from FreeFileSync (C++) afs/abstract.h                            *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes: C++ nested "AbstractFileSystem::FileInfo" -> top-level readonly
// record struct; uint64_t -> ulong; time_t -> long (epoch seconds); FingerPrint
// -> ulong. NOTE: collides with System.IO.FileInfo — only a concern in files
// that use both namespaces unqualified (resolve with an alias).

namespace Ffs.Afs.Abstract
{
    public readonly record struct FileInfo(
        string ItemName,
        ulong FileSize, //unit: bytes!
        long ModTime, //number of seconds since Jan. 1st 1970 GMT
        ulong FilePrint, //optional; persistent + unique (relative to device) or 0!
        bool IsFollowedSymlink)
    {
    }
}