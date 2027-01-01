// *****************************************************************************
// * Ported from FreeFileSync (C++) zen/sys_info.cpp (subset)                   *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   The sys_info subset the path resolver needs now (blueprint §4 maps
//   sys_info.h mostly to BCL: Environment/OperatingSystem); more functions
//   land with their consumers (e.g. getProcessPath/getUserDataPath).
//   zen::getUserHome (sys_info.cpp:224) -> NativeSysInfo.GetUserHome:
//   C++ non-root (getuid() != 0) returns $HOME verbatim (no existence
//   check), else (root or HOME unset) resolves the passwd-DB entry of the
//   *login* user (getLoginUser() + getpwnam_r -> pw_dir), deliberately
//   ignoring $HOME when running as root ("elevation, NOT impersonation!").
//   C# reads $HOME directly first (exact C++ match for non-root), then falls
//   back to Environment.GetFolderPath(UserProfile) — which returns $HOME
//   when it names an *existing* directory, else the passwd-DB home
//   (verified on .NET 10/Linux).
//   Gaps: (1) no managed getuid() — under root, C# returns $HOME (=/root)
//   where C++ returns the invoking user's home; (2) C++ honors an empty $HOME
//   verbatim, C# treats it as unset (docs/AGENTS_dotnetTodo.md).

using System;
using Ffs.Afs.Errors;

namespace Ffs.Afs.Native
{
    internal static class NativeSysInfo
    {
        internal static string GetUserHome() //throw FileException
        {
            //C++: if (getuid() != 0): getEnvironmentVar("HOME") — "allows the user to modify their
            //notion of 'the home directory' during a login session" (returned verbatim, no check)
            string? homeDirPath = Environment.GetEnvironmentVariable("HOME");
            if (homeDirPath is { Length: > 0 })
                return homeDirPath;

            //C++: root(0) or HOME unset: getLoginUser() + getpwnam_r() -> pw_dir
            string homePath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (homePath.Length == 0)
                throw new FileException("Cannot get process information."); //TODO (Phase 5): i18n — C++: _("Cannot get process information.")
            return homePath;
        }
    }
}