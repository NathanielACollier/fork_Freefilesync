// *****************************************************************************
// * Ported from FreeFileSync (C++) base/path_filter.h + base/path_filter.cpp  *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   Zstring                      -> string
//   FilterRef (SharedRef<...>)   -> PathFilter class reference
//   std::strong_ordering         -> int (-1 / 0 / +1) via Compare / CompareTo
//   template <bool allowParentMatch> / <bool haveWildcards>
//                                -> bool parameters
//   std::set<Zstring>            -> SortedSet<string> (StringComparer.Ordinal)
//   std::unordered_set<Zstring>  -> HashSet<string>   (StringComparer.Ordinal)
//   bool* childItemMightMatch    -> out bool (hint is only meaningful when the
//                                   method returns false; when it returns true the
//                                   value is ignored, so we assign a benign value)
//   zen getUpperCase             -> string.ToUpperInvariant()
//       CAVEAT: the C++ slow path also normalizes the Unicode normalization form
//       ("native") before upper-casing. ToUpperInvariant() is culture-invariant but
//       does not normalize. Revisit if golden-file compatibility ever requires it.
//   zen trimCpy                  -> string.Trim()
//   FILE_NAME_SEPARATOR          -> constant '/' (zen/file_path.h); both '/' and '\'
//                                   found in a user filter phrase are mapped to '/'.

using System;
using System.Collections.Generic;

namespace Ffs.Core.Model
{
    /*  Semantics of PathFilter:
        1. using it creates a NEW folder hierarchy! -> must be considered by <Two way> variant!
        2. it applies equally to both sides => it always matches either both sides or none! => can be used while traversing a single folder!

                      PathFilter (interface)
                          /|\
               ____________|_____________
              |            |             |
        NullFilter    NameFilter  CombinedFilter                         */

    /// <summary>Base class of all path filters. Decides whether a (base-relative) file/folder path passes a filter.</summary>
    public abstract class PathFilter
    {
        /// <summary>Separator between individual filter phrases (C++ <c>FILTER_ITEM_SEPARATOR</c>).</summary>
        public const char FilterItemSeparator = '|';

        /// <summary>Canonical relative-path separator (C++ <c>FILE_NAME_SEPARATOR</c>, a constant '/').</summary>
        internal const char PathSeparator = '/';

        public abstract bool PassFileFilter(string relFilePath);

        //childItemMightMatch: file/dir in subdirectories could(!) match
        //note: this hint is only meaningful if the method returns false!
        public abstract bool PassDirFilter(string relDirPath, out bool childItemMightMatch);

        public abstract bool IsNull();

        public abstract PathFilter CopyFilterAddingExclusion(string excludePhrase);

        //C++: private virtual compareSameType (friend of operator<=>). Assumes same runtime type.
        protected abstract int CompareSameType(PathFilter other);

        //C++: free operator<=>(FilterRef, FilterRef): order by dynamic type, then by content.
        public static int Compare(PathFilter? lhs, PathFilter? rhs)
        {
            if (lhs is null)
                return rhs is null ? 0 : -1;
            if (rhs is null)
                return 1;

            //C++ uses std::type_index(typeid(...)); a stable type-name ordering is the deterministic equivalent.
            int typeCmp = string.CompareOrdinal(lhs.GetType().FullName, rhs.GetType().FullName);
            if (typeCmp != 0)
                return typeCmp;

            return lhs.CompareSameType(rhs);
        }

        //--------------- zen string helpers (string_tools.h / zstring.h equivalents) ---------------

        //beforeLast(str, term, IfNotFoundReturn::none): substring before the last `term`, or "" if absent.
        internal static string BeforeLast(string str, char term)
        {
            int idx = str.LastIndexOf(term);
            return idx >= 0 ? str[..idx] : string.Empty;
        }

        //afterFirst(str, term, IfNotFoundReturn::none): substring after the first `term`, or "" if absent.
        internal static string AfterFirst(string str, string term)
        {
            int idx = str.IndexOf(term, StringComparison.Ordinal);
            return idx >= 0 ? str[(idx + term.Length)..] : string.Empty;
        }

