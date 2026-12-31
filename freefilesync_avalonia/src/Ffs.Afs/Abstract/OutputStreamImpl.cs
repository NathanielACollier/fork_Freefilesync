// *****************************************************************************
// * Ported from FreeFileSync (C++) afs/abstract.h                            *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes (C++ -> C#): C++ nested "AbstractFileSystem::OutputStreamImpl" ->
// top-level abstract class; size_t -> nint; const void* buffer (read-only) ->
// ReadOnlySpan<byte>.

using System;

namespace Ffs.Afs.Abstract
{
    public abstract class OutputStreamImpl
    {
        public abstract nint GetBlockSize(); //throw FileException; non-zero block size is AFS contract

        public abstract nint TryWrite(ReadOnlySpan<byte> buffer, nint bytesToWrite, IoCallback notifyUnbufferedIO /*throw X*/); //throw FileException, X; may return short! CONTRACT: bytesToWrite > 0

        public abstract FinalizeResult Finalize(IoCallback notifyUnbufferedIO /*throw X*/); //throw FileException, X
    }
}