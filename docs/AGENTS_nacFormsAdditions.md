# AGENTS_nacFormsAdditions.md

> **Purpose.** Specifies what must be **added to Nac.Forms** to support the FreeFileSync .NET
> migration described in [`AGENTS_MigrationTonacForms.md`](AGENTS_MigrationTonacForms.md).
> Nac.Forms is first-party (repo owner: Nathaniel A Collier, MIT), so these are upstream
> contributions to the library — **not** workarounds inside the app.
>
> **Nac.Forms local source:** `/home/nathaniel/sc/dotnet/dotnetLib_nac.Forms`
> (git origin `github.com/NathanielACollier/dotnetLib_nac.Forms`, branch
> `Additions-needed-by-FreeFileSync-port`, HEAD `b78daa1` "Increment version", version
> **12.2.2.3** — **published to nuget.org**; `net10.0`, Avalonia **12.2.2**).
>
> ✅ **Implemented + released (2026-12-29):** ADD-01 and ADD-03…ADD-08 are implemented +
> headless-tested (19 MSTest cases, all green) and shipped as **nac.Forms 12.2.2.3** on nuget.org
> — consume via `PackageReference` or `ProjectReference`. **ADD-02 needed no new code** (the
> existing splitter already covers it) and **ADD-09 stays deferred** (Avalonia 12 has no tray
> API). As-built notes are recorded in each ADD section; the test strategy is in §1.9.

---

## 0. TL;DR

Nine additions are specified, in recommended implementation order:

| ID | Addition | Priority | Effort | Blocks (FFS feature) |
|---|---|---|---|---|
| ADD-01 | `CheckBoxFor` / `CheckBox` | **Critical** | S | File-grid selection cells; settings toggles |
| ADD-02 | Split panes — **no new API**: existing `VerticalGroup`/`HorizontalGroup(…, isSplit: true)` + `Style.widthPercent/heightPercent` | **Critical** | — | Main-window triple splitter (tree \| results \| settings) |
| ADD-03 | Drag & drop (`AllowDropFiles`, `Style.OnDropFiles`) | **Critical** | S/M | Drag folders into path fields; drag files into grids |
| ADD-04 | `TreeView<T>` fluent factory | High | M | Folder tree (`tree_grid`) |
| ADD-05 | `RadioGroup<T>` / `RadioButtonFor` | High | S/M | Settings (direction, variant, delete handling) |
| ADD-06 | `ShowOpenFileDialog` / `ShowSaveFileDialog` | Medium | S | Config import/export, `.ffs_db`, RTS scripts |
| ADD-07 | `StatusBarFor` (bound status row) | Medium | S | Sync status / speed / ETA display |
| ADD-08 | `SetDarkMode(bool)` theme switch | Medium | S/M | Dark-mode parity |
| ADD-09 | Tray icon (platform-native) | Low — **defer** | L | Minimize-to-tray, RTS tray |

Everything else the migration needs **already exists** (§3): menu bar, context menus, tooltips,
bound progress bar, folder picker dialog, image control, date picker, dropdowns/autocomplete,
tabs, virtualization-aware `TableView`, object viewer, CSS-based styling, spinner controls,
child-form dialogs, UI-thread marshalling, and `_Extend_*` escape hatches.

---

## 1. Ground rules — conventions to follow

All conventions below were verified in the local source; additions must match them so the
library stays coherent:

1. **`Form` is a partial class split into `Form.<Feature>.cs` files** in `nac.Forms/`
   (`Form.cs`, `Form.Primatives.cs`, `Form.Layout.cs`, `Form.TableView.cs`, …). New features get
   a new partial file (e.g. `Form.CheckBox.cs`, `Form.Split.cs`, `Form.Tray.cs`) — or extend the
   closest existing partial for small primitives.
2. **Every fluent method returns `this`** so calls chain: `f.Text(...).Button(...).Display()`.
3. **Controls join the layout via `AddRowToHost`** (`Form.HostManagement.cs`): the root is a
   `Grid`, each control becomes a row. Row-level options (show/hide callbacks) go through
   `AddRowToHostFunctions { Action show; Action hide; }`.
4. **Model binding goes through `AddBinding<T>(modelFieldName, control, property)`**; the default
   model is `nac.utilities.BindableDynamicDictionary`; typed classes ride on `DataContext`.
   Optional model fields use `nac.utilities.Optional<T>` (see `model/Style.cs`).
5. **Option bags are model classes** in `nac.Forms/model/` (pattern: `MenuItem`, `Style`,
   `Column`, `TabCreationInfo`) — public settable properties, `Optional<T>` where "unset" is
   meaningful.
6. **Styling flows through `model.Style` + `lib/styleUtil.cs`** (which parses CSS via
   `nac.CSSParsing`). New controls should accept an optional `Style` parameter and honor at
   least visibility (`isVisibleModelName`/`isHiddenModelName`), context menu, and tooltip.
