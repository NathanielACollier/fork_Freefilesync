// *****************************************************************************
// * Ported from FreeFileSync (C++) afs/abstract.h + afs/abstract.cpp         *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes (C++ -> C#): the C++ STATIC conveniences of "struct
// AbstractFileSystem" (abstract.h:46) -> this static class. The C++ VIRTUALS
// live in IAbstractFileSystem; the nested types are top-level types in
// Abstract/. Type mappings: AfsDevice -> IAbstractFileSystem; time_t -> long;
// size_t -> nint; FingerPrint (uint64_t) -> ulong; std::weak_ordering -> int;
// std::optional<T> -> T?; std::function -> Action/delegates; typeid ->
// GetType(); RingBuffer -> List; std::vector/std::pair ->
// IReadOnlyList<(,)>; i18n _() -> literal English + TODO (Phase 5).
// Omitted (§9.3): getFileIcon/getThumbnailImage. Stubs:
// CopyFileTransactional (needs unported zen GUID/CRC/Unicode infrastructure,
// Phase 2).

using System;
using System.Collections.Generic;
using Ffs.Afs.Errors;

namespace Ffs.Afs.Abstract
{
    public static class AbstractFileSystem
    {
        //=============== convenience =================
        public static string GetItemName(AbstractPath itemPath) { /*C++: assert(getParentPath(itemPath)); — device root has no item name*/ return GetItemName(itemPath.Path); }
        public static string GetItemName(AfsPath itemPath)
        {
            //C++: afterLast(itemPath.value, FILE_NAME_SEPARATOR, IfNotFoundReturn::all) => whole string if separator absent
            int idx = itemPath.Value.LastIndexOf(FilePath.FileNameSeparator);
            return idx < 0 ? itemPath.Value : itemPath.Value[(idx + 1)..];
        }

        public static bool IsNullPath(AbstractPath itemPath) { return IsNullDevice(itemPath.Device) /*&& itemPath.afsPath.value.empty()*/; }

        public static AbstractPath AppendRelPath(AbstractPath itemPath, string relPath)
        {
            return new AbstractPath(itemPath.Device, new AfsPath(FilePath.AppendPath(itemPath.Path.Value, relPath)));
        }

        public static AbstractPath? GetParentPath(AbstractPath itemPath)
        {
            AfsPath? parentPath = GetParentPath(itemPath.Path);
            if (parentPath is not null)
                return new AbstractPath(itemPath.Device, parentPath.Value);

            return null;
        }

        public static AfsPath? GetParentPath(AfsPath itemPath)
        {
            if (itemPath.Value.Length != 0)
            {
                //C++: beforeLast(itemPath.value, FILE_NAME_SEPARATOR, IfNotFoundReturn::none) => "" if separator absent
                int idx = itemPath.Value.LastIndexOf(FilePath.FileNameSeparator);
                return new AfsPath(idx < 0 ? string.Empty : itemPath.Value[..idx]);
            }

            return null;
        }
        //=============================================

        public static int CompareDevice(IAbstractFileSystem lhs, IAbstractFileSystem rhs)
        {
            //note: in worst case, order is guaranteed to be stable only during each program run
            //caveat: typeid returns static type for pointers, dynamic type for references!!!
            //C++: std::type_index(typeid(...)); C# uses ordinal comparison of the runtime type name
            //     (stable across runs — a deliberate, noted improvement; see PathFilter.Compare).
            int cmp = string.CompareOrdinal(lhs.GetType().FullName, rhs.GetType().FullName);
            if (cmp != 0)
                return cmp;

            return lhs.CompareDeviceSameAfsType(rhs);
        }

        public static bool IsNullDevice(IAbstractFileSystem afsDevice) { return afsDevice.IsNullFileSystem(); }

        public static string GetDisplayPath(AbstractPath itemPath) { return itemPath.Device.GetDisplayPath(itemPath.Path); }

