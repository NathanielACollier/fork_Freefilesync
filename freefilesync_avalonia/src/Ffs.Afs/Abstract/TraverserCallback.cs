// *****************************************************************************
// * Ported from FreeFileSync (C++) afs/abstract.h                            *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes (C++ -> C#): C++ nested "AbstractFileSystem::TraverserCallback"
// -> top-level abstract class; the nested HandleLink/HandleError enums + the
// ErrorInfo struct stay nested (mirroring C++); std::shared_ptr<TraverserCallback>
// -> TraverserCallback? (null = ignore); the C++ virtual destructor is subsumed
// by GC. ErrorInfo.failTime (std::chrono::steady_clock::time_point) -> long (a
// Stopwatch.GetTimestamp() value; consumed only by UI status handlers, Phase 5).

namespace Ffs.Afs.Abstract
{
    public abstract class TraverserCallback
    {
        public enum HandleLink
        {
            Follow, //follows link, then calls "onFolder()" or "onFile()"
            Skip
        }

        public enum HandleError
        {
            Retry,
            Ignore
        }

        public abstract void OnFile(FileInfo fi); //
        public abstract HandleLink OnSymlink(SymlinkInfo si); //throw X
        public abstract TraverserCallback? OnFolder(FolderInfo fi); //
        //nullptr: ignore directory, non-nullptr: traverse into, using the (new) callback

        public readonly record struct ErrorInfo(
            string Msg,
            long FailTime,
            nint RetryNumber = 0)
        {
        }

        public abstract HandleError ReportDirError(ErrorInfo errorInfo); //failed directory traversal -> consider directory data at current level as incomplete!
        public abstract HandleError ReportItemError(ErrorInfo errorInfo, string itemName); //failed to get data for single file/dir/symlink only!
    }
}