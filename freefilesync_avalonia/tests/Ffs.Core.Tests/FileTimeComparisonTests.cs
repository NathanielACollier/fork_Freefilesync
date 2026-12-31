// *****************************************************************************
// * Unit tests for the C++ base/cmp_filetime.h port (Ffs.Core/Model/         *
// * FileTimeComparison.cs + TimeResult.cs). Expected values follow the C++    *
// * oracle.                                                                    *
// *****************************************************************************
//
// Note: the comparison.cpp helpers (Comparison.CategorizeSymlinkByTime /
// Comparison.StripExcludedDirectories / conflict texts) are internal and need a
// constructed hierarchy (AbstractPath device), so their tests land with the
// Phase 4/7 fake IAbstractFileSystem. The pure time-comparison rules below are
// the dependency-free core.

using System;
using Ffs.Core.Model;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Ffs.Core.Tests;


[TestClass]
public class SameFileTimeTests
{
    [TestMethod]
    public void EqualTimestamps_AreSame()
    {
        Assert.IsTrue(FileTimeComparison.SameFileTime(100, 100, 0u, Array.Empty<uint>()));
    }

    [TestMethod]
    public void WithinTolerance_AreSame()
    {
        Assert.IsTrue(FileTimeComparison.SameFileTime(100, 105, 10u, Array.Empty<uint>()));
    }

    [TestMethod]
    public void DifferenceEqualsTolerance_AreSame()
    {
        Assert.IsTrue(FileTimeComparison.SameFileTime(100, 110, 10u, Array.Empty<uint>()));
    }

    [TestMethod]
    public void DifferenceExceedsTolerance_AreNotSame()
    {
        Assert.IsFalse(FileTimeComparison.SameFileTime(100, 111, 10u, Array.Empty<uint>()));
    }

    [TestMethod]
    public void ReversedOperands_AreSame() //operand order is irrelevant (larger value is swapped up front)
    {
        Assert.IsTrue(FileTimeComparison.SameFileTime(105, 100, 10u, Array.Empty<uint>()));
    }

    [TestMethod]
    public void TimeShiftBridgesGap_AreSame()
    {
        //1000 vs 4600 = 3600 s apart; a 60-minute shift bridges the gap exactly
        Assert.IsTrue(FileTimeComparison.SameFileTime(1000, 4600, 0u, new uint[] { 60u }));
    }

    [TestMethod]
    public void NoTimeShift_LargeGap_AreNotSame()
    {
        Assert.IsFalse(FileTimeComparison.SameFileTime(1000, 4600, 0u, Array.Empty<uint>()));
    }

    [TestMethod]
    public void NegativeEqualTimestamps_AreSame()
    {
        Assert.IsTrue(FileTimeComparison.SameFileTime(-100, -100, 0u, Array.Empty<uint>()));
    }

    [TestMethod]
    public void NearLongMax_OverflowGuard_TreatsAsSame()
    {
        //rhs + tolerance would overflow long -> the guard short-circuits to "same" (protect against overflow!)
        Assert.IsTrue(FileTimeComparison.SameFileTime(long.MaxValue, long.MaxValue - 5, 10u, Array.Empty<uint>()));
    }
}


[TestClass]
public class CompareFileTimeTests
{
    [TestMethod]
    public void EqualTimestamps_IsEqual()
    {
        Assert.AreEqual(TimeResult.Equal, FileTimeComparison.CompareFileTime(100, 100, 0u, Array.Empty<uint>()));
    }

    [TestMethod]
    public void WithinTolerance_IsEqual()
    {
        Assert.AreEqual(TimeResult.Equal, FileTimeComparison.CompareFileTime(100, 105, 10u, Array.Empty<uint>()));
    }

    [TestMethod]
    public void LeftIsNewer()
    {
        Assert.AreEqual(TimeResult.LeftNewer, FileTimeComparison.CompareFileTime(200, 100, 0u, Array.Empty<uint>()));
    }

    [TestMethod]
    public void RightIsNewer()
    {
        Assert.AreEqual(TimeResult.RightNewer, FileTimeComparison.CompareFileTime(100, 200, 0u, Array.Empty<uint>()));
    }

    [TestMethod]
    public void NegativeLeft_IsLeftInvalid() //earlier than Jan 1st 1970
    {
        Assert.AreEqual(TimeResult.LeftInvalid, FileTimeComparison.CompareFileTime(-1, 100, 0u, Array.Empty<uint>()));
    }

    [TestMethod]
    public void NegativeRight_IsRightInvalid()
    {
        Assert.AreEqual(TimeResult.RightInvalid, FileTimeComparison.CompareFileTime(100, -1, 0u, Array.Empty<uint>()));
    }

    [TestMethod]
    public void LeftBeyondOneYear_IsLeftInvalid()
    {
        Assert.AreEqual(TimeResult.LeftInvalid,
            FileTimeComparison.CompareFileTime(FileTimeComparison.OneYearFromNow + 1, 100, 0u, Array.Empty<uint>()));
    }

    [TestMethod]
    public void RightBeyondOneYear_IsRightInvalid()
    {
        Assert.AreEqual(TimeResult.RightInvalid,
            FileTimeComparison.CompareFileTime(100, FileTimeComparison.OneYearFromNow + 1, 0u, Array.Empty<uint>()));
    }

    [TestMethod]
    public void InvalidDate_TakesPrecedenceOverNewer()
    {
        //-1 is "newer" than -200, but the invalid-date check wins
        Assert.AreEqual(TimeResult.LeftInvalid, FileTimeComparison.CompareFileTime(-1, -200, 0u, Array.Empty<uint>()));
    }

    [TestMethod]
    public void TimeShiftBridgesGap_IsEqual()
    {
        Assert.AreEqual(TimeResult.Equal, FileTimeComparison.CompareFileTime(1000, 4600, 0u, new uint[] { 60u }));
    }
}