// *****************************************************************************
// * Ported from FreeFileSync (C++) afs/abstract.h + afs/abstract.cpp         *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes (C++ -> C#): C++ nested "AbstractFileSystem::RecycleSession" ->
// top-level abstract class; Zstring -> string; std::function -> Action (the C++
// contract requires a non-empty callback); the C++ virtual destructor is subsumed
// by GC. moveToRecycleBinIfExists is non-virtual in C++ and forwards to the
// virtual moveToRecycleBin + the static ItemExists check.

using System;
using Ffs.Afs.Errors;

namespace Ffs.Afs.Abstract
{
    public abstract class RecycleSession
    {
        //- multi-threaded access: internally synchronized!
        public void MoveToRecycleBinIfExists(AbstractPath itemPath, string logicalRelPath) //throw FileException, RecycleBinUnavailable
        {
            try
            {
                MoveToRecycleBin(itemPath, logicalRelPath); //throw FileException, RecycleBinUnavailable
            }
            catch (RecycleBinUnavailable) { throw; } //[!] no need for itemExists() file access!
            catch (FileException e)
            {
                try
                {
                    if (!AbstractFileSystem.ItemExists(itemPath)) //throw FileException
                        return;
                }
                //abstract context => unclear which exception is more relevant/useless:
                catch (FileException e2) { throw new FileException(e.Message.Replace("\n\n", "\n"), e2.Message.Replace("\n\n", "\n")); }

                throw;
            }
        }

        //- fails if item is not existing: don't leave user wonder why it isn't in the recycle bin!
        //- multi-threaded access: internally synchronized!
        public abstract void MoveToRecycleBin(AbstractPath itemPath, string logicalRelPath); //throw FileException, RecycleBinUnavailable

        public abstract void TryCleanup(Action<string> notifyDeletionStatus /*throw X*; displayPath may be empty*/); //throw FileException, X
    }
}