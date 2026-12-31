// *****************************************************************************
// * Ported from FreeFileSync (C++) base/cmp_filetime.h (TimeResult)          *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   C++ "enum class TimeResult" (default underlying int) -> plain enum (int);
//   member order preserved. Consumed by FileTimeComparison.CompareFileTime().

namespace Ffs.Core.Model
{
    public enum TimeResult
    {
        Equal,
        LeftNewer,
        RightNewer,
        LeftInvalid,
        RightInvalid
    }
}