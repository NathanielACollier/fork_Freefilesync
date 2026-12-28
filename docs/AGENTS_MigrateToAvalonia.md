# AGENTS_MigrateToAvalonia.md

> **Purpose.** This document is the migration blueprint for porting this FreeFileSync fork
> from **C++26 / wxWidgets 3.4 (GTK3)** to **.NET (C#) / Avalonia UI**. It is written as an
> executable plan for an AI coding agent (or human) to follow. Every section maps an existing
> C++ module to its .NET/Avalonia counterpart, calls out compatibility constraints, and ends
> with a phased plan, a risk register, and a verification strategy.
>
> **Repo layout note:** the C++ tree has since been reorganized into `freefilesync_cpp/`; all
> C++ paths cited in this document (e.g. `FreeFileSync/Source/base/...`, `zen/...`, `wx+/...`)
> are relative to `freefilesync_cpp/`. The future .NET solution will live in `freefilesync_avalonia/`.
>
> **Target stack.** .NET 8 LTS (or newer), Avalonia 11.x, C# 12+. Cross-platform
> (Windows / Linux / macOS), matching the original's intent.
>
> **License.** The source is GPL-3.0. The .NET port must remain GPL-3.0 compatible. Any
> third-party .NET libraries used must be GPL-compatible (e.g. avoid GPL-incompatible deps;
> prefer MIT/BSD/Apache-2.0 or the BCL).

---

## 0. TL;DR for the implementing agent

1. **Do not** try a line-by-line transliteration. Re-express the C++ idioms in native C#:
   `Zstring`→`string`, `SharedRef<T>`→class references, `ThreadStopRequest`→`CancellationToken`,
   `AsyncGuiQueue`→Avalonia `Dispatcher`, custom `zen::Grid`→Avalonia virtualized controls.
2. **Preserve the on-disk data formats** (`.ffs_cfg` XML, `GlobalSettings.xml`, `.ffs_db`
   binary, `.ffs_tmp`, `.ffs_lock`) so existing user configurations and sync databases remain
   readable. This is a hard requirement for a drop-in replacement.
3. **Build bottom-up**: domain core (`base/`) and the abstract file system (`afs/`) first —
   they are pure logic and portable — then the Avalonia UI. The UI is the largest rewrite.
4. **The two hardest problems** are (a) the virtual file/tree/settings grids and
   (b) the wxFormBuilder-generated dialogs (`gui_generated.*`). Budget the most effort there.
5. **Keep the C++ tree as the reference.** Every C# type should be traceable to a C++ header.
   Use the mapping tables in §4–§9 as the contract.

---

## 1. Current architecture (C++ / wxWidgets)

The repo is a single-tree, Makefile-driven build (no CMake). Two executables are produced:

| Binary | Source root | Makefile |
|---|---|---|
| `FreeFileSync_<arch>` | `FreeFileSync/Source/` | `FreeFileSync/Source/Makefile` |
| `RealTimeSync_<arch>` | `FreeFileSync/Source/RealTimeSync/` | `.../RealTimeSync/Makefile` |

Build deps (pkg-config): `openssl`, `libcurl`, `libidn2`, `libssh2`, `gtk+-3.0`, optional
`libselinux`; plus `wxWidgets` (std, aui, richtext). Compiler flag `-std=c++26`, but the code
is effectively **C++17-flavoured** (no concepts/coroutines/ranges/modules/`jthread`/`stop_token`
anywhere — verified by grep). Threading is `std::thread` + exception-based interruption.

### 1.1 Layer map

```
┌─────────────────────────────────────────────────────────────┐
│  FreeFileSync/Source/ui/      wxWidgets UI (main_dlg, grids) │  ← rewrite as Avalonia XAML
│  FreeFileSync/Source/RealTimeSync/  RTS UI + inotify monitor │
├─────────────────────────────────────────────────────────────┤
│  wx+/                          wxWidgets helper lib (grid,    │  ← replace w/ Avalonia + BCL
│                                async_task, image_*, popup)   │
├─────────────────────────────────────────────────────────────┤
│  FreeFileSync/Source/base/     DOMAIN + SYNC ENGINE          │  ← port to C# (pure logic)
│  FreeFileSync/Source/afs/      ABSTRACT FILE SYSTEM + backends│  ← port; backends via .NET libs
├─────────────────────────────────────────────────────────────┤
│  zen/  zenXml/                 platform/foundation lib       │  ← mostly replaced by .NET BCL
│  xBRZ/  libcurl/  libssh2/     vendored 3rd-party            │  ← dropped / substituted
└─────────────────────────────────────────────────────────────┘
```

### 1.2 Directory inventory

| Dir | Origin | Role in port |
|---|---|---|
| `zen/` | 3rd-party utility lib (Zenju, GPL) | **Mostly dropped** — replaced by .NET BCL. A few helpers need a C# re-implementation (path phrases, `SharedRef` semantics, `serialize.h` binary format). |
| `zenXml/` | 3rd-party (zen) | **Dropped** — use `System.Xml.Linq`. |
| `wx+/` | 3rd-party wx helper lib | **Dropped** — replaced by Avalonia + BCL. |
| `xBRZ/` | 3rd-party image scaler | **Dropped** — Avalonia handles DPI scaling natively. |
| `libcurl/` | thin curl wrapper | **Dropped** — use `HttpClient` (or keep curl via P/Invoke if FTP needs it). |
| `libssh2/` | thin libssh2 wrapper | **Dropped** — use SSH.NET (or keep libssh2 via P/Invoke). |
| `FreeFileSync/Source/base/` | **project core** | **Port** — domain model + sync engine. |
| `FreeFileSync/Source/afs/` | **project core** | **Port** — AFS abstraction + 4 backends. |
| `FreeFileSync/Source/ui/` | **project core** | **Rewrite** — Avalonia XAML + view-models. |
| `FreeFileSync/Source/RealTimeSync/` | **project core** | **Port + rewrite** — monitor logic + Avalonia UI. |

---

## 2. Target architecture (.NET / Avalonia)

Proposed solution layout (new repo or subdirectory `dotnet/`):

```
FreeFileSync.NET/
├── FreeFileSync.sln
├── src/
│   ├── Ffs.Core/                 # domain + sync engine  (port of base/)
│   │   ├── Model/                # structures, file_hierarchy, filters, versioning
│   │   ├── Comparison/           # comparison, binary (content hash), time diff
│   │   ├── Sync/                 # synchronization, parallel_scan, db_file, dir_lock
│   │   └── Platform/             # XDG paths, recycler/trash, sys_info, errors
│   ├── Ffs.Afs/                  # abstract file system + backends (port of afs/)
│   │   ├── Abstract/             # IAbstractFileSystem, AbstractPath, streams
│   │   ├── Native/               # System.IO based
│   │   ├── Sftp/                 # SSH.NET
│   │   ├── Ftp/                  # HttpClient / FluentFTP
│   │   └── Gdrive/               # HttpClient + Google Drive REST
│   ├── Ffs.Config/               # config model + XML/binary persistence (config.h/cpp)
│   ├── Ffs.App/                  # Avalonia UI — main application (port of ui/)
│   │   ├── Views/                # XAML windows/usercontrols
│   │   ├── ViewModels/           # MVVM glue
│   │   └── Assets/               # icons, sounds, CSS-equivalent themes
│   └── Ffs.RealTimeSync/         # Avalonia UI — RealTimeSync (port of RealTimeSync/)
├── tests/
│   ├── Ffs.Core.Tests/
│   ├── Ffs.Afs.Tests/
│   └── Ffs.Config.Tests/
└── docs/
```

**Guiding principles**
- `Ffs.Core` and `Ffs.Afs` are **UI-free** class libraries (unit-testable headless). This
  mirrors the existing separation: `base/` + `afs/` never touch wxWidgets except through the
  `StatusHandler` callback interface.
- `Ffs.App` / `Ffs.RealTimeSync` are Avalonia executables. They reference the class libraries.
- Use **MVVM** (e.g. CommunityToolkit.Mvvm) for the UI layer; the C++ code is not MVVM, so the
  view-models are a new layer that adapts the domain events to Avalonia binding.
- Keep the C++ exception style: throw domain exceptions (`FileError`, `SysError`) and let the
  UI layer catch and surface them — this maps cleanly to C# exceptions.

---

## 3. Global idiom translations

Apply these everywhere. They are the single most important part of the port.

| C++ idiom | .NET / Avalonia replacement | Notes |
|---|---|---|
| `Zstring` (`zen::Zbase<char>`, ref-counted COW) | `string` | .NET strings are immutable refs; no COW needed. |
| `std::wstring` literals `L"..."` | `string` `"..."` | The code mixes `Zstring`/`wstring`; unify on `string`. |
| `zen::SharedRef<T>` / `makeSharedRef` | plain class reference `T` | GC handles lifetime. Remove all ref-count noise. |
| `zen::Range`, `DerefIter` | `IEnumerable<T>`, LINQ | |
| `ThreadStopRequest` exception (interruption) | `CancellationToken` + `OperationCanceledException` | The single biggest threading change. |
| `zen::InterruptibleThread`, `ThreadGroup` | `Task` / `Task.WhenAll` / `Parallel` | |
| `zen::Protected<T>` | `lock` + field, or `ConcurrentDictionary` | |
| `wx+/async_task.h AsyncGuiQueue` (wxTimer polling) | `Dispatcher.UIThread.InvokeAsync` / `DispatcherChannel` | |
| `base/status_handler_impl.h AsyncCallback` (mutex+condvar) | `TaskCompletionSource<T>` / `System.Threading.Channels` | Headless/batch bridge. |
| `ZEN_ON_SCOPE_EXIT(...)` (scope guard) | `using` / `try`/`finally` / `IDisposable` | |
| `std::optional<T>` | `T?` / `Nullable<T>` | |
| `std::variant<...>` | `record` hierarchy or `object` + pattern match | |
| `std::function<...>` | `Func<...>` / `Action<...>` | |
| `std::chrono::duration` | `TimeSpan` | |
| `zen::serialize.h` `readNumber/writeNumber` | `BinaryReader`/`BinaryWriter` | **Must preserve byte format** (§8). |
| `#include <zen/i18n.h>` `_("...")` macro | resource files / `Properties.Resources` or a translation handler | §7. |
| wxWidgets `wxString::Format` | `string.Format` / interpolation | |
| `assert(...)` | `Debug.Assert` / guard clauses | |
| exceptions `throw FileError` | custom `FileException : Exception` | §6.4. |

---

## 4. `zen/` foundation → .NET BCL

Most of `zen/` disappears. The table lists what to use instead and what needs a hand-written
C# helper.

| zen header | Responsibility | .NET replacement |
|---|---|---|
| `zstring.h`, `string_base.h`, `string_tools.h` | COW string + path helpers | `string` + a small `FfsStringTools` static class for path-phrase ops (`trim`, `startsWith`, `endsWith`, `getFormattedDirectoryName`). **Note** path-phrase semantics (trailing-space survival) must be preserved — see §4.1. |
| `stl_tools.h` (`SharedRef`, `Range`, `eraseIf`, `mergeTraversal`) | container helpers | LINQ + class refs. `mergeTraversal` → a small merge iterator. |
| `thread.h` (`InterruptibleThread`, `ThreadGroup`, `runAsync`, `Protected<T>`, `AsyncFirstResult`) | threading | `Task`, `CancellationTokenSource`, `Parallel`. `AsyncFirstResult` → `Task.WhenAny`. |
| `file_io.h` | stream concepts | `System.IO.Stream`, `FileStream`, `BufferedStream`. |
| `file_access.h` (stat/chmod/copy/move/symlink) | file ops | `System.IO.File`/`FileOperations`/`Directory`. For `chmod`/symlinks/ownership on Linux use `Mono.Posix.NETStandard` or P/Invoke `libc`. |
| `file_path.h` (`appendPath`, path-phrase replacement) | path math | `System.IO.Path` + custom phrase resolver (§4.1). |
| `file_traverser.h` (non-recursive `traverseFolder`) | directory enumeration | `Directory.EnumerateFileSystemEntries` + manual symlink/attr fetch; or `System.IO` + P/Invoke `lstat`. |
| `serialize.h` (binary `.ffs_db`, `unbufferedLoad/Save`, `StreamCopy`) | binary I/O | `BinaryReader`/`BinaryWriter`. **Preserve format** (§8). |
| `crc.h` | CRC | `System.IO.Hashing.Crc32` (needs `System.IO.Hashing` pkg). |
| `open_ssl.h` | crypto | `System.Security.Cryptography` (SHA256, AES, etc.). |
| `argon2.h` (password hashing for config encryption) | KDF | `Konscious.Security.Cryptography.Argon2` (MIT) or ASP.NET Core `PasswordHasher<T>` (Argon2id). |
| `zlib_wrap.h` | inflate/deflate + Adler | `System.IO.Compression` (`DeflateStream`/`ZLibStream`) + `System.IO.Hashing.Adler32` (.NET 9+). |
| `socket.h` | raw sockets | `System.Net.Sockets`. |
| `http.h` | HTTP/TLS client | `System.Net.Http.HttpClient` (+ `SocketsHttpHandler`). |
| `sys_error.h` (GLib `formatSystemError`) | error strings | Custom `SysError`; format via P/Invoke `strerror_r` or a managed errno table. |
| `sys_info.h` | OS/mem info | `Environment`, `GC.GetGCMemoryInfo`, `OperatingSystem`. |
| `sys_version.h` | OS version | `Environment.OSVersion` / `RuntimeInformation`. |
| `dir_watcher.h` (inotify, recursive) | FS watching | `System.IO.FileSystemWatcher` (inotify-backed on Linux). Re-arm on subdir add — same caveat as C++. |
| `recycler.h` (GIO trash) | recycle bin | **No BCL equivalent.** Implement the FreeDesktop.org Trash spec (`~/.local/share/Trash/{files,info}`) in pure C#, or P/Invoke GIO `g_trash...`. §6.5. |
| `resolve_path.h` (path phrase → concrete paths) | path resolution | Custom resolver; preserve trailing-space + alias semantics. |
| `process_exec.h` | run external cmd | `System.Diagnostics.Process`. |
| `process_priority.h` | thread/process priority | `ProcessPriorityClass` + P/Invoke for thread priority. |
| `shutdown.h` | exit/session hooks | `AppDomain.CurrentDomain.ProcessExit`, `Console.CancelKeyPress`, SIGTERM via P/Invoke. |
| `json.h` (minimal DOM) | JSON | `System.Text.Json`. |
| `time.h` | time | `DateTime`/`DateTimeOffset`/`Stopwatch`. |
| `guid.h` | GUID | `Guid` (or custom if the on-disk format depends on it). |
| `i18n.h` | translation macros | §7. |
| `utf.h` | UTF helpers | `System.Text.Encoding.UTF8`. |
| `base64.h` | Base64 | `Convert.ToBase64String`. |
| `format_unit.h` | human-readable sizes | Custom `FormatUnit` (byte/KB/MB… + i18n). |
| `scope_guard.h` | scope exit | `using`/`try-finally`. |
| `ring_buffer.h` | ring buffer | `System.Buffers` or a small custom class. |
| `type_traits.h` (`std::span`) | spans | `Span<T>`/`ReadOnlySpan<T>`. |

### 4.1 Path-phrase semantics (do not lose these)

`zen/string_tools.h` + `resolve_path.cpp` implement FreeFileSync's "path phrase" rules that
the UI and config rely on. Re-implement faithfully in `Ffs.Core/Platform`:
- Trailing spaces are **significant** and must survive round-trips (the C++ code goes to great
  lengths for this). .NET `string.Trim()` must **not** be applied to path phrases.
- `getFormattedDirectoryName`, `appendPath`, separator normalization (`/` on Linux).
- Path-phrase **aliases** (`getPathPhraseAliases`) used by AFS devices.

---

## 5. `base/` domain + sync engine → `Ffs.Core`

This is the heart of the app and is **almost pure logic** — the most portable part. Port it
faithfully; it has no wxWidgets dependency except the `StatusHandler` callback interface.

| C++ file | C# target | Key types / notes |
|---|---|---|
| `base/structures.h` | `Ffs.Core/Model/Structures.cs` | Enums: `CompareVariant{timeSize,content,size}`, `SymLinkHandling`, `SyncDirection{none,left,right}`, `CompareFileResult`, `CompareDirResult`, `CompareSymlinkResult`, `SyncOperation` (`SO_CREATE_LEFT`…`SO_UNRESOLVED_CONFLICT`), `CudAction`, `DirectionByDiff`, `DirectionByChange`, `MainConfiguration`, `SyncConfig`, `FilterConfig`. Keep enum **values/order** stable (they are serialized). |
| `base/file_hierarchy.h` | `Ffs.Core/Model/FileHierarchy.cs` | `FileSystemObject` (name, type file/folder/symlink, children, side flags), `FilePair`/`SymlinkPair`/`FolderPair` (`BaseFolderPair<T>`). Replace `SharedRef` children with `List<T>`/class refs. Preserve `SelectSide` traversal pattern via a generic or two explicit paths. |
| `base/comparison.h` | `Ffs.Core/Comparison/Comparison.cs` | `FileTimeDiff`-based rules, `isFiletimeEqual`, ignore masks. |
| `base/binary.h` | `Ffs.Core/Comparison/BinaryComparison.cs` | rsync-style rolling checksum + `System.IO.Hashing`. **Match the C++ hashing exactly** if `.ffs_db` stores hashes (§8). |
| `base/synchronization.h` | `Ffs.Core/Sync/Synchronization.cs` | Item-level `SyncCanOnlyMove`, byte counting, versioning interplay. |
| `base/parallel_scan.h` | `Ffs.Core/Sync/ParallelScan.cs` | `Task.WhenAll` over folder workers; cancellation via `CancellationToken`. |
| `base/path_filter.h` | `Ffs.Core/Model/PathFilter.cs` | Wildcard + regex filter compilation. |
| `base/versioning.h` | `Ffs.Core/Sync/Versioning.cs` | Versioning-folder naming/numbering. |
| `base/db_file.h` | `Ffs.Core/Sync/DbFile.cs` | `.ffs_db` persistence. **Binary-compatible** (§8). |
| `base/dir_lock.h` | `Ffs.Core/Sync/DirLock.cs` | Cross-process folder locks (`FileShare`/`Mutex`/lockfile). |
| `base/speed_test.h` | `Ffs.Core/Sync/SpeedTest.cs` | |
| `base/multi_rename.h` | `Ffs.Core/Sync/MultiRename.cs` | |
| `base/icon_loader.h` | `Ffs.App` (UI concern) | Move to UI; see §9.3. |
| `base/process_callback.h` | `Ffs.Core` delegates | Per-item progress/user callbacks → `IProgress<T>` / events. |
| `base/algorithm.h`, `norm_filter.h`, `soft_filter.h`, `cmp_filetime.h`, `lock_holder.h`, `dir_exist_async.h` | `Ffs.Core` helpers | Port as needed. |
| `base/status_handler_impl.h` (`AsyncCallback`) | `Ffs.Core` + `Ffs.App` bridge | The worker→UI channel. In C#: define `IStatusHandler`; GUI implements it via `Dispatcher`, headless/batch via `TaskCompletionSource`. |
| `ffs_paths.h` | `Ffs.Core/Platform/FfsPaths.cs` | XDG: `getConfigDirPath() = ~/.config/FreeFileSync`. Use `Environment.GetFolderPath(SpecialFolder…) ` or XDG env vars. |

---

## 6. `afs/` abstract file system → `Ffs.Afs`

### 6.1 Core abstraction

`afs/abstract.h` defines the central interface. Port it 1:1 as a C# interface:

```csharp
// Ffs.Afs/Abstract/IAbstractFileSystem.cs
public enum ItemType : byte { File, Folder, Symlink }

public readonly record struct AfsPath(string Value);          // device-relative, no lead/trail '/'
public readonly record struct AbstractPath(IAbstractFileSystem Device, AfsPath Path);

public interface IAbstractFileSystem
{
    bool IsNullFileSystem { get; }
    string GetDisplayPath(AfsPath p);
    string GetInitPathPhrase(AfsPath p);
    IReadOnlyList<string> GetPathPhraseAliases(AfsPath p);

    ItemType GetItemType(AbstractPath p);                       // throws FileException
    ItemType? TryGetItemTypeIfExists(AbstractPath p);
    bool ItemExists(AbstractPath p);

    void CreateFolderPlain(AbstractPath p);
    void CreateFolderIfMissingRecursion(AbstractPath p);
    void RemoveFolderIfExistsRecursion(AbstractPath p, Action<string>? onBeforeFileDeletion,
        Action<string>? onBeforeSymlinkDeletion, Action<string>? onBeforeFolderDeletion);
    void RemoveFileIfExists(AbstractPath p);
    // ... streams, attributes, recycle session, fingerprint, auth (mirror abstract.h) ...

    InputStream OpenInputStream(AbstractPath p);
    OutputStream OpenOutputStream(AbstractPath p);
    AbstractFileAttributes GetAttributes(AbstractPath p);
    bool HasNativeTransactionalCopy { get; }
    bool SupportPermissionCopy(AbstractPath source, AbstractPath target);
}
```

- `AfsDevice` (`SharedRef<const AbstractFileSystem>`) → `IAbstractFileSystem` reference
  (treat as thread-safe / immutable, same contract as C++).
- `AbstractPathError`, `AfsConnectionLost`, etc. → C# exception hierarchy (§6.4).
- `InputStream`/`OutputStream` → wrap `System.IO.Stream`.
- `zen::TraverserCallback`-based traversal → `IEnumerable<FileSystemEntry>` or a callback
  delegate; keep it **non-recursive** like the C++ `traverseFolder`.

### 6.2 Backends

| C++ backend | Library used | .NET replacement | Effort |
|---|---|---|---|
| `afs/native.cpp` (`NativeFileSystem`) | POSIX | `System.IO` + `Mono.Posix`/P-Invoke for attrs | Low |
| `afs/sftp.cpp` (`SftpFileSystem`) | libssh2 | **SSH.NET** (`Renci.SshNet`) — MIT | Medium |
| `afs/ftp.cpp` (`FtpFileSystem`) | libcurl | `HttpClient` is weak for FTP; use **FluentFTP** (MIT) or keep libcurl via P/Invoke | Medium-High |
| `afs/gdrive.cpp` (`GdriveFileSystem`) | libcurl + own HTTP/TLS + Google Drive REST | `HttpClient` + OAuth; **the path→ID mapping logic is the most intricate** (~3.9k lines) | High |

> **Decision point:** For SFTP/FTP/GDrive you may either (a) re-implement on managed libs
> (SSH.NET / FluentFTP / HttpClient) — cleaner, no native deps — or (b) keep the C libraries via
> P/Invoke for byte-for-byte behavioral parity. **Recommend (a)** for a true .NET port; document
> any behavioral differences (buffer sizes, retry timing). The `SFTP_OPTIMAL_BLOCK_SIZE_*`
> constants and the `MAX_SFTP_*` sizing in `sftp.cpp` should be re-derived for SSH.NET.

### 6.3 AFS init/teardown

`afs/init_curl_libssh2.cpp` initializes global curl/libssh2 state. In .NET this largely
disappears (HttpClient/SSH.NET manage their own state); keep an `Afs.Initialize()`/
`Afs.Shutdown()` hook for parity and for the GDrive OAuth token cache.

### 6.4 Exception taxonomy

Map the C++ error types to a C# hierarchy in `Ffs.Core`:

```csharp
public class FileException : Exception { public FileException(string msg) : base(msg) {} }
public class SysError : FileException { public int Errno { get; } /* ... */ }
public class AbstractPathError : FileException { /* ... */ }
public class AfsConnectionLost : FileException { /* ... */ }
public class ErrorRestartRequired : Exception { /* ... */ }   // dark-mode/theme change
```

Preserve the "which exceptions may escape which function" contract from the C++ `//throw X`
comments — the UI relies on it to decide what to catch and how to report.

### 6.5 Recycle bin / trash

`zen/recycler.h` uses GIO on Linux. .NET has **no built-in trash**. Options:
1. **Implement FreeDesktop.org Trash spec** in `Ffs.Core/Platform/Trash.cs` (pure C#, no native
   dep): move to `~/.local/share/Trash/files`, write `.info` files. Recommended.
2. P/Invoke GIO (`g_file_move` with `G_FILE_MOVE_OPERATION_MOVE` to trash / `gio trash`).
On Windows use `FileSystem` recycle via `Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile`
(recycle option) or P/Invoke `SHFileOperation`. macOS: `.Trash` via Foundation P/Invoke.

---

## 7. Localization

C++ uses `zen/i18n.h` macros `_("...")` / `_P(s,p,n)` backed by a global `TranslationHandler`,
with translations shipped as a **zip** loaded via `localizationInit(zipPath)`; parsing helpers
`parse_lng.h` / `parse_plural.h`; `localization.cpp` drives `wxTranslations`.

**.NET approach**
- Replace `_("...")` with a static `Tr.String(string key)` (or source generators / resx). For a
  faithful port, keep the **same translation zip format** and loader so existing `.ffs_lng`
  assets work; implement `TranslationHandler` in C# and a `Localize` helper.
- Plural forms `_P(s,p,n)` → `Tr.Plural(...)`.
- If you prefer idiomatic .NET, switch to `.resx` + `IStringLocalizer`, but then **you lose
  compatibility with the existing translation zips** — call this out as a product decision.
- Language switching at runtime (C++ re-inits `wxTranslations`) → in Avalonia, raise a
  resource-changed event and re-render; or require restart (simpler, document it).

---

## 8. Data-format compatibility (HARD requirement)

To be a drop-in replacement, the .NET app **must read and write the same files** the C++ app
produces. Preserve byte-for-byte where stated.

| Artifact | Format | Compatibility action |
|---|---|---|
| `GlobalSettings.xml` | XML, `XML_FORMAT_GLOBAL_CFG = 28` | Same element/attribute names + values. Implement the same **version-migration** ladder on load. |
| `*.ffs_cfg` (per-config) | XML, `XML_FORMAT_SYNC_CFG = 23` | Same. |
| `sync.ffs_db` | **binary** (`zen/serialize.h`) | **Byte-identical.** Re-implement `readNumber/writeNumber` with the same widths/endian/compression. Add a round-trip test against a C++-produced `.ffs_db`. |
| `*.ffs_tmp`, `*.ffs_lock` | binary/temp/lock | Same endings + semantics (shared with RealTimeSync). |
| Password-protected config values | Argon2 + OpenSSL | Same KDF params if existing encrypted configs must decrypt. Verify Argon2 variant/params match. |
| Translations (`*.ffs_lng` zip) | zip | Same layout if reusing the loader (§7). |

**Action:** before porting `db_file.cpp`, write a small C++ harness that dumps a `.ffs_db` and
a golden-file test in C# that asserts identical bytes. This is the highest-risk compatibility
area; treat it as a first-class deliverable.

> Note: the current fork's `Bugs.txt` documents hand-patches to wxWidgets/libssh2/libcurl that
> the **stock** distro packages lack. That does not affect the .NET port (those libs are
> dropped), but it confirms the C++ reference build expects specific library behavior — another
> reason to keep the C++ tree as the behavioral oracle.

---

## 9. `ui/` + `wx+/` → Avalonia (`Ffs.App`)

This is the largest rewrite. wxWidgets is imperative and widget-centric; Avalonia is XAML +
binding + MVVM. Treat the C++ UI as a **specification of behavior**, not code to transliterate.

### 9.1 Widget mapping

| wxWidgets / wx+ | Avalonia |
|---|---|
| `wxFrame` / `wxDialog` (`main_dlg`, `small_dlgs`, `rename_dlg`) | `Window` / `UserControl` + `Dialog` services |
| `wxFormBuilder`-generated `gui_generated.*` (~6k+ lines) | **Hand-authored XAML** reproducing the layout |
| `wx+/grid.h` custom virtual `zen::Grid` (`GridData` provider) | **Avalonia virtualized `DataGrid`** or a custom `ItemsControl`/`Control` with on-demand rendering — *the single hardest UI item* |
| `ui/file_grid`, `ui/tree_grid`, `ui/cfg_grid`, `ui/search_grid` (virtual grids) | Avalonia `DataGrid` with `EnableRowVirtualization`, or custom virtual panel |
| `wx+/async_task.h AsyncGuiQueue` | `Dispatcher.UIThread.InvokeAsync` / `DispatcherChannelWriter` |
| `wx+/popup_dlg*` | `Window` + `DialogHost`/`MessageBox` (Avalonia) |
| `wx+/darkmode` (GTK theme detect) | `Application.RequestedThemeVariant` + platform theme detection |
| `wx+/file_drop` | Avalonia `DragDrop` / `AllowDrop` |
| `wx+/graph` (speed graph) | Custom `Control` overriding `Render(DrawingContext)` |
| `wx+/taskbar`, `ui/tray_icon` | Avalonia `TrayIcon`/`StatusIcon` (Avalonia 11) + platform APIs |
| `wx+/tooltip` | Avalonia `ToolTip.Tip` |
| `wx+/context_menu` | Avalonia `ContextMenu` / `MenuFlyout` |
| `wx+/image_resources` (xBRZ DPI scaling) | Avalonia assets + native DPI scaling (xBRZ not needed) |
| `wx+/image_holder`, `image_tools` | `WriteableBitmap` / `Bitmap` |
| `wx+/color_tools` | `Avalonia.Media.Color` helpers |
| `wx+/choice_enum` | `ComboBox` + enum `IValueConverter` |
| `wx+/bitmap_button`, `toggle_button`, `std_button_layout` | `Button` styles / `UniformGrid` |
| `wx+/rtl` | `FlowDirection` |
| `wx+/window_tools`, `dc.h`, `app_main` | Avalonia window/App helpers |
| `wxPanel`/`wxSplitterWindow` (`triple_splitter`) | `Grid`/`DockPanel` + `GridSplitter` |
| `wxTreeCtrl`/custom tree (`tree_grid`) | `TreeView` or virtualized custom |
| `wxPropertyGrid`-like settings matrix (`cfg_grid`) | `DataGrid` |

### 9.2 The grids (highest effort)

`wx+/grid.h` is a custom virtual grid: cells are rendered on demand from a `GridData` provider,
not backed by a UI-framework control tree. Avalonia has no drop-in equivalent with this exact
model. Recommended approach:
- Use **Avalonia `DataGrid`** (`Avalonia.Controls.DataGrid`) with row virtualization for the
  file/tree/search grids; bind to view-models exposing the same columns the C++ grid renders.
- For the settings matrix (`cfg_grid`) and any pixel-exact needs, implement a custom
  `Control`/`Panel` that overrides `Render` and paints cells from a data provider — mirroring
  `GridData`.
- Preserve the **column model, sorting, multi-select, drag-drop, and inline edit** behaviors
  from the C++ grids; enumerate them from `file_grid.cpp`/`tree_grid.cpp`/`cfg_grid.cpp` as the
  behavioral spec.

### 9.3 Icons

- App/UI icons: move `FreeFileSync/Build/Resources` images into `Ffs.App/Assets` (embedded
  `avares://`). Avalonia scales for DPI natively — **drop xBRZ**.
- **File-type icons**: C++ uses GTK `GIcon` (`zen::FileIconHolder`, `g_content_type_get_icon`).
  In Avalonia, use an `IIconThemeProvider`/icon-theme lookup, or P/Invoke the platform icon
  service; provide a managed fallback set for Linux. This is a known gap — implement a
  `FileIconProvider` abstraction with a GTK/P-Invoke backend on Linux.

### 9.4 Threading in the UI

Replace `AsyncGuiQueue` (wxTimer polling) with proper async:
- Long tasks → `Task.Run` / `Channel`; results marshalled via `Dispatcher.UIThread.Post`.
- Cancellation → `CancellationTokenSource` wired to the Stop button (replaces
  `ThreadStopRequest`).
- The `StatusHandler` interface (§5) is the seam: GUI thread-safe implementation posts to the
  dispatcher; batch/RTS uses a headless implementation.

---

## 10. RealTimeSync → `Ffs.RealTimeSync`

| C++ | .NET |
|---|---|
| `monitor.cpp` (`monitorDirectories(...)`: inotify + debounce + external cmd) | `FileSystemWatcher` (inotify on Linux) + debounce timer + `Process` |
| `zen/dir_watcher.h` (`DirWatcher`, re-arm on subdir add) | `FileSystemWatcher` with `IncludeSubdirectories`; **re-create watcher when subdirs are added** (same inotify caveat as C++) |
| `main_dlg` (folder panels, `AsyncGuiQueue`, config, shutdown cookie) | Avalonia `Window` + view-model + `Dispatcher` |
| `config.h` (external command template, delay, monitor settings) | Config model in `Ffs.Config`; same `.ffs_cfg`/`.ffs_db`/`.ffs_lock` endings |
| `executeExternalCommand(const std::wstring& action)` | `ProcessStartInfo` with the action name |
| Debounce: `nextExecTime = steady_clock::now() + delay` | `Stopwatch`/`DateTime` + `Task.Delay` |

Preserve: `FOLDER_EXISTENCE_CHECK_INTERVAL`, `cbInterval` polling, error reporting callback, and
the UI-update request callback.

---

## 11. Phased migration plan

Each phase is independently buildable and testable. Do **not** skip the compatibility tests.

- **Phase 0 — Scaffolding.** Create the solution (§2), target frameworks, Avalonia app that
  opens an empty window, CI that builds + runs unit tests. *Deliverable: `dotnet build` green,
  empty Avalonia window launches on Linux/Windows/macOS.*
- **Phase 1 — Core domain.** Port `base/structures.h`, `file_hierarchy.h`, `path_filter.h`,
  `comparison.h` to `Ffs.Core`. Port the path-phrase helpers (§4.1). *Deliverable: unit tests
  for comparison rules + filters pass.*
- **Phase 2 — Sync engine.** Port `synchronization.h`, `binary.h`, `versioning.h`,
  `parallel_scan.h`, `dir_lock.h`, `speed_test.h`, `multi_rename.h`. Implement `IStatusHandler`
  + headless bridge. *Deliverable: headless two-way sync of a temp folder tree produces correct
  results; cancellation works.*
- **Phase 3 — Data compatibility.** Port `db_file.h` + `config.h`/`config.cpp` (XML + binary).
  **Write golden-file round-trip tests** against C++-produced `.ffs_db`/`.ffs_cfg`
  (§8). *Deliverable: .NET reads a C++ `.ffs_db` and re-emits identical bytes; reads an existing
  `GlobalSettings.xml` (format 28) and `.ffs_cfg` (format 23).*
- **Phase 4 — AFS native.** Port `afs/abstract.h` + `afs/native.cpp` on `System.IO`. Implement
  trash (§6.5). *Deliverable: native copy/move/delete/trash pass integration tests.*
- **Phase 5 — Avalonia UI shell.** Build `Ffs.App`: main window, folder-pair editor, settings
  panel, run/cancel, progress + log. Use MVVM; wire `IStatusHandler` to the dispatcher.
  *Deliverable: GUI-driven two-way sync end-to-end on the native backend.*
- **Phase 6 — Virtual grids.** Implement the file/tree/search/cfg grids (§9.2) — the hardest UI
  work. *Deliverable: grids match C++ behavior (sorting, selection, drag-drop, inline edit).*
- **Phase 7 — Remote backends.** Port SFTP (SSH.NET), FTP (FluentFTP/HttpClient), GDrive
  (HttpClient + OAuth + path→ID mapping). *Deliverable: each backend passes an AFS conformance
  suite (run the same tests as the native backend).*
- **Phase 8 — RealTimeSync.** Port `Ffs.RealTimeSync` (§10). *Deliverable: RTS reacts to FS
  changes, debounces, runs the external command.*
- **Phase 9 — Polish & parity.** Tray icon, dark mode, localization (§7), batch mode, version
  check, sounds, exit codes (`return_codes.h`), `process_priority`. *Deliverable: feature parity
  checklist signed off; performance within tolerance of the C++ build.*

---

## 12. Risk register

| # | Risk | Impact | Mitigation |
|---|---|---|---|
| 1 | Virtual grid rendering model has no Avalonia drop-in | High (schedule) | §9.2: DataGrid + custom `Render` fallback; prototype early in Phase 6 |
| 2 | `.ffs_db` binary format drift | High (data loss / incompat) | Golden-file byte-identical tests (Phase 3) |
| 3 | GDrive path→ID mapping (~3.9k lines) is intricate | High | Port last (Phase 7); keep C++ as oracle; extensive conformance tests |
| 4 | Path-phrase trailing-space semantics lost | Med (silent bugs) | Dedicated `FfsStringTools` + round-trip tests (§4.1) |
| 5 | No .NET trash/recycler | Med | FreeDesktop spec or P/Invoke (§6.5) |
| 6 | FTP support weak in BCL | Med | FluentFTP or keep libcurl via P/Invoke (§6.2) |
| 7 | Argon2 params mismatch → encrypted configs won't decrypt | Med | Verify KDF params in Phase 3 |
| 8 | File-type icons (GTK GIcon) unavailable | Low-Med | `FileIconProvider` abstraction + fallback (§9.3) |
| 9 | wxFormBuilder layouts (~6k lines) must be re-authored | Med (effort) | Treat C++ as spec; XAML per dialog in Phase 5 |
| 10 | Localization zip format vs resx | Low | Decide in §7; keep zip loader for compatibility |
| 11 | Exception `//throw X` contract drift | Low-Med | Preserve taxonomy (§6.4); UI catch sites mirror C++ |
| 12 | GPL compatibility of chosen .NET libs | Low | Prefer MIT/BSD/Apache; audit before adding deps |

---

## 13. Verification strategy

1. **Unit tests** (`Ffs.Core.Tests`, `Ffs.Config.Tests`): comparison rules, filters, versioning,
   path phrases, config (de)serialization.
2. **Golden-file compatibility tests** (Phase 3): byte-identical `.ffs_db` round-trip; parse
   existing `GlobalSettings.xml`/`.ffs_cfg`; assert identical re-serialization.
3. **AFS conformance suite**: one shared test set run against **every** backend (native/sftp/
   ftp/gdrive) — list attrs, create/remove, streams, traversal, trash.
4. **Headless sync integration test**: two temp trees, run the engine, assert resulting tree +
   byte counts + status-handler event order.
5. **UI smoke test**: launch Avalonia app, drive a sync, assert progress/log/tray behavior.
6. **Differential test (optional, high value)**: run C++ and .NET binaries on the same input
   trees and diff the produced `.ffs_db` and log output.
7. **Performance**: time a large-tree scan + copy vs the C++ `-O3` build; investigate any
   regression > ~20%.

---

## 14. Agent working agreements

- **Traceability:** every new C# file starts with a comment naming the C++ source it derives
  from (e.g. `// Ported from FreeFileSync/Source/base/comparison.h`).
- **No premature UI:** get Phases 1–4 green headless before touching Avalonia.
- **Compatibility first:** never change an on-disk format without a migration + test (§8).
- **Keep the oracle:** the C++ tree stays in-repo as the behavioral reference; when in doubt,
  read the C++ and match it.
- **Incremental commits:** one phase per logical change set; keep `dotnet build` + tests green
  at every step.
- **License:** remain GPL-3.0 compatible; audit every NuGet dependency.

---

*End of migration blueprint. Generated from analysis of the C++/wxWidgets source tree; the C++
sources remain the authoritative specification.*