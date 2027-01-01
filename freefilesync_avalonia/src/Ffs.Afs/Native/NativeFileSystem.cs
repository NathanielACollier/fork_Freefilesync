// *****************************************************************************
// * Ported from FreeFileSync (C++) afs/native.cpp (NativeFileSystem + the      *
// * fff:: free functions)                                                       *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0           *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   The native AFS backend. NativeFileSystem implements IAbstractFileSystem by
//   delegating to the zen layer (NativeFileAccess), the path helpers (NativePath),
//   the folder traversal (NativeTraversal), the trash (NativeTrash) and the
//   streams (NativeStreams).
//   C++ free functions fff::getNativeItemPath / fff::acceptsItemPathPhraseNative /
//   fff::createItemPathNative / fff::createItemPathNativeNoFormatting
//   (native.cpp:719-758) -> public static members of this class; the phrase
//   entry points use the getResolvedFilePath/expandMacros resolver chain
//   (NativePath, §4.1).
//   Type mappings: Zstring -> string; time_t -> long; size_t -> nint;
//   std::optional<T> -> T?; std::weak_ordering -> int (-1/0/+1);
//   std::vector -> IReadOnlyList/List; std::function -> Action/delegates;
//   dynamic_cast -> C# pattern matching (is).
//   Omitted: initComForThread() (Windows COM initialization, N/A in .NET);
//   zenToAfsItemType (NativeFileAccess.GetItemType already returns the AFS enum);
//   getFileIcon/getThumbnailImage (§9.3 deferred).
//   Stubs: CopyFileForSameAfsType — needs the unported zen copyNewFile/
//   getFileFingerprint infrastructure (native.cpp:561).
//   Default interface members NOT overridden: RemoveFolderIfExistsRecursion (the
//   C++ override purely forwards to the AFS-level default), TraverseFolder,
//   CopyFileAsStream, GenerateMoveErrorMsg, GetNativeItemPath(AfsPath).
//   Divergences: the C++ getNativePath (native.cpp:410) is a public member only
//   because the fff:: free function needs it; in C# that free function is a
//   static member of this class, so GetNativePath is private (encapsulation).
//   CAVEAT: the C++ marks every virtual "const" = thread-safe access contract;
//   the C# implementations must be thread-safe.

using System;
using System.Collections.Generic;
using Ffs.Afs.Abstract;
using Ffs.Afs.Errors;

namespace Ffs.Afs.Native
{
    public sealed class NativeFileSystem : IAbstractFileSystem
    {
        private readonly string rootPath;

        //= C++: explicit NativeFileSystem(const Zstring& rootPath) (native.cpp:407)
        public NativeFileSystem(string rootPath)
        {
            this.rootPath = rootPath;
        }

        //= C++: NativeFileSystem::getNativePath (native.cpp:410) — volume root + device-relative path
        private string GetNativePath(AfsPath itemPath) => IsNullFileSystem() ? string.Empty : FilePath.AppendPath(rootPath, itemPath.Value);

        //= C++: fff::getNativeItemPath (native.cpp:753) — dynamic_cast to NativeFileSystem, else ""
        public static string GetNativeItemPath(AbstractPath itemPath) =>
            itemPath.Device is NativeFileSystem nativeDevice ? nativeDevice.GetNativePath(itemPath.Path) : string.Empty;

        //= C++: fff::acceptsItemPathPhraseNative (native.cpp:719) — "coordinate changes with getResolvedFilePath()!"
        public static bool AcceptsItemPathPhraseNative(string itemPathPhrase) //no exception
        {
            string path = NativePath.ExpandMacros(itemPathPhrase); //C++: expand before trimming!
            path = NativePath.TrimWhiteSpace(path);

            if (path.Length == 0) //C++: eat up empty paths before other AFS implementations get a chance!
                return true;

            if (path.StartsWith('[')) //C++: drive letter by volume name syntax
                return true;

            //C++: //don't accept relative paths!!! indistinguishable from MTP paths as shown in Explorer's address bar!
            return NativePath.ParsePathComponents(path) is not null;
        }

        //= C++: fff::createItemPathNative (native.cpp:736)
        public static AbstractPath CreateItemPathNative(string itemPathPhrase) //no exception
        {
            string itemPath = NativePath.GetResolvedFilePath(itemPathPhrase);
            return CreateItemPathNativeNoFormatting(itemPath);
        }

        //= C++: fff::createItemPathNativeNoFormatting (native.cpp:743)
        public static AbstractPath CreateItemPathNativeNoFormatting(string nativePath) //no exception
        {
            if (NativePath.ParsePathComponents(nativePath) is PathComponents pc) //C++: parsePathComponents -> std::optional<PathComponents>
                return new AbstractPath(new NativeFileSystem(pc.RootPath), new AfsPath(pc.RelPath));

            //C++: assert(nativePath.empty()); //broken path syntax — C# assert skipped
            return new AbstractPath(new NativeFileSystem(nativePath), new AfsPath("")); //C++: AfsPath() default-constructs to ""
        }

