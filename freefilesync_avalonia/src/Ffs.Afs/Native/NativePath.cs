// *****************************************************************************
// * Ported from FreeFileSync (C++) zen/file_path.cpp + zen/resolve_path.cpp   *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   The path helpers the native AFS backend needs (blueprint §4.1 "path-phrase
//   work"): zen::parsePathComponents/compareNativePath (zen/file_path.cpp) +
//   zen::makePathPhrase/getPathPhraseAliases + zen::expandMacros/
//   getResolvedFilePath (zen/resolve_path.cpp — the resolver chain the fff::
//   free functions need).
//   Type mappings: std::optional<PathComponents> -> PathComponents?;
//   std::weak_ordering -> int (-1/0/+1); std::vector<Zstring> ->
//   IReadOnlyList<string>; std::optional<Zstring> (env var) -> string?.
//   Divergences (pragmatic; full fidelity would need reimplementation):
//     * compareNativePath: the C++ Zstring on Linux is UTF-8 (byte-wise <=>);
//       C# string.CompareOrdinal compares UTF-16 code units -- they differ only
//       for astral-plane characters (gap, blueprint §4).
//     * getPathPhraseAliases: C++ sorts with LessNaturalSort (natural order);
//       C# uses an ordinal sort (gap). replaceCpyAsciiNoCase is ASCII
//       case-insensitive; C# OrdinalIgnoreCase is full-Unicode (gap).
//     * getEnvironmentVar -> Environment.GetEnvironmentVariable (C++ caches the
//       environ in a global map; .NET reads the process environment directly).
//     * appendSeparator/beforeFirst/LessNaturalSort/replaceCpyAsciiNoCase are
//       zen helpers, reimplemented inline below (not yet ported as standalone
//       types); the C++ assert()s are skipped.
//     * formatTime: C++ is a full strftime wrapper taking a TimeComp; C#
//       FormatTime covers the directives the macro resolver uses
//       (%Y %m %d %H %M %S %b %a %V %w) and always formats the current local
//       time (the C++ default argument).
//     * getFirstDayOfWeek: C++ reads nl_langinfo(_NL_TIME_FIRST_WEEKDAY) under
//       the C locale (zen/format_unit.cpp:223); C# uses
//       CultureInfo.CurrentCulture -- the locale-to-culture mapping is not
//       1:1 (gap).
//     * equalAsciiNoCase -> StringComparison.OrdinalIgnoreCase (full-Unicode
//       gap, same as replaceCpyAsciiNoCase above).
//     * trim -> TrimWhiteSpace/TrimWhiteSpaceLeft over the C++ isWhiteSpace
//       character set (' ' or '\t'..'\r', zen/string_tools.h:120).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Ffs.Afs.Abstract;
using Ffs.Afs.Errors;

namespace Ffs.Afs.Native
{
    //= volume root + device-relative path (C++: zen::PathComponents, zen/file_path.h:22)
    //= itemPath = RootPath + (FileNameSeparator?) + RelPath
    public readonly record struct PathComponents(string RootPath, string RelPath)
    {
    }

    public static class NativePath
    {
        //- compare *local* file paths --------------------------------------------------------------
        public static int CompareNativePath(string lhs, string rhs) //C++: std::weak_ordering -> -1/0/+1
        {
            //C++: assert(!contains(lhs, '\0')); assert(!contains(rhs, '\0')); return lhs <=> rhs;
            return Math.Sign(string.CompareOrdinal(lhs, rhs));
        }

        //- path phrases ----------------------------------------------------------------------------
        public static string MakePathPhrase(string itemPath)
        {
            //C++: if (endsWith(itemPath, ' ')) return itemPath + FILE_NAME_SEPARATOR; return itemPath;
            if (itemPath.EndsWith(' ')) //path phrase concept must survive trimming!
                return itemPath + FilePath.FileNameSeparator;
            return itemPath;
        }

