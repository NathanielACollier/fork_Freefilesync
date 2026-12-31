// *****************************************************************************
// * Ported from FreeFileSync (C++) base/structures.h                          *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   C++ "enum class UnitTime { none, today, thisMonth, thisYear, lastDays }"
//   -> PascalCase members; underlying type (int) + member order preserved
//   because enum values get serialized.

namespace Ffs.Core.Model
{
    public enum UnitTime
    {
        None,
        Today,
        ThisMonth,
        ThisYear,
        LastDays
    }
}