        //----------------------------------------------------------------------------------------------------------------
        public string GetInitPathPhrase(AfsPath itemPath) => NativePath.MakePathPhrase(GetNativePath(itemPath));

        public IReadOnlyList<string> GetPathPhraseAliases(AfsPath itemPath)
        {
            if (IsNullFileSystem())
                return Array.Empty<string>(); //C++: return {};

            return NativePath.GetPathPhraseAliases(GetNativePath(itemPath));
        }

        public string GetDisplayPath(AfsPath itemPath) => GetNativePath(itemPath); //C++: utfTo<std::wstring>(getNativePath(...))

        public bool IsNullFileSystem() => rootPath.Length == 0;

        public int CompareDeviceSameAfsType(IAbstractFileSystem afsRhs) => //C++: std::weak_ordering -> -1/0/+1
            NativePath.CompareNativePath(rootPath, ((NativeFileSystem)afsRhs).rootPath); //C++: static_cast + compareNativePath

        //----------------------------------------------------------------------------------------------------------------
        public ItemType GetItemType(AfsPath itemPath) => NativeFileAccess.GetItemType(GetNativePath(itemPath)); //throw FileException

        public ItemType? GetItemTypeIfExists(AfsPath itemPath) => NativeFileAccess.GetItemTypeIfExists(GetNativePath(itemPath)); //throw FileException

        //----------------------------------------------------------------------------------------------------------------
        //already existing: fail
        public void CreateFolderPlain(AfsPath folderPath) => NativeFileAccess.CreateDirectory(GetNativePath(folderPath)); //throw FileException, ErrorTargetExisting

        //non-recursive folder deletion:
        public void RemoveFilePlain(AfsPath filePath) => NativeFileAccess.RemoveFilePlain(GetNativePath(filePath)); //throw FileException
        public void RemoveSymlinkPlain(AfsPath linkPath) => NativeFileAccess.RemoveSymlinkPlain(GetNativePath(linkPath)); //throw FileException
        public void RemoveFolderPlain(AfsPath folderPath) => NativeFileAccess.RemoveDirectoryPlain(GetNativePath(folderPath)); //throw FileException

        //----------------------------------------------------------------------------------------------------------------
        public AbstractPath GetSymlinkResolvedPath(AfsPath linkPath) //throw FileException
        {
            string nativePath = GetNativePath(linkPath);
            string resolvedPath = NativeFileAccess.GetSymlinkResolvedPath(nativePath); //throw FileException

            PathComponents? comp = NativePath.ParsePathComponents(resolvedPath);
            if (comp is null)
                throw new FileException("Cannot determine final path for %x.".Replace("%x", FmtPath.Format(nativePath)),
                                        "Invalid path %x.".Replace("%x", FmtPath.Format(resolvedPath)));

            return new AbstractPath(new NativeFileSystem(comp.Value.RootPath), new AfsPath(comp.Value.RelPath));
        }

        public bool EqualSymlinkContentForSameAfsType(AfsPath linkPathL, AbstractPath linkPathR) //throw FileException
        {
            var nativeFsR = (NativeFileSystem)linkPathR.Device; //C++: static_cast — the caller guarantees the same device type

            SymlinkRawContent linkContentL = NativeFileAccess.GetSymlinkRawContent(GetNativePath(linkPathL)); //throw FileException
            SymlinkRawContent linkContentR = NativeFileAccess.GetSymlinkRawContent(nativeFsR.GetNativePath(linkPathR.Path)); //throw FileException

            return linkContentL.TargetPath == linkContentR.TargetPath;
        }

        //----------------------------------------------------------------------------------------------------------------
        //return value always bound:
        public InputStream GetInputStream(AfsPath filePath) => new InputStreamNative(GetNativePath(filePath)); //throw FileException, ErrorFileLocked

        //already existing: undefined behavior! (e.g. fail/overwrite/auto-rename)
        public OutputStreamImpl GetOutputStream(AfsPath filePath, ulong? streamSize, long? modTime) =>
            new OutputStreamNative(GetNativePath(filePath), streamSize, modTime); //throw FileException, ErrorTargetExisting

        //----------------------------------------------------------------------------------------------------------------
        public void TraverseFolderRecursive(IReadOnlyList<(AfsPath Path, TraverserCallback Callback)> workload, nint parallelOps)
        {
            //C++: map the AFS workload to native paths; parallelOps is dropped (single-threaded traverser)
            var initialWorkItems = new List<(string DirPath, TraverserCallback Callback)>(workload.Count);
            foreach ((AfsPath folderPath, TraverserCallback cb) in workload)
                initialWorkItems.Add((GetNativePath(folderPath), cb));

            NativeTraversal.TraverseFolderRecursive(initialWorkItems); //throw X
        }

