# FreeFileSync — Linux fork (Makefile build)

A fork of [FreeFileSync](https://freefilesync.org) restructured for a simple Makefile-based
build on Linux (the upstream project uses CMake). Builds two GTK3/wxWidgets applications:

| Binary | Purpose |
|---|---|
| `FreeFileSync_x86_64` | Main folder synchronization GUI |
| `RealTimeSync_x86_64` | Companion tool: runs a command/folder-sync on filesystem changes (inotify) |

---

## Building on Arch Linux

### 1. Install dependencies

```bash
sudo pacman -S --needed base-devel wxwidgets-gtk3 openssl curl libidn2 libssh2 gtk3 zlib libselinux
```

| Package | Provides | Required? |
|---|---|---|
| `base-devel` | `g++` (GCC 16+ needed for `-std=c++26`), `make` | yes |
| `wxwidgets-gtk3` | wxWidgets 3.4 (GTK3) with `wx-config` (std, aui, richtext libs) | yes |
| `openssl` | TLS/crypto (`pkg-config openssl`) | yes |
| `curl` | FTP + Google Drive + version check (`pkg-config libcurl`) | yes |
| `libidn2` | IDN handling (`pkg-config libidn2`) | yes |
| `libssh2` | SFTP backend (`pkg-config libssh2`) | yes |
| `gtk3` | GTK3 (`pkg-config gtk+-3.0`); also pulled in by wxwidgets-gtk3 | yes |
| `zlib` | compression for `.ffs_db` (linked via `pkg-config zlib`) | yes (usually preinstalled) |
| `libselinux` | SELinux support — **optional**, auto-detected by the Makefile | no |

### 2. Build

```bash
cd freefilesync_cpp/FreeFileSync/Source
make -j$(nproc)          # builds ../Build/Bin/FreeFileSync_x86_64

cd RealTimeSync
make -j$(nproc)          # builds ../../Build/Bin/RealTimeSync_x86_64
```

Binaries land in `freefilesync_cpp/FreeFileSync/Build/Bin/`. Remove them (and object files) with:

```bash
cd freefilesync_cpp/FreeFileSync/Source           && make clean
cd freefilesync_cpp/FreeFileSync/Source/RealTimeSync && make clean
```

Object files are compiled into a temp directory (`/tmp/...`), so the source tree stays clean;
`freefilesync_cpp/FreeFileSync/Build/Bin/` is git-ignored (see `.gitignore`).
`freefilesync_cpp/FreeFileSync/Build/Resources` (sounds, icons, CSS, `cacert.pem`) contains
**checked-in runtime assets** — do not delete.

### 3. Run

```bash
./freefilesync_cpp/FreeFileSync/Build/Bin/FreeFileSync_x86_64
./freefilesync_cpp/FreeFileSync/Build/Bin/RealTimeSync_x86_64
```

User configuration lives in `~/.config/FreeFileSync/` (`GlobalSettings.xml`, `*.ffs_cfg`,
`sync.ffs_db`).

---

## Important: stock-library build deviations

The upstream project is designed to be built against **hand-patched dependencies** — see
[`freefilesync_cpp/Bugs.txt`](freefilesync_cpp/Bugs.txt), which documents required patches to
wxWidgets 3.4.0 (custom `wxColorHook` API, bug fixes), libssh2 (`MAX_SFTP_*` constants in the
public header), and libcurl. Stock distro packages do not provide these.

This fork has been adapted to build against **stock Arch packages** with the following small,
documented deviations (each is marked with a comment in the code; all paths below are relative
to `freefilesync_cpp/`):

1. **`wx+/wx_color_hook_compat.h`** (new): shim providing the `wxColorHook`/`refGlobalColorHook()`
   API that `Bugs.txt` patches into wxWidgets. Stock wxWidgets never consults the hook, so the
   dark-mode grey-text contrast enhancement is **inactive** (cosmetic only).
2. **`application.cpp` (both apps)**: the `#error` guard requiring wxWidgets to be compiled with
   exceptions disabled was relaxed. Consequence: with stock wxWidgets, *uncaught* exceptions are
   intercepted by wxWidgets, which shows its own fatal-error dialog instead of the app's console
   logging. All normal error handling is unaffected.
3. **`libssh2/libssh2_wrap.h`**: provides `MAX_SFTP_READ_SIZE`/`MAX_SFTP_OUTGOING_SIZE` (30000)
   for stock libssh2, and `#ifdef`-guards the dev-only `LIBSSH2_ERROR_STORE_OVERFLOW` constant
   (author's libssh2 1.11.2_DEV; stock 1.11.1 lacks it — unknown codes fall through to the
   generic `"SSH status %x"` formatter).
4. **glib 2.78+ compatibility**: `::g_free(...)` → `g_free(...)` in scope guards
   (`g_free` became a macro; the `::` prefix broke compilation). Files: `base/icon_loader.cpp`,
   `afs/ftp.cpp`, `zen/zstring.cpp`.
5. **Makefiles**: `$(shell arch)` → `$(shell uname -m)` (`arch` is not installed on Arch Linux);
   explicit `pkg-config --libs gtk+-3.0` (+ `zlib` for the main app) added to `LDFLAGS` because
   `wx-config --libs` does not include them and the code calls GTK/GLib/zlib directly.

For a fully faithful build, apply the `Bugs.txt` patches to your own wxWidgets/libssh2/libcurl
builds and revert deviations 1–3.

---

## Repository layout

```
freefilesync_cpp/                 complete C++/wxWidgets source distribution (the original
                                  FreeFileSync source download, reorganized into one folder)
├── FreeFileSync/Source/          main application (domain: base/, file systems: afs/, UI: ui/)
├── FreeFileSync/Source/RealTimeSync/   RealTimeSync application
├── FreeFileSync/Build/Resources/ runtime assets (checked in)
├── zen/, zenXml/                 foundation/utility library (Zenju, GPL)
├── wx+/                          wxWidgets helper library (Zenju, GPL)
├── xBRZ/                         image scaling algorithm (3rd party)
├── libcurl/, libssh2/            thin wrappers around system libcurl/libssh2
└── Bugs.txt                      required patches for hand-built library dependencies
docs/                             project documentation (incl. Avalonia/.NET migration blueprint)
README.md, .gitignore             repo-level files
```

A future `freefilesync_avalonia/` will hold the .NET/C# + Avalonia port (see the migration
blueprint below); it will not need any of the C++ folders above.

## Related documentation

- [`docs/AGENTS_MigrateToAvalonia.md`](docs/AGENTS_MigrateToAvalonia.md) — blueprint for
  migrating this project to .NET/C# + Avalonia.
- [`freefilesync_cpp/Bugs.txt`](freefilesync_cpp/Bugs.txt) — upstream library-patch notes.
- [`freefilesync_cpp/Changelog.txt`](freefilesync_cpp/Changelog.txt),
  [`freefilesync_cpp/License.txt`](freefilesync_cpp/License.txt) (GPL-3.0).