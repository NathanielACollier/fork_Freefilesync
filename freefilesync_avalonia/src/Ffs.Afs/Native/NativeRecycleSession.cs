// *****************************************************************************
// * Ported from FreeFileSync (C++) afs/native.cpp (RecycleSessionNative)       *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0           *
// *****************************************************************************
//
// Port notes (C++ -> C#): the native recycle-bin session.
//   C++ RecycleSessionNative : AFS::RecycleSession (native.cpp:310) ->
//   NativeRecycleSession : RecycleSession; moveToRecycleBin/tryCleanup ->
//   MoveToRecycleBin/TryCleanup. The C++ moveToRecycleBin (native.cpp:702)
//   resolves the native path via the fff:: free function getNativeItemPath ->
//   NativeFileSystem.GetNativeItemPath.
//   Type mappings: Zstring -> string; std::function -> Action<string>;
//   std::logic_error -> InvalidOperationException.
//   Divergences:
//     * the C++ stores a baseFolderPath_ field that is NEVER read (vestigial,
//       native.cpp:320); the C# accepts the constructor parameter for contract
//       compatibility but does not store it (no dead state).
//     * the C++ moveToRecycleBin ignores its logicalRelPath parameter (matched).
//     * tryCleanup is empty in both (the native trash has nothing to clean up).

using System;
using Ffs.Afs.Abstract;

namespace Ffs.Afs.Native
{
    public sealed class NativeRecycleSession : RecycleSession
    {
        //= C++: explicit RecycleSessionNative(const Zstring& baseFolderPath) — the stored field is vestigial (never read)
        public NativeRecycleSession(string baseFolderPath) { }

        //- fails if item is not existing: don't leave user wonder why it isn't in the recycle bin!
        public override void MoveToRecycleBin(AbstractPath itemPath, string logicalRelPath)
        {
            string itemPathNative = NativeFileSystem.GetNativeItemPath(itemPath);
            if (itemPathNative.Length == 0)
                throw new InvalidOperationException("Contract violation!"); //C++: std::logic_error (file/line + "Contract violation!")

            NativeTrash.MoveToRecycleBin(itemPathNative); //throw FileException, RecycleBinUnavailable
        }

        public override void TryCleanup(Action<string> notifyDeletionStatus) { } //C++: empty body
    }
}