7. **Custom XAML controls live in `nac.Forms/controls/`** (pattern: `DirectoryPicker.xaml(.cs)`).
   Prefer pure-code controls where Avalonia allows (the `lib/ObjectPropertiesView/` TreeView
   builder is the in-code precedent).
8. **Escape hatches stay as they are** (`_Extend_*` in `Form.ExposeInternals.cs`) — they are the
   app-side integration seam, not a substitute for missing basics.
9. **Tests:** new UI tests use the repo's **headless harness** in `Tests/HeadlessTesting/`
   (`HeadlessForm.Create()` → `Build(f => ..., dataContext: model)` → `On(v => ...)` /
   `Run(...)`, every UI call inside a Dispatch; a `ViewModelBase` model supplies the fields) —
   **not** the older `Display()` pattern in `FormTests.cs`/`TextBlockTests.cs` (which blocks on
   a real display and hangs headless). Run them **filtered** (headless contamination rule):
   `dotnet test Tests/Tests.csproj --filter "FullyQualifiedName~Headless<Feature>"`.
   Manual verification through `TestApp/` and `nac.Forms.UITesterApp/`.
10. **Versioning:** the 4th component tracks edits (12.1.2.**1**); version aligns with the
    Avalonia major. Commit style follows the repo history ("increment version", feature commits).
    `GeneratePackageOnBuild=true` emits the `.nupkg` automatically.

---

## 2. Workflow: build, test, pack, consume

```bash
# 0. Clone is at 12.2.2.3 (additions published 2026-12-29); re-sync only if it falls behind:
cd /home/nathaniel/sc/dotnet/dotnetLib_nac.Forms
git fetch && git pull            # reconcile; re-verify the ADD list against updated source

# 1. Build + test the library
dotnet build nac.Forms/nac.Forms.csproj
# ⚠ run tests FILTERED — the full suite blocks on Display() (FormTests/TextBlockTests):
dotnet test  Tests/Tests.csproj --filter "FullyQualifiedName~Headless"

# 2. Manual check in the harnesses
dotnet run --project TestApp
dotnet run --project nac.Forms.UITesterApp

# 3. Pack (GeneratePackageOnBuild also does this on every build)
dotnet pack nac.Forms/nac.Forms.csproj -c Release
#    → nac.Forms/bin/Release/nac.Forms.<version>.nupkg

# 4. Consume from the FreeFileSync .NET solution — either:
#    a) ProjectReference (development loop, fastest):
#       <ProjectReference Include="/home/nathaniel/sc/dotnet/dotnetLib_nac.Forms/nac.Forms/nac.Forms.csproj" />
#    b) local NuGet feed (intermediate releases):
#       dotnet nuget push nac.Forms/bin/Release/*.nupkg --source <local-feed> --api-key LOCAL
#    c) nuget.org (when stable): dotnet nuget push ... --source https://api.nuget.org/v3/index.json
```

Note: `~/.nuget/packages/nac.forms/` on this machine holds only legacy 1.0.6–2.4.6; 12.x has
never been restored here — option (a) or (b) is the pragmatic path until a restore proves
nuget.org reachability.

---

## 3. What already exists — do NOT re-add

Verified inventory (condensed; source files in `nac.Forms/`):