        //Normalize a user filter phrase: ignore case + map both path separators to '/'.
        //(C++ getUpperCase + replace('\\', FILE_NAME_SEPARATOR).)
        internal static string NormalizeFilterPhrase(string phrase) =>
            phrase.ToUpperInvariant().Replace('\\', PathSeparator);

        //Normalize an incoming relative path for matching: ignore case (C++ ZstringNoCase.upperCase).
        //Relative paths already use '/' as separator, so no separator mapping is needed.
        internal static string NormalizeInputPath(string path) => path.ToUpperInvariant();
    }


    /// <summary>No filtering at all: everything passes.</summary>
    public sealed class NullFilter : PathFilter
    {
        public override bool PassFileFilter(string relFilePath) => true;

        public override bool PassDirFilter(string relDirPath, out bool childItemMightMatch)
        {
            childItemMightMatch = true; //hint is ignored when the result is true
            return true;
        }

        public override bool IsNull() => true;

        public override PathFilter CopyFilterAddingExclusion(string excludePhrase)
        {
            var filter = new NameFilter("*", excludePhrase);
            return filter.IsNull() ? new NullFilter() : filter;
        }

        protected override int CompareSameType(PathFilter other) => 0; //all NullFilters are equal
    }


    /// <summary>Filter by base-relative file path using wildcard (&lt;code&gt;*&lt;/code&gt;, &lt;code&gt;?&lt;/code&gt;) masks.</summary>
    public sealed class NameFilter : PathFilter
    {
        private readonly FilterSet includeFilter;
        private readonly FilterSet excludeFilter;

        public NameFilter(string includePhrase, string excludePhrase)
        {
            includeFilter = new FilterSet();
            excludeFilter = new FilterSet();
            ParseFilterPhrase(includePhrase, includeFilter);
            ParseFilterPhrase(excludePhrase, excludeFilter);
        }

        //private copy constructor (C++ relies on SharedRef value-copy semantics)
        private NameFilter(NameFilter other)
        {
            includeFilter = new FilterSet(other.includeFilter);
            excludeFilter = new FilterSet(other.excludeFilter);
        }

        public void AddExclusion(string excludePhrase) => ParseFilterPhrase(excludePhrase, excludeFilter);

        public override bool PassFileFilter(string relFilePath)
        {
            string upper = NormalizeInputPath(relFilePath);
            string parentPath = BeforeLast(upper, PathSeparator);

            //either match on file or any parent folder
            if (excludeFilter.FileMasks.Matches(upper, allowParentMatch: false) ||
                (parentPath.Length > 0 && excludeFilter.FolderMasks.Matches(parentPath, allowParentMatch: true)))
                return false;

            return includeFilter.FileMasks.Matches(upper, allowParentMatch: false) ||
                   (parentPath.Length > 0 && includeFilter.FolderMasks.Matches(parentPath, allowParentMatch: true));
        }

        public override bool PassDirFilter(string relDirPath, out bool childItemMightMatch)
        {
            string upper = NormalizeInputPath(relDirPath);

            if (excludeFilter.FolderMasks.Matches(upper, allowParentMatch: true))
            {
                //perf: no need to traverse deeper; subfolders/subfiles would be excluded by filter anyway!
                childItemMightMatch = false;
                return false;
            }

            if (includeFilter.FolderMasks.Matches(upper, allowParentMatch: true))
            {
                childItemMightMatch = true; //hint is ignored when the result is true
                return true;
            }

            //might match a file or folder in a subdirectory
            childItemMightMatch = includeFilter.FileMasks.MatchesBegin(upper) ||
                                  includeFilter.FolderMasks.MatchesBegin(upper);
            return false;
        }

        public override bool IsNull() =>
            CompareSameType(new NameFilter("*", string.Empty)) == 0;

        /// <summary>*fast* check without expensive NameFilter construction!</summary>
        public static bool IsNull(string includePhrase, string excludePhrase) =>
            includePhrase.Trim() == "*" && //harmonize with ui/folder_pair.cpp tooltip
            excludePhrase.Trim().Length == 0;

