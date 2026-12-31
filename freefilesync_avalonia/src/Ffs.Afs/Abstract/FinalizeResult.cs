// *****************************************************************************
// * Ported from FreeFileSync (C++) afs/abstract.h                            *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes: C++ nested "AbstractFileSystem::FinalizeResult" -> top-level
// readonly record struct; FingerPrint -> ulong; std::optional<zen::FileError>
// -> FileException? (a backend stores, rather than throws, a failure to set the
// modification time).

using Ffs.Afs.Errors;

namespace Ffs.Afs.Abstract
{
    public readonly record struct FinalizeResult(
        ulong FilePrint = 0, //optional
        FileException? ErrorModTime = null)
    {
    }
}