| Capability | API | File |
|---|---|---|
| App bootstrap / main window | `Form.NewForm(beforeAppBuilderInit)`, `Display(h, w, onClosing, onDisplay)` | `Form.cs` |
| Child window / **dialog** | `DisplayChildForm(setup, ..., isDialog: true)`, `Close()` | `Form.cs` |
| UI-thread marshalling | `Task InvokeAsync(Func<Task>)` | `Form.cs` |
| Model | `Model` (BindableDynamicDictionary), `DataContext`, `Title`, `getModelValue` / `setModelValue` / `setModelIfNull` | `Form.cs`, `Form.DataContext.cs` |
| Vertical / horizontal composition | `VerticalDock/Stack/Group`, `HorizontalStack/Group`, `Panel<T>` | `Form.Layout.cs` |
| Tabs | `Tabs(TabCreationInfo[])`, `Tabs(InitializeTabDelegate[])` | `Form.Tabs.cs` |
| Text / textbox | `Text`, `TextFor`, `TextBoxFor` | `Form.Primatives.cs` |
| Buttons | `Button(displayText, Func<Task>, ...)`, `Button(populateContent, ...)` | `Form.Primatives.cs` |
| **Progress bar (model-bound)** | `Progress(modelFieldName)` — binds `double` to `ProgressBar.Value` | `Form.Primatives.cs` |
| **Menu bar** | `Menu(MenuItem[])` — nested items via `MenuItem.Items` | `Form.Primatives.cs`, `model/MenuItem.cs` |
| **Context menus** | `Style.contextMenu`, `Style.contextMenuItems` (applied by `styleUtil`) | `model/Style.cs`, `lib/styleUtil.cs` |
| **Tooltips** | `Style.TooltipText`, `Style.Tooltip` → `ToolTip.SetTip` | `lib/styleUtil.cs` |
| Image control | `Image(modelFieldName, ...)` | `Form.Primatives.cs` |
| Date picker | `DateFor(modelFieldName, ...)` | `Form.Primatives.cs` |
| Dropdowns | `SimpleDropDown<T>`, `DropDown<T>`, `Autocomplete<T>`, `List<T>` | `Form.Primatives.cs`, `Form.Collections.cs` |
| Tables (DataGrid) | `Table<T>`, `TableView<T>(itemsModelFieldName, columns, autoGenerateColumns, onVisibleRowsChanged, style)`; `Column { Header, modelBindingPropertyName, template }` | `Form.Table.cs`, `Form.TableView.cs` |
| Folder path fields | `FilePathFor`, `DirectoryPathFor` | `Form.FileSystem.cs` |
| **Open-folder dialog** | `Task<string> ShowOpenFolderDialog()` | `Form.FileSystem.cs` |
| Object viewer (has in-code TreeView) | `ObjectViewer<T>(...)`, `lib/ObjectPropertiesView/TreeViewObjectPropertiesBuilder.cs` | `Form.ObjectViewer.cs` |
| Spinners / busy | `SpinningElipse()`, `LoadingTextAnimation()`, `controls/LoadingIndicatorText`, `controls/ElipseSpinnerControl` | `Form.Primatives.cs`, `controls/` |
| Embedded pickers | `controls/DirectoryPicker`, `controls/FilePicker` (XAML) | `controls/` |
| CSS-based styling | `styleUtil.fromCSS(cssText)` (nac.CSSParsing), `styleUtil.style(form, ctrl, style)` | `lib/styleUtil.cs` |
| Escape hatches | `_Extend_AddRowToHost`, `_Extend_AddBinding<T>`, `_Extend_AccessApp`, `_Extend_AccessHost` | `Form.ExposeInternals.cs` |

---

## 4. Gap analysis (FreeFileSync UI needs → status)

C++ references are relative to `freefilesync_cpp/`.

| FFS need | C++ source | Exists? | Addition |
|---|---|---|---|
| Checkbox per file row (selection) | `FreeFileSync/Source/ui/file_grid.cpp`, `wx+/grid.h` | ❌ no checkbox factory anywhere | **ADD-01** |
| Settings toggles (bool options) | `FreeFileSync/Source/ui/small_dlgs.cpp`, `cfg_grid` | ❌ | **ADD-01** |
| Resizable split panes (tree \| results \| settings) | `FreeFileSync/Source/ui/triple_splitter.cpp` (`wxSplitterWindow`) | ❌ no splitter | **ADD-02** |
| Drag folder into path field | `wx+/file_drop.cpp` | ❌ no `AllowDrop`/drop handlers | **ADD-03** |
| Drag files into grids / onto app | `wx+/file_drop.cpp`, `ui/file_grid.cpp` | ❌ | **ADD-03** |
| Folder hierarchy tree | `FreeFileSync/Source/ui/tree_grid.cpp` (custom `wxTreeCtrl`) | ⚠️ TreeView exists only *inside* `ObjectViewer` (`lib/ObjectPropertiesView/`), not exposed fluently | **ADD-04** |
| Radio-button groups (sync direction, variant, delete handling) | `wx+/choice_enum.cpp` usage in settings | ❌ no radio factory | **ADD-05** |
| Open/Save **file** dialogs (config export/import, `.ffs_db`, RTS command script) | `wx+/popup_dlg.cpp`, RTS config | ⚠️ folder dialog only (`ShowOpenFolderDialog`) | **ADD-06** |
| Bottom status bar (sync state, speed, ETA, errors) | `StatusHandler` output in `ui/MainFrame` | ⚠️ approximable with `Text()` (unbound position/styling) | **ADD-07** |
| Dark/light theme switch | `wx+/darkmode.cpp` (GTK theme detection) | ❌ fixed Simple theme, no switch API | **ADD-08** |
| Tray icon (FFS minimize-to-tray; RTS) | `FreeFileSync/Source/ui/tray_icon.cpp`, `wx+/taskbar.cpp` | ❌ **and Avalonia 12.1.2 has no tray API** (verified: zero `TrayIcon`/`StatusIcon` hits in `avalonia`/`avalonia.desktop` 12.1.2 assemblies) → needs platform-native interop | **ADD-09** |
| Speed graph during sync | `wx+/graph.cpp` | 🔧 reachable via `_Extend_AddRowToHost` + custom `Control` | *not an addition* (§6) |
| Log/output panel | RTS status output | 🔧 read-only multiline `TextBoxFor` + `Style` | *not an addition* (§6) |
| Localization | `zen/i18n`, `localization.cpp` | app-layer concern (resource files) | *not an addition* (§6) |
| Logging wiring | nac.Logging dep already present | 🔧 `Form.NewForm(beforeAppBuilderInit)` hook | *not an addition* (§6) |
| Window chrome (min/max/close) | `wxFrame` defaults | Avalonia default decorations | *not an addition* (§6) |

