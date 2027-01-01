// *****************************************************************************
// * Ported from FreeFileSync (C++) zen/file_access.cpp + zen/symlink_target.h *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes (C++ -> C#): the zen file-access layer built on System.IO.
//   This is the LOW-LEVEL (zen) layer. The AFS-level convenience helpers live in
//   AbstractFileSystem (port of afs/abstract.cpp) and delegate to the
//   IAbstractFileSystem virtuals; NativeFileSystem (port of afs/native.cpp)
//   implements those virtuals by calling into this class.
//   Zstring -> string; time_t/timespec -> long (seconds; the foundation's
//   FileCopyResult.ModTime is likewise seconds-only); errno formatting
//   (formatSystemError) is deferred — .NET exception messages stand in as details.
//
//   .NET / POSIX divergences (empirically probed; full fidelity would require
//   P/Invoke — see the per-function notes):
//     * File.GetAttributes has lstat semantics (a symlink reports ReparsePoint),
//       matching S_ISLNK/S_ISDIR — including for broken symlinks.
//     * File.Delete on a symlink removes the LINK (target survives) = unlink().
//     * Directory.Delete(recursive) does not follow symlinks = removeDirectoryImpl().
//     * File.Delete succeeds silently when the file is missing (unlink() fails
//       with ENOENT) — compensated with an explicit existence check.
//     * Directory.CreateDirectory creates missing parents (mkdir() requires them)
//       and succeeds silently when the directory exists (mkdir() returns EEXIST)
//       — compensated with an explicit existence check.
//     * ResolveLinkTarget resolves a relative target to an absolute path, whereas
//       readlink() preserves the raw target — gap for CopySymlink / symlink compare.
//     * SetLastWriteTimeUtc follows symlinks; there is no managed "set the link's
//       own mtime" (utimensat with AT_SYMLINK_NOFOLLOW) — gap for ProcSymlink.AsLink.
//     * No managed chown()/SELinux — gap in CopyItemPermissions.
//     * File.Move cannot distinguish EXDEV — ErrorMoveUnsupported cannot be raised
//       reliably for cross-device moves.

using System;
using System.IO;
using System.Linq;
using Ffs.Afs.Abstract;
using Ffs.Afs.Errors;

namespace Ffs.Afs.Native
{
    public static class NativeFileAccess
    {
        //- item type -------------------------------------------------------------------------

        public static ItemType GetItemType(string itemPath) //throw FileException
        {
            try
            {
                return GetItemTypeImpl(itemPath);
            }
            catch (Exception e) //C++: catch (const SysError&) from lstat
            {
                throw new FileException("Cannot read file attributes of %x.".Replace("%x", FmtPath.Format(itemPath)),
                                        e.Message); //TODO: formatSystemError("lstat", errno)
            }
        }

        private static ItemType GetItemTypeImpl(string itemPath) //throws on lstat failure
        {
            //C++: lstat + S_ISLNK/S_ISDIR. C#: File.GetAttributes = lstat semantics (probed).
            FileAttributes attrs = File.GetAttributes(itemPath);
            if (attrs.HasFlag(FileAttributes.ReparsePoint))
                return ItemType.Symlink; //C++: S_ISLNK (includes broken symlinks)
            if (attrs.HasFlag(FileAttributes.Directory))
                return ItemType.Folder; //C++: S_ISDIR
            return ItemType.File;
        }

        public static ItemType? GetItemTypeIfExists(string itemPath) //throw FileException
        {
            //C++: getItemTypeIfExistsImpl "digs deeper" (walks up the parents) to distinguish
            //"does not exist" (-> nullopt) from access errors (-> rethrow) and name clashes.
            //Approximation: .NET throws FileNotFoundException/DirectoryNotFoundException when
            //something is missing. Edge cases (parent is a file, "Temporary access error" race,
            //root rethrow) are not reproduced.
            try
            {
                return GetItemTypeImpl(itemPath);
            }
            catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
            {
                return null; //C++: item does not exist -> nullopt
            }
            catch (Exception e)
            {
                throw new FileException("Cannot read file attributes of %x.".Replace("%x", FmtPath.Format(itemPath)),
                                        e.Message);
            }
        }

        //- folder / file creation and removal ----------------------------------------------------

