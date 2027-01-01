// *****************************************************************************
// * Ported from FreeFileSync (C++) zen/file_path.h + zen/file_path.cpp       *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes (C++ -> C#): a minimal subset of zen/file_path that the AFS
// foundation needs now (the full resolver chain, parsePathComponents,
// compareNativePath, ... land with the path-phrase work, blueprint §4.1):
//   FILE_NAME_SEPARATOR (const Zchar '/') -> FileNameSeparator (constant '/')
//   appendPath(basePath, relPath)         -> AppendPath
//   zen endsWith/startsWith               -> string.EndsWith/StartsWith (BCL)
//   assert(isValidRelPath(relPath))       -> skipped; validation arrives with the
//                                            path-tools port (§4.1)

namespace Ffs.Afs.Abstract
{
    public static class FilePath
    {
        //C++: const Zchar FILE_NAME_SEPARATOR = '/'; (zen/file_path.h:12 — unconditional)
        public const char FileNameSeparator = '/';

        public static string AppendPath(string basePath, string relPath)
        {
            //C++: assert(isValidRelPath(relPath));
            if (relPath.Length == 0)
                return basePath; //with or without path separator, e.g. C:\ or C:\folder

            //C++: //assert(!basePath.empty());
            if (basePath.Length == 0) //basePath might be a relative path, too!
                return relPath;

            if (basePath.EndsWith(FileNameSeparator.ToString()))
                return basePath + relPath;

            //C++: output.reserve(...); return std::move(output) + FILE_NAME_SEPARATOR + relPath;
            return basePath + FileNameSeparator + relPath; //
        }

        //C++: inline Zstring getItemName(itemPath) { return afterLast(itemPath, FILE_NAME_SEPARATOR, IfNotFoundReturn::all); }
        public static string GetItemName(string itemPath)
        {
            int pos = itemPath.LastIndexOf(FileNameSeparator);
            return pos >= 0 ? itemPath[(pos + 1)..] : itemPath; //IfNotFoundReturn::all: whole string if no separator
        }

        //C++: std::optional<Zstring> getParentFolderPath(itemPath) — parsePathComponents-based (volume/UNC aware).
        //SIMPLIFIED for absolute POSIX paths; the full parsePathComponents resolver lands with the
        //path-phrase work (blueprint §4.1). Caveats: relative names, UNC/volume roots and trailing
        //separator normalization are not (yet) modeled.
        public static string? GetParentFolderPath(string itemPath)
        {
            int pos = itemPath.LastIndexOf(FileNameSeparator);
            if (pos < 0)
                return null; //no separator: bare relative name
            if (pos == 0)
                return itemPath.Length == 1 ? null : FileNameSeparator.ToString(); //"/" -> null (device root); "/x" -> "/"
            return itemPath[..pos];
        }
    }
}