        public static IReadOnlyList<string> GetPathPhraseAliases(string itemPath)
        {
            //C++: assert(!itemPath.empty());
            List<string> pathAliases = [MakePathPhrase(itemPath)];

            //environment variables: C:\Users\<user> -> %UserProfile%; Linux /home/<user>, macOS /Users/<user>
            //C++: for envName in { "HOME" }: if (envPath = getEnvironmentVar(envName)) substByMacro(envName, envPath)
            string? homePath = Environment.GetEnvironmentVariable("HOME");
            if (homePath is not null && itemPath.Contains(homePath, StringComparison.Ordinal))
            {
                //C++: replaceCpyAsciiNoCase(itemPath, macroPath, MACRO_SEP + macroName + MACRO_SEP); MACRO_SEP = '%'
                pathAliases.Add(MakePathPhrase(itemPath.Replace(homePath,
                    "%" + "HOME" + "%", StringComparison.OrdinalIgnoreCase)));
            }
            //C++: //removeDuplicates()? should not be needed...

            //C++: std::sort(pathAliases, LessNaturalSort()); --C#: ordinal sort (gap: natural sort)
            pathAliases.Sort((lhs, rhs) => string.CompareOrdinal(lhs, rhs));
            return pathAliases;
        }

        //- macro expansion ----------------------------------------------------------------------------
        private const char MacroSep = '%'; //C++: MACRO_SEP (zen/resolve_path.cpp:124)

        public static string ExpandMacros(string text) //C++: zen::expandMacros (zen/resolve_path.cpp:129) — returns expanded or original string
        {
            //C++: if (contains(text, MACRO_SEP))
            int macroSepIdx = text.IndexOf(MacroSep);
            if (macroSepIdx >= 0)
            {
                //C++: prefix = beforeFirst(text, MACRO_SEP, IfNotFoundReturn::none);
                //     rest   = afterFirst (text, MACRO_SEP, IfNotFoundReturn::none);
                //IfNotFoundReturn::none is unreachable here: contains() succeeded above.
                string prefix = text[..macroSepIdx];
                string rest = text[(macroSepIdx + 1)..];

                int restSepIdx = rest.IndexOf(MacroSep);
                if (restSepIdx >= 0) //C++: contains(rest, MACRO_SEP)
                {
                    string potentialMacro = rest[..restSepIdx]; //C++: beforeFirst(rest, ...)
                    string postfix = rest[(restSepIdx + 1)..]; //C++: afterFirst(rest, ...) — text == prefix + MACRO_SEP + potentialMacro + MACRO_SEP + postfix

                    if (TryResolveMacro(potentialMacro) is string value)
                        return prefix + value + ExpandMacros(postfix);
                    else
                        return prefix + MacroSep + potentialMacro + ExpandMacros(MacroSep + postfix); //keep unresolved macros verbatim
                }
            }
            return text;
        }

        private static string? TryResolveMacro(string macro) //macro without %-characters; C++: anonymous namespace (zen/resolve_path.cpp:75)
        {
            //C++: resolveTimePhrase lambda: if (!equalAsciiNoCase(macro, phrase)) return false; timeStr = formatTime(format); return true;
            //https://en.cppreference.com/w/cpp/chrono/c/strftime
            //C++: //there exist environment variables named %TIME%, %DATE% so check for our internal macros first!
            if (EqualsAsciiNoCase(macro, "Date"))        return FormatTime("%Y-%m-%d");
            if (EqualsAsciiNoCase(macro, "Time"))        return FormatTime("%H%M%S");
            if (EqualsAsciiNoCase(macro, "TimeStamp"))   return FormatTime("%Y-%m-%d %H%M%S"); //C++: e.g. "2012-05-15 131513"
            if (EqualsAsciiNoCase(macro, "Year"))        return FormatTime("%Y");
            if (EqualsAsciiNoCase(macro, "Month"))       return FormatTime("%m");
            if (EqualsAsciiNoCase(macro, "MonthName"))   return FormatTime("%b"); //C++: e.g. "Jan"
            if (EqualsAsciiNoCase(macro, "Day"))         return FormatTime("%d");
            if (EqualsAsciiNoCase(macro, "Hour"))        return FormatTime("%H");
            if (EqualsAsciiNoCase(macro, "Min"))         return FormatTime("%M");
            if (EqualsAsciiNoCase(macro, "Sec"))         return FormatTime("%S");
            if (EqualsAsciiNoCase(macro, "WeekDayName")) return FormatTime("%a"); //C++: e.g. "Mon"
            if (EqualsAsciiNoCase(macro, "Week"))        return FormatTime("%V"); //C++: ISO 8601 week of the year

            //C++: if (equalAsciiNoCase(macro, Zstr("WeekDay")))
            if (EqualsAsciiNoCase(macro, "WeekDay"))
            {
                //C++: const int weekDayStartSunday = stringTo<int>(formatTime(Zstr("%w"))); //[0 (Sunday), 6 (Saturday)] => not localized!
                DateTime now = DateTime.Now;
                int weekDayStartSunday = (int)now.DayOfWeek;
                //C++: alternative 1: use "%u": ISO 8601 weekday as number with Monday as 1 (1-7) => newer standard than %w
                //C++: alternative 2: ::mktime() + std::tm::tm_wday
                int weekDayStartMonday = (weekDayStartSunday + 6) % 7; //C++: +6 == -1 in Z_7; [0-Monday, 6-Sunday]
                //C++: const int weekDayStartLocal = ((weekDayStartMonday + 7 - static_cast<int>(getFirstDayOfWeek())) % 7) + 1;
                int weekDayStartLocal = ((weekDayStartMonday + 7 - ToMondayBased(CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek)) % 7) + 1;
                //[1 (local first day of week), 7 (local last day of week)]
                return weekDayStartLocal.ToString(CultureInfo.InvariantCulture); //C++: numberTo<Zstring>
            }

            //C++: //try to resolve as environment variables
            //C++: if (std::optional<Zstring> value = getEnvironmentVar(macro)) return *value;
            return Environment.GetEnvironmentVariable(macro); //C++: getEnvironmentVar (zen/file_path.cpp:168) — null == unset
        }

