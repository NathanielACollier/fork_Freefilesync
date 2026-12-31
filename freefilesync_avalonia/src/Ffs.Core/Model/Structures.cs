// *****************************************************************************
// * Ported from FreeFileSync (C++) base/structures.h + base/structures.cpp    *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   Free functions declared in base/structures.h + defined in base/structures.cpp.
//   Type mappings: Zstring/std::string -> string; size_t -> nint; uint64_t ->
//   ulong; time_t -> long; std::optional<T> -> T?; i18n _() -> literal English
//   + TODO (Phase 5).
//   "assert(false); return ..." fallbacks -> switch-expression discard arms
//   ("" / "Error"): C# cannot prove enum exhaustiveness (CS8524), so the
//   discard arm is required and is reachable for undefined enum values. Per-line
//   comments (incl. the "*.cvs" typo) kept verbatim for oracle traceability.
//   getDefaultSyncCfg's unreachable arm throws InvalidOperationException; the
//   C++ std::logic_error uses __FILE__/__LINE__/numberTo, unavailable in C#.
//   resolveUnits is stubbed; its private "resolve" helpers are omitted (they
//   need the unported local-time resolver chain, zen/time.h). The Zstring
//   get/setDeviceParallelOps overloads are stubbed pending createAbstractPath
//   (§4.1) + backends (Phase 4/7); the AfsDevice overloads are ported for real.

using System;
using System.Collections.Generic;
using Ffs.Afs.Abstract;

namespace Ffs.Core.Model
{
    public static class Structures
    {
        public static string GetSymbol(CompareFileResult cmpRes) => cmpRes switch
        {
            CompareFileResult.FileEqual => "'=", //added quotation mark to avoid error in Excel cell when exporting to *.cvs
            CompareFileResult.FileRenamed => "renamed",
            CompareFileResult.FileLeftOnly => "only <-",
            CompareFileResult.FileRightOnly => "only ->",
            CompareFileResult.FileLeftNewer => "newer <-",
            CompareFileResult.FileRightNewer => "newer ->",
            CompareFileResult.FileDifferentContent => "!=",
            CompareFileResult.FileTimeInvalid or CompareFileResult.FileConflict => "conflict",
            _ => ""
        };

        //method used for exporting .csv file only!
        public static string GetSymbol(SyncOperation op) => op switch
        {
            SyncOperation.SoCreateLeft => "create <-",
            SyncOperation.SoCreateRight => "create ->",
            SyncOperation.SoDeleteLeft => "delete <-",
            SyncOperation.SoDeleteRight => "delete ->",
            SyncOperation.SoMoveLeftFrom => "move from <-",
            SyncOperation.SoMoveLeftTo => "move to <-",
            SyncOperation.SoMoveRightFrom => "move from ->",
            SyncOperation.SoMoveRightTo => "move to ->",
            SyncOperation.SoOverwriteLeft => "update <-",
            SyncOperation.SoOverwriteRight => "update ->",
            SyncOperation.SoRenameLeft => "rename <-",
            SyncOperation.SoRenameRight => "rename ->",
            SyncOperation.SoDoNothing => " -",
            SyncOperation.SoEqual => "'=", //added quotation mark to avoid error in Excel cell when exporting to *.cvs
            SyncOperation.SoUnresolvedConflict => "conflict", //portable Unicode symbol: ⚡
            _ => ""
        };

        public static bool EffectivelyEqual(SyncDirectionConfig lhs, SyncDirectionConfig rhs) => lhs == rhs; //no change in behavior

        public static SyncVariant GetSyncVariant(SyncDirectionConfig cfg)
        {
            if (cfg.Kind == SyncDirectionConfigKind.ByDiff)
            {
                if (cfg.Diff == GetMirrorDirSet())
                    return SyncVariant.Mirror;
                if (cfg.Diff == GetDiffDirDefault(GetUpdateDirSet())) //poor man's "update", still deserves name on GUI
                    return SyncVariant.Update;
            }
            else
            {
                if (cfg.Change == GetTwoWayDirSet())
                    return SyncVariant.TwoWay;
                if (cfg.Change == GetChangesDirDefault(GetMirrorDirSet())) //equivalent: "mirror" defined in terms of "changes"
                    return SyncVariant.Mirror;
                if (cfg.Change == GetUpdateDirSet())
                    return SyncVariant.Update;
            }
            return SyncVariant.Custom;
        }