        public override PathFilter CopyFilterAddingExclusion(string excludePhrase)
        {
            var tmp = new NameFilter(this); //copy
            tmp.AddExclusion(excludePhrase);
            return tmp;
        }

        protected override int CompareSameType(PathFilter other)
        {
            var rhs = (NameFilter)other;

            int cmp = includeFilter.CompareTo(rhs.includeFilter);
            if (cmp != 0)
                return cmp;

            return excludeFilter.CompareTo(rhs.excludeFilter);
        }

        private static void ParseFilterPhrase(string filterPhrase, FilterSet filter)
        {
            //normalize filter: 1. ignore Unicode normalization form 2. ignore case 3. fix path separator
            string filterPhraseNorm = NormalizeFilterPhrase(filterPhrase);

            const string sepAsterisk = "/*";
            const string asteriskSep = "*/";

            static void ProcessTail(string phrase, FilterSet filter)
            {
                if (phrase.EndsWith(":")) //file-only tag
                    filter.FileMasks.Insert(phrase[..^1]);
                else if (phrase.EndsWith("/") || phrase.EndsWith(sepAsterisk)) //folder-only tag: abc\*
                    filter.FolderMasks.Insert(BeforeLast(phrase, PathSeparator));
                else
                {
                    filter.FileMasks.Insert(phrase);
                    filter.FolderMasks.Insert(phrase);
                }
            }

            //split2(filterPhraseNorm, c => c == '|' || c == '\n', ...)
            foreach (string rawItem in filterPhraseNorm.Split(PathFilter.FilterItemSeparator, '\n'))
            {
                string itemPhrase = rawItem.Trim();
                if (itemPhrase.Length == 0)
                    continue;

                /*    phrase  | action
                    +---------+--------
                    | \blah   | remove \
                    | \*blah  | remove \
                    | \*\blah | remove \
                    | \*\*    | remove \
                    +---------+--------
                    | *blah   |
                    | *\blah  | -> add blah
                    | *\*blah | -> add *blah
                    +---------+--------
                    | blah:   | remove : (file only)
                    | blah\*: | remove : (file only)
                    +---------+--------
                    | blah\   | remove \ (folder only)
                    | blah*\  | remove \ (folder only)
                    | blah\*\ | remove \ (folder only)
                    +---------+--------
                    | blah*   |
                    | blah\*  | remove \* (folder only)
                    | blah*\* | remove \* (folder only)
                    +---------+--------                    */
                if (itemPhrase.StartsWith("/")) // \abc
                    ProcessTail(AfterFirst(itemPhrase, "/"), filter);
                else
                {
                    ProcessTail(itemPhrase, filter);
                    if (itemPhrase.StartsWith(asteriskSep)) // */abc
                        ProcessTail(AfterFirst(itemPhrase, asteriskSep), filter);
                }
            }
        }


        private sealed class MaskMatcher
        {
            private readonly SortedSet<string> realMasks;   //always containing ? or *       (use a set to scrap duplicates!)
            private readonly HashSet<string> relPaths;      //never containing ? or *
            private readonly SortedSet<string> relPathsCmp; //req. for comparison only

            public MaskMatcher()
            {
                realMasks = new SortedSet<string>(StringComparer.Ordinal);
                relPaths = new HashSet<string>(StringComparer.Ordinal);
                relPathsCmp = new SortedSet<string>(StringComparer.Ordinal);
            }

            internal MaskMatcher(MaskMatcher other)
            {
                realMasks = new SortedSet<string>(other.realMasks, StringComparer.Ordinal);
                relPaths = new HashSet<string>(other.relPaths, StringComparer.Ordinal);
                relPathsCmp = new SortedSet<string>(other.relPathsCmp, StringComparer.Ordinal);
            }

            //expected: upper-case + (Unicode-normalized)
            public void Insert(string mask)
            {
                if (mask.Length == 0)
                    return;

                if (mask.Contains('?') || mask.Contains('*'))
                    realMasks.Add(mask);
                else
                {
                    relPaths.Add(mask);
                    relPathsCmp.Add(mask);
                }
            }

