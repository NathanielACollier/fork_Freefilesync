// *****************************************************************************
// * Ported from FreeFileSync (C++) afs/native.cpp (anonymous-namespace        *
// * traversal helpers + SingleFolderTraverser) + afs/abstract_impl.h          *
// * (tryReportingDirError / tryReportingItemError)                            *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#):
//   getDirContentFlat / getItemDetails / getSymlinkTargetDetails /
//   SingleFolderTraverser / traverseFolderRecursiveNative -> this internal
//   helper class; tryReportingDirError / tryReportingItemError (abstract_impl.h)
//   -> TryReportingDirError / TryReportingItemError. NativeFileSystem maps the
//   AFS workload to native paths and calls TraverseFolderRecursive.
//   Type mappings: Zstring -> string; time_t -> long (epoch seconds);
//   uint64_t -> ulong; size_t -> nint; std::vector -> IReadOnlyList/List;
//   std::shared_ptr<TraverserCallback> -> TraverserCallback?; anonymous-
//   namespace helpers -> internal static; std::function -> Action.
//   Omitted: initComForThread() (Windows COM initialization, N/A in .NET);
//   zenToAfsItemType (NativeFileAccess.GetItemType already returns the AFS enum).
//
//   .NET / POSIX divergences (empirically probed; see NativeFileAccess.cs):
//     * File.GetAttributes has lstat semantics (a symlink reports ReparsePoint,
//       including broken symlinks), so item-type detection matches
//       S_ISLNK/S_ISDIR; a symlink to a directory reports BOTH Directory and
//       ReparsePoint, so ReparsePoint is tested FIRST (as in GetItemTypeImpl).
//     * File.GetLastWriteTimeUtc is lstat (it does NOT follow symlinks) — this
//       matches getItemDetails (lstat st_mtime). GetSymlinkTargetDetails must
//       replicate stat() (follow the link): the link is resolved with
//       File.ResolveLinkTarget and the TARGET is statted, where lstat == stat.
//     * FileInfo.Length throws FileNotFoundException for directories (and for
//       symlinks pointing at directories) in this environment, whereas the C++
//       lstat returns st_size for every item. The traversal consumes FileSize
//       for regular files ONLY (folders go through OnFolder; the symlink case
//       carries ModTime only), so FileSize is queried for regular files alone
//       and 0 is returned for folders/symlinks (unused — gap).
//     * filePrint (the st_ino-derived fingerprint via getFileFingerprint) has no
//       managed equivalent — 0 is returned (gap; consistent with NativeStreams).
//     * getDirContentFlat: C++ distinguishes opendir ("Cannot open directory")
//       from readdir ("Cannot read directory") failures and guards against an
//       empty item name; Directory.EnumerateFileSystemEntries conflates them —
//       a single "Cannot open directory %x." message is used (gap).
//     * getSymlinkTargetDetails: C++ reports a stat() failure as "Cannot resolve
//       symbolic link %x.". The .NET code resolves the link first, so a broken
//       link surfaces as a stats failure on the (missing) target — same message.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Ffs.Afs.Abstract;
using Ffs.Afs.Errors;
using IoFileInfo = System.IO.FileInfo; //resolve the FileInfo collision: bare FileInfo is the AFS type (constructed via target-typed new in the OnFile calls)

namespace Ffs.Afs.Native
{
    //= item details from a single lstat/stat (C++: FsItemDetails, native.cpp:171, anonymous namespace)
    internal readonly record struct FsItemDetails(ItemType Type, long ModTime, ulong FileSize, ulong FilePrint)
    {
    }

    internal static class NativeTraversal
    {
        //- C++: getDirContentFlat (native.cpp:99) — the flat directory listing, item names only
        internal static IReadOnlyList<string> GetDirContentFlat(string dirPath) //throw FileException
        {
            try
            {
                //C++: opendir + readdir, skipping "." and "..". .NET's EnumerateFileSystemEntries
                //never returns "."/".." itself. GAP: C++ distinguishes opendir ("Cannot open
                //directory") from readdir ("Cannot read directory") failures + guards against an
                //empty item name; EnumerateFileSystemEntries conflates them (single message).
                return Directory.EnumerateFileSystemEntries(dirPath)
                    .Select(FilePath.GetItemName)
                    .ToList();
            }
            catch (Exception e)
            {
                throw new FileException("Cannot open directory %x.".Replace("%x", FmtPath.Format(dirPath)), e.Message);
            }
        }