        public static string GetInitPathPhrase(AbstractPath itemPath) { return itemPath.Device.GetInitPathPhrase(itemPath.Path); }

        public static IReadOnlyList<string> GetPathPhraseAliases(AbstractPath itemPath) { return itemPath.Device.GetPathPhraseAliases(itemPath.Path); }

        //----------------------------------------------------------------------------------------------------------------
        public static void AuthenticateAccess(IAbstractFileSystem afsDevice, RequestPasswordFun requestPassword /*throw X*/) //throw FileException, X
        { afsDevice.AuthenticateAccess(requestPassword); }

        public static bool SupportPermissionCopy(AbstractPath sourcePath, AbstractPath targetPath) //throw FileException
        {
            if (sourcePath.Device.GetType() != targetPath.Device.GetType())
                return false;

            return sourcePath.Device.SupportsPermissions(sourcePath.Path) && //throw FileException
                   targetPath.Device.SupportsPermissions(targetPath.Path);
        }

        public static bool HasNativeTransactionalCopy(AbstractPath itemPath) { return itemPath.Device.HasNativeTransactionalCopy(); }
        //----------------------------------------------------------------------------------------------------------------

        //(hopefully) fast: does not distinguish between error/not existing
        //root path? => do access test
        public static ItemType GetItemType(AbstractPath itemPath) { return itemPath.Device.GetItemType(itemPath.Path); } //throw FileException

        //assumes: - folder traversal access right (=> yes, because we can assume base path exist at this point; e.g. avoids problem when SFTP parent paths might deny access)
        //         - all child item path parts must correspond to folder traversal
        //           => conclude whether an item is *not* existing anymore by doing a *case-sensitive* name search => potentially SLOW!
        //         - root path? => do access test
        public static ItemType? GetItemTypeIfExists(AbstractPath itemPath)
        { return itemPath.Device.GetItemTypeIfExists(itemPath.Path); } //throw FileException

        public static bool ItemExists(AbstractPath itemPath) { return GetItemTypeIfExists(itemPath) is not null; } //throw FileException
        //----------------------------------------------------------------------------------------------------------------

        //already existing: fail
        //does NOT create parent directories recursively if not existing
        public static void CreateFolderPlain(AbstractPath folderPath) { folderPath.Device.CreateFolderPlain(folderPath.Path); } //throw FileException

        //creates directories recursively if not existing
        //returns false if folder already exists
        public static void CreateFolderIfMissingRecursion(AbstractPath folderPath) //throw FileException
        {
            static ItemType GetItemTypeImpl(AbstractPath itemPath) //throw SysError
            {
                try { return GetItemType(itemPath); } //throw FileException
                catch (FileException e) { throw new SysError(e.Message.Replace("\n\n", "\n")); } //needs additional context!
            }

            try
            {
                //- path most likely already exists (see: versioning, base folder, log file path) => check first
                //- do NOT use getItemTypeIfExists()! race condition when multiple threads are calling createDirectoryIfMissingRecursion(): https://freefilesync.org/forum/viewtopic.php?t=10137#p38062
                //- find first existing + accessible parent folder (backwards iteration):
                AbstractPath folderPathEx = folderPath;
                List<string> folderNames = []; //caveat: 1. might have been created in the meantime 2. getItemTypeImpl() may have failed with access error
                for (; ; )
                {
                    ItemType type;
                    try { type = GetItemTypeImpl(folderPathEx); /*throw SysError*/ }
                    catch (SysError) //not yet existing or access error
                    {
                        AbstractPath? parentPath = GetParentPath(folderPathEx);
                        if (parentPath is null) //device root => quick access test
                            throw;
                        folderNames.Insert(0, GetItemName(folderPathEx)); //C++: RingBuffer::push_front
                        folderPathEx = parentPath.Value;
                        continue;
                    }

                    if (type == ItemType.File /*obscure, but possible*/)
                        throw new SysError("The name %x is already used by another item.".Replace("%x", FmtPath.Format(GetItemName(folderPathEx))));
                    break;
                }
                //-----------------------------------------------------------

                AbstractPath folderPathNew = folderPathEx;
                foreach (string folderName in folderNames)
                    try
                    {
                        folderPathNew = AppendRelPath(folderPathNew, folderName);

                        CreateFolderPlain(folderPathNew); //throw FileException
                    }
                    catch (FileException e)
                    {
                        ItemType type;
                        try { type = GetItemTypeImpl(folderPathNew); /*throw SysError*/ }
                        //(not yet existing) or access error:
                        catch (SysError e2) { throw new FileException(e.Message.Replace("\n\n", "\n"), e2.Message); }

                        if (type == ItemType.File /*obscure, but possible*/)
                            throw new SysError("The name %x is already used by another item.".Replace("%x", FmtPath.Format(GetItemName(folderPathNew))));
                        //else: already existing => possible, if createDirectoryIfMissingRecursion() is run in parallel
                    }
            }
            catch (SysError e)
            {
                throw new FileException("Cannot create directory %x.".Replace("%x", FmtPath.Format(GetDisplayPath(folderPath))), e.Message);
            }
        }