---

## 5. Additions — specifications

Effort scale: **S** ≈ hours · **M** ≈ 1–2 days · **L** ≈ week+.
"Impl. location" assumes the conventions in §1.

### ADD-01 — CheckBox (Critical, S)

> ✅ **AS-BUILT (2026-12-28):** implemented in `Form.CheckBox.cs` + 4 headless tests
> (`HeadlessCheckBoxTests.cs`). As-built detail: `CheckBox.IsChecked` is Avalonia's `bool?`
> (null = indeterminate), so the binding is `AddBinding<bool?>` with converters (the model holds
> a plain `bool`; indeterminate is never written back) and `setModelIfNull(field, false)` seeds
> the default. The stateless `CheckBox(text, onToggled)` variant subscribes via `GetObservable` +
> `AnonymousObserver<bool?>`. The proposal below is kept for reference.

**FFS rationale:** the comparison grid renders a selection checkbox per file row (column
template); settings dialogs use bool toggles throughout.

**Proposed API** (new partial `Form.CheckBox.cs`, or appended to `Form.Primatives.cs`):

```csharp
// Model-bound: bool in the model; two-way sync with CheckBox.IsChecked
public Form CheckBoxFor(string modelFieldName, string text = null, Style style = null)

// Stateless: caller keeps the state
public Form CheckBox(string text, Action<bool> onToggled, Style style = null)
```

**Impl. notes:**
- Avalonia control: `Avalonia.Controls.CheckBox`.
- Model-bound variant: `AddBinding<bool>(modelFieldName, checkBox, CheckBox.IsCheckedProperty)`
  (same pattern as `Progress` binding `ProgressBar.ValueProperty`, `Form.Primatives.cs:46-58`).
- Content: `TextBlock` (or the existing text helper) beside the box when `text != null`.
- Route through `AddRowToHost`; apply `styleUtil.style(...)` so visibility/context-menu/tooltip
  work like every other control.
- Grid-cell usage: `Column.template = cell => cell.CheckBoxFor("row_" + i + "_selected")` —
  document this pattern in the NuGet readme so FFS column templates stay trivial.

**Tests:** MSTest — create form, add `CheckBoxFor("flag")`, set model value, assert
`IsChecked` and reverse (model change → control). Harness: `TestApp` entry "checkbox round-trip".

---

### ADD-02 — SplitContainer: `HorizontalSplit` / `VerticalSplit` (Critical, M)

> ✅ **AS-BUILT (2026-12-28): no new code was needed.** The existing `VerticalGroup` /
> `HorizontalGroup` already provide a resizable split: pass `isSplit: true` and a `GridSplitter`
> is inserted between the panes, and a child's `Style.widthPercent` / `heightPercent` (object
> initializer `new Style { heightPercent = 50 }` or CSS `"height: 50%"`) turns its row/column
> into a proportional (star) share. The FFS triple splitter is a composition of these (e.g. a
> `HorizontalGroup` whose three children are `VerticalGroup`s). Verified by
> `Tests/HeadlessTesting/HeadlessSplitLayoutTests.cs`. The original proposal below is kept for
> reference but was **not** implemented.

**FFS rationale:** the main window is a `wxSplitterWindow`-based **triple splitter**: folder
tree | comparison results | settings — all resizable. This is the single most structural missing
piece; without it the main window layout cannot be built at all.

**Proposed API** (new partial `Form.Split.cs`):

```csharp
// Horizontal split: left/right panes with a draggable divider.
// proportion = initial fraction taken by the LEFT pane (0..1, default 0.5).
public Form HorizontalSplit(double proportion,
                            Action<Form> populateLeft,
                            Action<Form> populateRight,
                            Style style = null)

// Vertical split: top/bottom panes.
public Form VerticalSplit(double proportion,
                          Action<Form> populateTop,
                          Action<Form> populateBottom,
                          Style style = null)

// Triple split convenience for the FFS main window (left | middle | right,
// proportions default 0.25/0.5/0.25):
public Form TripleSplit(double[] proportions,
                        Action<Form> populateFirst,
                        Action<Form> populateSecond,
                        Action<Form> populateThird,
                        Style style = null)
```

