// *****************************************************************************
// * Ported from FreeFileSync (C++) base/structures.h                          *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   Zstring/std::string -> string; default-constructed (empty) postSyncCommand/
//   altLogFolderPathPhrase/emailNotifyAddress -> "". std::chrono::seconds ->
//   TimeSpan. size_t -> nint.
//   C++ std::map<AfsDevice, size_t> deviceParallelOps -> Dictionary<IAbstractFileSystem, nint>.
//   DEVIATION: C++ std::map is ordered + uses compareDevice (value-like key equality);
//   C# Dictionary uses the key's default (reference) equality. SortedDictionary +
//   AbstractFileSystem.CompareDevice is the documented upgrade path.
//   Property initializers require an explicit parameterless ctor (CS8983) and run
//   inside it.
//   C++ "operator==(...) const = default" -> custom Equals (the Dictionary/List are
//   compared by value); GetHashCode mirrors that (order-independent hash for the
//   dictionary). The C++ has no hash - this is a C# necessity for the record struct.

using System;
using System.Collections.Generic;
using System.Linq;
using Ffs.Afs.Abstract;

namespace Ffs.Core.Model
{
    public readonly record struct MainConfiguration
    {
        public CompConfig CmpCfg { get; init; } = new();       //global compare settings:         may be overwritten by folder pair settings
        public SyncConfig SyncCfg { get; init; } = new();      //global synchronisation settings: may be overwritten by folder pair settings
        public FilterConfig GlobalFilter { get; init; } = new(); //global filter settings:          combined with folder pair settings

        public LocalPairConfig FirstPair { get; init; } = new(); //there needs to be at least one pair!
        public List<LocalPairConfig> AdditionalPairs { get; init; } = new();

        public Dictionary<IAbstractFileSystem, nint> DeviceParallelOps { get; init; } = new(); //should only include devices with >= 2  parallel ops

        public bool IgnoreErrors { get; init; } = false; //true: errors will still be logged
        public nint AutoRetryCount { get; init; } = 0;
        public TimeSpan AutoRetryDelay { get; init; } = TimeSpan.FromSeconds(5);

        public string PostSyncCommand { get; init; } = ""; //user-defined command line
        public PostSyncCondition PostSyncCondition { get; init; } = PostSyncCondition.Completion;

        public string AltLogFolderPathPhrase { get; init; } = ""; //fill to use different log file folder (other than the default %appdata%\FreeFileSync\Logs)

        public string EmailNotifyAddress { get; init; } = ""; //optional
        public ResultsNotification EmailNotifyCondition { get; init; } = ResultsNotification.Always;

        public MainConfiguration() { } //CS8983: property initializers run inside this ctor

        public bool Equals(MainConfiguration other) =>
            CmpCfg.Equals(other.CmpCfg) &&
            SyncCfg.Equals(other.SyncCfg) &&
            GlobalFilter == other.GlobalFilter &&
            FirstPair == other.FirstPair &&
            AdditionalPairs.SequenceEqual(other.AdditionalPairs) &&
            DeviceParallelOps.Count == other.DeviceParallelOps.Count &&
            DeviceParallelOps.All(kv => other.DeviceParallelOps.TryGetValue(kv.Key, out nint ops) && ops == kv.Value) &&
            IgnoreErrors == other.IgnoreErrors &&
            AutoRetryCount == other.AutoRetryCount &&
            AutoRetryDelay == other.AutoRetryDelay &&
            PostSyncCommand == other.PostSyncCommand &&
            PostSyncCondition == other.PostSyncCondition &&
            AltLogFolderPathPhrase == other.AltLogFolderPathPhrase &&
            EmailNotifyAddress == other.EmailNotifyAddress &&
            EmailNotifyCondition == other.EmailNotifyCondition;

        public override int GetHashCode()
        {
            var hash = HashCode.Combine(CmpCfg, SyncCfg, GlobalFilter, FirstPair);
            foreach (LocalPairConfig lpc in AdditionalPairs)
                hash = HashCode.Combine(hash, lpc);
            int deviceHash = 0; //order-independent (commutative) hash for the dictionary
            foreach (KeyValuePair<IAbstractFileSystem, nint> kv in DeviceParallelOps)
                deviceHash ^= HashCode.Combine(kv.Key, kv.Value);
            hash = HashCode.Combine(hash, deviceHash, IgnoreErrors, AutoRetryCount, AutoRetryDelay, PostSyncCommand, PostSyncCondition);
            return HashCode.Combine(hash, AltLogFolderPathPhrase, EmailNotifyAddress, EmailNotifyCondition);
        }
    }
}