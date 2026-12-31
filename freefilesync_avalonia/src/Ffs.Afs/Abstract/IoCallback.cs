// *****************************************************************************
// * Ported from FreeFileSync (C++) zen/serialize.h                           *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes: C++ "using IoCallback = std::function<void(int64_t bytesDelta)>;"
// (zen/serialize.h:47) -> named delegate; int64_t -> long.

namespace Ffs.Afs.Abstract
{
    public delegate void IoCallback(long bytesDelta); //throw X
}