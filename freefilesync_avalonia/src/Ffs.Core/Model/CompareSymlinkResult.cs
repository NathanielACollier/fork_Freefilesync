// *****************************************************************************
// * Ported from FreeFileSync (C++) base/structures.h                          *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   C++ unscoped "enum CompareSymlinkResult { SYMLINK_EQUAL = FILE_EQUAL, ... }"
//   -> cross-enum constant references preserve the value mapping
//   (SymlinkEqual = CompareFileResult.FileEqual); underlying type (int) +
//   member order preserved. Keep in sync with CompareFileResult (the /|\  \|/
//   three-enum invariant from structures.h).

namespace Ffs.Core.Model
{
    public enum CompareSymlinkResult
    {
        SymlinkEqual             = CompareFileResult.FileEqual,
        SymlinkRenamed           = CompareFileResult.FileRenamed,
        SymlinkLeftOnly          = CompareFileResult.FileLeftOnly,
        SymlinkRightOnly         = CompareFileResult.FileRightOnly,
        SymlinkLeftNewer         = CompareFileResult.FileLeftNewer,
        SymlinkRightNewer        = CompareFileResult.FileRightNewer,
        SymlinkTimeInvalid       = CompareFileResult.FileTimeInvalid,
        SymlinkDifferentContent  = CompareFileResult.FileDifferentContent,
        SymlinkConflict          = CompareFileResult.FileConflict
    }
}