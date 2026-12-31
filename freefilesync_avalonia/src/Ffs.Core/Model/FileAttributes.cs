// *****************************************************************************
// * Ported from FreeFileSync (C++) base/file_hierarchy.h                      *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   time_t -> long; uint64_t -> ulong; AFS::FingerPrint -> ulong (no alias
//   type in the C# AFS port). C++ "std::strong_ordering operator<=> = default"
//   -> readonly record struct equality (all-members value equality); ordering
//   is unused by the ported code (verified by grep), so CompareTo is omitted.
//   C++ default member initializers -> positional parameter defaults; C++
//   aggregate re-assignment ("= FileAttributes()") -> "default" / "with".

namespace Ffs.Core.Model
{
    public readonly record struct FileAttributes(long ModTime = 0, //number of seconds since Jan. 1st 1970 GMT
                                                 ulong FileSize = 0,
                                                 ulong FilePrint = 0, //optional
                                                 bool IsFollowedSymlink = false);
}