**Impl. notes:**
- Avalonia control: `Grid` with `ColumnDefinitions`/`RowDefinitions` = `*, Auto, *` (middle Auto
  column hosts `Avalonia.Controls.GridSplitter`). GridSplitter is built into Avalonia — **no new
  dependency**. (Alternative spotted in the local NuGet cache:
  `avalonia.controls.proportionalstackpanel` 11.2.0 — not needed unless drag-resize proves
  awkward; prefer the built-in.)
- Each pane gets a **child `Form`** — the existing `Form(Form parentForm)` constructor shares the
  parent's model (isolation available via the `(Form, BindableDynamicDictionary)` ctor). The pane
  child's root grid is added as the splitter's cell content instead of a host row — i.e. this
  addition bypasses `AddRowToHost` for its panes and inserts the child forms' hosts into the
  split grid. Keep `AddRowToHostFunctions` semantics (show/hide) working on the split container.
- Persist pane proportions in the model if `style` carries a model-field name (optional; FFS can
  re-implement its own persistence later).
- Nested splits must work (FFS needs vertical split *inside* the results pane later) — the child
  forms returned by `populate*` are full `Form`s, so nesting falls out naturally.

**Tests:** MSTest — construct, assert grid structure + child hosts wired; harness: `UITesterApp`
entry with a nested H+V split containing a `TableView` and a settings group (the FFS main-window
shape).

---

### ADD-03 — Drag & drop (Critical, S/M)

