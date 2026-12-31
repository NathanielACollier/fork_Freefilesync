// *****************************************************************************
// * Ported from FreeFileSync (C++) base/structures.h                          *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   C++ unscoped "enum CompareDirResult { DIR_EQUAL = FILE_EQUAL, ... }"
//   -> cross-enum constant references preserve the value mapping
//   (DirEqual = CompareFileResult.FileEqual); underlying type (int) + member
//   order preserved. Keep in sync with CompareFileResult (the /|\  \|/
//   three-enum invariant from structures.h).

namespace Ffs.Core.Model
{
    public enum CompareDirResult
    {
        DirEqual      = CompareFileResult.FileEqual,
        DirRenamed    = CompareFileResult.FileRenamed,
        DirLeftOnly   = CompareFileResult.FileLeftOnly,
        DirRightOnly  = CompareFileResult.FileRightOnly,
        DirConflict   = CompareFileResult.FileConflict
    }
}