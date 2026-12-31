// *****************************************************************************
// * Ported from FreeFileSync (C++) base/structures.h                          *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   C++ "operator==(const DirectionByDiff&) const = default" (structural, all
//   fields value types) -> synthesized record equality; no custom Equals needed.

namespace Ffs.Core.Model
{
    public readonly record struct DirectionByDiff(
        SyncDirection LeftOnly = SyncDirection.None,
        SyncDirection RightOnly = SyncDirection.None,
        SyncDirection LeftNewer = SyncDirection.None,
        SyncDirection RightNewer = SyncDirection.None);
}