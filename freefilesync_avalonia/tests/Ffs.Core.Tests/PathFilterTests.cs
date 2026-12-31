// *****************************************************************************
// * Unit tests for the C++ base/path_filter.h + base/path_filter.cpp port      *
// * (Ffs.Core/Model/PathFilter.cs). Expected values follow the C++ oracle.     *
// *****************************************************************************

using Ffs.Core.Model;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Ffs.Core.Tests;


[TestClass]
public class NullFilterTests
{
    [TestMethod]
    public void PassFileFilter_AlwaysTrue()
    {
        var f = new NullFilter();
        Assert.IsTrue(f.PassFileFilter("anything"));
        Assert.IsTrue(f.PassFileFilter("a/b/c.txt"));
    }

    [TestMethod]
    public void PassDirFilter_AlwaysTrue()
    {
        var f = new NullFilter();
        Assert.IsTrue(f.PassDirFilter("some/dir", out _));
    }

    [TestMethod]
    public void IsNull_True()
    {
        Assert.IsTrue(new NullFilter().IsNull());
    }

    [TestMethod]
    public void CopyFilterAddingExclusion_EmptyExclusion_ReturnsNullFilter()
    {
        var result = new NullFilter().CopyFilterAddingExclusion("");
        Assert.IsInstanceOfType(result, typeof(NullFilter));
        Assert.IsTrue(result.IsNull());
    }

    [TestMethod]
    public void CopyFilterAddingExclusion_NonEmpty_ReturnsNameFilter()
    {
        var result = new NullFilter().CopyFilterAddingExclusion("*.bak");
        Assert.IsInstanceOfType(result, typeof(NameFilter));
        Assert.IsFalse(result.PassFileFilter("data.bak"));
        Assert.IsTrue(result.PassFileFilter("data.txt"));
    }
}


[TestClass]
public class NameFilterTests
{
    [TestMethod]
    public void StarInclude_MatchesEverything()
    {
        var f = new NameFilter("*", "");
        Assert.IsTrue(f.PassFileFilter("anything"));
        Assert.IsTrue(f.PassFileFilter("a/b/c.txt"));
    }

    [TestMethod]
    public void ExtensionWildcard()
    {
        var f = new NameFilter("*.txt", "");
        Assert.IsTrue(f.PassFileFilter("data.txt"));
        Assert.IsTrue(f.PassFileFilter("DATA.TXT")); //case-insensitive
        Assert.IsFalse(f.PassFileFilter("data.csv"));
    }

    [TestMethod]
    public void QuestionMarkWildcard()
    {
        var f = new NameFilter("?.txt", "");
        Assert.IsTrue(f.PassFileFilter("a.txt"));
        Assert.IsFalse(f.PassFileFilter("ab.txt")); //'?' matches exactly one char
    }

    [TestMethod]
    public void CaseInsensitive()
    {
        Assert.IsTrue(new NameFilter("Photo.JPG", "").PassFileFilter("photo.jpg"));
        Assert.IsTrue(new NameFilter("photo.jpg", "").PassFileFilter("PHOTO.JPG"));
    }

    [TestMethod]
    public void BackslashSeparatorNormalizedInFilter()
    {
        //filter phrase "a\b" normalizes to "A/B"; input "a/b" normalizes to "A/B" -> match
        var f = new NameFilter(@"a\b", "");
        Assert.IsTrue(f.PassFileFilter("a/b"));
    }

    [TestMethod]
    public void ExcludeTakesPrecedence()
    {
        var f = new NameFilter("*", "*.tmp");
        Assert.IsFalse(f.PassFileFilter("data.tmp"));
        Assert.IsTrue(f.PassFileFilter("data.txt"));
    }

    [TestMethod]
    public void FolderOnlyFilter_MatchesDirAndChildren()
    {
        var f = new NameFilter("photos/", "");
        Assert.IsTrue(f.PassDirFilter("photos", out _));
        Assert.IsTrue(f.PassFileFilter("photos/a.jpg"));   //file under matched folder
        Assert.IsFalse(f.PassFileFilter("documents/a.jpg"));
        Assert.IsFalse(f.PassDirFilter("documents", out _));
    }

