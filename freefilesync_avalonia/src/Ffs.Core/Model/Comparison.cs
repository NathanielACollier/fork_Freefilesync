// *****************************************************************************
// * Ported from FreeFileSync (C++) base/comparison.cpp (pure, UI-free        *
// * helpers: conflict descriptions, categorizeSymlinkByTime,                 *
// * stripExcludedDirectories)                                                 *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   The C++ originals live in comparison.cpp's anonymous namespace (file-local)
//   and feed the comparison orchestration (ComparisonBuffer / performComparison
//   / compare), which is deferred to Phase 2/4/7 (needs FolderContainer +
//   parallel_scan + the AFS backend). Only the pure helpers are ported here;
//   visibility mirrors the anonymous namespace (internal).
//   Zstringc -> string (utfTo<Zstringc> is a no-op); replaceCpy(str, "%x", x)
//   -> str.Replace("%x", x) (matches Ffs.Afs usage); fmtPath -> FmtPath.Format;
//   AFS::getDisplayPath -> AbstractFileSystem.GetDisplayPath;
//   formatUtcToLocalTime -> FileHierarchy.FormatUtcToLocalTime; formatNumber ->
//   FormatNumber (locale grouping); TAB_SPACE/arrows -> consts; the
//   getConflictInvalidDate<side, FileOrLinkPair> template -> FilePair/SymlinkPair
//   overloads + a shared private helper (GetLastWriteTime is per-class, not on
//   the FileSystemObject base).

using System.Globalization;
using Ffs.Afs.Abstract;
using Ffs.Afs.Errors;

namespace Ffs.Core.Model
{
    //C++: anonymous-namespace helpers in base/comparison.cpp
    internal static class Comparison
    {
        //C++: comparison.cpp:306-307; unicode arrows -> too small
        private const string ArrowLeft = "<-";
        private const string ArrowRight = "->";

        //C++: zen::TAB_SPACE (zen/zstring.h:100): the only sensible space count for tabs
        private const string TabSpace = "    ";


        //--------------------assemble conflict descriptions---------------------------

        //NOTE: conflict texts are NOT expected to contain additional path info (already implicit through associated item!)
        //      => only add path info if information is relevant, e.g. conflict is specific to left/right side only

        //C++: template <SelectSide side, class FileOrLinkPair> getConflictInvalidDate()
        internal static string GetConflictInvalidDate(FilePair file, SelectSide side) =>
            GetConflictInvalidDate(file.GetAbstractPath(side), file.GetLastWriteTime(side));

        internal static string GetConflictInvalidDate(SymlinkPair symlink, SelectSide side) =>
            GetConflictInvalidDate(symlink.GetAbstractPath(side), symlink.GetLastWriteTime(side));

        //TODO (Phase 5): i18n - C++ wraps every string in _()
        private static string GetConflictInvalidDate(AbstractPath abstractPath, long lastWriteTime) =>
            "File %x has an invalid date.".Replace("%x", FmtPath.Format(AbstractFileSystem.GetDisplayPath(abstractPath))) + '\n' +
            "Date:" + ' ' + FileHierarchy.FormatUtcToLocalTime(lastWriteTime);


        //TODO (Phase 5): i18n
        internal static string GetConflictSameDateDiffSize(FilePair file) =>
            "Files have the same date but a different size." + '\n' +
            "Date:" + ' ' + FileHierarchy.FormatUtcToLocalTime(file.GetLastWriteTime(SelectSide.Left)) + TabSpace + "Size:" + ' ' + FormatNumber(file.GetFileSize(SelectSide.Left)) + ' ' + ArrowLeft + '\n' +
            "Date:" + ' ' + FileHierarchy.FormatUtcToLocalTime(file.GetLastWriteTime(SelectSide.Right)) + TabSpace + "Size:" + ' ' + FormatNumber(file.GetFileSize(SelectSide.Right)) + ' ' + ArrowRight;


        //TODO (Phase 5): i18n
        internal static string GetConflictSkippedBinaryComparison() =>
            "Content comparison was skipped for excluded files.";


        //TODO (Phase 5): i18n
        internal static string GetConflictAmbiguousItemName(string itemName) =>
            "The name %x is used by more than one item in the folder.".Replace("%x", FmtPath.Format(itemName));


        //-----------------------------------------------------------------------------

        //C++: categorizeSymlinkByTime()
        internal static void CategorizeSymlinkByTime(SymlinkPair symlink)
        {
            //categorize symlinks that exist on both sides
            switch (FileTimeComparison.CompareFileTime(symlink.GetLastWriteTime(SelectSide.Left),
                                                        symlink.GetLastWriteTime(SelectSide.Right),
                                                        symlink.Base.GetFileTimeTolerance(), symlink.Base.GetIgnoredTimeShift()))
            {
                case TimeResult.Equal:
                    symlink.SetContentCategory(FileContentCategory.Equal);
                    break;

                case TimeResult.LeftNewer:
                    symlink.SetContentCategory(FileContentCategory.LeftNewer);
                    break;

                case TimeResult.RightNewer:
                    symlink.SetContentCategory(FileContentCategory.RightNewer);
                    break;

                case TimeResult.LeftInvalid:
                    symlink.SetCategoryInvalidTime(GetConflictInvalidDate(symlink, SelectSide.Left));
                    break;

                case TimeResult.RightInvalid:
                    symlink.SetCategoryInvalidTime(GetConflictInvalidDate(symlink, SelectSide.Right));
                    break;
            }
        }


        //-----------------------------------------------------------------------------------------------

        //C++: stripExcludedDirectories()
        //uncheck excluded directories (see parallelFolderScan()) + remove superfluous excluded subdirectories
        internal static void StripExcludedDirectories(ContainerObject conObj, PathFilter filter)
        {
            foreach (FolderPair folder in conObj.Subfolders)
                StripExcludedDirectories(folder, filter);

            //C++ reasoned about SharedRef pointer stability here (undefinedFiles vector); .NET class
            //references + List.RemoveAll make that concern moot.
            conObj.FoldersRemoveIf(folder =>
            {
                bool included = folder.PassDirFilter(filter, out _ /*childItemMightMatch*/); //child items were already excluded during scanning

                if (!included) //falsify only! (e.g. might already be inactive due to read error!)
                    folder.SetActive(false);

                return !included && //don't check active status, but eval filter directly!
                       folder.Subfolders.Count == 0 &&
                       folder.Symlinks.Count == 0 &&
                       folder.Files.Count == 0;
            });
        }


        //-----------------------------------------------------------------------------------------------

        //C++: zen::formatNumber (zen/format_unit.cpp): locale-aware thousands grouping ("%'lld")
        //TODO (Phase 5): i18n - locale-aware grouping
        private static string FormatNumber(ulong value) => value.ToString("N0", CultureInfo.CurrentCulture);
    }
}