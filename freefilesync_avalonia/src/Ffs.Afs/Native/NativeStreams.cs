// *****************************************************************************
// * Ported from FreeFileSync (C++) afs/native.cpp (InputStreamNative /        *
// * OutputStreamNative) on zen/file_io.{h,cpp} (FileInputPlain/FileOutputPlain)*
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes (C++ -> C#): the native AFS streams.
//   C++ layering: AFS::InputStream/OutputStreamImpl -> zen::FileInputPlain/
//   FileOutputPlain (raw open/read/write/fstat file handles). C#: the AFS
//   streams wrap System.IO.FileStream directly — the zen "plain" stream layer
//   is not reproduced as a separate class; its observable behavior (block size,
//   short reads/writes, O_EXCL create, reserveSpace no-op) is inlined here.
//
//   Divergences (pragmatic; full fidelity would need P/Invoke — see notes):
//     * Block size: C++ clamps 2*st_blksize to [256 KiB, 32 MiB]; .NET does not
//       expose st_blksize, so a fixed 256 KiB (the C++ minimum, and the typical
//       value for local disks) is used.
//     * filePrint (a per-AFS persistent fingerprint derived from st_ino) has no
//       managed equivalent — 0 is returned (gap).
//     * The "Unsupported item type" guard (character device / block device /
//       FIFO / socket) and ErrorFileLocked are not reproduced; .NET open errors
//       map to FileException ("Cannot open file %x.").
//     * C++ FileOutputPlain's destructor deletes the file when it was never
//       finalized ("clean up garbage"); System.IO.FileStream has no such
//       behavior — an unfinalized stream leaves the partial file behind (gap).
//     * reserveSpace is a no-op in C++ (its fallocate body is #if 0'd out) —
//       matched here exactly.

using System;
using System.IO;
using Ffs.Afs.Abstract;
using Ffs.Afs.Errors;

namespace Ffs.Afs.Native
{
    public sealed class InputStreamNative : InputStream
    {
        //C++: FileBase::defaultBlockSize = 256 * 1024 — also the minimum of the clamped block size.
        public const nint DefaultBlockSize = 256 * 1024;

        private readonly FileStream fileIn; //bound!
        private readonly string filePath;

        public InputStreamNative(string filePath) //throw FileException, ErrorFileLocked
        {
            this.filePath = filePath;
            try
            {
                //C++: openHandleForRead — stat (rejects char device/block device/FIFO/socket with
                //"Unsupported item type") + open(O_RDONLY | O_CLOEXEC). Gaps: those guards and
                //ErrorFileLocked are not reproduced; .NET open errors map to FileException.
                fileIn = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            }
            catch (Exception e)
            {
                throw new FileException("Cannot open file %x.".Replace("%x", FmtPath.Format(filePath)), e.Message);
            }
        }

        public override nint GetBlockSize() => DefaultBlockSize; //C++: clamp(2*st_blksize, 256 KiB, 32 MiB) — gap: fixed

        //may return short; only 0 means EOF! CONTRACT: bytesToRead > 0!
        public override nint TryRead(Span<byte> buffer, nint bytesToRead, IoCallback notifyUnbufferedIO /*throw X*/) //throw FileException, ErrorFileLocked, X
        {
            nint bytesRead;
            try
            {
                //C++: read() with EINTR retry; may return short; 0 indicates end of file.
                bytesRead = (nint)fileIn.Read(buffer.Slice(0, checked((int)bytesToRead)));
            }
            catch (Exception e)
            {
                throw new FileException("Cannot read file %x.".Replace("%x", FmtPath.Format(filePath)), e.Message);
            }
            notifyUnbufferedIO?.Invoke(bytesRead); //throw X
            return bytesRead;
        }

        public override StreamAttributes? TryGetAttributesFast() //throw FileException
        {
            //C++: getNativeFileInfo(fileIn_) — buffered fstat -> {st_mtim, st_size, getFileFingerprint(st_ino)}.
            //GAP: filePrint (the st_ino-derived fingerprint) has no managed equivalent — 0 is returned.
            var info = new System.IO.FileInfo(filePath);
            long modTime = new DateTimeOffset(info.LastWriteTimeUtc).ToUnixTimeSeconds();
            return new StreamAttributes(modTime, (ulong)info.Length, 0);
        }
    }

    public sealed class OutputStreamNative : OutputStreamImpl
    {
        private readonly FileStream fileOut; //bound!
        private readonly string filePath;
        private readonly long? modTime;

        public OutputStreamNative(string filePath, ulong? streamSize, long? modTime) //throw FileException, ErrorTargetExisting
        {
            this.filePath = filePath;
            this.modTime = modTime;
            try
            {
                //C++: openHandleForWrite — open(O_CREAT | O_EXCL | O_WRONLY | O_CLOEXEC, mode 0666).
                //EEXIST -> ErrorTargetExisting. Gaps: the 0666 mode (umask applied) — .NET uses the
                //process default; the EINVAL forbidden-character check is not reproduced.
                fileOut = new FileStream(filePath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            }
            catch (Exception e) when (e is IOException && new System.IO.FileInfo(filePath).Exists) //C++: EEXIST (best-effort; check-then-throw race noted)
            {
                throw new ErrorTargetExisting("Cannot write file %x.".Replace("%x", FmtPath.Format(filePath)), e.Message);
            }
            catch (Exception e)
            {
                throw new FileException("Cannot write file %x.".Replace("%x", FmtPath.Format(filePath)), e.Message);
            }

            if (streamSize is > 0)
                ReserveSpace(streamSize.Value); //C++: reserveSpace — a no-op (the fallocate body is #if 0'd out)
        }

        public override nint GetBlockSize() => InputStreamNative.DefaultBlockSize; //C++: clamp(2*st_blksize, 256 KiB, 32 MiB) — gap: fixed

        //GAP: C++ FileOutputPlain's destructor deletes the file when it was never finalized;
        //     System.IO.FileStream has no such behavior (a partial file is left behind).
        public override nint TryWrite(ReadOnlySpan<byte> buffer, nint bytesToWrite, IoCallback notifyUnbufferedIO /*throw X*/) //throw FileException, X; may return short! CONTRACT: bytesToWrite > 0
        {
            nint bytesWritten;
            try
            {
                //C++: write() with EINTR retry; may return short. .NET's Write writes the entire buffer or throws —
                //short writes are not observable (gap); report the full requested count.
                fileOut.Write(buffer.Slice(0, checked((int)bytesToWrite)));
                bytesWritten = bytesToWrite;
            }
            catch (Exception e)
            {
                throw new FileException("Cannot write file %x.".Replace("%x", FmtPath.Format(filePath)), e.Message);
            }
            notifyUnbufferedIO?.Invoke(bytesWritten); //throw X
            return bytesWritten;
        }

        public override FinalizeResult Finalize(IoCallback notifyUnbufferedIO /*throw X*/) //throw FileException, X
        {
            FinalizeResult result = new FinalizeResult();
            try
            {
                //C++: result.filePrint = getNativeFileInfo(fileOut_).filePrint (fstat); then fileOut_.close().
                //GAP: filePrint (the st_ino-derived fingerprint) has no managed equivalent — 0 is returned.
                fileOut.Dispose(); //C++: close() -> "Cannot write file %x." on error
            }
            catch (Exception e)
            {
                throw new FileException("Cannot write file %x.".Replace("%x", FmtPath.Format(filePath)), e.Message);
            }
            //output finalized => no more exceptions from here on!
            //--------------------------------------------------------------------

            /* C++: is setting modtime after closing the file handle a pessimization?
               no, needed for functional correctness, see file_access.cpp::copyNewFile() for macOS/Linux */
            try
            {
                if (modTime is long mt)
                    NativeFileAccess.SetFileTime(filePath, mt, ProcSymlink.Follow); //C++: setFileTime(..., ProcSymlink::follow)
            }
            catch (FileException e) { result = result with { ErrorModTime = e }; } //C++: result.errorModTime = e; /*might slice derived class?*/

            return result;
        }

        private static void ReserveSpace(ulong expectedSize)
        {
            //C++: reserveSpace — if (expectedSize < 1024) return; otherwise the fallocate(FALLOC_FL_KEEP_SIZE)
            //body is #if 0'd out ("no real benefit ... breaks Btrfs compression"), making this a no-op. Matched here.
        }
    }
}