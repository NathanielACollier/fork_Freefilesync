// *****************************************************************************
// * Ported from FreeFileSync (C++) afs/abstract.cpp                          *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes: C++ anonymous-namespace "FlatTraverserCallback" (abstract.cpp:60)
// -> internal sealed class; the default TraverseFolder hook
// (IAbstractFileSystem.TraverseFolder) wraps the three optional callbacks in it.
// std::function -> Action<T>?.

using System;
using Ffs.Afs.Errors;

namespace Ffs.Afs.Abstract
{
    internal sealed class FlatTraverserCallback : TraverserCallback
    {
        private readonly Action<FileInfo>? onFile;
        private readonly Action<FolderInfo>? onFolder;
        private readonly Action<SymlinkInfo>? onSymlink;

        public FlatTraverserCallback(Action<FileInfo>? onFile,
                                     Action<FolderInfo>? onFolder,
                                     Action<SymlinkInfo>? onSymlink)
        {
            this.onFile = onFile;
            this.onFolder = onFolder;
            this.onSymlink = onSymlink;
        }

        public override void OnFile(FileInfo fi) { if (onFile is not null) onFile(fi); }
        public override TraverserCallback? OnFolder(FolderInfo fi) { if (onFolder is not null) onFolder(fi); return null; }
        public override HandleLink OnSymlink(SymlinkInfo si) { if (onSymlink is not null) onSymlink(si); return HandleLink.Skip; }

        public override HandleError ReportDirError(ErrorInfo errorInfo) { throw new FileException(errorInfo.Msg); }
        public override HandleError ReportItemError(ErrorInfo errorInfo, string itemName) { throw new FileException(errorInfo.Msg); }
    }
}