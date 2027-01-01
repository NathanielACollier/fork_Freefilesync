# AGENTS_dotnetTodo.md — deferred work for the .NET port

Companion to the migration blueprints:

- `docs/AGENTS_MigrateToAvalonia.md` (blueprint #1 — port architecture; §6 owns the `afs/` layer)
- `docs/AGENTS_MigrationTonacForms.md` (blueprint #2 — UI strategy)

This file tracks work that is deliberately *not* part of the current build-green
slices: deferred features, known fidelity gaps, and platform-specific follow-ups.
Each item states the current shipped behavior so the gap is visible rather than
silent. Items here are tracked, not scheduled — do not implement one without an
explicit request. New items follow the same structure (status / area / background /
current behavior / deferred work).

---

## 1. Copy Windows ACLs (security descriptors)

**Status:** deferred · **Priority:** low · **Area:** `Ffs.Afs` — `NativeFileAccess.CopyItemPermissions` (blueprint #1 §6)

### Background

- The behavioral oracle (`freefilesync_cpp/`) is a **Linux-only fork** (Makefile/GTK3
  build). `zen/file_access.cpp` `copyItemPermissions` (~line 489) uses raw POSIX
  calls (`::stat`, `::chmod`, `::lstat`, `::chown`, `::lchown`) with **no platform
  branches**; the tree contains zero `_WIN32`/`WIN32`/`_MSC_VER` references.
  The oracle therefore defines **no Windows behavior to match**.
- Blueprint #1 nonetheless targets cross-platform (Windows / Linux / macOS), so the
  .NET port must not crash or throw on Windows.

### Current shipped behavior

- `NativeFileAccess.CopyItemPermissions` opens with an `OperatingSystem.IsWindows()`
  guard and returns early: POSIX mode bits do not exist on Windows, and sync
  proceeds without permission copying. This dissolves the CA1416 platform-compat
  warnings honestly — no suppression, no throws, no annotation cascade.

### Deferred work

- Copy Windows security descriptors (DACL/SACL) when syncing on Windows, in
  `NativeFileAccess.CopyItemPermissions`:
  - Managed option: `System.Security.AccessControl` (`File.GetAccessControl` /
    `File.SetAccessControl`).
  - P/Invoke option: Advapi32 `GetNamedSecurityInfo` / `SetNamedSecurityInfo`.
- Decide how symlink targets are handled (no managed equivalent of `lchown`;
  either leave links untouched or use `SetFileSecurity` on the link itself).
- No reference behavior exists in the oracle tree. The official upstream
  FreeFileSync has a Windows build with ACL support, but matching it would be a
  deliberate scope expansion beyond this fork's spec — flag any such decision
  here before implementing.

### Related known gaps (same method, flagged in code comments)

- SELinux security context (`copySecurityContext`) and uid/gid (`chown`/`lchown`)
  copying are not reproduced — .NET has no managed API for these; full fidelity
  would require P/Invoke (`chown`/`lchown` + libselinux).

---

## 2. i18n string extraction

**Status:** deferred to Phase 5 · **Priority:** medium · **Area:** all ported code

- All user-facing strings are currently literal English with `TODO(i18n)` markers,
  matching the C++ `_()` call sites only in English. When the Avalonia UI phase
  begins, wire the ported strings into a resource/localization mechanism
  (blueprint #2 covers UI-side string handling).

---

## 3. Remaining path-phrase free functions (Phase 4 slice 4)

**Status:** done (2026-12-31) · **Area:** `Ffs.Afs` — `NativePath` / `NativeFileSystem`

- `zen::expandMacros` / `zen::getResolvedFilePath` (plus the private
  `resolveRelativePath` / `tryExpandVolumeName` / `tryResolveMacro` /
  `formatTime` subset / `getUserHome`) are ported to `NativePath` and
  `NativeSysInfo`; the `fff::` free functions `AcceptsItemPathPhraseNative` /
  `CreateItemPathNative` / `CreateItemPathNativeNoFormatting` (native.cpp:719-750)
  are now static members of `NativeFileSystem`, covered by `tests/Ffs.Afs.Tests`.

---

## 4. `getUserHome` fidelity gaps (root elevation, empty `$HOME`)

**Status:** deferred · **Priority:** low · **Area:** `Ffs.Afs` — `NativeSysInfo.GetUserHome`

- C++ `zen::getUserHome` branches on `getuid() != 0`: non-root returns `$HOME`
  verbatim (no existence check); root deliberately ignores `$HOME` and resolves
  the *login* user's passwd entry (`getlogin()` + `getpwnam_r` → `pw_dir`) —
  "elevation, NOT impersonation!". C# has no managed `getuid()`/`getlogin()`/
  passwd-DB access, so:
  - under root it returns `$HOME` (=/root) where C++ returns the invoking
    user's home;
  - an empty `$HOME` is treated as unset (C++ honors it verbatim).
- Closing the gaps would need P/Invoke (`getuid`, `getlogin`, `getpwnam_r`) or
  `/etc/passwd` parsing; no known consumer depends on it yet.