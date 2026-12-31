// *****************************************************************************
// * Ported from FreeFileSync (C++) afs/abstract.h                            *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes (C++ -> C#): C++ nested "AbstractFileSystem::OutputStream" ->
// top-level concrete class; size_t -> nint; const void* -> ReadOnlySpan<byte>;
// std::optional<uint64_t> -> ulong?; std::unique_ptr<OutputStreamImpl> ->
// OutputStreamImpl reference; the C++ virtual destructor is subsumed by GC.
// TODO (Phase 5, i18n): the C++ error message uses zen::formatNumber (thousands
// separator) — ported here as plain ToString() until the format layer lands.

using System;
using System.Globalization;
using Ffs.Afs.Errors;

namespace Ffs.Afs.Abstract
{
    public sealed class OutputStream
    {
        private readonly OutputStreamImpl outStream; //bound!
        private readonly AbstractPath filePath;
        private readonly ulong? bytesExpected;
        private ulong bytesWrittenTotal;

        public OutputStream(OutputStreamImpl outStream, AbstractPath filePath, ulong? streamSize)
        {
            this.outStream = outStream;
            this.filePath = filePath;
            bytesExpected = streamSize;
        }

        public nint GetBlockSize() => outStream.GetBlockSize(); //throw FileException

        public nint TryWrite(ReadOnlySpan<byte> buffer, nint bytesToWrite, IoCallback notifyUnbufferedIO /*throw X*/) //throw FileException, X
        {
            nint bytesWritten = outStream.TryWrite(buffer, bytesToWrite, notifyUnbufferedIO /*throw X*/); //throw FileException, X may return short!
            bytesWrittenTotal += (ulong)bytesWritten;
            return bytesWritten;
        }

        //call finalize when done!() when done, or (incomplete) file will be automatically deleted
        public FinalizeResult Finalize(IoCallback notifyUnbufferedIO /*throw X*/) //throw FileException, X
        {
            //important check: catches corrupt SFTP download with libssh2!
            if (bytesExpected is not null && bytesExpected != bytesWrittenTotal)
                throw new FileException("Cannot write file %x.".Replace("%x", FmtPath.Format(AbstractFileSystem.GetDisplayPath(filePath))), //instead we should report the source file, but don't have it here...
                                        "Unexpected size of data stream:" + ' ' + FormatNumber(bytesWrittenTotal) + '\n' +
                                        "Expected:" + ' ' + FormatNumber(bytesExpected.Value));

            FinalizeResult result = outStream.Finalize(notifyUnbufferedIO); //throw FileException, X (C++: const local — C# const is not allowed for structs)
            return result;
        }

        //C++: zen::formatNumber (thousands separator) — TODO Phase 5 (i18n/format layer)
        private static string FormatNumber(ulong value) => value.ToString(CultureInfo.InvariantCulture);
    }
}