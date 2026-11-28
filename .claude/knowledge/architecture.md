# Architecture

## Projects and dependencies

```
tests/LightMarkdownWriter.Tests  ──references──▶  src/LightMarkdownWriter (WinExe, net10.0-windows, UseWPF)
```

NuGet dependencies of the app are listed in `src/LightMarkdownWriter/LightMarkdownWriter.csproj`:

| Package | Used for |
|---|---|
| WPF-UI | FluentWindow, Mica, theme manager, Fluent controls |
| AvalonEdit | Editor (`TextEditor`, `TextDocument`, undo stack, highlighting) |
| Markdig | Markdown → HTML |
| Microsoft.Web.WebView2 | Preview, plus off-screen PDF printing |
| CommunityToolkit.Mvvm | `ObservableObject`, `[ObservableProperty]`, `[RelayCommand]` |

Vendored web libraries live in `src/LightMarkdownWriter/Assets/Preview/vendor/`, at pinned versions downloaded from jsDelivr:
- github-markdown-css 5.8.1 (`github-markdown.css`, and the `-light` variant used for exports)
- highlight.js 11.11.1 (`highlight.min.js`, `hljs-github(-dark).min.css`)
- mermaid 11.4.1
- KaTeX 0.16.11 (`katex/katex.min.js`, `katex/katex.min.css`, and the WOFF2 fonts only in `katex/fonts/`)

`.gitattributes` marks them `linguist-vendored -diff`.

## Composition (no DI container)

`App.OnStartup` in `src/LightMarkdownWriter/App.xaml.cs` wires everything by hand, in this order:

0. **Crash safety net.** `InstallCrashHandlers()` runs first.
   - UI-thread errors: log to `CrashLog`, call `MainWindow.PersistSessionNow()`, show a dialog, and keep running. After more than 5 errors in 10 s, the app closes instead.
   - Background-thread errors: log and persist (they always end the process).
   - Unobserved task exceptions: logged only.
1. **Single instance.** `SingleInstance.TryBecomePrimary()` (a named mutex). If another instance is running, the files are sent to it with `SendToPrimary` and this process exits.
2. **Settings and theme.** `SettingsService.Load()` gives `AppSettings`. The theme is applied before the first frame, using the `--theme=` argument if given, otherwise the setting.
3. **Session.** `SessionService.Load()` gives a `Session`.
4. **View model.** `new MainViewModel(new DialogService(), files, sessionService, session, recentFiles)` restores tabs, opens the files from the command line, then runs `CheckExternalChanges()`. Before that, `RecentFilesService` is created and its `Changed` event wired to `TaskbarJumpList.Update`.
5. **Window.** `new MainWindow(viewModel, settings, themeOverride, session)` is shown. Then `SingleInstance.Listen(...)` forwards paths from later launches to `MainWindow.OpenFromOtherInstance`.

## Data entities

