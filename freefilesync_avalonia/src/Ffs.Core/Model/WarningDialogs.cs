// *****************************************************************************
// * Ported from FreeFileSync (C++) base/structures.h                          *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   C++ "operator==(...) const = default" (all fields bool) -> synthesized record
//   equality; no custom Equals needed.

namespace Ffs.Core.Model
{
    public readonly record struct WarningDialogs(
        bool WarnFolderNotExisting = true,
        bool WarnFoldersDifferInCase = true,
        bool WarnDependentFolderPair = true,
        bool WarnDependentBaseFolders = true,
        bool WarnSignificantDifference = true,
        bool WarnNotEnoughDiskSpace = true,
        bool WarnUnresolvedConflicts = true,
        bool WarnRecyclerMissing = true,
        bool WarnDirectoryLockFailed = true,
        bool WarnVersioningFolderPartOfSync = true);
}