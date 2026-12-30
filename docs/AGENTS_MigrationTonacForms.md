# AGENTS_MigrationTonacForms.md

> **Purpose.** Migration blueprint #2: port this FreeFileSync fork to **.NET (C#)** using the
> **Nac.Forms** NuGet package for **all UI layout**. This document is the UI-strategy sibling of
> [`AGENTS_MigrateToAvalonia.md`](AGENTS_MigrateToAvalonia.md) (blueprint #1, raw Avalonia/MVVM).
> Where the two overlap, **this document wins for the UI layer**; blueprint #1 remains authoritative
> for everything else.
>
> **Repo layout note:** the C++ tree lives in `freefilesync_cpp/`; all C++ paths cited below
> (e.g. `FreeFileSync/Source/ui/...`, `wx+/...`, `zen/...`) are relative to `freefilesync_cpp/`.
> The .NET solution will live in a new top-level `freefilesync_avalonia/` (Nac.Forms is
> Avalonia-based, so the planned folder name still fits).
>
> **Nac.Forms local source (authoritative):** `/home/nathaniel/sc/dotnet/dotnetLib_nac.Forms`
>
> **Companion document:** [`AGENTS_nacFormsAdditions.md`](AGENTS_nacFormsAdditions.md) specifies
> the controls Nac.Forms is missing that this migration needs (checkboxes, splitters, drag-drop,
> tree view, tray icon, …). Read both before starting UI work.

---

## 0. TL;DR for the implementing agent

1. **All layout is Nac.Forms.** Every window/screen in `Ffs.App` / `Ffs.RealTimeSync` is a C#
   class that creates a `nac.Forms.Form` and chains its fluent API. **No XAML, no MVVM
   framework, no raw Avalonia views** in the app projects. Raw Avalonia is reachable only through
   Nac.Forms' documented `_Extend_*` escape hatches, and only for controls Nac.Forms does not
   wrap yet (see companion doc §6 — prefer adding to Nac.Forms instead).
2. **Blueprint #1 applies unchanged** for: current C++ architecture (§1), idiom translations
   (§3), `zen/`→BCL (§4), `base/`→`Ffs.Core` (§5), `afs/`→`Ffs.Afs` (§6), localization (§7),
   data-format compatibility (§8 — *hard requirement*), RealTimeSync behavior (§10), and the
   verification strategy (§13).
3. **Blueprint #1 is superseded here** for: the target solution layout (§2 — no Views/ViewModels),
   the UI mapping (§9.1 — replaced by §5 below), and phases 0/5/6/9 of its plan (§11 — adjusted
   in §7 below).
4. **Before UI phases:** the Nac.Forms additions listed in the companion doc (ADD-01…ADD-08) are
   **implemented + headless-tested and published as `nac.Forms` 12.2.2.3** (ADD-02 needed **no new
   code** — the existing splitter covers it; ADD-09 stays deferred). Build the UI directly on them
   via `PackageReference` (or `ProjectReference`) — no separate "additions" phase is needed.
5. **Version (published 2026-12-29):** the additions are committed on branch
   `Additions-needed-by-FreeFileSync-port` (HEAD `b78daa1`) and pushed to nuget.org as
   **`12.2.2.3`** (Avalonia **12.2.2**). The local tree is in sync with nuget.org.

---

## 1. Relationship to `AGENTS_MigrateToAvalonia.md`

| Blueprint #1 section | Status in this document |
|---|---|
| §1 Current architecture (C++/wxWidgets) | **Applies as-is** — the C++ spec is unchanged |
| §2 Target architecture (.NET/Avalonia, MVVM) | **Replaced** by §3 below (no MVVM; Nac.Forms fluent UI) |
| §3 Global idiom translations | **Applies as-is** |
| §4 `zen/` foundation → .NET BCL | **Applies as-is** |
| §5 `base/` domain + sync engine → `Ffs.Core` | **Applies as-is** |
| §6 `afs/` abstract file system → `Ffs.Afs` | **Applies as-is** |
| §7 Localization | **Applies as-is** (app-layer resource files; Nac.Forms stays i18n-neutral) |
| §8 Data-format compatibility (`.ffs_db`, XML 28/23) | **Applies as-is — hard requirement** |
| §9 `ui/` + `wx+/` → Avalonia | **Replaced** by §5–§6 below |
| §10 RealTimeSync | **Applies as-is** (behavior); UI built per §5 |
| §11 Phased plan | **Adjusted** in §7 below (phases 1–4, 7–8 unchanged) |
| §12 Risk register | **Applies**, plus the Nac.Forms-specific risks in §9 below |
| §13 Verification strategy | **Applies as-is** |
| §14 Agent working agreements | **Applies**, plus the Nac.Forms agreements in §10 below |

**Why Nac.Forms instead of raw Avalonia/MVVM (blueprint #1's approach):**

- Nac.Forms is **first-party** — maintained by the repo owner (Nathaniel A Collier). Gaps can be
  fixed at the source instead of worked around in app code (companion doc).
- Its **model-driven fluent API** (`BindableDynamicDictionary` binding, `DataContext` typed
  classes) maps naturally onto FreeFileSync's config-driven UI: most screens are "a set of
  settings bound to a model + a run button", which is exactly what the fluent API expresses.
- It removes the View/ViewModel boilerplate layer that blueprint #1 §2 proposed — domain events
  update the model; the model updates the controls.
- Cost: less expressivity than XAML for exotic layouts. Mitigation: composition primitives
  (`HorizontalGroup`, `Tabs`, `Panel<T>`) and the `_Extend_*` escape hatches; anything still
  missing becomes an addition (companion doc).

---

## 2. Nac.Forms: facts and local source

| Fact | Value (verified 2026-12-29) |
|---|---|
| What it is | Fluent-API shortcut layer over **Avalonia 12.2.2** for building GUI apps quickly on Linux/macOS/Windows |
| Author | Nathaniel Collier (repo owner) — MIT license |
| NuGet PackageId | `nac.Forms` |
| Local source version | **12.2.2.3** (`net10.0`, `LangVersion=latest`, `GeneratePackageOnBuild=true`) |
| nuget.org latest | **12.2.2.3** — the additions are **published** (2026-12-29); local clone in sync |
| **Local source path** | **`/home/nathaniel/sc/dotnet/dotnetLib_nac.Forms`** |
| Git origin | `git@github.com:NathanielACollier/dotnetLib_nac.Forms.git` (branch `Additions-needed-by-FreeFileSync-port`, HEAD `b78daa1` "Increment version"; the ADD-01…08 additions + headless tests are committed here) |
| Solution | `dotnetCoreAvaloniaNCForms.sln` — projects: `nac.Forms` (library), `TestApp` (example suite), `nac.Forms.UITesterApp` (manual harness), `Tests` (MSTest: legacy `FormTests`/`TextBlockTests`/`UtilTests` + the headless `HeadlessTesting/` suite) |
| Dependencies | `Avalonia.Desktop` 12.2.2, `Avalonia.Themes.Simple` 12.2.2, `Avalonia.Controls.DataGrid` 12.1.2, `nac.Logging` 1.0.10, `nac.utilities` 1.0.5, `nac.CSSParsing` 1.0.2 |
| Sibling local sources | `/home/nathaniel/sc/dotnet/dotnetLib_nac.utilities`, `/home/nathaniel/sc/dotnetLib_nac.Logging` |
| .NET SDK on this machine | 10.0.4xx and 11.0.100 installed (default `11.0.100`) — `net10.0` targets build fine |
| NuGet cache state | `~/.nuget/packages/nac.forms/` holds only legacy 1.0.6–2.4.6; 12.x not cached locally |

**Library layout** (for navigating the source):

```
nac.Forms/
├── Form.cs, Form.<Feature>.cs   # partial class Form — the fluent API (see §4)
├── controls/                    # XAML custom controls: DirectoryPicker, FilePicker,
│                                #   LoadingIndicatorText, ElipseSpinnerControl
├── model/                       # MenuItem, Style, Column, TabCreationInfo,
│                                #   DataContextValueResult, SpecialModelKeys, ...
├── lib/                         # styleUtil (CSS via nac.CSSParsing),
│                                #   AvaloniaModelHelpers, ObjectPropertiesView/
│                                #   TreeViewObjectPropertiesBuilder (in-code TreeView)
├── repos/, converters/, Reactive/
└── docs/                        # NugetPackageReadme.md
```

**Consumption options** (in preference order):

1. **ProjectReference** to `/home/nathaniel/sc/dotnet/dotnetLib_nac.Forms/nac.Forms/nac.Forms.csproj`
   while developing — fastest loop; use it when iterating on the library itself.
2. **PackageReference** `nac.Forms` **`12.2.2.3`** from nuget.org — the additions are published,
   so this is the default for the FFS app (no local library checkout required).
3. `dotnet pack` + local NuGet feed for intermediate builds (`GeneratePackageOnBuild=true`
   already emits `.nupkg` on every build into `nac.Forms/bin/...`).

---

## 3. Target architecture (.NET + Nac.Forms)

Same solution shape as blueprint #1 §2, **except** `Ffs.App` / `Ffs.RealTimeSync` contain no
`Views/` or `ViewModels/` — only fluent-Nac.Forms window classes:

```
freefilesync_avalonia/
├── FreeFileSync.sln
├── src/
│   ├── Ffs.Core/                 # domain + sync engine (port of base/) — UI-free, per blueprint #1 §5
│   │   ├── Model/  Comparison/  Sync/  Platform/
│   ├── Ffs.Afs/                  # abstract file system + backends (port of afs/) — per blueprint #1 §6
│   │   ├── Abstract/  Native/  Sftp/  Ftp/  Gdrive/
│   ├── Ffs.Config/               # config model + XML/binary persistence — per blueprint #1 §8
│   ├── Ffs.App/                  # Nac.Forms fluent UI (port of ui/)
│   │   ├── Windows/              # one class per window; each builds a nac.Forms.Form
│   │   ├── Screens/              # screen-level fluent assemblies (MainMenu, FolderPairEditor, ...)
│   │   └── Assets/               # icons, sounds (avares://)
│   └── Ffs.RealTimeSync/         # Nac.Forms fluent UI (port of RealTimeSync/)
├── tests/
│   ├── Ffs.Core.Tests/  Ffs.Afs.Tests/  Ffs.Config.Tests/
└── docs/
```

**Guiding principles** (extend blueprint #1 §2):

- `Ffs.Core`, `Ffs.Afs`, `Ffs.Config` are **UI-free class libraries** — unchanged from blueprint #1.
- `Ffs.App` screens are plain C#: create `Form`, chain fluent calls, `Display()`. Model state
  lives in `Form.Model` (`BindableDynamicDictionary`) by default; complex screens may set a typed
  `DataContext` class instead (Nac.Forms supports both).
- Domain → UI: long-running work runs on `Task.Run`; results are pushed into the model or into
  controls via `Form.InvokeAsync(Func<Task>)` (this replaces blueprint #1's dispatcher glue and
  the C++ `AsyncGuiQueue`).
- **All layout goes through Nac.Forms.** If a needed control is missing: add it to Nac.Forms
  (companion doc) — do not sprinkle raw Avalonia into `Ffs.App`. The only sanctioned exception is
  `_Extend_AddRowToHost` for genuinely custom-painted controls (e.g. the speed graph), and even
  those should be promoted into Nac.Forms if they prove reusable.

**Hello-Nac.Forms sketch** (the shape every `Ffs.App` window takes):

```csharp
using nac.Forms;
using nac.Forms.model;

public class MainWindow
{
    public void Run()
    {
        var f = Form.NewForm();
        f.Title = "FreeFileSync (.NET)";

        f.Menu(new[]
        {
            new MenuItem { Header = "&File", Items = new[]
            {
                new MenuItem { Header = "E&xit", Action = f.Close },
            }},
        });

        f.DirectoryPathFor("leftFolder");     // folder path field, bound to model["leftFolder"]
        f.DirectoryPathFor("rightFolder");

        f.Progress("syncProgress");            // ProgressBar bound to model["syncProgress"] (double)

        f.Button("Synchronize", async () =>
        {
            await FfsSync.RunAsync(f.Model, ...);   // domain call; updates model via InvokeAsync
        });

        f.Display(height: 700, width: 1000);
    }
}
```

---

## 4. Nac.Forms API surface (what exists today)

Verified inventory of the local source (signatures condensed; the source is the authority).
Every fluent method returns `this`; each added control becomes a row in the form's root `Grid`
(`AddRowToHost`, `Form.HostManagement.cs`).

| Area | API | Source file |
|---|---|---|
| Lifecycle | `static Form NewForm(ConfigureAppBuilder beforeAppBuilderInit = null)`; `Display(height=600, width=800, onClosing=null, onDisplay=null)`; `Task DisplayChildForm(setup, height, width, onClosing, onDisplay, useIsolatedModel=false, isDialog=false)`; `Close()`; `Task InvokeAsync(Func<Task>)` | `Form.cs` |
| Model | `Model` (`BindableDynamicDictionary`), `DataContext` (object, typed-class mode), `Title`; `getModelValue`, `setModelValue`, `setModelIfNull` | `Form.cs`, `Form.DataContext.cs` |
| Layout | `VerticalDock`, `VerticalStack`, `VerticalGroup`, `HorizontalStack`, `HorizontalGroup` (all take `Action<Form>` to populate a child form), `Panel<T>(modelFieldName, populate)` | `Form.Layout.cs` |
| Tabs | `Tabs(params TabCreationInfo[])`, `Tabs(params InitializeTabDelegate[])` | `Form.Tabs.cs` |
| Primitives | `Text`, `TextFor(modelFieldName)`, `TextBoxFor(modelFieldName)`, `Button(displayText, Func<Task> onClick, ...)` + `Button(populateContent, ...)`, `Progress(modelFieldName)` (bound `ProgressBar`), `Image(modelFieldName)`, `DateFor(modelFieldName)`, `SimpleDropDown<T>(items, onItemSelected)` | `Form.Primatives.cs` |
| Menus | `Menu(MenuItem[] items)` — real Avalonia `Menu` bar; `MenuItem { Header, Action, Items[] }` supports nesting | `Form.Primatives.cs`, `model/MenuItem.cs` |
| Collections | `List<T>(itemSourcePropertyName, ...)`, `DropDown<T>(itemSourceModelName, ...)`, `Autocomplete<T>(...)` | `Form.Collections.cs` |
| Tables | `Table<T>(itemsModelFieldName, ...)`; `TableView<T>(itemsModelFieldName, columns=null, autoGenerateColumns=true, onVisibleRowsChanged=null, style=null)` — DataGrid-based, virtualization-aware callback; `Column { Header, modelBindingPropertyName, template: Action<Form> }` | `Form.Table.cs`, `Form.TableView.cs`, `model/Column.cs` |
| File system | `FilePathFor(fieldName, ...)`, `DirectoryPathFor(fieldName, ...)`, `Task<string> ShowOpenFolderDialog()` | `Form.FileSystem.cs` |
| Object viewer | `Task<Form> ObjectViewer<T>(initialItemValue=null, ...)` — includes an in-code `TreeView` property builder | `Form.ObjectViewer.cs`, `lib/ObjectPropertiesView/` |
| Spinners | `LoadingTextAnimation(style)`, `SpinningElipse(style)` | `Form.Primatives.cs`, `controls/ElipseSpinnerControl.cs` |
| Styling | `model.Style { foregroundColor, backgroundColor, width, height, isVisibleModelName, isHiddenModelName, contextMenu, contextMenuItems, Tooltip, TooltipText, fontWeight, fontSize, ... }`; `styleUtil.fromCSS(cssText)` (parsed via **nac.CSSParsing**); `styleUtil.style(form, ctrl, style)` | `model/Style.cs`, `lib/styleUtil.cs` |
| Escape hatches | `_Extend_AddRowToHost(Control, ...)`, `_Extend_AddBinding<T>(modelFieldName, ctrl, prop)`, `_Extend_AccessApp(Action<Application>)`, `_Extend_AccessHost(Action<Grid>)` | `Form.ExposeInternals.cs` |
| Custom controls | `DirectoryPicker`, `FilePicker` (XAML), `LoadingIndicatorText`, `ElipseSpinnerControl` | `controls/` |

Notable for the migration:

- **Context menus already exist** — `Style.contextMenu` / `Style.contextMenuItems` attach menus to
  any styled control (used by `styleUtil`, incl. `ToolTip.SetTip` for tooltips).
- **Tooltips already exist** — `Style.TooltipText` / `Style.Tooltip`.
- **A progress bar already exists** — `Progress(modelFieldName)` binds a `double` from the model.
- **A folder picker dialog already exists** — `ShowOpenFolderDialog()`.
- **CSS styling already exists** — `styleUtil.fromCSS` via nac.CSSParsing (relevant: FFS ships
  `Gtk3Styles.css`; a translated stylesheet could feed this).

---

## 5. UI mapping: wxWidgets → Nac.Forms

Replaces blueprint #1 §9.1. C++ paths are relative to `freefilesync_cpp/`.
**Status legend:** ✅ exists today · 🔧 reachable via existing API/escape hatch · ➕ requires an
addition (ID from the companion doc).

| wxWidgets / wx+ (C++) | Nac.Forms approach | Status |
|---|---|---|
| `wxFrame` / `wxDialog` (`main_dlg`, `small_dlgs`, `rename_dlg`) | `Form.NewForm().Display(...)` / `DisplayChildForm(..., isDialog: true)` | ✅ |
| `wxFormBuilder` `gui_generated.*` (~6k+ lines) | Hand-authored fluent chains in C# (the layout *is* the code) | ✅ |
| Menu bar (`wx+/` menus, `main_dlg`) | `Menu(MenuItem[])` | ✅ |
| Context menus (`wx+/context_menu`) | `Style.contextMenu` / `Style.contextMenuItems` | ✅ |
| Tooltips (`wx+/tooltip`) | `Style.TooltipText` / `Style.Tooltip` | ✅ |
| Settings combos incl. enums (`wx+/choice_enum`) | `DropDown<T>` / `SimpleDropDown<T>` / `Autocomplete<T>` bound to model | ✅ |
| Folder path fields (`ui/AbstractFolderPicker`, `cfg_*`) | `DirectoryPathFor(fieldName)`, `FilePathFor(fieldName)`, `ShowOpenFolderDialog()` | ✅ |
| Run/cancel button, progress (`ui/MainFrame` run controls) | `Button(text, onClick)`, `Progress(modelFieldName)` | ✅ |
| Busy indicator (`wx+/` spinners) | `SpinningElipse()`, `LoadingTextAnimation()`, `controls/LoadingIndicatorText` | ✅ |
| Settings/tabs dialogs (`ui/small_dlgs`) | `Tabs(...)` inside a `DisplayChildForm(isDialog: true)` | ✅ |
| Async UI queue (`wx+/async_task.h`) | `Task.Run` + `Form.InvokeAsync(...)` | ✅ |
| Custom-painted speed graph (`wx+/graph`) | Custom Avalonia `Control` via `_Extend_AddRowToHost` | 🔧 |
| Log panel (RTS / batch output) | Read-only multiline `TextBoxFor` + `Style` (monospace); promote to library later if needed | 🔧 |
| Images/icons (`wx+/image_resources`) | `Image(modelFieldName)`; Avalonia does DPI scaling — **drop xBRZ** | ✅ |
| Triple splitter: tree \| results \| settings (`ui/triple_splitter`, `wxSplitterWindow`) | Proportional split w/ draggable divider — **existing** `HorizontalGroup`/`VerticalGroup(…, isSplit: true)` + `Style.widthPercent/heightPercent` (ADD-02 needed no new code) | ✅ |
| File grid: virtual rows, per-row checkboxes, icons (`ui/file_grid`, `wx+/grid.h`) | `TableView<T>` + `Column.template` hosting `CheckBoxFor` / `Image` cells | ➕ **ADD-01** (checkbox cell); rest ✅ |
| Folder tree (`ui/tree_grid`, `wxTreeCtrl`) | First-class fluent `TreeView<T>` | ➕ **ADD-04** |
| Settings radio groups (direction, variant, delete handling) | `RadioGroup<T>` / `RadioButtonFor` | ➕ **ADD-05** |
| Open/Save **file** dialogs (config import/export, `.ffs_db`, scripts) | `ShowOpenFileDialog` / `ShowSaveFileDialog` (folder dialog exists) | ➕ **ADD-06** |
| Status bar (sync state, speed, ETA — `StatusHandler` output) | Bound status row | ➕ **ADD-07** |
| Dark mode (`wx+/darkmode`, GTK theme detect) | App-level theme switch | ➕ **ADD-08** |
| Drag & drop files/folders (`wx+/file_drop`) | `AllowDrop` + drop handler on host/controls | ➕ **ADD-03** |
| Tray icon (`ui/tray_icon`, `wx+/taskbar`, RTS minimize-to-tray) | Platform-native tray (Avalonia 12 has **no** tray API — verified) | ➕ **ADD-09** (large; defer) |
| `wx+/rtl` | Out of scope for parity milestone (note as gap) | — |

---

## 6. Gaps → `AGENTS_nacFormsAdditions.md`

The companion document specifies **nine additions** (ADD-01…ADD-09) with API sketches,
implementation locations in the Nac.Forms source, effort estimates, and test plans. Summary:

| ID | Addition | Priority | Blocks |
|---|---|---|---|
| ADD-01 | `CheckBoxFor` / `CheckBox` | Critical | File-grid selection cells, settings toggles |
| ADD-02 | Split panes — ✅ **no new API** (existing `HorizontalGroup`/`VerticalGroup(…, isSplit: true)` + `Style` percent) | Critical | Main window triple-splitter layout |
| ADD-03 | Drag & drop (`AllowDropFiles` / `Style.OnDropFiles`) | Critical | Folder-pair DnD, grid DnD |
| ADD-04 | `TreeView<T>` fluent factory | High | Folder tree screen |
| ADD-05 | `RadioGroup<T>` / `RadioButtonFor` | High | Settings dialogs |
| ADD-06 | `ShowOpenFileDialog` / `ShowSaveFileDialog` | Medium | Config import/export, RTS scripts |
| ADD-07 | Status bar (`StatusBarFor`) | Medium | Sync status display |
| ADD-08 | Dark/light theme switch (`SetDarkMode`) | Medium | Dark-mode parity |
| ADD-09 | Tray icon (platform-native) | Low (defer) | Minimize-to-tray, RTS tray |

**Status (2026-12-29):** ADD-01 and ADD-03…ADD-08 are **implemented + headless-tested and
published as `nac.Forms` 12.2.2.3** (branch `Additions-needed-by-FreeFileSync-port`); ADD-02
needed no new code; ADD-09 stays deferred. Review also fixed TreeView lazy loading (a placeholder
keeps childless nodes expandable — companion ADD-04). **Rule (unchanged):** do not fork Nac.Forms
inside `Ffs.App`; do not reimplement a control ad-hoc in app code when a library addition covers
it.

---

## 7. Phased plan (delta from blueprint #1 §11)

Phases 1–4 and 7–8 are **identical** to blueprint #1 (UI-free work). Phases 0, 5, 6, 9 are
restated here for the Nac.Forms stack. Each phase stays independently buildable/testable.

- **Phase 0 — Scaffolding (adjusted).** Create `freefilesync_avalonia/` (§3), `net10.0`,
  PackageReference `nac.Forms` **12.2.2.3** (or a ProjectReference to the local source while
  iterating on the library).
  *Deliverable:* `dotnet build` green; a `Form.NewForm()...Display()` window opens on Linux.
- **Phase 1 — Core domain.** *Unchanged* (blueprint #1): port `structures`, `file_hierarchy`,
  `path_filter`, `comparison` → `Ffs.Core`; unit tests pass.
- **Phase 2 — Sync engine.** *Unchanged*: `synchronization`, `binary`, `versioning`,
  `parallel_scan`, `dir_lock`, `speed_test`, `multi_rename`; headless two-way sync correct.
- **Phase 3 — Data compatibility.** *Unchanged — hard requirement*: golden-file round-trip tests
  for `.ffs_db` byte-identity, `GlobalSettings.xml` (format 28), `.ffs_cfg` (format 23).
- **Phase 3.5 — Nac.Forms additions (new).** ✅ **Done + published (2026-12-29):** ADD-01…ADD-08
  are implemented + headless-tested (ADD-02 needed no new code — the existing splitter covers it;
  ADD-09 deferred) and shipped as **`nac.Forms` 12.2.2.3** on nuget.org. Each addition has MSTest
  coverage in `Tests/HeadlessTesting/`. *Deliverable:* met — 19 headless tests green; package
  published.
- **Phase 4 — AFS native.** *Unchanged*: `System.IO` backend + trash integration tests.
- **Phase 5 — UI shell (Nac.Forms).** `Ffs.App` main window: menu bar (`Menu`), folder-pair
  editor (`DirectoryPathFor` + `ShowOpenFolderDialog`), run/cancel (`Button`), progress
  (`Progress`), status (ADD-07), `IStatusHandler` → model updates via `InvokeAsync`.
  *Deliverable:* GUI-driven two-way sync end-to-end on the native backend.
- **Phase 6 — Grids (Nac.Forms).** Triple-splitter shell (ADD-02); file grid as `TableView<T>`
  with checkbox/icon/template columns (ADD-01); tree grid (ADD-04); settings matrix as
  `TableView` or composed groups. Preserve C++ behaviors: sorting, multi-select, inline edit,
  row context menus (`Style.contextMenuItems`).
  *Deliverable:* grids match C++ behavior; 100k-row folder scrolls smoothly (virtualization
  check via `onVisibleRowsChanged`).
- **Phase 7 — Remote backends.** *Unchanged*: SFTP, FTP, GDrive conformance suites.
- **Phase 8 — RealTimeSync.** *Unchanged* behavior (blueprint #1 §10); UI via Nac.Forms
  (fluent form + tray if ADD-09 lands).
- **Phase 9 — Polish & parity.** Dark mode (ADD-08), tray (ADD-09, optional), localization
  (blueprint #1 §7 — app-layer resource files), sounds, exit codes (`return_codes.h`),
  process priority, batch mode. *Deliverable:* parity checklist signed off; performance within
  tolerance of the C++ build.

---

## 8. Build configuration

`freefilesync_avalonia/src/Ffs.App/Ffs.App.csproj` (essentials):

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
  </PropertyGroup>

  <!-- Default: released package (the ADD-01…08 additions ship in nac.Forms 12.2.2.3) -->
  <ItemGroup>
    <PackageReference Include="nac.Forms" Version="12.2.2.3" />
  </ItemGroup>

  <!-- Alternative (iterating on the library): local source ProjectReference -->
  <!-- <ItemGroup><ProjectReference Include="/home/nathaniel/sc/dotnet/dotnetLib_nac.Forms/nac.Forms/nac.Forms.csproj" /></ItemGroup> -->

  <ItemGroup>
    <ProjectReference Include="../Ffs.Core/Ffs.Core.csproj" />
    <ProjectReference Include="../Ffs.Afs/Ffs.Afs.csproj" />
    <ProjectReference Include="../Ffs.Config/Ffs.Config.csproj" />
  </ItemGroup>
</Project>
```

- Theme: `Avalonia.Themes.Simple` comes transitively via nac.Forms; no app-side theme setup
  needed initially. ⚠️ SimpleTheme 12.2.2 ships **no dark/light variant**, so ADD-08's
  `SetDarkMode`/`IsDarkMode` switch has **no visual effect** until the app opts into a
  variant-aware theme (e.g. Avalonia Fluent) app-side via `Form.NewForm(beforeAppBuilderInit)`.
- `Form.NewForm(beforeAppBuilderInit)` is the sanctioned hook for app-level configuration
  (e.g. nac.Logging wiring) before Avalonia starts.
- For a local-feed workflow: `dotnet pack` the Nac.Forms project, add the output dir as a NuGet
  source in `nuget.config`, and consume the packed version.

---

## 9. Risks (Nac.Forms-specific; added to blueprint #1 §12)

| # | Risk | Impact | Mitigation |
|---|---|---|---|
| N1 | ~~Local clone behind published NuGet — additions might duplicate shipped work~~ **RESOLVED:** clone synced + each ADD re-verified; additions published as **12.2.2.3** (2026-12-29) | None (was: wasted effort / merge conflicts) | Additions implemented against the synced tree, then released |
| N2 | `TableView`/DataGrid performance on 100k+ file grids | UI freezes on large folders | `onVisibleRowsChanged` virtualization hook exists — run a Phase-6 spike early; consider typed `DataContext` rows instead of per-row `BindableDynamicDictionary` if memory-bound |
| N3 | Fluent API expressiveness ceiling for complex screens | Workarounds creep into app code | Composition primitives + `_Extend_*`; anything recurring becomes an addition (companion doc governs) |
| N4 | Avalonia 12 novelty (Simple theme limits, sparse docs) | Unknowns in styling/theming | **Confirmed:** SimpleTheme 12.2.2 has no dark variant — ADD-08 ships the switch forward-compatible; FluentTheme migration is the app-side path for dark mode |
| N5 | Tray icon has no Avalonia 12 API (verified: zero TrayIcon hits in Avalonia 12.2.2 assemblies) | Phase-9 feature may slip | ADD-09 explicitly deferred; window-minimize is the interim behavior |
| N6 | Single-maintainer library | Breaking changes | Owner is also repo owner — coordination cost is ~zero; keep additions convention-compliant (§ companion doc §1) |
| N7 | `net10.0` requirement vs older SDKs on other dev machines | Build friction | SDKs 10.0.4xx + 11.0.100 verified on this machine; document in README |

---

## 10. Agent working agreements (delta to blueprint #1 §14)

1. **All UI code is fluent Nac.Forms.** No `.xaml` files, no `ViewModel` classes, no
   `CommunityToolkit.Mvvm` in `Ffs.App` / `Ffs.RealTimeSync`.
2. **New controls go into Nac.Forms** (local source, per companion doc conventions: new
   `Form.<Feature>.cs` partial, model classes in `nac.Forms/model/`, fluent `this` returns,
   `Style`-driven options, MSTest in `Tests/`). Never a private copy in app code.
3. **Escape hatches are last resort.** `_Extend_AddRowToHost` etc. are for custom-painted
   controls only (speed graph); document any use in the PR/commit message.
4. **Model-first.** Screen state lives in `Form.Model` (or typed `DataContext`); controls bind
   via the model, not via event spaghetti. Long tasks marshal results with `Form.InvokeAsync`.
5. **Keep the C++ tree untouched.** `freefilesync_cpp/` is the behavioral specification; the
   .NET work happens only in `freefilesync_avalonia/` (and, for additions, in the Nac.Forms
   repo).
6. **Compatibility tests are non-negotiable** (blueprint #1 §8/§13): `.ffs_db` byte-identity and
   XML format round-trips gate every release of the .NET port.
