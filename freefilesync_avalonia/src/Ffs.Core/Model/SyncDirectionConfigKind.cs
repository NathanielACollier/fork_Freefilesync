// *****************************************************************************
// * Ported from FreeFileSync (C++) base/structures.h                          *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   C++ SyncDirectionConfig holds a std::variant<DirectionByDiff, DirectionByChange>.
//   C# has no union type, so the active alternative is represented by this
//   discriminator enum plus payload fields on SyncDirectionConfig. ByDiff = 0
//   matches the std::variant first-alternative (the default-constructed value).

namespace Ffs.Core.Model
{
    public enum SyncDirectionConfigKind
    {
        ByDiff = 0, //std::variant<DirectionByDiff, DirectionByChange> first alternative (default)
        ByChange = 1,
    }
}