// *****************************************************************************
// * Ported from FreeFileSync (C++) afs/abstract.h                            *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes: C++ nested "AbstractFileSystem::FileCopyResult" -> top-level
// readonly record struct; uint64_t/time_t -> ulong/long; FingerPrint -> ulong;
// std::optional<zen::FileError> -> FileException? (C++ field defaults preserved).

using Ffs.Afs.Errors;

namespace Ffs.Afs.Abstract
{
    public readonly record struct FileCopyResult(
        ulong FileSize = 0,
        long ModTime = 0, //number of seconds since Jan. 1st 1970 GMT
        ulong SourceFilePrint = 0, //optional
        ulong TargetFilePrint = 0, //
        FileException? ErrorModTime = null) //failure to set modification time
    {
    }
}