        //- C++: getItemDetails (native.cpp:178) — lstat, does NOT resolve symlinks
        internal static FsItemDetails GetItemDetails(string itemPath) //throw FileException
        {
            try
            {
                //C++: lstat + S_ISLNK/S_ISDIR. C#: File.GetAttributes = lstat semantics (probed).
                FileAttributes attrs = File.GetAttributes(itemPath);
                ItemType type = attrs.HasFlag(FileAttributes.ReparsePoint) ? ItemType.Symlink //C++: S_ISLNK (broken symlinks included)
                             : attrs.HasFlag(FileAttributes.Directory) ? ItemType.Folder      //C++: S_ISDIR
                             : ItemType.File;
                long modTime = new DateTimeOffset(File.GetLastWriteTimeUtc(itemPath)).ToUnixTimeSeconds(); //C++: lstat st_mtime
                //GAP: C++ returns st_size for every item (lstat). FileInfo.Length throws for directories
                //(and symlink->directory) here; FileSize is consumed for regular files only, so it is
                //queried for regular files alone (0 for folder/symlink — unused by the traversal).
                ulong fileSize = type == ItemType.File ? (ulong)new IoFileInfo(itemPath).Length : 0;
                //GAP: filePrint (getFileFingerprint(st_ino)) has no managed equivalent — 0.
                return new FsItemDetails(type, modTime, fileSize, 0);
            }
            catch (Exception e)
            {
                //C++: THROW_LAST_FILE_ERROR("Cannot read file attributes of %x.", "lstat")
                throw new FileException("Cannot read file attributes of %x.".Replace("%x", FmtPath.Format(itemPath)), e.Message);
            }
        }

        //- C++: getSymlinkTargetDetails (native.cpp:193) — stat, FOLLOWS symlinks
        internal static FsItemDetails GetSymlinkTargetDetails(string linkPath) //throw FileException
        {
            try
            {
                //C++: stat (follows the symlink). .NET has no "stat following symlinks" API
                //(File.GetAttributes is lstat), so the link is resolved to its final target and
                //the TARGET is statted — there, lstat == stat (the target is not a symlink).
                var target = File.ResolveLinkTarget(linkPath, returnFinalTarget: true);
                string targetPath = target?.FullName ?? linkPath; //non-symlink (not reached by the traversal): stat the path itself

                //GAP: a broken link makes GetAttributes throw on the (missing) target — matching the
                //C++ stat() failure, both surface as "Cannot resolve symbolic link %x." below.
                FileAttributes attrs = File.GetAttributes(targetPath);
                ItemType targetType = attrs.HasFlag(FileAttributes.Directory) ? ItemType.Folder : ItemType.File; //C++: S_ISDIR ? folder : file

                long modTime = new DateTimeOffset(File.GetLastWriteTimeUtc(targetPath)).ToUnixTimeSeconds(); //C++: stat st_mtime (target's)
                //GAP: FileInfo.Length throws for a directory target; folder-target FileSize is unused
                //(the traversal reports followed folder symlinks through OnFolder), so it is queried
                //for file targets alone.
                ulong fileSize = targetType == ItemType.File ? (ulong)new IoFileInfo(targetPath).Length : 0;
                //GAP: filePrint — C++: folder -> 0, file -> getFileFingerprint(st_ino). No managed
                //equivalent — 0 for both.
                return new FsItemDetails(targetType, modTime, fileSize, 0);
            }
            catch (Exception e)
            {
                //C++: catch (const SysError&) from stat -> FileError("Cannot resolve symbolic link %x.")
                throw new FileException("Cannot resolve symbolic link %x.".Replace("%x", FmtPath.Format(linkPath)), e.Message);
            }
        }

        //- C++: tryReportingDirError (abstract_impl.h:15) — returns "" on success, the ignored error message otherwise
        internal static string TryReportingDirError(Action cmd /*throw FileException, X*/, TraverserCallback cb /*throw X*/)
        {
            for (nint retryNumber = 0; ; ++retryNumber)
                try
                {
                    cmd(); //throw FileException, X
                    return string.Empty;
                }
                catch (FileException e)
                {
                    switch (cb.ReportDirError(new TraverserCallback.ErrorInfo(e.Message, Stopwatch.GetTimestamp(), retryNumber))) //throw X
                    {
                        case TraverserCallback.HandleError.Ignore:
                            return e.Message;
                        case TraverserCallback.HandleError.Retry:
                            break; //continue with the loop
                    }
                }
        }

