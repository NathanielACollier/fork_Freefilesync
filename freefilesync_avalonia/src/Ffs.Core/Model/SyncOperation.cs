// *****************************************************************************
// * Ported from FreeFileSync (C++) base/structures.h                          *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   C++ unscoped "enum SyncOperation { SO_CREATE_LEFT, ... SO_UNRESOLVED_CONFLICT }"
//   -> PascalCase (SO_CREATE_LEFT -> SoCreateLeft); underlying type (int) +
//   member order preserved because enum values get serialized. Blank-line
//   grouping + per-member comments kept verbatim from the C++ original.

namespace Ffs.Core.Model
{
    public enum SyncOperation
    {
        SoCreateLeft,
        SoCreateRight,
        SoDeleteLeft,
        SoDeleteRight,

        SoOverwriteLeft,
        SoOverwriteRight,

        SoMoveLeftFrom, //SO_DELETE_LEFT - optimization!
        SoMoveLeftTo,   //SO_CREATE_LEFT

        SoMoveRightFrom, //SO_DELETE_RIGHT - optimization!
        SoMoveRightTo,   //SO_CREATE_RIGHT

        SoRenameLeft,  //items are otherwise equal
        SoRenameRight, //

        SoDoNothing, //nothing will be synced: both sides differ
        SoEqual,      //nothing will be synced: both sides are equal
        SoUnresolvedConflict
    }
}