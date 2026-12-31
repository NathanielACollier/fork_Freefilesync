// *****************************************************************************
// * Ported from FreeFileSync (C++) base/structures.h                          *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   C++ "enum class SyncDirection : unsigned char" -> ": byte" (C++ comment:
//   "save space for use in FileSystemObject!"); PascalCase members; underlying
//   type + member order preserved because enum values get serialized.

namespace Ffs.Core.Model
{
    public enum SyncDirection : byte //save space for use in FileSystemObject!
    {
        None,
        Left,
        Right
    }
}