    [TestMethod]
    public void FileOnlyFilter_MatchesFileNotDir()
    {
        var f = new NameFilter("logs:", "");
        Assert.IsTrue(f.PassFileFilter("logs"));
        Assert.IsFalse(f.PassDirFilter("logs", out _));    //dir itself does not pass a file-only filter
    }

    [TestMethod]
    public void MultiPhrasePipeSeparator()
    {
        var f = new NameFilter("*.txt|*.log", "");
        Assert.IsTrue(f.PassFileFilter("data.txt"));
        Assert.IsTrue(f.PassFileFilter("data.log"));
        Assert.IsFalse(f.PassFileFilter("data.csv"));
    }

    [TestMethod]
    public void MultiPhraseNewlineSeparator()
    {
        var f = new NameFilter("*.txt\n*.log", "");
        Assert.IsTrue(f.PassFileFilter("data.txt"));
        Assert.IsTrue(f.PassFileFilter("data.log"));
        Assert.IsFalse(f.PassFileFilter("data.csv"));
    }

    [TestMethod]
    public void LeadingSeparatorStripped()
    {
        var f = new NameFilter("/abc", "");
        Assert.IsTrue(f.PassFileFilter("abc"));
    }

    [TestMethod]
    public void EmptyFilter_MatchesNothing()
    {
        var f = new NameFilter("", "");
        Assert.IsFalse(f.PassFileFilter("abc"));
        Assert.IsFalse(f.PassDirFilter("abc", out _));
    }

    [TestMethod]
    public void StaticIsNull()
    {
        Assert.IsTrue(NameFilter.IsNull("*", ""));
        Assert.IsTrue(NameFilter.IsNull(" * ", "   "));    //whitespace is trimmed
        Assert.IsFalse(NameFilter.IsNull("*.txt", ""));
        Assert.IsFalse(NameFilter.IsNull("*", "*.tmp"));
    }

    [TestMethod]
    public void IsNull_Instance()
    {
        Assert.IsTrue(new NameFilter("*", "").IsNull());
        Assert.IsFalse(new NameFilter("*.txt", "").IsNull());
        Assert.IsFalse(new NameFilter("*", "*.tmp").IsNull());
    }

    [TestMethod]
    public void CopyFilterAddingExclusion_DoesNotMutateOriginal()
    {
        var original = new NameFilter("*", "");
        var copy = original.CopyFilterAddingExclusion("*.bak");
        Assert.IsFalse(copy.PassFileFilter("data.bak"));    //copy carries the exclusion
        Assert.IsTrue(original.PassFileFilter("data.bak")); //original is unchanged
        Assert.IsTrue(copy.PassFileFilter("data.txt"));
    }

    [TestMethod]
    public void AddExclusion()
    {
        var f = new NameFilter("*", "");
        f.AddExclusion("*.bak");
        Assert.IsFalse(f.PassFileFilter("data.bak"));
        Assert.IsTrue(f.PassFileFilter("data.txt"));
    }
}


[TestClass]
public class CombinedFilterTests
{
    [TestMethod]
    public void PassFileFilter_AndSemantics()
    {
        //both filters must match (logical and)
        var f = new CombinedFilter(new NameFilter("*a*", ""), new NameFilter("*b*", ""));
        Assert.IsTrue(f.PassFileFilter("abc"));  //contains 'a' and 'b'
        Assert.IsFalse(f.PassFileFilter("ccc")); //contains neither
    }

    [TestMethod]
    public void PassDirFilter_SecondDecides_WhenFirstPasses()
    {
        var f = new CombinedFilter(new NameFilter("photos/", ""), new NameFilter("*.txt", ""));
        bool result = f.PassDirFilter("photos", out bool hint);
        Assert.IsFalse(result); //second ("*.txt") does not match the dir itself...
        Assert.IsTrue(hint);    //...but its children might match
    }

    [TestMethod]
    public void PassDirFilter_HintRefined_WhenFirstFails()
    {
        //first hints "children might match", second prunes -> combined hint is false
        var f = new CombinedFilter(new NameFilter("*.txt", ""), new NameFilter("abc", ""));
        bool result = f.PassDirFilter("photos", out bool hint);
        Assert.IsFalse(result);
        Assert.IsFalse(hint);
    }

    [TestMethod]
    public void IsNull_False()
    {
        //a CombinedFilter is only ever built from two non-null filters
        var f = new CombinedFilter(new NameFilter("*.txt", ""), new NameFilter("*.log", ""));
        Assert.IsFalse(f.IsNull());
    }