        //- C++: tryReportingItemError (abstract_impl.h:37) — "true" on success, "false" if the error was ignored
        internal static bool TryReportingItemError(Action cmd /*throw FileException*/, TraverserCallback callback, string itemName /*throw X*/)
        {
            for (nint retryNumber = 0; ; ++retryNumber)
                try
                {
                    cmd(); //throw FileException
                    return true;
                }
                catch (FileException e)
                {
                    switch (callback.ReportItemError(new TraverserCallback.ErrorInfo(e.Message, Stopwatch.GetTimestamp(), retryNumber), itemName)) //throw X
                    {
                        case TraverserCallback.HandleError.Retry:
                            break;
                        case TraverserCallback.HandleError.Ignore:
                            return false;
                    }
                }
        }

        //- C++: traverseFolderRecursiveNative (native.cpp:303) + SingleFolderTraverser (native.cpp:216).
        //  C++ traverseFolderRecursiveNative ignores its parallelOps argument (it just constructs the
        //  single-threaded SingleFolderTraverser); the C++ SingleFolderTraverser constructor takes only
        //  the workload — parallelOps is dropped at the NativeFileSystem.TraverseFolderRecursive level.
        //  QUORK: a LIFO worklist; a retried TryReportingDirError re-runs TraverseWithException, re-pushing
        //  subfolders onto the shared worklist (possible duplicates — faithful to C++; reachable only with
        //  a custom Retry-returning callback).
        internal static void TraverseFolderRecursive(IReadOnlyList<(string DirPath, TraverserCallback Callback)> workload /*throw X*/)
        {
            List<(string DirPath, TraverserCallback Callback)> worklist = [];
            foreach ((string dirPath, TraverserCallback cb) in workload)
                worklist.Add((dirPath, cb));

            while (worklist.Count > 0)
            {
                (string DirPath, TraverserCallback Callback) wi = worklist[^1]; //C++: yes, no strong exception guarantee (std::bad_alloc)
                worklist.RemoveAt(worklist.Count - 1);

                TryReportingDirError(() => TraverseWithException(wi.DirPath, wi.Callback, worklist), wi.Callback);
            }
        }

        //- C++: SingleFolderTraverser::traverseWithException (native.cpp:240)
        private static void TraverseWithException(string dirPath, TraverserCallback cb, List<(string DirPath, TraverserCallback Callback)> worklist) //throw FileException, X
        {
            foreach (string itemName in GetDirContentFlat(dirPath)) //throw FileException
            {
                string itemPath = FilePath.AppendPath(dirPath, itemName);

                FsItemDetails itemDetails = default;
                if (!TryReportingItemError(() => itemDetails = GetItemDetails(itemPath), cb, itemName))
                    continue; //ignore the error: skip the file

                switch (itemDetails.Type)
                {
                    case ItemType.File:
                        //target-typed new: the AFS FileInfo (constructed without naming the type, avoiding
                        //the FileInfo collision with System.IO.FileInfo)
                        cb.OnFile(new(itemName, itemDetails.FileSize, itemDetails.ModTime, itemDetails.FilePrint, false /*isFollowedSymlink*/)); //throw X
                        break;

                    case ItemType.Folder:
                        TraverserCallback? cbSub = cb.OnFolder(new FolderInfo(itemName, false /*isFollowedSymlink*/)); //throw X
                        if (cbSub is not null)
                            worklist.Add((itemPath, cbSub));
                        break;

                    case ItemType.Symlink:
                        switch (cb.OnSymlink(new SymlinkInfo(itemName, itemDetails.ModTime))) //throw X
                        {
                            case TraverserCallback.HandleLink.Follow:
                            {
                                FsItemDetails targetDetails = default;
                                if (!TryReportingItemError(() => targetDetails = GetSymlinkTargetDetails(itemPath), cb, itemName))
                                    continue;

                                if (targetDetails.Type == ItemType.Folder)
                                {
                                    TraverserCallback? cbSub2 = cb.OnFolder(new FolderInfo(itemName, true /*isFollowedSymlink*/)); //throw X
                                    if (cbSub2 is not null)
                                        worklist.Add((itemPath, cbSub2)); //the symlink may link to a different volume!
                                }
                                else //a file or named pipe, etc.
                                    cb.OnFile(new(itemName, targetDetails.FileSize, targetDetails.ModTime, targetDetails.FilePrint, true /*isFollowedSymlink*/)); //throw X
                            }
                            break;

                            case TraverserCallback.HandleLink.Skip:
                                break;
                        }
                        break;
                }
            }
        }
    }
}