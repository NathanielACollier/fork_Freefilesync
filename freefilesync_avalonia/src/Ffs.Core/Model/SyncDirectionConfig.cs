// *****************************************************************************
// * Ported from FreeFileSync (C++) base/structures.h                          *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   C++ "std::variant<DirectionByDiff, DirectionByChange> dirs" -> discriminator
//   (Kind) + payload fields (Diff / Change). C++ "operator==(...) const = default"
//   on a variant compares the active alternative only, so custom Equals /
//   GetHashCode compare Kind + the active alternative (strict std::variant
//   semantics); the inactive payload is ignored.

using System;

namespace Ffs.Core.Model
{
    public readonly record struct SyncDirectionConfig
    {
        public SyncDirectionConfigKind Kind { get; init; }
        public DirectionByDiff Diff { get; init; }
        public DirectionByChange Change { get; init; }

        public bool Equals(SyncDirectionConfig other) =>
            Kind == other.Kind &&
            (Kind == SyncDirectionConfigKind.ByDiff
                ? Diff.Equals(other.Diff)
                : Change.Equals(other.Change));

        public override int GetHashCode() =>
            Kind == SyncDirectionConfigKind.ByDiff
                ? HashCode.Combine(Kind, Diff)
                : HashCode.Combine(Kind, Change);
    }
}