// *****************************************************************************
// * Ported from FreeFileSync (C++) base/file_hierarchy.h                      *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   C++ "enum class SelectSide { left, right }" -> PascalCase members;
//   underlying type (int) preserved because enum values get serialized.
//   The C++ "selectParam<side>(lhs, rhs)" template + "getOtherSide<side>"
//   constexpr -> runtime enum parameters with ternary/if-else (no ref magic;
//   see FileHierarchy.cs for the mutation sites).

namespace Ffs.Core.Model
{
    public enum SelectSide
    {
        Left,
        Right
    }

    public static class SelectSideExtensions
    {
        //C++: template <SelectSide side> constexpr SelectSide getOtherSide = ...
        public static SelectSide GetOtherSide(this SelectSide side) =>
            side == SelectSide.Left ? SelectSide.Right : SelectSide.Left;
    }
}