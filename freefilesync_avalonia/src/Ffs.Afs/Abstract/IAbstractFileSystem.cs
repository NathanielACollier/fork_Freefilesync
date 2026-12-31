// *****************************************************************************
// * Ported from FreeFileSync (C++) afs/abstract.h + afs/abstract.cpp         *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   C++ "struct AbstractFileSystem" splits into TWO C# types (blueprint §6.1
//   kept; §14 oracle wins where the blueprint sketch conflates them):
//     - the C++ VIRTUALS            -> this interface (IAbstractFileSystem)
//     - the C++ STATIC conveniences -> static class AbstractFileSystem
//   The C++ nested types become top-level C# types (Abstract/ folder).
//   Type mappings: AfsDevice (SharedRef<const AbstractFileSystem>) ->
//   IAbstractFileSystem reference; time_t -> long; size_t -> nint; FingerPrint
//   (uint64_t) -> ulong; std::weak_ordering -> int (-1/0/+1); std::optional<T>
//   -> T?; std::function -> named delegates / Action; typeid comparisons ->
//   GetType(); std::shared_ptr -> nullable reference; std::vector/std::pair ->
//   IReadOnlyList<(,)>; RingBuffer -> List.
//   The 5 C++ hooks with default implementations become C# default interface
//   members (DIMs); all C++ backends override removeFolderIfExistsRecursion
//   purely to forward to the base, so the DIM captures the behavior.
//   FILE_NAME_SEPARATOR is '/' on all platforms (zen/file_path.h:12).
//   i18n _() -> literal English strings + TODO (Phase 5).
//   CAVEAT: the C++ marks every virtual "const" = thread-safe access contract;
//   C# interfaces have no const — implementations must be thread-safe.
//   Deferred (§9.3): getFileIcon/getThumbnailImage (icon/thumbnail methods).
//   Stubs: CopyFileAsStream (DIM) + CopyFileTransactional (static) need unported
//   zen stream/GUID/CRC/Unicode infrastructure — they land with Phase 2.

using System;
using System.Collections.Generic;
using Ffs.Afs.Errors;

