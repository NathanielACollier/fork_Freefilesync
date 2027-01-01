// *****************************************************************************
// * Unit tests for the C++ zen/resolve_path.cpp + zen/file_path.cpp port       *
// * (Ffs.Afs/Native/NativePath.cs). Expected values follow the C++ oracle.     *
// *****************************************************************************
//
// Environment-dependent behavior (%<envvar> macros, "~") is tested by setting
// process environment variables inside try/finally; MSTest runs an assembly's
// tests sequentially by default, [DoNotParallelize] keeps this class from ever
// overlapping with others. Time macros assert the strftime *format* only —
// their values depend on the current time (the C++ has the same property).

using System;
using System.IO;
using System.Text.RegularExpressions;
using Ffs.Afs.Abstract;
using Ffs.Afs.Native;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Ffs.Afs.Tests;


[TestClass]
[DoNotParallelize]
public class NativePathTests
{
    //- ExpandMacros ------------------------------------------------------------------------------

    [TestMethod]
    public void ExpandMacros_WithoutMacro_ReturnsOriginal()
    {
        Assert.AreEqual("no macros here", NativePath.ExpandMacros("no macros here"));
        Assert.AreEqual("50% off", NativePath.ExpandMacros("50% off"));         //single %: no closing separator
        Assert.AreEqual("%", NativePath.ExpandMacros("%"));                     //lone separator
        Assert.AreEqual("%unresolved", NativePath.ExpandMacros("%unresolved")); //opening separator without a pair
    }

    [TestMethod]
    public void ExpandMacros_UnresolvedMacro_KeptVerbatim()
    {
        //C++: unresolved macros are left in place (prefix + MACRO_SEP + potentialMacro + expandMacros(MACRO_SEP + postfix))
        Assert.AreEqual("%FFS_NO_SUCH_VAR_9X%", NativePath.ExpandMacros("%FFS_NO_SUCH_VAR_9X%"));
        Assert.AreEqual("%FFS_NO_SUCH_VAR_9X%/sub", NativePath.ExpandMacros("%FFS_NO_SUCH_VAR_9X%/sub"));
        Assert.AreEqual("pre%FFS_NO_SUCH_VAR_9X%post", NativePath.ExpandMacros("pre%FFS_NO_SUCH_VAR_9X%post"));
    }