        //----------------------------------------------------------------------------------------------------------------
        //symlink handling: follow
        //already existing: undefined behavior! (e.g. fail/overwrite/auto-rename)
        public FileCopyResult CopyFileForSameAfsType(AfsPath sourcePath, StreamAttributes sourceAttr, AbstractPath targetPath, bool copyFilePermissions, IoCallback notifyUnbufferedIO)
        {
            //C++ (native.cpp:561) requires the zen copyNewFile (unbufferedStreamCopy) + getFileFingerprint
            //(st_ino) infrastructure — not yet ported; it lands with the sync engine (Phase 2).
            throw new NotSupportedException("CopyFileForSameAfsType: requires the zen copyNewFile/getFileFingerprint infrastructure — see blueprint Phase 2.");
        }

        //symlink handling: follow
        //already existing: fail
        public void CopyNewFolderForSameAfsType(AfsPath sourcePath, AbstractPath targetPath, bool copyFilePermissions) //throw FileException
        {
            string sourcePathNative = GetNativePath(sourcePath);
            string targetPathNative = ((NativeFileSystem)targetPath.Device).GetNativePath(targetPath.Path); //C++: static_cast

            NativeFileAccess.CreateDirectory(targetPathNative); //throw FileException, ErrorTargetExisting

            try { NativeFileAccess.CopyDirectoryAttributes(sourcePathNative, targetPathNative); } //throw FileException
            catch (FileException) { } //[!] too unimportant + too frequent for external devices (C++: catch (FileError&))

            if (copyFilePermissions)
                NativeFileAccess.CopyItemPermissions(sourcePathNative, targetPathNative, ProcSymlink.Follow); //throw FileException
        }

        //already existing: fail
        public void CopySymlinkForSameAfsType(AfsPath sourcePath, AbstractPath targetPath, bool copyFilePermissions) //throw FileException
        {
            string targetPathNative = ((NativeFileSystem)targetPath.Device).GetNativePath(targetPath.Path); //C++: static_cast

            NativeFileAccess.CopySymlink(GetNativePath(sourcePath), targetPathNative); //throw FileException (cleans up a partial link itself)

            if (copyFilePermissions)
                try { NativeFileAccess.CopyItemPermissions(GetNativePath(sourcePath), targetPathNative, ProcSymlink.AsLink); } //throw FileException
                catch
                {
                    //C++: ZEN_ON_SCOPE_FAIL — remove the created symlink if the permission copy fails
                    try { NativeFileAccess.RemoveSymlinkPlain(targetPathNative); } catch (FileException) { /*C++: logExtraError*/ }
                    throw;
                }
        }

        //already existing: undefined behavior! (e.g. fail/overwrite)
        public void MoveAndRenameItemForSameAfsType(AfsPath pathFrom, AbstractPath pathTo) //throw FileException, ErrorMoveUnsupported
        {
            //C++: detecting different volumes by path is ~30x faster than a failing cross-device move
            if (CompareDeviceSameAfsType(pathTo.Device) != 0)
                throw new ErrorMoveUnsupported(((IAbstractFileSystem)this).GenerateMoveErrorMsg(pathFrom, pathTo),
                                               "Operation not supported between different devices.");

            string nativePathTarget = ((NativeFileSystem)pathTo.Device).GetNativePath(pathTo.Path); //C++: static_cast
            NativeFileAccess.MoveAndRenameItem(GetNativePath(pathFrom), nativePathTarget, replaceExisting: false); //throw FileException, ErrorMoveUnsupported
        }

        public bool SupportsPermissions(AfsPath folderPath) => NativeFileAccess.SupportsPermissions(GetNativePath(folderPath)); //throw FileException

        //----------------------------------------------------------------------------------------------------------------
        public void AuthenticateAccess(RequestPasswordFun requestPassword) { } //C++: empty (the native backend needs no authentication)

        public bool HasNativeTransactionalCopy() => false;
        //----------------------------------------------------------------------------------------------------------------

        //returns < 0 if not available
        public long GetFreeDiskSpace(AfsPath folderPath) => NativeFileAccess.GetFreeDiskSpace(GetNativePath(folderPath)); //throw FileException

        public RecycleSession CreateRecyclerSession(AfsPath folderPath) => new NativeRecycleSession(GetNativePath(folderPath));

        //fails if item is not existing
        public void MoveToRecycleBin(AfsPath itemPath) => NativeTrash.MoveToRecycleBin(GetNativePath(itemPath)); //throw FileException, RecycleBinUnavailable
    }
}