            public bool Matches(string relPath, bool allowParentMatch)
            {
                foreach (string mask in realMasks)
                    if (MatchesMask(relPath, mask, allowParentMatch))
                        return true;

                //perf: for relPaths we can go from linear to *constant* time!!!

                if (allowParentMatch)
                {
                    string parentPath = relPath;
                    while (true)
                    {
                        if (relPaths.Contains(parentPath))
                            return true;

                        parentPath = BeforeLast(parentPath, PathSeparator);
                        if (parentPath.Length == 0)
                            return false;
                    }
                }
                return relPaths.Contains(relPath);
            }

            public bool MatchesBegin(string relPath)
            {
                foreach (string mask in realMasks)
                    if (MatchesMaskBegin(relPath, mask, haveWildcards: true))
                        return true;

                foreach (string mask in relPaths)
                    if (MatchesMaskBegin(relPath, mask, haveWildcards: false))
                        return true;

                return false;
            }

            //C++ MaskMatcher operator<=>: std::tie(realMasks_, relPathsCmp_)
            public int CompareTo(MaskMatcher other)
            {
                int cmp = CompareSortedSets(realMasks, other.realMasks);
                if (cmp != 0)
                    return cmp;

                return CompareSortedSets(relPathsCmp, other.relPathsCmp);
            }

            private static int CompareSortedSets(SortedSet<string> lhs, SortedSet<string> rhs)
            {
                using IEnumerator<string> lit = lhs.GetEnumerator();
                using IEnumerator<string> rit = rhs.GetEnumerator();
                while (true)
                {
                    bool hasL = lit.MoveNext();
                    bool hasR = rit.MoveNext();
                    if (!hasL || !hasR)
                        return hasL ? 1 : (hasR ? -1 : 0);

                    int cmp = string.CompareOrdinal(lit.Current, rit.Current);
                    if (cmp != 0)
                        return cmp;
                }
            }

            //Recursive wildcard matcher (C++ matchesMask<allowParentMatch>).
            private static bool MatchesMask(ReadOnlySpan<char> path, ReadOnlySpan<char> mask, bool allowParentMatch)
            {
                while (true)
                {
                    if (mask.Length == 0) //end of mask
                    {
                        if (allowParentMatch)
                            return path.Length == 0 || path[0] == PathSeparator; //"full" or parent path match
                        return path.Length == 0;
                    }

                    char m = mask[0];
                    if (m == '?') //should not match the path separator
                    {
                        if (path.Length == 0 || path[0] == PathSeparator)
                            return false;

                        path = path[1..];
                        mask = mask[1..];
                    }
                    else if (m == '*')
                    {
                        mask = mask[1..]; //consume '*'
                        while (mask.Length > 0 && mask[0] == '*')
                            mask = mask[1..]; //advance to next non-* char

                        if (mask.Length == 0)
                            return true; //mask ends with '*'

                        m = mask[0];
                        mask = mask[1..]; //consume the non-* char

                        if (m == '?') //*? pattern
                        {
                            while (path.Length > 0)
                            {
                                char c = path[0];
                                path = path[1..];
                                if (c != PathSeparator && MatchesMask(path, mask, allowParentMatch))
                                    return true;
                            }
                        }
                        else //*[letter or /] pattern
                        {
                            while (path.Length > 0)
                            {
                                char c = path[0];
                                path = path[1..];
                                if (c == m && MatchesMask(path, mask, allowParentMatch))
                                    return true;
                            }
                        }
                        return false;
                    }
                    else
                    {
                        if (path.Length == 0 || path[0] != m)
                            return false;

                        path = path[1..];
                        mask = mask[1..];
                    }
                }
            }

            //"true" if path matches (only!) the beginning of mask
            private static bool MatchesMaskBegin(string relPath, string mask, bool haveWildcards)
            {
                if (haveWildcards)
                {
                    int itP = 0;
                    for (int itM = 0; itM < mask.Length; itM++, itP++)
                    {
                        char m = mask[itM];
                        if (m == '?')
                        {
                            if (itP == relPath.Length || relPath[itP] == PathSeparator)
                                return false;
                        }
                        else if (m == '*')
                        {
                            return true;
                        }
                        else
                        {
                            if (itP == relPath.Length)
                                return m == PathSeparator && mask.Length - itM > 1; //require strict sub match

                            if (relPath[itP] != m)
                                return false;
                        }
                    }
                    return false; //not a strict sub match
                }
                //perf: going overboard? remaining fruits are hanging higher and higher...
                return mask.Length > relPath.Length + 1 && //room for the separator *and* at least one more char
                       mask[relPath.Length] == PathSeparator &&
                       relPath.AsSpan().SequenceEqual(mask.AsSpan(0, relPath.Length));
            }
        }