    [TestMethod]
    public void ExpandMacros_EnvVar_Resolves()
    {
        //C++: //try to resolve as environment variables — getEnvironmentVar(macro)
        string? backup = Environment.GetEnvironmentVariable("FFS_TEST_MACRO_HOME");
        try
        {
            Environment.SetEnvironmentVariable("FFS_TEST_MACRO_HOME", "/tmp/ffs_test_home");
            Assert.AreEqual("/tmp/ffs_test_home", NativePath.ExpandMacros("%FFS_TEST_MACRO_HOME%"));
            Assert.AreEqual("/tmp/ffs_test_home/sub", NativePath.ExpandMacros("%FFS_TEST_MACRO_HOME%/sub"));
            Assert.AreEqual("x/tmp/ffs_test_home", NativePath.ExpandMacros("x%FFS_TEST_MACRO_HOME%"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("FFS_TEST_MACRO_HOME", backup); //null => unset (restore)
        }
    }

    [TestMethod]
    public void ExpandMacros_TimeMacros_Format()
    {
        //C++: strftime-based; assert the format only (values depend on the current time)
        Assert.IsTrue(Regex.IsMatch(NativePath.ExpandMacros("%Date%"), @"^\d{4}-\d{2}-\d{2}$"));
        Assert.IsTrue(Regex.IsMatch(NativePath.ExpandMacros("%Time%"), @"^\d{6}$"));
        Assert.IsTrue(Regex.IsMatch(NativePath.ExpandMacros("%TimeStamp%"), @"^\d{4}-\d{2}-\d{2} \d{6}$"));
        Assert.IsTrue(Regex.IsMatch(NativePath.ExpandMacros("%Year%"), @"^\d{4}$"));
        Assert.IsTrue(Regex.IsMatch(NativePath.ExpandMacros("%Month%"), @"^(0[1-9]|1[0-2])$"));
        Assert.IsTrue(Regex.IsMatch(NativePath.ExpandMacros("%Day%"), @"^(0[1-9]|[12]\d|3[01])$"));
        Assert.IsTrue(Regex.IsMatch(NativePath.ExpandMacros("%Hour%"), @"^([01]\d|2[0-3])$"));
        Assert.IsTrue(Regex.IsMatch(NativePath.ExpandMacros("%Min%"), @"^[0-5]\d$"));
        Assert.IsTrue(Regex.IsMatch(NativePath.ExpandMacros("%Sec%"), @"^[0-5]\d$"));
    }

    [TestMethod]
    public void ExpandMacros_WeekMacros_Format()
    {
        //C++: %V = ISO 8601 week of the year; %WeekDay = day within the local week [1..7]
        Assert.IsTrue(Regex.IsMatch(NativePath.ExpandMacros("%Week%"), @"^(0[1-9]|[1-4]\d|5[0-3])$"));
        Assert.IsTrue(Regex.IsMatch(NativePath.ExpandMacros("%WeekDay%"), @"^[1-7]$"));
        //C++: %b/%a — locale-dependent names (e.g. "Jan", "Mon")
        Assert.IsFalse(string.IsNullOrEmpty(NativePath.ExpandMacros("%MonthName%")));
        Assert.IsFalse(string.IsNullOrEmpty(NativePath.ExpandMacros("%WeekDayName%")));
    }

    [TestMethod]
    public void ExpandMacros_MacroNames_AreCaseInsensitive()
    {
        //C++: equalAsciiNoCase; internal macros win over same-named environment variables
        Assert.IsTrue(Regex.IsMatch(NativePath.ExpandMacros("%year%"), @"^\d{4}$"));
        Assert.IsTrue(Regex.IsMatch(NativePath.ExpandMacros("%DATE%"), @"^\d{4}-\d{2}-\d{2}$"));
    }

    //- GetResolvedFilePath -------------------------------------------------------------------------

    [TestMethod]
    public void GetResolvedFilePath_Absolute_UnderRoot()
    {
        Assert.AreEqual("/abs/path", NativePath.GetResolvedFilePath("/abs/path"));
        Assert.AreEqual("/", NativePath.GetResolvedFilePath("/"));
    }

    [TestMethod]
    public void GetResolvedFilePath_CruftRemoved()
    {
        //C++: replace(pathTmp, "/./", '/') + trailing "/." removal (just like GetFullPathName())
        Assert.AreEqual("/a/b", NativePath.GetResolvedFilePath("/a/./b"));
        Assert.AreEqual("/a", NativePath.GetResolvedFilePath("/a/."));
        Assert.AreEqual("/", NativePath.GetResolvedFilePath("/.")); //C++: keep the "/" => consider pathTmp == "/."
        Assert.AreEqual("/a/../b", NativePath.GetResolvedFilePath("/a/../b")); //C++: "/../" might be relative to symlinks => preserve!
    }

    [TestMethod]
    public void GetResolvedFilePath_Relative_JoinedWithCwd()
    {
        //C++: ::getcwd + appendPath ("we cannot use ::realpath() which only resolves *existing* relative paths!")
        Assert.AreEqual(FilePath.AppendPath(Directory.GetCurrentDirectory(), "rel/path"),
                        NativePath.GetResolvedFilePath("rel/path"));
    }

    [TestMethod]
    public void GetResolvedFilePath_Tilde_ExpandsToHome()
    {
        //C++: basic support for '~' (a shell-layer feature) via getUserHome()
        string? homeBackup = Environment.GetEnvironmentVariable("HOME");
        try
        {
            Environment.SetEnvironmentVariable("HOME", "/tmp/ffs_test_home");
            Assert.AreEqual("/tmp/ffs_test_home/sub", NativePath.GetResolvedFilePath("~/sub"));
            Assert.AreEqual("/tmp/ffs_test_home", NativePath.GetResolvedFilePath("~"));
            Assert.AreEqual("/tmp/ffs_test_home", NativePath.GetResolvedFilePath("~/"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("HOME", homeBackup); //null => unset (restore)
        }
    }

    [TestMethod]
    public void GetResolvedFilePath_VolumeName_MadeAbsolute()
    {
        //C++: tryExpandVolumeName — "[volname]:\folder" -> "/...[volname]:\folder" on Linux
        Assert.AreEqual("/...[volname]:\\folder", NativePath.GetResolvedFilePath("[volname]:\\folder"));
        //C++: "[.*]" only expected at the beginning => dir names like "C:\somedir\[stuff]" stay untouched
        Assert.AreEqual(FilePath.AppendPath(Directory.GetCurrentDirectory(), "C:\\somedir/[stuff]"),
                        NativePath.GetResolvedFilePath("C:\\somedir/[stuff]"));
    }

    [TestMethod]
    public void GetResolvedFilePath_TrailingSpace_Semantics()
    {
        //C++: trim() removes leading/trailing whitespace — protecting legit trailing blanks is
        //MakePathPhrase's job ("path " -> "path/"), not the resolver's
        Assert.AreEqual("/path", NativePath.GetResolvedFilePath("/path "));    //trailing blank trimmed
        Assert.AreEqual("/path ", NativePath.GetResolvedFilePath("/path /"));   //blank before a separator survives
    }

    [TestMethod]
    public void GetResolvedFilePath_ExpandsMacrosBeforeTrimming()
    {
        //C++: path = expandMacros(path); //expand before trimming!
        string? backup = Environment.GetEnvironmentVariable("FFS_TEST_MACRO_HOME");
        try
        {
            Environment.SetEnvironmentVariable("FFS_TEST_MACRO_HOME", "/tmp/ffs_test_home "); //trailing blank
            //the expanded blank is then removed by the subsequent trim(path)
            Assert.AreEqual("/tmp/ffs_test_home", NativePath.GetResolvedFilePath("%FFS_TEST_MACRO_HOME%"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("FFS_TEST_MACRO_HOME", backup); //null => unset (restore)
        }
    }

    //- path helpers ported earlier (smoke tests) ----------------------------------------------------

    [TestMethod]
    public void MakePathPhrase_TrailingSpace_Survives()
    {
        Assert.AreEqual("path /", NativePath.MakePathPhrase("path ")); //C++: append FILE_NAME_SEPARATOR — the blank survives!
        Assert.AreEqual("path", NativePath.MakePathPhrase("path"));
    }

    [TestMethod]
    public void ParsePathComponents_RootsAndRelPaths()
    {
        PathComponents? pc = NativePath.ParsePathComponents("/foo/bar");
        Assert.IsNotNull(pc);
        Assert.AreEqual("/", pc.Value.RootPath);
        Assert.AreEqual("foo/bar", pc.Value.RelPath);

        pc = NativePath.ParsePathComponents("/");
        Assert.IsNotNull(pc);
        Assert.AreEqual("/", pc.Value.RootPath);
        Assert.AreEqual("", pc.Value.RelPath);

        Assert.IsNull(NativePath.ParsePathComponents("rel")); //relative: no volume root
    }

    [TestMethod]
    public void CompareNativePath_Ordinal()
    {
        Assert.AreEqual(0, NativePath.CompareNativePath("/a", "/a"));
        Assert.AreEqual(-1, NativePath.CompareNativePath("/a", "/b"));
        Assert.AreEqual(1, NativePath.CompareNativePath("/b", "/a"));
    }
}