namespace Ffs.Afs.Abstract
{
    //THREAD-SAFETY: "const" member functions must model thread-safe access!
    public interface IAbstractFileSystem
    {
        //default implementation: folder traversal
        void RemoveFolderIfExistsRecursion(AfsPath folderPath, //throw FileException
                                           Action<string>? onBeforeFileDeletion,
                                           Action<string>? onBeforeSymlinkDeletion, //optional; one call for each object!
                                           Action<string>? onBeforeFolderDeletion)
        {
            //C++: a self-capturing std::function ("deducing this" would crash GCC 15.2 :();
            //a C# local function recurses naturally:
            void RemoveFolderRecursionImpl(AfsPath folderPath2) //throw FileException
            {
                List<string> folderNames = [];
                {
                    List<string> fileNames = [];
                    List<string> symlinkNames = [];
                    try
                    {
                        TraverseFolder(folderPath2, //throw FileException
                                       fi => fileNames.Add(fi.ItemName),
                                       fi => folderNames.Add(fi.ItemName),
                                       si => symlinkNames.Add(si.ItemName));
                    }
                    catch (FileException e) //add context
                    {
                        throw new FileException("Cannot delete directory %x.".Replace("%x", FmtPath.Format(GetDisplayPath(folderPath2))),
                                                e.Message.Replace("\n\n", "\n"));
                    }

                    foreach (string fileName in fileNames)
                    {
                        AfsPath filePath = new AfsPath(FilePath.AppendPath(folderPath2.Value, fileName));
                        if (onBeforeFileDeletion is not null)
                            onBeforeFileDeletion(GetDisplayPath(filePath)); //throw X

                        RemoveFilePlain(filePath); //throw FileException
                    }

                    foreach (string symlinkName in symlinkNames)
                    {
                        AfsPath linkPath = new AfsPath(FilePath.AppendPath(folderPath2.Value, symlinkName));
                        if (onBeforeSymlinkDeletion is not null)
                            onBeforeSymlinkDeletion(GetDisplayPath(linkPath)); //throw X

                        RemoveSymlinkPlain(linkPath); //throw FileException
                    }
                } //=> save stack space and allow deletion of extremely deep hierarchies!

                foreach (string folderName in folderNames)
                    RemoveFolderRecursionImpl(new AfsPath(FilePath.AppendPath(folderPath2.Value, folderName))); //throw FileException

                if (onBeforeFolderDeletion is not null)
                    onBeforeFolderDeletion(GetDisplayPath(folderPath2)); //throw X

                RemoveFolderPlain(folderPath2); //throw FileException
            }
            //--------------------------------------------------------------------------------------------------------------

            ItemType? type;
            try
            {
                type = GetItemTypeIfExists(folderPath); //throw FileException
            }
            catch (FileException e) //add context
            {
                throw new FileException("Cannot delete directory %x.".Replace("%x", FmtPath.Format(GetDisplayPath(folderPath))),
                                        e.Message.Replace("\n\n", "\n"));
            }

            if (type is not null)
            {
                //C++: assert(*type != ItemType::symlink);
                if (type == ItemType.Symlink)
                {
                    if (onBeforeSymlinkDeletion is not null)
                        onBeforeSymlinkDeletion(GetDisplayPath(folderPath)); //throw X

                    RemoveSymlinkPlain(folderPath); //throw FileException
                }
                else
                    RemoveFolderRecursionImpl(folderPath); //throw FileException
            }
            else //no error situation if directory is not existing! manual deletion relies on it! significant I/O work was done => report:
                if (onBeforeFolderDeletion is not null) onBeforeFolderDeletion(GetDisplayPath(folderPath)); //throw X
        }

        void TraverseFolder(AfsPath folderPath, //throw FileException
                            Action<FileInfo>? onFile,
                            Action<FolderInfo>? onFolder, //optional
                            Action<SymlinkInfo>? onSymlink)
        {
            var ft = new FlatTraverserCallback(onFile, onFolder, onSymlink); //throw FileException
            TraverseFolderRecursive([(folderPath, ft)], 1 /*parallelOps*/); //throw FileException
        }

        //already existing: undefined behavior! (e.g. fail/overwrite/auto-rename)
        FileCopyResult CopyFileAsStream(AfsPath sourcePath, StreamAttributes sourceAttr, //throw FileException, ErrorFileLocked, X
                                        AbstractPath targetPath, IoCallback notifyUnbufferedIO /*throw X*/)
        {
            //C++ default implementation (abstract.cpp:95) requires the zen stream infrastructure
            //(unbufferedStreamCopy/IOCallbackDivider/formatNumber) — not yet ported; it lands
            //with the sync engine (Phase 2) together with that infrastructure.
            throw new NotSupportedException("CopyFileAsStream: requires the zen stream infrastructure (unbufferedStreamCopy/IOCallbackDivider) — see blueprint Phase 2.");
        }

        string GenerateMoveErrorMsg(AfsPath pathFrom, AbstractPath pathTo)
        {
            if (AbstractFileSystem.GetParentPath(pathFrom) == AbstractFileSystem.GetParentPath(pathTo.Path)) //pure "rename"
                return "Cannot rename %x to %y.".Replace("%x", FmtPath.Format(GetDisplayPath(pathFrom)))
                                               .Replace("%y", FmtPath.Format(AbstractFileSystem.GetItemName(pathTo)));
            else //"move" or "move + rename"
                return "Cannot move %x to %y.".Replace("%x", "\n" + FmtPath.Format(GetDisplayPath(pathFrom)))
                                              .Replace("%y", "\n" + FmtPath.Format(AbstractFileSystem.GetDisplayPath(pathTo)))
                                              .Trim();
        }