        public static SyncDirectionConfig GetDefaultSyncCfg(SyncVariant syncVar) => syncVar switch
        {
            SyncVariant.TwoWay => new SyncDirectionConfig { Kind = SyncDirectionConfigKind.ByChange, Change = GetTwoWayDirSet() },
            SyncVariant.Mirror => new SyncDirectionConfig { Kind = SyncDirectionConfigKind.ByDiff, Diff = GetMirrorDirSet() },
            SyncVariant.Update => new SyncDirectionConfig { Kind = SyncDirectionConfigKind.ByChange, Change = GetUpdateDirSet() },
            SyncVariant.Custom => new SyncDirectionConfig { Kind = SyncDirectionConfigKind.ByDiff, Diff = GetDiffDirDefault(GetTwoWayDirSet()) },
            //C++: throw std::logic_error(__FILE__ + '[' + __LINE__ + "] Contract violation!");
            //__FILE__/__LINE__/numberTo are unavailable in C#, so the message is simplified.
            _ => throw new InvalidOperationException("Contract violation!")
        };

        //= when sync.ffs_db not yet available
        public static DirectionByDiff GetDiffDirDefault(DirectionByChange changeDirs) =>
            new DirectionByDiff(
                changeDirs.Left.Create,
                changeDirs.Right.Create,
                changeDirs.Left.Update,
                changeDirs.Right.Update);

        public static DirectionByChange GetChangesDirDefault(DirectionByDiff diffDirs) =>
            new DirectionByChange
            {
                Left = new DirectionByChange.Changes(diffDirs.LeftOnly, diffDirs.LeftNewer, diffDirs.RightOnly),
                Right = new DirectionByChange.Changes(diffDirs.RightOnly, diffDirs.RightNewer, diffDirs.LeftOnly)
            };

        public static string GetVariantName(CompareVariant? var)
        {
            if (var is null)
                return "Multiple...";

            return var.Value switch
            {
                CompareVariant.TimeSize => "File time and size",
                CompareVariant.Content => "File content",
                CompareVariant.Size => "File size",
                _ => "Error"
            };
        }

        public static string GetVariantName(SyncVariant? var)
        {
            if (var is null)
                return "Multiple...";

            return var.Value switch
            {
                SyncVariant.TwoWay => "Two way",
                SyncVariant.Mirror => "Mirror",
                SyncVariant.Update => "Update",
                SyncVariant.Custom => "Custom",
                _ => "Error"
            };
        }

        //use in sync log files where users expect ANSI: https://freefilesync.org/forum/viewtopic.php?t=4647
        public static string GetVariantNameWithSymbol(SyncVariant var) => var switch
        {
            SyncVariant.TwoWay => "Two way" + " <->",
            SyncVariant.Mirror => "Mirror" + " ->",
            SyncVariant.Update => "Update" + " >",
            SyncVariant.Custom => "Custom" + " <>",
            _ => "Error"
        };

        public static bool EffectivelyEqual(CompConfig lhs, CompConfig rhs) => lhs == rhs; //no change in behavior

        public static bool EffectivelyEqual(SyncConfig lhs, SyncConfig rhs) =>
            EffectivelyEqual(lhs.DirectionCfg, rhs.DirectionCfg) &&
            lhs.DeletionVariant == rhs.DeletionVariant &&
            (lhs.DeletionVariant != DeletionVariant.Versioning || //only evaluate versioning folder if required!
             (
                 lhs.VersioningFolderPhrase == rhs.VersioningFolderPhrase &&
                 lhs.VersioningStyle == rhs.VersioningStyle &&
                 (lhs.VersioningStyle == VersioningStyle.Replace ||
                  (
                      lhs.VersionMaxAgeDays == rhs.VersionMaxAgeDays &&
                      (lhs.VersionMaxAgeDays <= 0 ||
                       lhs.VersionCountMin == rhs.VersionCountMin) &&
                      lhs.VersionCountMax == rhs.VersionCountMax
                  ))
             ));