        public static void CreateDirectory(string dirPath) //throw FileException, ErrorTargetExisting
        {
            try
            {
                //C++: don't allow creating irregular folders!
                string dirName = FilePath.GetItemName(dirPath);

                //e.g. "...."
                if (dirName.All(c => c == '.')) //C++: std::all_of (empty range -> true!)
                    throw new SysError($"Invalid folder name {FmtPath.Format(dirName)}.");

                //C++: mkdir(dirPath, 0777); EEXIST -> ErrorTargetExisting. .NET's Directory.CreateDirectory
                //succeeds silently when the directory exists -> check first.
                if (GetItemTypeIfExists(dirPath) is not null)
                    throw new ErrorTargetExisting("Cannot create directory %x.".Replace("%x", FmtPath.Format(dirPath)),
                                                   "File exists"); //TODO: formatSystemError("mkdir", EEXIST)

                //.NET's Directory.CreateDirectory creates missing parents (C++ mkdir() would fail with ENOENT).
                Directory.CreateDirectory(dirPath); //TODO: mkdir() mode 0777 (umask!) — .NET uses the process default
            }
            catch (Exception e) when (e is not FileException) //C++: catch (const SysError&) -> FileError; ErrorTargetExisting propagates
            {
                throw new FileException("Cannot create directory %x.".Replace("%x", FmtPath.Format(dirPath)), e.Message);
            }
        }

        public static void RemoveFilePlain(string filePath) //throw FileException
        {
            try
            {
                //C++: unlink (fails with ENOENT when missing). .NET's File.Delete succeeds silently -> check first.
                if (GetItemTypeIfExists(filePath) is null)
                    throw new SysError("No such file or directory"); //C++: unlink ENOENT
                File.Delete(filePath); //C++: unlink (probed: removes the file)
            }
            catch (Exception e) when (e is not FileException)
            {
                throw new FileException("Cannot delete file %x.".Replace("%x", FmtPath.Format(filePath)), e.Message);
            }
        }

        public static void RemoveSymlinkPlain(string linkPath) //throw FileException
        {
            try
            {
                //C++: unlink. Probed: File.Delete on a symlink removes the link (target survives).
                if (GetItemTypeIfExists(linkPath) is null)
                    throw new SysError("No such file or directory"); //C++: unlink ENOENT
                File.Delete(linkPath);
            }
            catch (Exception e) when (e is not FileException)
            {
                throw new FileException("Cannot delete symbolic link %x.".Replace("%x", FmtPath.Format(linkPath)), e.Message);
            }
        }

        public static void RemoveDirectoryPlain(string dirPath) //throw FileException
        {
            try
            {
                //C++: rmdir (fails when missing or non-empty). .NET's Directory.Delete(path, false) ~ rmdir.
                Directory.Delete(dirPath, recursive: false);
            }
            catch (Exception e) when (e is not FileException)
            {
                throw new FileException("Cannot delete directory %x.".Replace("%x", FmtPath.Format(dirPath)), e.Message);
            }
        }

        public static void RemoveDirectoryPlainRecursion(string dirPath) //throw FileException
        {
            try
            {
                //C++: if symlink -> removeSymlinkPlain; else removeDirectoryImpl (traverse + delete).
                if (GetItemTypeImpl(dirPath) == ItemType.Symlink) //C++: getItemTypeImpl (throws when missing)
                    RemoveSymlinkPlain(dirPath);
                else
                    Directory.Delete(dirPath, recursive: true); //C++: removeDirectoryImpl; probed: does not follow symlinks
            }
            catch (Exception e) when (e is not FileException) //C++: catch (const SysError&) -> FileError
            {
                throw new FileException("Cannot delete directory %x.".Replace("%x", FmtPath.Format(dirPath)), e.Message);
            }
        }

        //- file times ---------------------------------------------------------------------------

        public static void SetFileTime(string filePath, long modTime, ProcSymlink procSl) //throw FileException
        {
            try
            {
                //C++: utimensat(AT_FDCWD, itemPath, [access=now, mod=modTime], asLink ? AT_SYMLINK_NOFOLLOW : 0).
                //.NET's File.SetLastWriteTimeUtc follows symlinks (would set the target's mtime).
                File.SetLastWriteTimeUtc(filePath, DateTimeOffset.FromUnixTimeSeconds(modTime).UtcDateTime);
                //Gaps: (1) ProcSymlink.AsLink — .NET has no "set the symlink's own mtime" (needs P/Invoke
                //      utimensat/lutimes); (2) access time — C++ also sets it to "now"; (3) sub-second precision.
            }
            catch (Exception e)
            {
                throw new FileException("Cannot write modification time of %x.".Replace("%x", FmtPath.Format(filePath)), e.Message);
            }
        }

        //- disk space / size / temp ---------------------------------------------------------------

