// *****************************************************************************
// * Ported from FreeFileSync (C++) afs/abstract.h                            *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes (C++ -> C#): C++ nested "AbstractFileSystem::InputStream" ->
// top-level abstract class; size_t -> nint; void* buffer (writable) ->
// Span<byte>; std::optional<StreamAttributes> -> StreamAttributes?; the C++
// virtual destructor is subsumed by GC.

using System;

namespace Ffs.Afs.Abstract
{
    public abstract class InputStream
    {
        public abstract nint GetBlockSize(); //throw FileException; non-zero block size is AFS contract!

        public abstract nint TryRead(Span<byte> buffer, nint bytesToRead, IoCallback notifyUnbufferedIO /*throw X*/); //throw FileException, ErrorFileLocked, X
        //may return short; only 0 means EOF! CONTRACT: bytesToRead > 0!

        //only returns attributes if they are already buffered within stream handle and determination would be otherwise expensive (e.g. FTP/SFTP):
        public abstract StreamAttributes? TryGetAttributesFast(); //throw FileException
    }
}