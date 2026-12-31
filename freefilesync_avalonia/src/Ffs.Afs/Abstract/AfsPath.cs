// *****************************************************************************
// * Ported from FreeFileSync (C++) afs/abstract.h + afs/abstract.cpp         *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   AfsPath //= path relative to the file system root folder
//   Zstring value               -> string Value
//   explicit AfsPath(Zstring)   -> primary constructor; the C++ debug-only
//       assert(zen::isValidRelPath(value)) is SKIPPED (validation arrives with
//       the path-tools port, §4.1) — sanitizeDeviceRelativePath() below
//       guarantees validity by construction.
//   AfsPath() {}                -> NOTE: C++ default-constructs to "" (empty);
//       C# default(AfsPath).Value is null. Construct explicitly: new AfsPath("").
//   std::strong_ordering <=>    -> CompareTo (ordinal) + relational operators
//   sanitizeDeviceRelativePath()-> SanitizeDeviceRelativePath (static method)

using System;

namespace Ffs.Afs.Abstract
{
    //= path relative to the file system root folder (no leading/traling separator)
    public readonly record struct AfsPath(string Value) : IComparable<AfsPath>
    {
        //C++: std::strong_ordering operator<=>(const AfsPath&) const = default;
        //C++ Zstring comparison is memcmp-based (UTF-8 byte order on Linux); C#
        //string.CompareOrdinal compares UTF-16 code units — they differ only for
        //astral-plane characters (noted caveat, blueprint §4).
        public int CompareTo(AfsPath other) => string.CompareOrdinal(Value, other.Value);

        public static bool operator <(AfsPath lhs, AfsPath rhs) => lhs.CompareTo(rhs) < 0;
        public static bool operator >(AfsPath lhs, AfsPath rhs) => lhs.CompareTo(rhs) > 0;
        public static bool operator <=(AfsPath lhs, AfsPath rhs) => lhs.CompareTo(rhs) <= 0;
        public static bool operator >=(AfsPath lhs, AfsPath rhs) => lhs.CompareTo(rhs) >= 0;

        public static AfsPath SanitizeDeviceRelativePath(string relPath)
        {
            //C++ (abstract.cpp:19): FILE_NAME_SEPARATOR is '/' on all platforms, so the
            //'/'->SEP branch is a no-op; the '\'->SEP branch + the trim remain:
            relPath = relPath.Replace('\\', '/');
            relPath = relPath.Trim([FilePath.FileNameSeparator]); //trim(relPath, TrimSide::both, c == FILE_NAME_SEPARATOR)
            return new AfsPath(relPath);
        }
    }
}