        public static void ResolveUnits(nint timeSpan, UnitTime unitTimeSpan,
                                       ulong sizeMin, UnitSize unitSizeMin,
                                       ulong sizeMax, UnitSize unitSizeMax,
                                       out long timeFrom,  //unit: UTC time, seconds
                                       out ulong sizeMinBy, //unit: bytes
                                       out ulong sizeMaxBy) //unit: bytes
        {
            //C++ resolve() helpers (omitted) need the unported local-time resolver chain (zen/time.h).
            throw new NotSupportedException("ResolveUnits: requires the local-time resolver chain (zen/time.h: getLocalTime/localToTimeT/TimeComp/bytesPerKilo), not yet ported.");
        }

        public static nint GetDeviceParallelOps(Dictionary<IAbstractFileSystem, nint> deviceParallelOps, IAbstractFileSystem afsDevice) =>
            deviceParallelOps.TryGetValue(afsDevice, out nint ops) ? (ops > 1 ? ops : 1) : 1;

        public static void SetDeviceParallelOps(Dictionary<IAbstractFileSystem, nint> deviceParallelOps, IAbstractFileSystem afsDevice, nint parallelOps)
        {
            //C++: assert(parallelOps > 0);
            if (!AbstractFileSystem.IsNullDevice(afsDevice))
            {
                if (parallelOps > 1)
                    deviceParallelOps[afsDevice] = parallelOps;
                else
                    deviceParallelOps.Remove(afsDevice);
            }
        }

        //C++: return getDeviceParallelOps(deviceParallelOps, createAbstractPath(folderPathPhrase).afsDevice);
        public static nint GetDeviceParallelOps(Dictionary<IAbstractFileSystem, nint> deviceParallelOps, string folderPathPhrase) =>
            throw new NotSupportedException("GetDeviceParallelOps: requires createAbstractPath (§4.1) + backends (Phase 4/7).");

        //C++: setDeviceParallelOps(deviceParallelOps, createAbstractPath(folderPathPhrase).afsDevice, parallelOps);
        public static void SetDeviceParallelOps(Dictionary<IAbstractFileSystem, nint> deviceParallelOps, string folderPathPhrase, nint parallelOps) =>
            throw new NotSupportedException("SetDeviceParallelOps: requires createAbstractPath (§4.1) + backends (Phase 4/7).");

        public static CompareVariant? GetCommonCompVariant(MainConfiguration mainCfg)
        {
            CompareVariant firstVar = mainCfg.FirstPair.LocalCmpCfg?.CompareVar ?? mainCfg.CmpCfg.CompareVar; //fallback to main sync cfg

            //test if there's a deviating variant within the additional folder pairs
            foreach (LocalPairConfig lpc in mainCfg.AdditionalPairs)
            {
                CompareVariant localVariant = lpc.LocalCmpCfg?.CompareVar ?? mainCfg.CmpCfg.CompareVar; //fallback to main sync cfg
                if (localVariant != firstVar)
                    return null;
            }
            return firstVar; //seems to be all in sync...
        }

        public static SyncVariant? GetCommonSyncVariant(MainConfiguration mainCfg)
        {
            SyncVariant firstVar = GetSyncVariant(mainCfg.FirstPair.LocalSyncCfg?.DirectionCfg ?? mainCfg.SyncCfg.DirectionCfg); //fallback to main sync cfg

            //test if there's a deviating variant within the additional folder pairs
            foreach (LocalPairConfig lpc in mainCfg.AdditionalPairs)
            {
                SyncVariant localVariant = GetSyncVariant(lpc.LocalSyncCfg?.DirectionCfg ?? mainCfg.SyncCfg.DirectionCfg);
                if (localVariant != firstVar)
                    return null;
            }
            return firstVar; //seems to be all in sync...
        }

        private static DirectionByChange GetTwoWayDirSet() =>
            new DirectionByChange
            {
                Left = new DirectionByChange.Changes(SyncDirection.Right, SyncDirection.Right, SyncDirection.Right),
                Right = new DirectionByChange.Changes(SyncDirection.Left, SyncDirection.Left, SyncDirection.Left)
            };

        private static DirectionByDiff GetMirrorDirSet() =>
            new DirectionByDiff(SyncDirection.Right, SyncDirection.Right, SyncDirection.Right, SyncDirection.Right);

        private static DirectionByChange GetUpdateDirSet() =>
            new DirectionByChange
            {
                Left = new DirectionByChange.Changes(SyncDirection.Right, SyncDirection.Right, SyncDirection.None),
                Right = new DirectionByChange.Changes(SyncDirection.None, SyncDirection.None, SyncDirection.None)
            };
    }
}