        public static void RemoveFolderIfExistsRecursion(AbstractPath folderPath, //throw FileException
                                                         Action<string>? onBeforeFileDeletion    /*throw X*/, //
                                                         Action<string>? onBeforeSymlinkDeletion /*throw X*/, //optional; one call for each object!
                                                         Action<string>? onBeforeFolderDeletion  /*throw X*/) //
        { folderPath.Device.RemoveFolderIfExistsRecursion(folderPath.Path, onBeforeFileDeletion, onBeforeSymlinkDeletion, onBeforeFolderDeletion); }

        public static void RemoveFileIfExists(AbstractPath filePath) //throw FileException
        {
            try
            {
                RemoveFilePlain(filePath); //throw FileException
            }
            catch (FileException e)
            {
                try
                {
                    if (!ItemExists(filePath)) //throw FileException
                        return;
                }
                //abstract context => unclear which exception is more relevant/useless:
                catch (FileException e2) { throw new FileException(e.Message.Replace("\n\n", "\n"), e2.Message.Replace("\n\n", "\n")); }

                throw;
            }
        }

        public static void RemoveSymlinkIfExists(AbstractPath linkPath) //throw FileException
        {
            try
            {
                RemoveSymlinkPlain(linkPath); //throw FileException
            }
            catch (FileException e)
            {
                try
                {
                    if (!ItemExists(linkPath)) //throw FileException
                        return;
                }
                //abstract context => unclear which exception is more relevant/useless:
                catch (FileException e2) { throw new FileException(e.Message.Replace("\n\n", "\n"), e2.Message.Replace("\n\n", "\n")); }

                throw;
            }
        }

        public static void RemoveEmptyFolderIfExists(AbstractPath folderPath) //throw FileException
        {
            try
            {
                RemoveFolderPlain(folderPath); //throw FileException
            }
            catch (FileException e)
            {
                try
                {
                    if (!ItemExists(folderPath)) //throw FileException
                        return;
                }
                //abstract context => unclear which exception is more relevant/useless:
                catch (FileException e2) { throw new FileException(e.Message.Replace("\n\n", "\n"), e2.Message.Replace("\n\n", "\n")); }

                throw;
            }
        }

        public static void RemoveFilePlain   (AbstractPath filePath  ) { filePath  .Device.RemoveFilePlain   (filePath  .Path); } //
        public static void RemoveSymlinkPlain(AbstractPath linkPath  ) { linkPath  .Device.RemoveSymlinkPlain(linkPath  .Path); } //throw FileException
        public static void RemoveFolderPlain (AbstractPath folderPath) { folderPath.Device.RemoveFolderPlain (folderPath.Path); } //
        //----------------------------------------------------------------------------------------------------------------
        //C++: //static void setModTime(...) { ... } //throw FileError, follows symlinks — commented out in the oracle

