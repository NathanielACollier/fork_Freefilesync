// *****************************************************************************
// * Ported from FreeFileSync (C++) base/structures.h                          *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   std::vector<unsigned int> -> List<uint>. C++ "operator==(...) const = default"
//   is structural, but a C# List uses reference equality inside synthesized record
//   equality, so custom Equals / GetHashCode compare the list by value
//   (SequenceEqual / element-wise hash) to restore the C++ structural semantics.
//   Property initializers require an explicit parameterless ctor (CS8983); the
//   initializers run inside it.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Ffs.Core.Model
{
    public readonly record struct CompConfig
    {
        public CompareVariant CompareVar { get; init; } = CompareVariant.TimeSize;
        public SymLinkHandling HandleSymlinks { get; init; } = SymLinkHandling.Exclude;
        public List<uint> IgnoreTimeShiftMinutes { get; init; } = new(); //treat modification times with these offsets as equal

        public CompConfig() { } //CS8983: property initializers run inside this ctor

        public bool Equals(CompConfig other) =>
            CompareVar == other.CompareVar &&
            HandleSymlinks == other.HandleSymlinks &&
            IgnoreTimeShiftMinutes.SequenceEqual(other.IgnoreTimeShiftMinutes);

        public override int GetHashCode()
        {
            var hash = HashCode.Combine(CompareVar, HandleSymlinks);
            foreach (uint minutes in IgnoreTimeShiftMinutes)
                hash = HashCode.Combine(hash, minutes);
            return hash;
        }
    }
}