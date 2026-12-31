// *****************************************************************************
// * Ported from FreeFileSync (C++) afs/abstract.h                            *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes: C++ nested alias "AbstractFileSystem::RequestPasswordFun"
// (abstract.h:71) -> top-level named delegate (nested types become top-level
// C# types); Zstring -> string; std::function -> named delegate.

namespace Ffs.Afs.Abstract
{
    public delegate string RequestPasswordFun(string msg, string lastErrorMsg); //throw X
}