        public static long GetFreeDiskSpace(string folderPath) //throw FileException; returns < 0 if unavailable
        {
            try
            {
                //C++: find an existing path (folderPath itself, or the last existing ancestor), then statfs.
                string existingPath = folderPath;
                while (GetItemTypeIfExists(existingPath) is null)
                {
                    string? parent = FilePath.GetParentFolderPath(existingPath);
                    if (parent is null)
                        throw new SysError("No such file or directory"); //C++: rethrow at the device root
                    existingPath = parent;
                }

                //C++: statfs (follows symlinks); f_bsize * f_bavail; -1 if unavailable.
                //.NET's DriveInfo throws DriveNotFoundException for non-existent paths — but an existing ancestor was found.
                long freeSpace = new DriveInfo(existingPath).AvailableFreeSpace;
                return freeSpace <= 0 ? -1 : freeSpace; //C++: returns -1 if unavailable
            }
            catch (Exception e) when (e is not FileException)
            {
                throw new FileException("Cannot determine free disk space for %x.".Replace("%x", FmtPath.Format(folderPath)), e.Message);
            }
        }

        public static ulong GetFileSize(string filePath) //throw FileException
        {
            try
            {
                //C++: stat (follows symlinks) -> st_size.
                return (ulong)new System.IO.FileInfo(filePath).Length; //TODO: verify FileInfo.Length semantics for missing/symlinks
            }
            catch (Exception e)
            {
                throw new FileException("Cannot read file attributes of %x.".Replace("%x", FmtPath.Format(filePath)), e.Message);
            }
        }

        public static string GetTempFolderPath()
        {
            //C++: TMPDIR environment variable, or P_tmpdir ("/tmp"). (The C++ signature claims //throw FileError, but the body does not throw.)
            string? tempDir = Environment.GetEnvironmentVariable("TMPDIR");
            return string.IsNullOrEmpty(tempDir) ? "/tmp" : tempDir; //C++: P_tmpdir is typically "/tmp"
        }

        //- move / rename --------------------------------------------------------------------------

        public static void MoveAndRenameItem(string pathFrom, string pathTo, bool replaceExisting) //throw FileException, ErrorMoveUnsupported, ErrorTargetExisting
        {
            string GetErrorMsg() => GenerateMoveErrorMsg(pathFrom, pathTo); //C++: generateMoveErrorMsg

            //C++: rename() never fails with EEXIST, but always (atomically) overwrites!
            //When !replaceExisting: lstat(source) + lstat(target); if target exists with a different dev/ino -> ErrorTargetExisting.
            if (!replaceExisting)
            {
                //TODO: C++ also checks lstat(source) failure + dev/ino hard-link identity (no managed API).
                if (GetItemTypeIfExists(pathTo) is not null)
                    throw new ErrorTargetExisting(GetErrorMsg(),
                        "The name %x is already used by another item.".Replace("%x", FmtPath.Format(FilePath.GetItemName(pathTo))));
            }

            try
            {
                File.Move(pathFrom, pathTo, replaceExisting); //C++: rename()
            }
            catch (Exception e)
            {
                //C++: EXDEV -> ErrorMoveUnsupported; EINVAL -> forbidden chars; else -> FileError.
                //.NET's File.Move cannot distinguish EXDEV from other failures (no errno).
                //TODO: P/Invoke rename() for the EXDEV -> ErrorMoveUnsupported mapping.
                throw new FileException(GetErrorMsg(), e.Message);
            }
        }

        private static string GenerateMoveErrorMsg(string pathFrom, string pathTo)
        {
            //C++: generateMoveErrorMsg (anonymous namespace in file_access.cpp)
            if (FilePath.GetParentFolderPath(pathFrom) == FilePath.GetParentFolderPath(pathTo)) //pure "rename"
                return "Cannot rename %x to %y.".Replace("%x", FmtPath.Format(pathFrom))
                                               .Replace("%y", FmtPath.Format(FilePath.GetItemName(pathTo)));
            else //"move" or "move + rename"
                return "Cannot move %x to %y.".Replace("%x", "\n" + FmtPath.Format(pathFrom))
                                               .Replace("%y", "\n" + FmtPath.Format(pathTo))
                                               .Trim();
        }

        //- permissions -----------------------------------------------------------------------------

        public static bool SupportsPermissions(string dirPath) //C++: always returns true (follows symlinks)
        {
            return true; //C++: supportsPermissions returns true
        }