| Entity | Defined in | Persisted as |
|---|---|---|
| `DocumentViewModel` (one tab) | `ViewModels/DocumentViewModel.cs` | A `SessionTab` record, plus `backups/{Id:N}.md` when it has unsaved text |
| `MainViewModel` (tabs, active tab, `ViewMode`) | `ViewModels/MainViewModel.cs` | `session.json` (`Tabs`, `ActiveIndex`, `ViewMode`) |
| `Session`, `SessionTab`, `WindowPlacement` | `Services/SessionService.cs` | `%LOCALAPPDATA%\LightMarkdownWriter\session.json` |
| `AppSettings`, `AppTheme` | `Services/SettingsService.cs` | `%LOCALAPPDATA%\LightMarkdownWriter\settings.json`, with enums written as strings. Besides preferences (theme, font, `FontSize` = zoom, word wrap, line numbers, `ShowOutline`, `AutoClosePairs`, `CheckForUpdates`) it caches the last update check: `LastUpdateCheckUtc`, `LatestReleaseTag`, `LatestReleaseUrl` |
| `ViewMode` (Editor / Split / Preview) | `ViewModels/MainViewModel.cs` | In the session |
| `AssociationState`, ProgId `LightMarkdownWriter.md` | `Services/FileAssociationService.cs` | `HKCU\Software\Classes`, `HKCU\Software\LightMarkdownWriter\Capabilities`, `RegisteredApplications` |
| Crash entries (exceptions only, no document text) | `Services/CrashLog.cs` | `%LOCALAPPDATA%\LightMarkdownWriter\crash.log`, rolled over to `crash.old.log` at 1 MB |
| `LineEnding`, word counts | `Editing/TextStats.cs` | Not stored; computed for the status bar |
| Recent files (up to 15, newest first) | `Services/RecentFilesService.cs` | `%LOCALAPPDATA%\LightMarkdownWriter\recent.json`, and mirrored to the taskbar jump list by `Services/TaskbarJumpList.cs` |
| Closed tabs (up to 20, for Ctrl+Shift+T) | `MainViewModel` (`_closedTabs`: a `SessionTab` plus discarded text) | Memory only, for the current run |
| `HeadingInfo` (level, text, line, anchor `Id`), `RenderResult` | `Services/MarkdownRenderer.cs` | Not stored; computed for the outline and `#heading` links on every render |

**Key invariants:**
- **The "unsaved" flag is the undo stack's.** `DocumentViewModel.IsDirty` mirrors `!Document.UndoStack.IsOriginalFile`. A tab restored from a backup calls `DiscardOriginalFileMarker()` so it counts as unsaved.
- **Encodings record the byte-order mark (BOM).** They're stored as `utf-8` or `utf-8+bom`, because `WebName` alone loses the BOM. `SessionTab.FileWriteTimeUtc` lets the app detect edits made while it was closed.
- **Backups are only kept while needed.** `backups/*.md` exists only for tabs with `HasBackup = true`, and `SessionService.Save` deletes the rest. All writes are temp-then-rename.

## End-to-end data flow