        //C++: WeekDay enum (zen/format_unit.h:26): monday = 0 ... sunday = 6 — the numbering of
        //getFirstDayOfWeek(); .NET DayOfWeek is sunday = 0 ... saturday = 6 => convert.
        private static int ToMondayBased(DayOfWeek dayOfWeek) => ((int)dayOfWeek + 6) % 7;

        private static bool EqualsAsciiNoCase(string lhs, string rhs) => //C++: zen::equalAsciiNoCase
            string.Equals(lhs, rhs, StringComparison.OrdinalIgnoreCase); //Gap: full-Unicode (same as replaceCpyAsciiNoCase in GetPathPhraseAliases)

        //- time formatting (C++: zen::formatTime (zen/time.h:266) — strftime subset for the macro resolver)
        private static string FormatTime(string format) //C++: formatTime(format, getLocalTime()) — default arg == current local time; "" on error (unreachable here)
        {
            DateTime now = DateTime.Now;
            StringBuilder sb = new StringBuilder(format.Length);
            for (int i = 0; i < format.Length; ++i)
            {
                if (format[i] != '%' || i + 1 >= format.Length)
                {
                    sb.Append(format[i]);
                    continue;
                }
                char directive = format[++i];
                //C++: std::strftime — https://en.cppreference.com/w/cpp/chrono/c/strftime
                sb.Append(directive switch
                {
                    'Y' => now.ToString("yyyy", CultureInfo.InvariantCulture),
                    'm' => now.ToString("MM", CultureInfo.InvariantCulture),
                    'd' => now.ToString("dd", CultureInfo.InvariantCulture),
                    'H' => now.ToString("HH", CultureInfo.InvariantCulture),
                    'M' => now.ToString("mm", CultureInfo.InvariantCulture),
                    'S' => now.ToString("ss", CultureInfo.InvariantCulture),
                    'b' => now.ToString("MMM", CultureInfo.CurrentCulture), //C++: strftime %b — locale-dependent (LC_TIME); gap: locale != culture
                    'a' => now.ToString("ddd", CultureInfo.CurrentCulture), //C++: strftime %a — locale-dependent (LC_TIME); gap: locale != culture
                    'V' => ISOWeek.GetWeekOfYear(now).ToString(CultureInfo.InvariantCulture), //C++: %V — ISO 8601 week of the year
                    'w' => ((int)now.DayOfWeek).ToString(CultureInfo.InvariantCulture), //C++: %w — [0 (Sunday), 6 (Saturday)]
                    _ => "%" + directive, //Gap: glibc passes unknown conversions through unchanged; only the directives above are modeled
                });
            }
            return sb.ToString();
        }

