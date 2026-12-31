// *****************************************************************************
// * Ported from FreeFileSync (C++) zen/file_error.h                          *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   FileError                    -> FileException : System.Exception
//   FileError(msg)               -> FileException(string message)
//   FileError(msg, details)      -> FileException(string message, string details)
//       (C++ joins with L"\n\n" -> C# joins with "\n\n")
//   DEFINE_NEW_FILE_ERROR(X)     -> one C# subclass per macro invocation
//   fmtPath(displayPath)         -> FmtPath.Format(displayPath)
//   THROW_LAST_FILE_ERROR macro  -> deferred (getLastError/formatSystemError,
//                                  Phase 4)
//   CAVEAT: thread-local Win32 error code is easily overwritten => evaluate
//   *before* making any (indirect) system calls (C++ comment, lines 37-40).

using System;

namespace Ffs.Afs.Errors
{
    //A high-level exception class giving detailed context information for end users
    public class FileException : Exception
    {
        public FileException(string message) : base(message) { }

        public FileException(string message, string details) : base(message + "\n\n" + details) { }
    }

    public class ErrorTargetExisting : FileException
    {
        public ErrorTargetExisting(string message) : base(message) { }
        public ErrorTargetExisting(string message, string details) : base(message, details) { }
    }

    public class ErrorFileLocked : FileException
    {
        public ErrorFileLocked(string message) : base(message) { }
        public ErrorFileLocked(string message, string details) : base(message, details) { }
    }

    public class ErrorMoveUnsupported : FileException
    {
        public ErrorMoveUnsupported(string message) : base(message) { }
        public ErrorMoveUnsupported(string message, string details) : base(message, details) { }
    }

    public class RecycleBinUnavailable : FileException
    {
        public RecycleBinUnavailable(string message) : base(message) { }
        public RecycleBinUnavailable(string message, string details) : base(message, details) { }
    }

    //----------- facilitate usage of std::wstring for error messages --------------------
    public static class FmtPath
    {
        public static string Format(string displayPath) => '"' + displayPath + '"';
    }
}