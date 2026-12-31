// *****************************************************************************
// * Ported from FreeFileSync (C++) base/structures.h                          *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   Zstring -> string; unsigned int -> uint; uint64_t -> ulong.
//   CAVEAT: the faithful member name "TimeSpan" (C++ timeSpan) shadows
//   System.TimeSpan within this type; FilterConfig does not use System.TimeSpan,
//   so this is benign, but flagged for review.
//   C++ "operator==(...) const = default" (all fields value types / strings) ->
//   synthesized record equality (string fields compare by value).

namespace Ffs.Core.Model
{
    public readonly record struct FilterConfig(
        /* Semantics of PathFilter:
            1. using it creates a NEW folder hierarchy! -> must be considered by <Two way> variant! (fortunately it turns out, doing nothing already has perfect semantics :)
            2. it applies equally to both sides => it always matches either both sides or none! => can be used while traversing a single folder!    */
        string IncludeFilter = "*",
        string ExcludeFilter = "",

        /* Semantics of SoftFilter:
            1. It potentially may match only one side => it MUST NOT be applied while traversing a single folder to avoid mismatches
            2. => it is applied after traversing and just marks rows, (NO deletions after comparison are allowed)
            3. => equivalent to a user temporarily (de-)selecting rows -> not relevant for <Two way> variant! ;)    */
        uint TimeSpan = 0,
        UnitTime UnitTimeSpan = UnitTime.None,

        ulong SizeMin = 0,
        UnitSize UnitSizeMin = UnitSize.None,

        ulong SizeMax = 0,
        UnitSize UnitSizeMax = UnitSize.None);
}