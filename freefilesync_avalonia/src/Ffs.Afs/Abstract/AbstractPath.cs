// *****************************************************************************
// * Ported from FreeFileSync (C++) afs/abstract.h                            *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   AbstractPath (device + device-relative path)
//   AfsDevice afsDevice         -> IAbstractFileSystem Device (reference)
//   AfsPath afsPath              -> AfsPath Path
//   operator<=> (tie of device, path) -> CompareTo: CompareDevice, then Path
//   operator==                    -> NOTE DIVERGENCE: C++ compares devices with
//       compareDevice (value-like equivalence); the synthesized record equality
//       uses reference equality for Device. Use CompareTo/CompareDevice for
//       value semantics. (No ported call site relies on == device equality yet.)

using System;

namespace Ffs.Afs.Abstract
{
    //THREAD-SAFETY: like an int!
    public readonly record struct AbstractPath(IAbstractFileSystem Device, AfsPath Path) : IComparable<AbstractPath>
    {
        //C++: std::weak_ordering operator<=> -> std::tie(afsDevice, afsPath) <=> ...
        public int CompareTo(AbstractPath other)
        {
            int cmp = AbstractFileSystem.CompareDevice(Device, other.Device);
            return cmp != 0 ? cmp : Path.CompareTo(other.Path);
        }

        public static bool operator <(AbstractPath lhs, AbstractPath rhs) => lhs.CompareTo(rhs) < 0;
        public static bool operator >(AbstractPath lhs, AbstractPath rhs) => lhs.CompareTo(rhs) > 0;
        public static bool operator <=(AbstractPath lhs, AbstractPath rhs) => lhs.CompareTo(rhs) <= 0;
        public static bool operator >=(AbstractPath lhs, AbstractPath rhs) => lhs.CompareTo(rhs) >= 0;
    }
}