        public static AbstractPath GetSymlinkResolvedPath(AbstractPath linkPath) { return linkPath.Device.GetSymlinkResolvedPath(linkPath.Path); } //throw FileException
        public static bool EqualSymlinkContent(AbstractPath linkPathL, AbstractPath linkPathR) //throw FileException
        {
            if (linkPathL.Device.GetType() != linkPathR.Device.GetType())
                return false;

            return linkPathL.Device.EqualSymlinkContentForSameAfsType(linkPathL.Path, linkPathR); //throw FileException
        }
        //----------------------------------------------------------------------------------------------------------------
        //C++ (§9.3 deferred): zen::FileIconHolder getFileIcon(...) / zen::ImageHolder getThumbnailImage(...)
        //----------------------------------------------------------------------------------------------------------------

        //return value always bound:
        public static InputStream GetInputStream(AbstractPath filePath) { return filePath.Device.GetInputStream(filePath.Path); } //throw FileException, ErrorFileLocked

        //----------------------------------------------------------------------------------------------------------------

        //already existing: undefined behavior! (e.g. fail/overwrite/auto-rename)
        public static OutputStream GetOutputStream(AbstractPath filePath, //throw FileException
                                                   ulong? streamSize,
                                                   long? modTime)
        { return new OutputStream(filePath.Device.GetOutputStream(filePath.Path, streamSize, modTime), filePath, streamSize); }
        //----------------------------------------------------------------------------------------------------------------

        //- client needs to handle duplicate file reports! (FilePlusTraverser fallback, retrying to read directory contents, ...)
        public static void TraverseFolderRecursive(IAbstractFileSystem afsDevice, IReadOnlyList<(AfsPath Path, TraverserCallback Callback)> workload /*throw X*/, nint parallelOps)
        { afsDevice.TraverseFolderRecursive(workload, parallelOps); }

        public static void TraverseFolder(AbstractPath folderPath, //throw FileException
                                          Action<FileInfo>? onFile,
                                          Action<FolderInfo>? onFolder, //optional
                                          Action<SymlinkInfo>? onSymlink)
        { folderPath.Device.TraverseFolder(folderPath.Path, onFile, onFolder, onSymlink); }
        //----------------------------------------------------------------------------------------------------------------

        //already existing: undefined behavior! (e.g. fail/overwrite)
        public static void MoveAndRenameItem(AbstractPath pathFrom, AbstractPath pathTo) //throw FileException, ErrorMoveUnsupported
        {
            if (pathFrom.Device.GetType() != pathTo.Device.GetType())
                throw new ErrorMoveUnsupported(GenerateMoveErrorMsg(pathFrom, pathTo), "Operation not supported between different devices.");

            //already existing: undefined behavior! (e.g. fail/overwrite)
            pathFrom.Device.MoveAndRenameItemForSameAfsType(pathFrom.Path, pathTo); //throw FileException, ErrorMoveUnsupported
        }

        public static string GenerateMoveErrorMsg(AbstractPath pathFrom, AbstractPath pathTo) { return pathFrom.Device.GenerateMoveErrorMsg(pathFrom.Path, pathTo); }


        //Note: it MAY happen that copyFileTransactional() leaves temp files behind, e.g. temporary network drop.
        // => clean them up at an appropriate time (automatically set sync directions to delete them). They have the following ending:
        public const string TempFileEnding = ".ffs_tmp"; //don't use Zstring as global constant: avoid static initialization order problem in global namespace!
        // caveat: ending is hard-coded by RealTimeSync