**Typing → preview**
1. AvalonEdit's `TextDocument.TextChanged` starts a debounce in `MainWindow`: 150 ms, or 400 ms / 800 ms for documents over 100k / 1M characters (`RenderDelay`).
2. `MarkdownRenderer.Render` parses the markdown once and returns the HTML plus the headings (`HeadingInfo`: level, plain text, line, and Markdig's auto-identifier `Id`, the same id the HTML carries) for the outline and cross-file heading links. It stamps `data-line` (0-based source line) on every block; setext headings are corrected via their span (`SourceLine`).
   - `MainWindow.RenderPreview` runs when the preview *or* the outline is visible, and only sends HTML to the preview when the preview is shown. `ToHtml` is a thin wrapper used by tests and export code.
   - **Big documents render off the UI thread** (12.2): over 100,000 characters (`BackgroundWorkThreshold`), the text is snapshotted on the UI thread (`TextDocument` belongs to it) and parsed in `Task.Run`; a stale result is dropped (`_renderGeneration`). The status bar's word count and line-ending scan work the same way (`_statsGeneration`).
   - The pipeline is `UseAdvancedExtensions`, `UseYamlFrontMatter` and `UseEmojiAndSmiley(enableSmileys: false)` (shortcodes only, like GitHub). The advanced extensions already include GitHub alerts (`> [!NOTE]` and the others) and math (`span.math` / `div.math`).
   - Markdig renders front matter as nothing, so `ToHtml` prepends a collapsed `<details class="front-matter">`. `preview.js` removes it from exports.
3. `PreviewView.ShowHtml` posts `{type:"render", html, baseHref, totalLines, line, edge}` to `Assets/Preview/preview.js`.
4. `preview.js` swaps the HTML, runs highlight.js, renders math with KaTeX (`renderMath`, keeping the TeX in `data-tex`), and adds a Copy button to each code block. It then runs Mermaid, caching each diagram's SVG by theme and source, and re-applies the scroll position.

**Scroll sync**
- **Editor → preview:** `TextView.ScrollOffsetChanged` → `EditorTopPosition()` gives a fractional line → `{type:"scrollToLine"}`.
- **Preview → editor:** a scroll in the preview posts `{type:"scroll", line, edge}` → `ScrollEditorTo`.
- **Loop guard:** each side ignores its own programmatic scroll for 150 ms.
- **Interpolation:** positions between `data-line` anchors are interpolated.

**Messages between the app and `preview.js`** (`chrome.webview` messages, JSON):

| Direction | Types |
|---|---|
| App → page | `render`, `scrollToLine`, `theme` (`background`, `accent`), `export` (`id`, `forClipboard`) |
| Page → app | `ready`, `scroll`, `exportResult` (`id`, `html` or `error`), `copyText` (`text`: a code block's Copy button; the app sets the clipboard), `jumpToLine` (`line`: double-click → `SourceLineRequested`) |

**Resource hosts inside WebView2:** both are served by the `WebResourceRequested` handler in `PreviewView.OnWebResourceRequested`.
- `https://app.local/`: the preview page and libraries, read from **embedded resources** through `PreviewAssets`. The resource names are `Preview/...`, set by `<EmbeddedResource LogicalName=...>` in the csproj.
- `https://doc.local/`: files from the *active document's* folder. Each request checks that the path stays inside that folder. Folder mappings aren't used, because they only apply on the next page load.

**Drag and drop:** handled by `MainWindow` on the window's tunnelling `PreviewDragOver`/`PreviewDrop` events.
- `.md`, `.markdown` and `.txt` files open as tabs.
- Images get `![](…)` links, built by `MarkdownFormatting.ImageLink`, in the active tab.
- `WebView2.AllowExternalDrop = false`, so drops onto the preview fall through to the window.

**Status bar:** `MainWindow` code-behind updates the caret position instantly, and the word count and line-ending label after a 300 ms debounce (`TextStats`).
- The encoding label is bound to `DocumentViewModel.EncodingLabel`.
- Conversions are `MainViewModel.ConvertLineEndingsCommand` and `SetEncodingCommand`, run from the status-bar context menus.

**Jumping to a line** (`MainWindow.NavigateToLine`), shared by the outline (heading at the top) and Go to line (line centred):
- It sets the caret and scrolls the editor; in split view, scroll sync then moves the preview.
- When the editor isn't visible, or for outline jumps, it also calls `Preview.SyncToLine` directly.

**Navigation:** only `index.html` may load in the preview.
- `.md` links open as tabs through `MarkdownFileLinkClicked(path, headingId)`. With a `#fragment`, `MainWindow.OpenAtHeading` puts the heading whose `Id` matches at the top, at `ContextIdle` priority so a newly opened tab has loaded first.
- Double-clicking the preview posts `jumpToLine`; `MainWindow` shows the editor (Split if it was preview-only) and moves the caret there.
- http, https and mailto links open in the default browser.
- Browser accelerator keys are disabled.

**Export** (`Services/ExportService.cs`, `MainWindow.ExportAsync`)
1. `PreviewView.GetExportHtmlAsync` asks the page to export a copy of its DOM. Mermaid is re-rendered in the light theme with `htmlLabels:false`, Copy buttons and front matter are removed, and the `data-*` attributes are stripped. For the clipboard, math is re-rendered as MathML only (no CSS reaches Word or mail).
2. The result becomes one of three outputs:
   - **HTML file:** `BuildStandaloneHtml`, which inlines the light CSS and embeds local images. When the HTML contains `class="katex`, it also appends KaTeX's CSS with the fonts as base64 data URIs (`KatexCss`).
   - **PDF:** `ExportPdfAsync`, which uses a hidden `CoreWebView2Controller` with scripts disabled and calls `PrintToPdfAsync`. Page size is A4 in metric regions, Letter elsewhere.
   - **Clipboard:** `CopyHtmlToClipboard`. It builds CF_HTML with `BuildCfHtml` (UTF-8 byte offsets), handed to WPF as a stream, with inline styles, PNG diagrams and the markdown source as plain text.

**Session persistence:** `MainWindow` saves about 2 s after any change, and on close with no prompt, by calling `MainViewModel.PersistSession(decorate)`. That writes the backups for dirty tabs, then `session.json`, adding the window placement and splitter share. If saving fails, closing falls back to the save prompt.

**External changes:** `Window.Activated` calls `CheckExternalChanges()`, which calls `DocumentViewModel.CheckDisk()` for each tab.
- A clean tab reloads with `ReloadFromDisk`, which replaces only the changed span so the caret and scroll position stay.
- A tab with unsaved edits gets `ExternalChange = Modified` or `Deleted`, which shows the banner in `MainWindow.xaml`.

## External services and OS integration

- **WebView2 Runtime:** comes with Windows 11. User data goes to `%LOCALAPPDATA%\LightMarkdownWriter\WebView2`. A missing runtime raises `WebView2RuntimeNotFoundException`, and the user sees an error.
- **Single instance:** a mutex `Local\LightMarkdownWriter-{user}-{session}` plus a pipe `...-open` (`PipeOptions.CurrentUserOnly`). The sender resolves absolute paths and calls `AllowSetForegroundWindow`.
- **Registry (HKCU only):** written by `FileAssociationService`, followed by `SHChangeNotify(SHCNE_ASSOCCHANGED)`. The Default apps page is opened with `ms-settings:defaultapps?registeredAppUser=LightMarkdownWriter`, or `?registeredAUMID=<AUMID>` in the Store build.
- **Package identity:** `Services/PackageIdentity.cs` calls `GetCurrentApplicationUserModelId` (kernel32) once. `IsPackaged` is true only in the Store (MSIX) build. When it is:
  - `UpdateService.CheckAsync` returns null without making a request.
  - `FileAssociationService.Register` and `Unregister` do nothing, because the manifest declares the associations and HKCU writes from a package are virtualized.
  - `IsDefaultForMarkdown` matches the chosen `AppX...` ProgId by its `Application\AppUserModelID`.
  - Settings hides the Updates section and the Register/Remove buttons.
  - Tests pass `packaged:` or `packageAumid:` instead.
- **GitHub:** Releases host the exe, the installer and `SHA256SUMS.txt`; `.github/workflows/release.yml` builds them as a draft release on a `v*` tag (first run still pending, see PLAN 13.1). Pages serves `docs/`.
- **GitHub API (the app's only network call):** `Services/UpdateService.cs` asks `api.github.com/repos/…/releases/latest` at most once a day, after the window loads, with a generic `User-Agent` and a 10 s timeout. Failures are silent. Off with `AppSettings.CheckForUpdates`, and always off in the Store build. It only shows a button that opens the release page; nothing downloads by itself.

## Packaging

There are three publish profiles in `src/LightMarkdownWriter/Properties/PublishProfiles/`. All are re-included by exceptions in `.gitignore`, which otherwise ignores `*.pubxml`.

| Setting | `win-x64.pubxml` (portable exe) | `win-x64-installer.pubxml` (for the installer) |
|---|---|---|
| Output | Framework-dependent single file, win-x64 | **Self-contained** single file, win-x64 (.NET bundled) |
| Compression | None | `EnableCompressionInSingleFile`: 180 MB down to 77 MB, about 0.9 s to show a document (against 0.66 s portable) |
| ReadyToRun | On | On |
| Native libraries | `IncludeNativeLibrariesForSelfExtract` (the WebView2 loader is extracted to `%TEMP%\.net\LightMarkdownWriter\…` on first run) | Same |
| Satellite assemblies | English only (set in the csproj) | Same |
| Output folder | `artifacts/publish/` (git-ignored) | `artifacts/installer-publish/` (git-ignored) |
| Size | About 15 MB | 77 MB installed; 71.6 MB setup exe |

The third, `win-x64-store.pubxml`, is for the Microsoft Store. It's self-contained and ReadyToRun like the installer, but **not single-file**, because MSIX already compresses the package and runs the files in place. Output goes to `artifacts/store-publish/`. The packed `.msix` is about 72 MB.

## Microsoft Store (MSIX)

`store/build-msix.ps1` runs these steps:
1. Runs the tests.
2. Publishes with `win-x64-store`.
3. Copies the output, `LICENSE` and `store/Assets/` to `artifacts/msix-stage/`.
4. Fills in `store/AppxManifest.xml`.
5. Runs `makepri`, then `makeappx`.

- **Identity** comes from `store/identity.json`, which holds `IdentityName`, `Publisher` and `PublisherDisplayName` from Partner Center → Product identity. Without that file the script uses a development identity (`LightMarkdownWriter.Dev`), which is fine for `-Install` but not for upload. The file also records `PackageFamilyName` and `StoreId`. The script recomputes the family name from Name + Publisher (SHA-256, Crockford base-32) and stops on a mismatch, which catches a mistyped Publisher.
- **Version** is `<Version>` plus `.0`. The Store reserves the 4th part.
- **Screenshots:** `store/screenshots/` holds the four listing PNGs (1920×1080) and the demo document they show (`demo/Trip planning.md`). To retake them, run the Debug exe with `LMW_DATA_DIR` set to a throwaway folder, `--theme=light|dark` and the demo file. Size the window to 1920×1080 with `SetWindowPos`, drive it with UI Automation, and capture with `PrintWindow`.
- **DPI:** `src/LightMarkdownWriter/app.manifest` (the csproj's `ApplicationManifest`, so every build has it) declares PerMonitorV2 DPI awareness. The certification kit checks the exe for it.
- **Certification kit:** run `appcert.exe test -packagefullname <full name>` against the `-Install` copy from an admin shell. Testing the `.msix` file would make the kit install it, which fails because the file is unsigned. The optional "Blocked executables" test always fails on framework DLLs, and that's accepted.
- **`resources.pri` is required.** The logos use `scale-` and `targetsize-` names, which Windows resolves only through it.
- **Nothing is signed locally.** Partner Center signs the upload. `-Install` registers the staged folder (`Add-AppxPackage -Register`), which needs Developer Mode but no certificate.
- **App data:** a packaged app writes to an existing `%LOCALAPPDATA%\LightMarkdownWriter\` in place.
  - This was checked with a Developer Mode install. The session was restored and saved there, and nothing went to `Packages\<PFN>\LocalCache`. So someone moving from the installer to the Store build keeps their tabs.
  - On a PC without that folder, MSIX creates it privately in `LocalCache`, and uninstalling the Store app deletes it.

## Installer

The Inno Setup 6 script is `installer/LightMarkdownWriter.iss`, built by `installer/build-installer.ps1`. The script reads `<Version>` from the csproj, publishes with `win-x64-installer`, runs ISCC and writes `.sha256`.

- **Per-user**, no admin (`PrivilegesRequired=lowest`), installing to `%LOCALAPPDATA%\Programs\LightMarkdownWriter`. The `AppId` GUID must never change, since upgrades and the uninstaller depend on it.
- **Task `mdfiles`** (ticked by default) writes the same registry keys as `FileAssociationService.Register`.
  - It sets the `.md`/`.markdown` default only when none exists (`HasNoDefault` in `[Code]`).
  - If another app is the default, the last page offers `ms-settings:defaultapps?registeredAppUser=LightMarkdownWriter`.
- **Uninstall** (`CurUninstallStepChanged`) deletes every association key, including ones the app's Settings created. It removes the `.md` default only if it's still ours, and keeps `%LOCALAPPDATA%\LightMarkdownWriter`.
- **Upgrades** use the Restart Manager (`CloseApplications=yes`) to close a running copy. The app saves on `Application.SessionEnding`.
- **Inno gotcha:** `ValueType: none` creates only the key, not a `REG_NONE` value. `OpenWithProgids` entries are written as empty strings instead.