    [TestMethod]
    public void CopyFilterAddingExclusion_AddsToFirst()
    {
        var f = new CombinedFilter(new NameFilter("*a*", ""), new NameFilter("*b*", ""));
        var copy = f.CopyFilterAddingExclusion("*.bak");
        Assert.IsInstanceOfType(copy, typeof(CombinedFilter));
        Assert.IsTrue(copy.PassFileFilter("abc"));
        Assert.IsFalse(copy.PassFileFilter("ab.bak")); //exclusion was added to the first filter
        Assert.IsTrue(f.PassFileFilter("ab.bak"));      //original is unchanged
    }
}


[TestClass]
public class PathFiltersTests
{
    [TestMethod]
    public void ConstructFilter_BothNull_ReturnsNullFilter()
    {
        var f = PathFilters.ConstructFilter("*", "", "*", "");
        Assert.IsInstanceOfType(f, typeof(NullFilter));
        Assert.IsTrue(f.IsNull());
        Assert.IsTrue(f.PassFileFilter("anything"));
    }

    [TestMethod]
    public void ConstructFilter_GlobalNull_UsesLocal()
    {
        var f = PathFilters.ConstructFilter("*", "*.tmp", "*.txt", "");
        Assert.IsInstanceOfType(f, typeof(NameFilter));
        Assert.IsTrue(f.PassFileFilter("data.txt"));
        Assert.IsFalse(f.PassFileFilter("data.tmp"));
    }

    [TestMethod]
    public void ConstructFilter_LocalNull_UsesGlobal()
    {
        var f = PathFilters.ConstructFilter("*.txt", "*.bak", "*", "");
        Assert.IsInstanceOfType(f, typeof(NameFilter));
        Assert.IsTrue(f.PassFileFilter("data.txt"));
        Assert.IsFalse(f.PassFileFilter("data.bak"));
    }

    [TestMethod]
    public void ConstructFilter_BothNonNull_CombinesWithAnd()
    {
        //global + local filters are combined via "logical and" (norm_filter.h)
        var f = PathFilters.ConstructFilter("*a*", "", "*b*", "");
        Assert.IsInstanceOfType(f, typeof(CombinedFilter));
        Assert.IsTrue(f.PassFileFilter("abc"));
        Assert.IsFalse(f.PassFileFilter("ccc"));
    }
}


[TestClass]
public class PathFilterCompareTests
{
    [TestMethod]
    public void NullFilters_AreEqual()
    {
        Assert.AreEqual(0, PathFilter.Compare(new NullFilter(), new NullFilter()));
    }

    [TestMethod]
    public void EqualNameFilters_AreZero()
    {
        Assert.AreEqual(0, PathFilter.Compare(new NameFilter("*.txt", ""), new NameFilter("*.txt", "")));
    }

    [TestMethod]
    public void DifferentNameFilters_NonZero()
    {
        Assert.AreNotEqual(0, PathFilter.Compare(new NameFilter("*.txt", ""), new NameFilter("*.log", "")));
    }

    [TestMethod]
    public void DifferentTypes_NonZero()
    {
        Assert.AreNotEqual(0, PathFilter.Compare(new NullFilter(), new NameFilter("*.txt", "")));
        Assert.AreNotEqual(0, PathFilter.Compare(new NameFilter("*.txt", ""), new NullFilter()));
    }

    [TestMethod]
    public void Null_SortsBeforeAny()
    {
        var f = new NameFilter("*.txt", "");
        Assert.AreEqual(-1, PathFilter.Compare(null, f));
        Assert.AreEqual(1, PathFilter.Compare(f, null));
        Assert.AreEqual(0, PathFilter.Compare(null, null));
    }

    [TestMethod]
    public void TypeOrdering_CombinedBeforeNameBeforeNull()
    {
        var combined = new CombinedFilter(new NameFilter("*.txt", ""), new NameFilter("*.log", ""));
        var name = new NameFilter("*.txt", "");
        var nullF = new NullFilter();
        Assert.IsTrue(PathFilter.Compare(combined, name) < 0);
        Assert.IsTrue(PathFilter.Compare(name, nullF) < 0);
        Assert.IsTrue(PathFilter.Compare(combined, nullF) < 0);
    }
}