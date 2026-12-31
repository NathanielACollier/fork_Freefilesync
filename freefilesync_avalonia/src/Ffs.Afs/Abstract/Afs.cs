// *****************************************************************************
// * Ported from FreeFileSync (C++) afs/concrete.h + afs/concrete.cpp         *
// * GNU General Public License: https://www.gnu.org/licenses/gpl-3.0         *
// *****************************************************************************
//
// Port notes (C++ -> C#): AfsConfig + the free functions initAfs/teardownAfs/
// getNullPath/createAbstractPath -> AfsConfig record struct + static class Afs.
// Foundation scope (pragmatic stubs): Initialize/Shutdown are no-ops (no
// backends yet — native = Phase 4, remote = Phase 7); GetNullPath +
// CreateAbstractPath throw NotSupportedException pending the native backend
// (Phase 4) + the path-phrase resolver chain (zen/resolve_path.cpp, §4.1).
// A partial resolver risks silent wrongness on macro/relative/volume inputs,
// so an honest throw is preferred over a half-correct stub.

using System;

namespace Ffs.Afs.Abstract
{
    public readonly record struct AfsConfig(
        string ResourceDirPath, //directory to read AFS-specific files
        string ConfigDirPath)   //directory to store AFS-specific files
    {
    }

    public static class Afs
    {
        //C++ (afs/concrete.cpp:17): initAfs(cfg) — ftpInit(); sftpInit();
        //gdriveInit(appendPath(cfg.configDirPath, "GoogleDrive"),
        //           appendPath(cfg.resourceDirPath, "cacert.pem")).
        //Foundation: no backends yet (native = Phase 4, remote = Phase 7) — nothing to initialize.
        public static void Initialize(AfsConfig cfg) { }

        //C++ (afs/concrete.cpp:26): teardownAfs() — gdriveTeardown(); sftpTeardown(); ftpTeardown().
        public static void Shutdown() { }

        //C++ (afs/concrete.cpp:34): getNullPath() = createItemPathNativeNoFormatting(Zstring()).
        //Foundation: stubbed — pending the native backend (Phase 4) + path-phrase resolver (§4.1).
        public static AbstractPath GetNullPath() => throw new NotSupportedException("GetNullPath: requires the native backend (Phase 4) + path-phrase resolver (§4.1).");

        //C++ (afs/concrete.cpp:40): createAbstractPath(itemPathPhrase) — greedy native-first dispatch.
        //Foundation: stubbed — pending the path-phrase resolver chain (zen/resolve_path.cpp, §4.1) + backends (Phase 4/7).
        public static AbstractPath CreateAbstractPath(string itemPathPhrase) => throw new NotSupportedException("CreateAbstractPath: requires the path-phrase resolver chain (§4.1) + backends (Phase 4/7).");
    }
}