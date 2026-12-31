// *****************************************************************************
// * Ported from FreeFileSync (C++) base/structures.h                          *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0          *
// *****************************************************************************
//
// Port notes (C++ -> C#), see docs/AGENTS_MigrateToAvalonia.md:
//   Zstring -> string; default-constructed (empty) folderPathPhraseLeft/Right -> "".
//   std::optional<T> -> T? (null = C++ std::nullopt).
//   localFilter's C++ default-constructed FilterConfig -> new() so FilterConfig's
//   parameter defaults run (default(FilterConfig) would zero IncludeFilter to null);
//   property initializers require an explicit parameterless ctor (CS8983) and run
//   inside it.
//   C++ "operator==(...) const = default" -> synthesized record equality; the
//   CompConfig?/SyncConfig? fields route through their custom Equals via the
//   synthesized ==/!=.

namespace Ffs.Core.Model
{
    public readonly record struct LocalPairConfig //enhanced folder pairs with (optional) alternate configuration
    {
        public string FolderPathPhraseLeft { get; init; } = "";  //unresolved directory names as entered by user!
        public string FolderPathPhraseRight { get; init; } = ""; //

        public CompConfig? LocalCmpCfg { get; init; }
        public SyncConfig? LocalSyncCfg { get; init; }
        public FilterConfig LocalFilter { get; init; } = new();

        public LocalPairConfig() { } //CS8983: property initializers run inside this ctor
    }
}