        //- path phrase resolution ---------------------------------------------------------------------
        public static string GetResolvedFilePath(string pathPhrase) //C++: zen::getResolvedFilePath (zen/resolve_path.cpp:209) — noexcept
        {
            string path = pathPhrase;

            path = ExpandMacros(path); //C++: expand before trimming!

            path = TrimWhiteSpace(path); //C++: trim(path) — remove leading/trailing whitespace before allowing misinterpretation in applyLongPathPrefix()

            /*C++: need to resolve relative paths:
                 WINDOWS:
                   - \\?\-prefix requires absolute names
                   - Volume Shadow Copy: volume name needs to be part of each file path
                   - file icon buffer (at least for extensions that are actually read from disk, like "exe")
                 WINDOWS/LINUX:
                   - detection of dependent directories, e.g. "\" and "C:\test" */
            path = TryExpandVolumeName(path); //C++: may block for slow USB sticks and idle HDDs!

            path = ResolveRelativePath(path);

            //C++: //remove trailing slash, unless volume root:
            //C++: if (const std::optional<PathComponents> pc = parsePathComponents(path)) path = appendPath(pc->rootPath, pc->relPath);
            if (ParsePathComponents(path) is PathComponents pc)
                path = FilePath.AppendPath(pc.RootPath, pc.RelPath);

            return path;
        }

        private static string ResolveRelativePath(string relativePath) //C++: anonymous namespace (zen/resolve_path.cpp:20)
        {
            if (relativePath.Length == 0)
                return relativePath;

            string pathTmp = relativePath;
            //https://linux.die.net/man/2/path_resolution
            //C++: if (!startsWith(pathTmp, FILE_NAME_SEPARATOR)) — absolute names are exactly those starting with a '/'
            if (!pathTmp.StartsWith(FilePath.FileNameSeparator))
            {
                /*C++: basic support for '~': strictly speaking this is a shell-layer feature, so "realpath()" won't handle it
                    https://www.gnu.org/software/bash/manual/html_node/Tilde-Expansion.html */
                //C++: if (startsWith(pathTmp, "~/") || pathTmp == "~")
                if (pathTmp.StartsWith("~/") || pathTmp == "~")
                {
                    try
                    {
                        string homePath = NativeSysInfo.GetUserHome(); //throw FileException
                        //C++: if (startsWith(pathTmp, "~/")) pathTmp = appendPath(homePath, pathTmp.c_str() + 2);
                        //     else pathTmp = homePath;
                        pathTmp = pathTmp.StartsWith("~/") ? FilePath.AppendPath(homePath, pathTmp[2..]) : homePath;
                    }
                    catch (FileException) { }
                    //C++: //else: error! no further processing!
                }
                else
                {
                    //C++: //we cannot use ::realpath() which only resolves *existing* relative paths!
                    //C++: if (char* dirPath = ::getcwd(nullptr, 0)) { ZEN_ON_SCOPE_EXIT(::free(dirPath)); pathTmp = appendPath(dirPath, pathTmp); }
                    try
                    {
                        pathTmp = FilePath.AppendPath(Directory.GetCurrentDirectory(), pathTmp); //C++: ::getcwd
                    }
                    catch (IOException) { } //C++: getcwd() failure => keep the relative path
                }
            }
            //C++: //get rid of some cruft (just like GetFullPathName())
            //C++: replace(pathTmp, "/./", '/'); — all occurrences
            pathTmp = pathTmp.Replace("/./", "/");

            //C++: if (endsWith(pathTmp, "/.")) { pathTmp.pop_back(); if (pathTmp.size() != 1) pathTmp.pop_back(); }
            if (pathTmp.EndsWith("/."))
            {
                pathTmp = pathTmp[..^1];
                if (pathTmp.Length != 1)
                    pathTmp = pathTmp[..^1];
                //C++: //else: keep the "/" => consider pathTmp == "/."
            }

            //C++: //what about "/../"? might be relative to symlinks => preserve!

            return pathTmp;
        }

        private static string TryExpandVolumeName(string pathPhrase) //C++: anonymous namespace (zen/resolve_path.cpp:155)
        {
            //C++: //expand volume name if possible, return original input otherwise
            //C++: // [volname]:\folder    [volname]\folder    [volname]folder    -> C:\folder
            //C++: //we only expect the [.*] pattern at the beginning => do not touch dir names like "C:\somedir\[stuff]"
            pathPhrase = TrimWhiteSpaceLeft(pathPhrase); //C++: trim(pathPhrase, TrimSide::left)

            //C++: if (startsWith(pathPhrase, Zstr('['))) return "/..." + pathPhrase;
            if (pathPhrase.StartsWith('['))
                return "/..." + pathPhrase; //Linux: the "[volname]" syntax is kept verbatim, made absolute via the "/..." prefix
            return pathPhrase;
        }

