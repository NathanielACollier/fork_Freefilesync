// *****************************************************************************
// * Ported from FreeFileSync (C++) base/structures.h                          *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   Zstring -> string; default-constructed (empty) versioningFolderPhrase -> "".
//   directionCfg's C++ default getDefaultSyncCfg(SyncVariant::twoWay) is a method
//   call (not a compile-time constant), so SyncConfig uses property-init style
//   rather than a positional record struct; property initializers require an
//   explicit parameterless ctor (CS8983) and run inside it.
//   C++ free operator== -> custom Equals: the numeric versioning fields are
//   compared only when versioningStyle != replace, so the synthesized record
//   equality (which compares every field) is not used; GetHashCode mirrors that
//   condition so equal instances hash equally (the C++ has no hash - this is a
//   C# necessity for the record struct). Per-line comments kept verbatim,
//   including the C++ enum spellings.
//   Section comments ("sync direction settings", ...) kept as standalone lines.
//   effectivelyEqual(SyncConfig) is a separate, NOT identical function and lives
//   in Structures (not here).

using System;

namespace Ffs.Core.Model
{
    public readonly record struct SyncConfig
    {
        //sync direction settings
        public SyncDirectionConfig DirectionCfg { get; init; } = Structures.GetDefaultSyncCfg(SyncVariant.TwoWay);

        public DeletionVariant DeletionVariant { get; init; } = DeletionVariant.Recycler; //use Recycle Bin, delete permanently or move to user-defined location

        //versioning options
        public string VersioningFolderPhrase { get; init; } = "";

        public VersioningStyle VersioningStyle { get; init; } = VersioningStyle.Replace;

        //limit number of versions per file: (if versioningStyle != replace)
        public int VersionMaxAgeDays { get; init; } = 0; //<= 0 := no limit
        public int VersionCountMin { get; init; } = 0; //only used if versionMaxAgeDays > 0 => < versionCountMax (if versionCountMax > 0)
        public int VersionCountMax { get; init; } = 0; //<= 0 := no limit

        public SyncConfig() { } //CS8983: property initializers run inside this ctor

        public bool Equals(SyncConfig other) =>
            DirectionCfg.Equals(other.DirectionCfg) &&
            DeletionVariant == other.DeletionVariant &&      //!= DeletionVariant::versioning => still consider versioningFolderPhrase: e.g. user temporarily
            VersioningFolderPhrase == other.VersioningFolderPhrase && //switched to "permanent" deletion and accidentally saved cfg => versioning folder can be restored
            VersioningStyle == other.VersioningStyle &&
            (VersioningStyle == VersioningStyle.Replace ||
             (
                 VersionMaxAgeDays == other.VersionMaxAgeDays &&
                 (VersionMaxAgeDays <= 0 ||
                  VersionCountMin == other.VersionCountMin)  &&
                 VersionCountMax == other.VersionCountMax
             ));
        //adapt effectivelyEqual() on changes, too!

        public override int GetHashCode()
        {
            var hash = HashCode.Combine(DirectionCfg, DeletionVariant, VersioningFolderPhrase, VersioningStyle);
            if (VersioningStyle != VersioningStyle.Replace)
                hash = HashCode.Combine(hash, VersionMaxAgeDays, VersionCountMin, VersionCountMax);
            return hash;
        }
    }
}