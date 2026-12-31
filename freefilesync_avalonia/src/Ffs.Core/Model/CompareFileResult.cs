// *****************************************************************************
// * Ported from FreeFileSync (C++) base/structures.h                          *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   C++ unscoped "enum CompareFileResult { FILE_EQUAL, ... FILE_CONFLICT }"
//   -> PascalCase (FILE_EQUAL -> FileEqual); underlying type (int) + member
//   order preserved because enum values get serialized.
//   Per-member comments kept verbatim from the C++ original (including the
//   "dirction" typo) for oracle traceability.
//   NOTE: structures.h warns "attention make sure these /|\  \|/ three enums
//   match!!!" - CompareFileResult / CompareDirResult / CompareSymlinkResult
//   stay interlinked via cross-enum constant references.

namespace Ffs.Core.Model
{
    public enum CompareFileResult
    {
        FileEqual,
        FileRenamed, //both sides equal, except for different file name
        FileLeftOnly,
        FileRightOnly,
        FileLeftNewer,   //
        FileRightNewer,  //CompareVariant::timeSize only!
        FileTimeInvalid, //  -> sync dirction can be determined (if leftNewer/rightNewer agree), unlike with FILE_CONFLICT
        FileDifferentContent, //CompareVariant::content, CompareVariant::size only!
        FileConflict
    }
}