> ✅ **AS-BUILT (2026-12-28):** implemented — `Form.DragDrop.cs` (`AllowDropFiles`),
> `model/Style.cs` (`OnDropFiles`), and `lib/styleUtil.cs` (`SetupFileDrop` /
> `ExtractDroppedFilePaths`, wired in `styleGeneric` so every styled control inherits it) +
> 2 headless tests (`HeadlessDragDropTests.cs`, which assert the `AllowDrop` wiring; a real drop
> payload can't be synthesized headless). As-built API detail: the drop handler reads
> `e.DataTransfer.TryGetFiles()` → `IStorageItem[]?` → `Path.LocalPath` (the property is
> `DragEventArgs.DragEffects`, not `DragDropEffects`). The proposal below is kept for reference.

**FFS rationale:** users drag folders from the file manager into the folder-pair editor; the
comparison grid accepts dropped files/folders. C++: `wx+/file_drop.cpp`.

**Proposed API:**

```csharp
// Host-level: allow the whole form (root grid) to accept file drops.
public Form AllowDropFiles(Func<IReadOnlyList<string>, Task> onDropFiles, Style style = null)

// Style-driven: any styled control can opt in (applied by styleUtil like context menus):
//   model/Style.cs  →  public Action<IReadOnlyList<string>> OnDropFiles { get; set; }
```

**Impl. notes:**
- Avalonia: `DragDrop.SetAllowDrop(ctrl, true)` + `ctrl.AddHandler(DragDrop.DropEvent, handler)`;
  extract local paths via `e.DataView.GetFiles(DragDropDataFormats.FileNames,
  DragDropEffects.Copy)` (verify exact Avalonia 12 API names — `GetFileNames`/`FileNames`
  format may differ; the drop handler must filter to `LocalFile`).
- Style integration point: `lib/styleUtil.cs` already applies context menus/tooltips from
  `Style` — add the drop wiring beside them so `Style.OnDropFiles` works on every control for
  free.
- Windows-only formats (e.g. `CF_HDROP`) are handled by Avalonia's `FileNames` format; do not
  hand-roll Win32 clipboard code.

**Tests:** MSTest — `SetAllowDrop` flag set on host; harness: drag a folder from the file manager
onto a `DirectoryPathFor` field in `UITesterApp` and assert the model updates.

---

### ADD-04 — TreeView fluent factory (High, M)

> ✅ **AS-BUILT (2026-12-29):** implemented in `Form.TreeView.cs` + 4 headless tests
> (`HeadlessTreeViewTests.cs`), shipped in **12.2.2.3**. Lazy expansion calls `childrenSelector`
> on the first `IsExpanded` (children are never materialized up front). **Key review fix
> (`e140076`):** each lazy node is seeded with a `"..."` placeholder `TreeViewItem` — both
> Avalonia themes hide a childless node's expand chevron (`:empty` pseudo-class) and Avalonia
> only honors expand gestures on nodes that have items, so without the placeholder a lazy node
> could never be expanded at all. The first expansion swaps the placeholder for the real
> children; a genuinely empty folder ends up childless again (reads as a leaf). The proposal
> below is kept for reference.

**FFS rationale:** the folder-tree pane (`ui/tree_grid.cpp`, custom `wxTreeCtrl` over
`base/file_hierarchy.h`) shows the left folder's hierarchy with per-node status; selection
drives the comparison scope.

**Proposed API** (new partial `Form.TreeView.cs`):

```csharp
public Form TreeView<T>(string itemsModelFieldName,
                        Func<T, string> labelSelector,
                        Func<T, IEnumerable<T>> childrenSelector = null,   // null = flat list
                        Action<T> onSelectionChanged = null,
                        Style style = null)
```

**Impl. notes:**
- Avalonia control: `Avalonia.Controls.TreeView` + `TreeViewItem` container.
- **Reuse the in-code precedent**: `lib/ObjectPropertiesView/TreeViewObjectPropertiesBuilder.cs`
  already builds a TreeView purely in code (no XAML) — extract/generalize its template-building
  approach rather than inventing a new one. If code-built `HierarchicalDataTemplate` proves
  limited in Avalonia 12, fall back to a `controls/TreePicker.xaml`-style custom control
  (DirectoryPicker pattern) — but keep the fluent signature above.
- Items come from the model (`itemsModelFieldName` holds `IEnumerable<T>`); `labelSelector`
  feeds the item template; lazy expansion calls `childrenSelector` on `Expanded` event (FFS trees
  can be huge — do **not** materialize all children up front).
- Optional later: per-node icon + status text via an overload taking
  `Func<T, (string icon, string status)>` — keep out of the first cut unless FFS needs it
  immediately (it does want status icons; treat as a fast-follow).

**Tests:** MSTest — flat + hierarchical construction, selection callback fires; harness:
UITesterApp entry expanding a lazy child provider.

---

### ADD-05 — RadioButton / RadioGroup (High, S/M)

**FFS rationale:** settings dialogs use radio groups (e.g. sync direction: Left→Right /
Right→Left / Two-way / Custom; delete handling: trash / permanent / versioning).
C++ analog: `wx+/choice_enum.cpp` rendered as radios in some dialogs.

**Proposed API** (new partial `Form.RadioButton.cs`):

```csharp
// Group bound to ONE model field; options are (displayText, value) pairs.
// The radio whose value equals the model value is checked; toggling writes back.
public Form RadioGroup<T>(string modelFieldName,
                          IEnumerable<(string Text, T Value)> options,
                          string groupName = null,          // Avalonia GroupName; default = field name
                          Style style = null)

// Single stateless radio (rare):
public Form RadioButton(string text, bool isChecked, Action<bool> onToggled, Style style = null)
```

**Impl. notes:**
- Avalonia control: `Avalonia.Controls.RadioButton` with `GroupName`; wrap the group in a
  `StackPanel` inside one host row (so the fluent row model stays intact).
- Selection write-back: on `Checked`, `setModelValue(modelFieldName, value)`; initial state read
  via `getModelValue` (same helper `Progress`/`DropDown` use).
- `T` equality: use `EqualityComparer<T>.Default` — document that enum/string/int values are the
  intended uses.

**Tests:** MSTest — model→checked mapping, click→model write; harness: UITesterApp radio group
bound to an enum.

---

### ADD-06 — Open/Save file dialogs (Medium, S)

> ✅ **AS-BUILT (2026-12-28):** implemented in `Form.FileSystem.cs`. As-built contract detail:
> both dialogs return **`""` on cancel** (matching the existing `ShowOpenFolderDialog` repo
> convention — not `null`); `pattern` is a **simple glob** (`*.xml`, `*.ffs_db`), not
> FileFilterParser syntax; and `TryGetFolderFromPathAsync` takes a **`Uri`**, so
> `initialDirectory` is wrapped in a best-effort `new Uri(...)` (try/catch `UriFormatException` +
> null-check). `FilePathFor`/`DirectoryPathFor` also gained an optional `Style` parameter.

**FFS rationale:** config import/export, `.ffs_db` golden files, RealTimeSync command/script
selection, log-file saving. `ShowOpenFolderDialog()` already exists — these complete the trio.

**Proposed API** (extend `Form.FileSystem.cs`, mirroring the existing folder dialog):

```csharp
public Task<string> ShowOpenFileDialog(string title = null, string pattern = null,
                                       string initialDirectory = null)
public Task<string> ShowSaveFileDialog(string title = null, string pattern = null,
                                       string initialFileName = null)
```

**Impl. notes:**
- Avalonia: `StorageProvider.OpenFilePickerAsync(new OpenFilePicker { ... })` /
  `SaveFilePickerAsync`; `AllowedFileTypes` from `pattern` (`*.xml`, `*.ffs_db`, ...); return
  `LocalPath` or null on cancel — same contract as `ShowOpenFolderDialog`.
- If Avalonia 12's picker lacks filter support in the simple theme, degrade gracefully (no
  filter) and note it.

**Tests:** MSTest — cancel path returns null (headless-safe guard: skip if no StorageProvider);
harness: open/save a text file in UITesterApp.

