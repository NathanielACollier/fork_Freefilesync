// *****************************************************************************
// * Ported from FreeFileSync (C++) base/structures.h                          *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   C++ "enum class CudAction { noChange, create, update, delete_ }"
//   -> PascalCase members; underlying type (int) + member order preserved.
//   C++ "delete_" (trailing underscore is a reserved-keyword workaround)
//   -> "Delete" (not a C# keyword).

namespace Ffs.Core.Model
{
    public enum CudAction
    {
        NoChange,
        Create,
        Update,
        Delete //"delete" is a reserved keyword :(
    }
}