        public static void CopyItemPermissions(string sourcePath, string targetPath, ProcSymlink procSl) //throw FileException
        {
            //The C++ oracle is a Linux-only fork: copyItemPermissions has no platform branches,
            //so no Windows reference behavior exists. POSIX mode bits don't exist on Windows —
            //sync proceeds without them. Copying Windows ACLs is deferred work:
            //see docs/AGENTS_dotnetTodo.md §1.
            if (OperatingSystem.IsWindows())
                return;
            //Gaps: C++ also copies the SELinux security context (copySecurityContext) and uid/gid (chown/lchown).
            //.NET has no managed chown()/SELinux API; best-effort permission bits only.
            //Full fidelity would require P/Invoke (chown/lchown + libselinux).
            try
            {
                UnixFileMode sourceMode = File.GetUnixFileMode(sourcePath); //C++: stat/lstat st_mode & 07777
                if (procSl == ProcSymlink.Follow || GetItemTypeImpl(targetPath) != ItemType.Symlink) //C++: no lchmod() on Linux
                    File.SetUnixFileMode(targetPath, sourceMode); //C++: chmod
            }
            catch (Exception e)
            {
                throw new FileException("Cannot write permissions of %x.".Replace("%x", FmtPath.Format(targetPath)), e.Message);
            }
        }

        public static void CopyDirectoryAttributes(string sourcePath, string targetPath) //throw FileException
        {
            //C++: do not copy attributes for volume root paths; on Linux this is a no-op.
            if (FilePath.GetParentFolderPath(sourcePath) is null) //=> root path
                return;
            //C++: (empty body on Linux — nothing else to copy)
        }

        //- symlinks ----------------------------------------------------------------------------------

        public static void CopySymlink(string sourcePath, string targetPath) //throw FileException
        {
            bool symlinkCreated = false;
            try
            {
                SymlinkRawContent linkContent = GetSymlinkRawContentImpl(sourcePath); //C++: accepts broken symlinks
                File.CreateSymbolicLink(targetPath, linkContent.TargetPath); //C++: symlink()
                symlinkCreated = true;
            }
            catch (Exception e) when (e is not FileException)
            {
                if (symlinkCreated) //C++: ZEN_ON_SCOPE_FAIL(removeSymlinkPlain(targetPath)) — clean up the partial symlink
                    try { RemoveSymlinkPlain(targetPath); } catch (FileException) { /* logExtraError */ }
                throw new FileException("Cannot copy symbolic link %x to %y.".Replace("%x", "\n" + FmtPath.Format(sourcePath))
                                                                            .Replace("%y", "\n" + FmtPath.Format(targetPath)), e.Message);
            }

            //C++: file times: essential for syncing a symlink: enforce this! (don't just try!)
            //     lstat(sourcePath).st_mtim + setFileTimeNative(targetPath, ..., asLink).
            //GAP: C++ reads the symlink's OWN mtime (lstat) and writes it with AT_SYMLINK_NOFOLLOW.
            //     .NET has no managed way to read/write a symlink's own mtime, and SetLastWriteTimeUtc
            //     would follow the link (clobbering the target). The mtime copy is therefore omitted.
            //TODO: P/Invoke lstat + utimensat(AT_SYMLINK_NOFOLLOW) for full fidelity.
        }

        internal static SymlinkRawContent GetSymlinkRawContentImpl(string linkPath) //throw SysError
        {
            try
            {
                //C++: readlink (raw target; accepts broken symlinks; EINVAL for non-symlinks).
                //GAP: .NET's ResolveLinkTarget resolves a relative target to an absolute path (readlink preserves it raw).
                var target = File.ResolveLinkTarget(linkPath, returnFinalTarget: false)
                    ?? throw new SysError("readlink"); //C++: readlink fails (EINVAL) for non-symlinks
                return new SymlinkRawContent(target.FullName);
            }
            catch (SysError) { throw; }
            catch (Exception e) { throw new SysError(e.Message); } //C++: readlink failure -> SysError
        }

        public static SymlinkRawContent GetSymlinkRawContent(string linkPath) //throw FileException
        {
            try { return GetSymlinkRawContentImpl(linkPath); }
            catch (SysError e) { throw new FileException("Cannot resolve symbolic link %x.".Replace("%x", FmtPath.Format(linkPath)), e.Message); }
        }

        internal static string GetSymlinkResolvedPathImpl(string linkPath) //throw SysError
        {
            try
            {
                var target = File.ResolveLinkTarget(linkPath, returnFinalTarget: true)
                    ?? throw new SysError("realpath");
                return target.FullName;
            }
            catch (SysError) { throw; }
            catch (Exception e) { throw new SysError(e.Message); }
        }

        public static string GetSymlinkResolvedPath(string linkPath) //throw FileException
        {
            try { return GetSymlinkResolvedPathImpl(linkPath); }
            catch (SysError e) { throw new FileException("Cannot determine final path for %x.".Replace("%x", FmtPath.Format(linkPath)), e.Message); }
        }
    }
}