---

### ADD-07 — Status bar (Medium, S)

**FFS rationale:** the C++ main window shows sync state, file counts, speed and ETA in a status
area fed by `StatusHandler`; FFS also flashes messages (e.g. "3 errors"). A bound bottom row
keeps that wiring trivial.

**Proposed API** (new partial `Form.Status.cs`):

```csharp
// Bound status text: model field is a string; updates push straight to the bar.
public Form StatusBarFor(string modelFieldName, Style style = null)

// Imperative one-shot:
public Form SetStatusBar(string text)
```

**Impl. notes:**
- Simplest correct implementation: a `Text` row carrying `Style { backgroundColor = subtle,
  height = ... }` pinned as the **last** host row — the host Grid's row model already supports
  ordering; no docking machinery needed. (A true `DockPanel`-based status area is over-engineering
  for parity.)
- Optional fast-follow: compose `StatusBarFor` with `Progress` + `SpinningElipse` in one row for
  the FFS "working…" state (pure composition of existing APIs — document, don't build).

**Tests:** MSTest — model change updates bar text; harness: UITesterApp entry.

---

### ADD-08 — Dark/light theme switch (Medium, S/M)

> ✅ **AS-BUILT (2026-12-28):** implemented in `Form.Theme.cs` (`SetDarkMode`/`IsDarkMode` via
> `Application.RequestedThemeVariant` + a pending flag applied at app creation). **Key finding:**
> `Avalonia.Themes.Simple` **12.2.2 ships no dark/light variant**, so flipping the requested
> variant has **no visual effect** until the app uses a variant-aware theme (e.g. Avalonia's
> Fluent theme, addable app-side via `NewForm(beforeAppBuilderInit)` / `_Extend_AccessApp`). No
> new package dependency was added and the theme is not swapped — the switch ships
> forward-compatible. The headless test (`HeadlessThemeTests.cs`) asserts the `IsDarkMode` state
> machine; the variant request can't be observed headless (SimpleTheme). The proposal below is
> kept for reference.

**FFS rationale:** parity with `wx+/darkmode.cpp` (which detects the GTK theme and adapts
colors). FFS users expect dark mode; the .NET port should offer an explicit switch (and later
follow-the-OS).

**Proposed API** (extend `Form.cs` or new `Form.Theme.cs`):

```csharp
public static void SetDarkMode(bool dark)   // app-level; safe before/after Display()
public static bool IsDarkMode { get; }
```

**Impl. notes:**
- Mechanism: `Application.Current.RequestedThemeVariant = dark ? ThemeVariant.Dark
  : ThemeVariant.Light`. **Verify** that `Avalonia.Themes.Simple` 12.1.2 ships a dark resource
  dictionary (the cached 11.0.6 assembly contains a `get_Dark` member, strongly suggesting yes —
  confirm against 12.1.2). If Simple lacks dark: options are (a) ship
  `Avalonia.Themes.Fluent` as an alternative and switch themes, or (b) document dark mode as
  Fluent-only. Decide during implementation; do not block ADD-01…07 on it.
- `Form.NewForm(beforeAppBuilderInit)` is already the sanctioned hook to set the variant at
  startup — `SetDarkMode` should compose with it (last call wins).
- FFS-specific follow-up (app-side, not library): read the platform theme at startup
  (`GTK_THEME`/settings) to default the variant — mirrors the C++ dark-mode detection.

**Tests:** MSTest — variant flips on `Application.Current`; harness: UITesterApp toggle button
flipping a form with mixed styling.

---

### ADD-09 — Tray icon (Low priority — DEFER, L)

> ⏸ **AS-BUILT (2026-12-28): remains DEFERRED.** Re-verified against Avalonia **12.2.2** — still
> no tray/status-icon API. No code shipped.

**FFS rationale:** C++ has `ui/tray_icon.cpp` + `wx+/taskbar.cpp` (minimize-to-tray for FFS;
RTS lives in the tray). Nice parity, **not** on the critical path.

**Hard truth (verified):** Avalonia 12.2.2 has **no tray/status-icon API** — zero `TrayIcon` /
`StatusIcon` hits in the `avalonia` and `avalonia.desktop` 12.2.2 assemblies. There is no
pure-managed implementation; this addition is inherently platform-native interop:

| Platform | Mechanism |
|---|---|
| Linux | GTK/ayatana appindicator via P/Invoke (or `libappindicator`); Wayland caveats |
| Windows | Win32 `Shell_NotifyIcon` via P/Invoke (or Hardcodet.NotifyIcon.Windows package) |
| macOS | `NSStatusItem` via ObjC interop |

**Proposed API** (new partial `Form.Tray.cs` — design only; implementation deferred):

```csharp
public TrayIconHandle AddTrayIcon(string iconPathOrModelField,   // avares:// or file path
                                  string tooltip,
                                  MenuItem[] menu,               // reuse model.MenuItem
                                  Action<TrayIconEvent> onEvent = null)
public void RemoveTrayIcon(TrayIconHandle handle)

// model/TrayIconEvent.cs:
public class TrayIconEvent
{
    public TrayIconAction Action { get; set; }   // MenuInvoked | BalloonClicked | DoubleClicked
    public MenuItem Trigger { get; set; }        // when Action == MenuInvoked
}
```

**Impl. notes:**
- Platform detection + three native backends behind one interface; graceful no-op where the
  platform API is unavailable (headless/CI).
- Menu reuse: `lib.AvaloniaModelHelpers.convertModelToAvaloniaMenuItem` already converts
  `model.MenuItem` — but tray menus need *native* menus, so this is conversion to platform
  structures, not Avalonia's. Budget accordingly.
- **Recommendation:** ship FFS/.NET without tray first (window minimize is acceptable interim
  behavior); revisit ADD-09 only if tray parity becomes a release blocker.

**Tests:** platform-smoke only (manual per-OS); MSTest covers the no-op/headless path.

---

## 6. Explicitly NOT additions (use existing mechanisms)

| Need | Mechanism |
|---|---|
| Speed graph (`wx+/graph.cpp`) | Custom Avalonia `Control` overriding `Render`, added via `_Extend_AddRowToHost`. If it proves reusable, promote to `Form.Graph.cs` later — not specified now. |
| Log/output panel | Read-only multiline `TextBoxFor` + `Style` (monospace `fontSize`/`backgroundColor`); append by updating the model field. |
| Localization | App-layer resource files (blueprint #1 §7). Nac.Forms stays i18n-neutral — no addition. |
| Logging wiring | `Form.NewForm(beforeAppBuilderInit)` hook (nac.Logging is already a dependency). |
| Window chrome / resizing | Avalonia default window decorations + `Display(height, width)`. |
| Grid virtualization | `TableView<T>`'s `onVisibleRowsChanged` callback already exposes visible rows; FFS renders/refreshes from it. |
| Row context menus in grids | `Column.template` cells carry `Style.contextMenuItems`; selection state via ADD-01 checkboxes in templates. |

---

## 7. Priority & ordering

> ✅ **AS-BUILT (2026-12-29):** ADD-01 and ADD-03…ADD-08 are all **implemented + headless-tested**
> (19 MSTest cases, green) and **shipped as nac.Forms 12.2.2.3** on nuget.org; ADD-02 needed **no
> new code**; ADD-09 stays **deferred**. The ordered list below was the original plan.

Dependency-aware order (matches migration phase 3.5 in
[`AGENTS_MigrationTonacForms.md`](AGENTS_MigrationTonacForms.md) §7):

1. **ADD-01 CheckBox** (S) — unblocks grid cells + settings; smallest, highest value.
2. **ADD-02 Split** (M) — unblocks the entire main-window layout.
3. **ADD-03 DragDrop** (S/M) — unblocks folder-pair UX; styleUtil integration is quick.
4. **ADD-06 File dialogs** (S) — trivial, needed by config export + RTS early.
5. **ADD-07 StatusBar** (S) — trivial, needed by phase 5 UI shell.
6. **ADD-05 RadioGroup** (S/M) — settings dialogs (phase 5/6).
7. **ADD-04 TreeView** (M) — tree pane (phase 6); lazy loading design keeps it bounded.
8. **ADD-08 Dark mode** (S/M) — parity polish; ⚠️ SimpleTheme 12.2.2 has **no dark variant** — the
   switch ships forward-compatible, but visual effect needs a variant-aware theme app-side
   (e.g. Fluent); see the ADD-08 as-built note.
9. **ADD-09 Tray** (L) — deferred; decide at phase 9 whether it's worth the native interop.

Each addition landed as: code in the Nac.Forms repo → headless MSTest in `Tests/HeadlessTesting/`
(run **filtered**; no `Display()`) → version increment → **published to nuget.org (`12.2.2.3`)**.
As-built, the `TestApp` manual harness also gained a dark-mode toggle (`TestFunctionGroups/Theme.cs`,
`4ddd728` — a stateless `CheckBox` driving `Form.SetDarkMode`/`IsDarkMode`); the headless tests
cover the additions, and manual visual verification remains available via `TestApp`/`UITesterApp`.

---

## 8. Out of scope

- Performance/virtualization engineering (app-level; `TableView` hooks suffice to start).
- Installers/packaging of the FFS .NET app (separate concern).
- Contributing anything back to Avalonia upstream (tray API etc. would be an Avalonia issue,
  not ours to fix here).
- RTL support (`wx+/rtl`) — noted as a parity gap, unspecified.
