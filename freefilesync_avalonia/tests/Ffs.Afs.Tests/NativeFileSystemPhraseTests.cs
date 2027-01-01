// *****************************************************************************
// * Unit tests for the C++ fff:: free functions port (afs/native.cpp:719-758,  *
// * Ffs.Afs/Native/NativeFileSystem.cs). Expected values follow the C++        *
// * oracle.                                                                     *
// *****************************************************************************

using System.IO;
using Ffs.Afs.Abstract;
using Ffs.Afs.Native;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Ffs.Afs.Tests;


[TestClass]
public class NativeFileSystemPhraseTests
{
    [TestMethod]
    public void AcceptsItemPathPhraseNative_EmptyIsAccepted()
    {
        //C++: eat up empty paths before other AFS implementations get a chance!
        Assert.IsTrue(NativeFileSystem.AcceptsItemPathPhraseNative(""));
        Assert.IsTrue(NativeFileSystem.AcceptsItemPathPhraseNative("   ")); //trim -> empty
    }

    [TestMethod]
    public void AcceptsItemPathPhraseNative_VolumeNameAndAbsolute()
    {
        Assert.IsTrue(NativeFileSystem.AcceptsItemPathPhraseNative("[volname]:\\folder")); //drive letter by volume name syntax
        Assert.IsTrue(NativeFileSystem.AcceptsItemPathPhraseNative("/abs/path"));
    }

    [TestMethod]
    public void AcceptsItemPathPhraseNative_RelativeIsRejected()
    {
        //C++: don't accept relative paths!!! indistinguishable from MTP paths as shown in Explorer's address bar!
        Assert.IsFalse(NativeFileSystem.AcceptsItemPathPhraseNative("rel/path"));
        Assert.IsFalse(NativeFileSystem.AcceptsItemPathPhraseNative("~/sub")); //tilde: no % macro => not expanded here
    }

    [TestMethod]
    public void CreateItemPathNative_RoundTrips()
    {
        AbstractPath itemPath = NativeFileSystem.CreateItemPathNative("  /vol/root/folder/item  "); //whitespace trimmed
        Assert.AreEqual("/vol/root/folder/item", NativeFileSystem.GetNativeItemPath(itemPath));
    }

    [TestMethod]
    public void CreateItemPathNative_RelativePhrase_JoinedWithCwd()
    {
        AbstractPath itemPath = NativeFileSystem.CreateItemPathNative("rel");
        Assert.AreEqual(FilePath.AppendPath(Directory.GetCurrentDirectory(), "rel"),
                        NativeFileSystem.GetNativeItemPath(itemPath));
    }

    [TestMethod]
    public void CreateItemPathNativeNoFormatting_BrokenPath_NullFileSystem()
    {
        //C++: assert(nativePath.empty()) — broken path syntax => null file system + default-constructed AfsPath
        AbstractPath itemPath = NativeFileSystem.CreateItemPathNativeNoFormatting("");
        Assert.IsTrue(itemPath.Device.IsNullFileSystem());
        Assert.AreEqual("", itemPath.Path.Value);
    }

    [TestMethod]
    public void CreateItemPathNativeNoFormatting_VolumeRoot()
    {
        AbstractPath itemPath = NativeFileSystem.CreateItemPathNativeNoFormatting("/");
        Assert.AreEqual("/", NativeFileSystem.GetNativeItemPath(itemPath));
    }
}