        //symlink handling: follow
        //already existing + no onDeleteTargetFile: undefined behavior! (e.g. fail/overwrite/auto-rename)
        //returns current attributes at the time of copy
        public static FileCopyResult CopyFileTransactional(AbstractPath sourcePath, StreamAttributes sourceAttr, //throw FileException, ErrorFileLocked, X
                                                           AbstractPath targetPath,
                                                           bool copyFilePermissions,
                                                           bool transactionalCopy,
                                                           //if target is existing user *must* implement deletion to avoid undefined behavior
                                                           //if transactionalCopy == true, full read access on source had been proven at this point, so it's safe to delete it.
                                                           Action? onDeleteTargetFile /*throw X*/,
                                                           //accummulated delta != file size! consider ADS, sparse, compressed files
                                                           IoCallback notifyUnbufferedIO /*throw X*/) //throw X
        {
            //C++ implementation (abstract.cpp:164) requires zen infrastructure (generateGUID/getCrc16/
            //getUnicodeSubstring/unicodeLength/printNumber) — not yet ported; it lands with the sync
            //engine (Phase 2) together with that infrastructure.
            throw new NotSupportedException("CopyFileTransactional: requires zen GUID/CRC/Unicode infrastructure — see blueprint Phase 2.");
        }
        //already existing: fail
        //symlink handling: follow
        public static void CopyNewFolder(AbstractPath sourcePath, AbstractPath targetPath, bool copyFilePermissions) //throw FileException
        {
            if (sourcePath.Device.GetType() != targetPath.Device.GetType()) //fall back:
            {
                //already existing: fail
                CreateFolderPlain(targetPath); //throw FileException

                if (copyFilePermissions)
                    throw new FileException("Cannot write permissions of %x.".Replace("%x", FmtPath.Format(GetDisplayPath(targetPath))),
                                            "Operation not supported between different devices.");
            }
            else
                sourcePath.Device.CopyNewFolderForSameAfsType(sourcePath.Path, targetPath, copyFilePermissions); //throw FileException
        }

        //already existing: fail
        public static void CopySymlink(AbstractPath sourcePath, AbstractPath targetPath, bool copyFilePermissions) //throw FileException
        {
            if (sourcePath.Device.GetType() != targetPath.Device.GetType())
                throw new FileException("Cannot copy symbolic link %x to %y.".Replace("%x", "\n" + FmtPath.Format(GetDisplayPath(sourcePath)))
                                                                        .Replace("%y", "\n" + FmtPath.Format(GetDisplayPath(targetPath))),
                                        "Operation not supported between different devices.");

            //already existing: fail
            sourcePath.Device.CopySymlinkForSameAfsType(sourcePath.Path, targetPath, copyFilePermissions); //throw FileException
        }

        //----------------------------------------------------------------------------------------------------------------

        //- returns < 0 if not available
        //- folderPath does not need to exist (yet)
        public static long GetFreeDiskSpace(AbstractPath folderPath) { return folderPath.Device.GetFreeDiskSpace(folderPath.Path); } //throw FileException

        //- return value always bound!
        //- constructor will be running on main thread => *no* file I/O!
        public static RecycleSession CreateRecyclerSession(AbstractPath folderPath) { return folderPath.Device.CreateRecyclerSession(folderPath.Path); } //throw FileException, RecycleBinUnavailable

        //- returns empty on success, item type if recycle bin is not available
        public static void MoveToRecycleBinIfExists(AbstractPath itemPath) //throw FileException, RecycleBinUnavailable
        {
            try
            {
                MoveToRecycleBin(itemPath); //throw FileException, RecycleBinUnavailable
            }
            catch (RecycleBinUnavailable) { throw; } //[!] no need for itemExists() file access!
            catch (FileException e)
            {
                try
                {
                    if (!ItemExists(itemPath)) //throw FileException
                        return;
                }
                //abstract context => unclear which exception is more relevant/useless:
                catch (FileException e2) { throw new FileException(e.Message.Replace("\n\n", "\n"), e2.Message.Replace("\n\n", "\n")); }

                throw;
            }
        }

        //fails if item is not existing
        public static void MoveToRecycleBin(AbstractPath itemPath) { itemPath.Device.MoveToRecycleBin(itemPath.Path); } //throw FileException, RecycleBinUnavailable
    }
}