        private sealed class FilterSet
        {
            public readonly MaskMatcher FileMasks;
            public readonly MaskMatcher FolderMasks;

            public FilterSet()
            {
                FileMasks = new MaskMatcher();
                FolderMasks = new MaskMatcher();
            }

            internal FilterSet(FilterSet other)
            {
                FileMasks = new MaskMatcher(other.FileMasks);
                FolderMasks = new MaskMatcher(other.FolderMasks);
            }

            //C++ FilterSet operator<=> = default: fileMasks, then folderMasks
            public int CompareTo(FilterSet other)
            {
                int cmp = FileMasks.CompareTo(other.FileMasks);
                if (cmp != 0)
                    return cmp;

                return FolderMasks.CompareTo(other.FolderMasks);
            }
        }
    }


    /// <summary>Combine two filters to match if and only if both match.</summary>
    public sealed class CombinedFilter : PathFilter
    {
        private readonly NameFilter first;
        private readonly NameFilter second;

        public CombinedFilter(NameFilter first, NameFilter second)
        {
            //if either is null, then why use CombinedFilter?
            System.Diagnostics.Debug.Assert(!first.IsNull() && !second.IsNull());

            this.first = first;
            this.second = second;
        }

        public override bool PassFileFilter(string relFilePath) =>
            first.PassFileFilter(relFilePath) && //short-circuit behavior
            second.PassFileFilter(relFilePath);

        public override bool PassDirFilter(string relDirPath, out bool childItemMightMatch)
        {
            bool firstPasses = first.PassDirFilter(relDirPath, out bool firstHint);
            if (firstPasses)
            {
                //second filter decides result + hint
                return second.PassDirFilter(relDirPath, out childItemMightMatch);
            }
            else
            {
                //C++: if (childItemMightMatch && *childItemMightMatch) second.passDirFilter(...);
                //firstHint is only "true" when a child of a non-matching folder could still match.
                bool hint = firstHint;
                if (hint)
                    second.PassDirFilter(relDirPath, out hint); //refine the hint with the second filter

                childItemMightMatch = hint;
                return false;
            }
        }

        public override bool IsNull() => first.IsNull() && second.IsNull();

        public override PathFilter CopyFilterAddingExclusion(string excludePhrase)
        {
            var tmp = (NameFilter)first.CopyFilterAddingExclusion(excludePhrase);
            return new CombinedFilter(tmp, second);
        }

        protected override int CompareSameType(PathFilter other)
        {
            var rhs = (CombinedFilter)other;

            int cmp = PathFilter.Compare(first, rhs.first);
            if (cmp != 0)
                return cmp;

            return PathFilter.Compare(second, rhs.second);
        }
    }


    public static class PathFilters
    {
        /// <summary>Small helper: build the filter for a folder pair from up to two include/exclude phrase pairs.</summary>
        public static PathFilter ConstructFilter(string includePhrase,
                                                 string excludePhrase,
                                                 string includePhrase2,
                                                 string excludePhrase2)
        {
            if (NameFilter.IsNull(includePhrase, string.Empty))
            {
                var filterTmp = new NameFilter(includePhrase2, excludePhrase + "\n" + excludePhrase2);
                if (filterTmp.IsNull())
                    return new NullFilter();

                return filterTmp;
            }
            else
            {
                if (NameFilter.IsNull(includePhrase2, string.Empty))
                    return new NameFilter(includePhrase, excludePhrase + "\n" + excludePhrase2);
                else
                    return new CombinedFilter(new NameFilter(includePhrase, excludePhrase + "\n" + excludePhrase2),
                                              new NameFilter(includePhrase2, string.Empty));
            }
        }
    }
}