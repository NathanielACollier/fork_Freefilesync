// *****************************************************************************
// * Ported from FreeFileSync (C++) base/structures.h                          *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   C++ nested "struct Changes { ... } left, right;" -> nested Changes record
//   struct + Left/Right init properties. A nested type cannot be a primary-ctor
//   parameter (CS0246), so DirectionByChange uses property-init style.
//   C++ "operator==(...) const = default" (all fields value types) -> synthesized
//   record equality; no custom Equals needed.

namespace Ffs.Core.Model
{
    public readonly record struct DirectionByChange //=> requires sync.ffs_db
    {
        public readonly record struct Changes(
            SyncDirection Create = SyncDirection.None,
            SyncDirection Update = SyncDirection.None,
            SyncDirection Delete = SyncDirection.None); //"delete" is a reserved keyword :(

        public Changes Left { get; init; }
        public Changes Right { get; init; }
    }
}