        //- path components -------------------------------------------------------------------------
        public static PathComponents? ParsePathComponents(string itemPath) //no value on error
        {
            PathComponents? DoParse(int sepCountVolumeRoot, bool rootWithSep)
            {
                //C++: assert(sepCountVolumeRoot > 0);
                //C++: const Zstring itemPathPf = appendSeparator(itemPath); //simplify analysis of root without separator
                string itemPathPf = AppendSeparator(itemPath);

                for (int i = 0; i < itemPathPf.Length; ++i)
                    if (itemPathPf[i] == FilePath.FileNameSeparator)
                        if (--sepCountVolumeRoot == 0)
                        {
                            string rootPath = rootWithSep ? itemPathPf[..(i + 1)] : itemPathPf[..i];
                            string relPath = itemPathPf[(i + 1)..].Trim(FilePath.FileNameSeparator);
                            return new PathComponents(rootPath, relPath);
                        }
                return null;
            }

            PathComponents? pc = null; //"/media/zenju/" and "/Volumes/" should not fail to parse

            if (pc is null && itemPath.StartsWith("/mnt/")) //e.g. /mnt/DEVICE_NAME
                pc = DoParse(3 /*sepCountVolumeRoot*/, false /*rootWithSep*/);

            if (pc is null && itemPath.StartsWith("/media/")) //Ubuntu: e.g. /media/zenju/DEVICE_NAME
            {
                string? username = Environment.GetEnvironmentVariable("USER");
                if (username is not null && itemPath.StartsWith("/media/" + username + "/"))
                    pc = DoParse(4 /*sepCountVolumeRoot*/, false /*rootWithSep*/);
            }

            if (pc is null && itemPath.StartsWith("/run/media/")) //CentOS, Suse: e.g. /run/media/zenju/DEVICE_NAME
            {
                string? username = Environment.GetEnvironmentVariable("USER");
                if (username is not null && itemPath.StartsWith("/run/media/" + username + "/"))
                    pc = DoParse(5 /*sepCountVolumeRoot*/, false /*rootWithSep*/);
            }

            if (pc is null && itemPath.StartsWith("/run/user/")) //Ubuntu, e.g.: /run/user/1000/gvfs/smb-share:server=192.168.62.145,share=folder
            {
                string tmp = itemPath["/run/user/".Length..];
                //C++: tmp = beforeFirst(tmp, "/gvfs/", IfNotFoundReturn::none);
                int gvfsIdx = tmp.IndexOf("/gvfs/", StringComparison.Ordinal);
                tmp = gvfsIdx < 0 ? string.Empty : tmp[..gvfsIdx];
                if (tmp.Length > 0 && tmp.All(c => char.IsDigit(c)))
                    pc = DoParse(6 /*sepCountVolumeRoot*/, false /*rootWithSep*/);
            }

            if (pc is null && itemPath.StartsWith("/"))
                pc = DoParse(1 /*sepCountVolumeRoot*/, true /*rootWithSep*/);

            return pc;
        }

        //- helpers (zen helpers, reimplemented inline) --------------------------------------------
        private static string AppendSeparator(string path)
        {
            //C++: zen::appendSeparator (zen/file_path.cpp:88): append FILE_NAME_SEPARATOR if not already
            //present. The C++ assert (path must not end with the *other* separator, '\\' on Linux) is skipped.
            if (!path.EndsWith(FilePath.FileNameSeparator))
                return path + FilePath.FileNameSeparator;
            return path;
        }

        //C++: zen::isWhiteSpace (zen/string_tools.h:120): c == ' ' || ('\t' <= c && c <= '\r')
        private static readonly char[] WhiteSpace = [' ', '\t', '\n', '\v', '\f', '\r'];

        public static string TrimWhiteSpace(string str) => str.Trim(WhiteSpace); //C++: trim(str) — TrimSide::both
        public static string TrimWhiteSpaceLeft(string str) => str.TrimStart(WhiteSpace); //C++: trim(str, TrimSide::left)
    }
}