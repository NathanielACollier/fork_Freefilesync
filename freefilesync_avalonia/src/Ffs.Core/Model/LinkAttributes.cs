// *****************************************************************************
// * Ported from FreeFileSync (C++) base/file_hierarchy.h                      *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   time_t -> long; C++ default member initializer -> positional parameter
//   default. See FileAttributes.cs for the equality/ordering rationale.

namespace Ffs.Core.Model
{
    public readonly record struct LinkAttributes(long ModTime = 0); //number of seconds since Jan. 1st 1970 GMT
}