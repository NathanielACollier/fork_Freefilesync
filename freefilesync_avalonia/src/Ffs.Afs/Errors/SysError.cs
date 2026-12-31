// *****************************************************************************
// * Ported from FreeFileSync (C++) zen/sys_error.h                            *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   SysError (C++, standalone)  -> SysError : System.Exception
//   toString()                  -> Message (inherited)
//   CAVEAT (deliberate): the C++ oracle keeps SysError and FileError as SEPARATE
//   hierarchies; the blueprint's "SysError : FileException" + "Errno" member are
//   inventions (blueprint §14: the C++ code wins). SysError has no Errno member.
//   Deferred: getLastError()/formatSystemError() (errno/GetLastError formatting,
//   Phase 4); the THROW_LAST_SYS_ERROR / ASSERT_SYSERROR / DEFINE_NEW_SYS_ERROR
//   macros; and the SysErrorTimeOut/SysErrorPassword/SysErrorAbusiveFile
//   subtypes (they arrive with their own modules: process_exec, sftp/ftp, ...).

using System;

namespace Ffs.Afs.Errors
{
    //A low-level exception class giving (non-translated) detail information only - same conceptional level like "GetLastError()"!
    public class SysError : Exception
    {
        public SysError(string message) : base(message) { }
    }
}