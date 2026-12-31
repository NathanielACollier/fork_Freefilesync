// *****************************************************************************
// * Ported from FreeFileSync (C++) base/cmp_filetime.h (sameFileTime,        *
// * compareFileTime, oneYearFromNow)                                          *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   time_t -> long; std::vector<unsigned int> -> IReadOnlyList<uint> (matches
//   BaseFolderPair.GetIgnoredTimeShift()); "/*unsigned*/ int tolerance" -> uint
//   (the C++ comment flags the unsigned intent, and assert(tolerance >= 0)
//   holds by construction); std::swap -> tuple swap;
//   std::numeric_limits<time_t>::max() -> long.MaxValue; oneYearFromNow
//   (inline const, init at startup) -> static readonly (init once at first
//   access - "needn't be too precise").

using System;
using System.Collections.Generic;

namespace Ffs.Core.Model
{
    //C++: free functions in namespace fff (base/cmp_filetime.h)
    public static class FileTimeComparison
    {
        //C++: inline const time_t oneYearFromNow = std::time(nullptr) + 365 * 24 * 3600;
        //number of seconds since Jan 1st 1970 + 1 year (needn't be too precise)
        public static readonly long OneYearFromNow = DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 365 * 24 * 3600;


        //C++: sameFileTime()
        public static bool SameFileTime(long lhs, long rhs, uint tolerance, IReadOnlyList<uint> ignoreTimeShiftMinutes)
        {
            //C++: assert(tolerance >= 0); //uint by construction

            if (lhs < rhs)
                (lhs, rhs) = (rhs, lhs); //std::swap

            if (rhs > long.MaxValue - tolerance) //protect against overflow!
                return true;

            if (lhs <= rhs + tolerance)
                return true;

            foreach (uint minutes in ignoreTimeShiftMinutes)
            {
                //C++: assert(minutes > 0);
                int shiftSec = (int)minutes * 60;

                long low = rhs;
                long high = lhs;

                if (low <= long.MaxValue - shiftSec) //protect against overflow!
                    low += shiftSec;
                else
                    high -= shiftSec;

                if (high < low)
                    (high, low) = (low, high); //std::swap

                if (low > long.MaxValue - tolerance) //protect against overflow!
                    return true;

                if (high <= low + tolerance)
                    return true;
            }

            return false;
        }


        //C++: compareFileTime()
        public static TimeResult CompareFileTime(long lhs, long rhs, uint tolerance, IReadOnlyList<uint> ignoreTimeShiftMinutes)
        {
            //C++: assert(oneYearFromNow != 0);
            if (SameFileTime(lhs, rhs, tolerance, ignoreTimeShiftMinutes)) //last write time may differ by up to 2 seconds (NTFS vs FAT32)
                return TimeResult.Equal;

            //check for erroneous dates
            if (lhs < 0 || lhs > OneYearFromNow) //earlier than Jan 1st 1970 or more than one year in future
                return TimeResult.LeftInvalid;

            if (rhs < 0 || rhs > OneYearFromNow)
                return TimeResult.RightInvalid;

            //regular time comparison
            if (lhs < rhs)
                return TimeResult.RightNewer;
            else
                return TimeResult.LeftNewer;
        }
    }
}