        string? GetNativeItemPath(AfsPath itemPath) => null; //C++: { return {}; }

        string GetInitPathPhrase(AfsPath itemPath);

        IReadOnlyList<string> GetPathPhraseAliases(AfsPath itemPath);

        string GetDisplayPath(AfsPath itemPath);

        bool IsNullFileSystem();

        int CompareDeviceSameAfsType(IAbstractFileSystem afsRhs); //C++: std::weak_ordering; backends return a total order (-1/0/+1)

        //----------------------------------------------------------------------------------------------------------------
        ItemType GetItemType(AfsPath itemPath); //throw FileException

        ItemType? GetItemTypeIfExists(AfsPath itemPath); //throw FileException

        //already existing: fail
        void CreateFolderPlain(AfsPath folderPath); //throw FileException

        //non-recursive folder deletion:
        void RemoveFilePlain(AfsPath filePath); //throw FileException
        void RemoveSymlinkPlain(AfsPath linkPath); //throw FileException
        void RemoveFolderPlain(AfsPath folderPath); //throw FileException

        //----------------------------------------------------------------------------------------------------------------
        AbstractPath GetSymlinkResolvedPath(AfsPath linkPath); //throw FileException
        bool EqualSymlinkContentForSameAfsType(AfsPath linkPathL, AbstractPath linkPathR); //throw FileException

        //----------------------------------------------------------------------------------------------------------------
        InputStream GetInputStream(AfsPath filePath); //throw FileException, ErrorFileLocked

        //already existing: undefined behavior! (e.g. fail/overwrite/auto-rename)
        OutputStreamImpl GetOutputStream(AfsPath filePath, //throw FileException
                                        ulong? streamSize,
                                        long? modTime);
        //----------------------------------------------------------------------------------------------------------------
        void TraverseFolderRecursive(IReadOnlyList<(AfsPath Path, TraverserCallback Callback)> workload /*throw X*/, nint parallelOps);
        //----------------------------------------------------------------------------------------------------------------
        bool SupportsPermissions(AfsPath folderPath); //throw FileException

        //already existing: undefined behavior! (e.g. fail/overwrite)
        void MoveAndRenameItemForSameAfsType(AfsPath pathFrom, AbstractPath pathTo); //throw FileException, ErrorMoveUnsupported

        //symlink handling: follow
        //already existing: undefined behavior! (e.g. fail/overwrite/auto-rename)
        FileCopyResult CopyFileForSameAfsType(AfsPath sourcePath, StreamAttributes sourceAttr, //throw FileException, ErrorFileLocked, X
                                              AbstractPath targetPath, bool copyFilePermissions,
                                              //accummulated delta != file size! consider ADS, sparse, compressed files
                                              IoCallback notifyUnbufferedIO /*throw X*/);


        //symlink handling: follow
        //already existing: fail
        void CopyNewFolderForSameAfsType(AfsPath sourcePath, AbstractPath targetPath, bool copyFilePermissions); //throw FileException

        //already existing: fail
        void CopySymlinkForSameAfsType(AfsPath sourcePath, AbstractPath targetPath, bool copyFilePermissions); //throw FileException

        //----------------------------------------------------------------------------------------------------------------
        //C++ (§9.3 deferred): zen::FileIconHolder getFileIcon(...) / zen::ImageHolder getThumbnailImage(...)

        void AuthenticateAccess(RequestPasswordFun requestPassword /*throw X*/); //throw FileException, X

        bool HasNativeTransactionalCopy();
        //----------------------------------------------------------------------------------------------------------------

        long GetFreeDiskSpace(AfsPath folderPath); //throw FileException, returns < 0 if not available
        RecycleSession CreateRecyclerSession(AfsPath folderPath); //throw FileException, RecycleBinUnavailable
        void MoveToRecycleBin(AfsPath itemPath); //throw FileException, RecycleBinUnavailable
    }
}