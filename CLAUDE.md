# LightMarkdownWriter

A light markdown editor for Windows with a live, GitHub-style preview. It's designed for Windows 11 and also supports Windows 10 1809+.

- Language and UI: WPF on .NET 10, with WPF-UI for the Fluent/Mica look.
- Editor: AvalonEdit. Markdown → HTML: Markdig. Preview: WebView2.
- Shipped as one portable, framework-dependent exe. A GitHub Pages site lives in `docs/`.
- Solo project. MIT license. Repo: github.com/lucasriechelmann/LightMarkdownWriter.

## Projects

| Path | What it is |
|---|---|
| `src/LightMarkdownWriter/` | The app (WinExe). Everything runs in this one project. |
| `tests/LightMarkdownWriter.Tests/` | xUnit tests for non-UI logic. It references the app project and targets `net10.0-windows` with WPF. |
| `docs/` | GitHub Pages site (`index.html`, `privacy.html`, favicon, README screenshot). Served from `main` `/docs`. Keep `privacy.html` true to what the app does: it's the Store's privacy policy URL. |
| `tools/make-icon.ps1` | Regenerates `src/LightMarkdownWriter/Assets/app.ico` and the 16–256 px sizes. |
| `installer/` | Inno Setup 6 script and `build-installer.ps1`, for a per-user installer with .NET bundled. |
| `store/` | Microsoft Store (MSIX) build: `AppxManifest.xml` template, logos in `Assets/` (from `make-store-assets.ps1`), `build-msix.ps1`, and the Partner Center listing text in `listing.md`. Plan and status: `MICROSOFT_STORE_PLAN.md`. |
| `.github/workflows/release.yml` | Builds a **draft** GitHub release (tests, both exes, SHA256SUMS, attestations) when a `v*` tag is pushed. First tag run (v1.2.0) stopped at the version check; see PLAN 13.1. |
| `PLAN.md` | **Design log.** The original plan plus the reasons behind non-obvious decisions. Keep it, and add new decisions to it. |

Inside the app project:
- `ViewModels/`: MVVM state for tabs and documents.
- `Views/`: preview, find bar and settings window.
- `Editing/`: AvalonEdit add-ons (highlighting, list/inline formatting, auto-close pairs, tables, text stats).
- `Services/`: rendering, export, session, settings, file association, single instance, update check (the only network call).
- `Assets/Preview/`: the preview web page and vendored JS/CSS, embedded into the exe.

## Standing rules

- **Search before creating.** Check `Services/`, `Editing/` and the view models for an existing helper before adding one. For example, use `MediaTypes.ForPath` for content types, `PreviewAssets` for embedded web assets and `ExportService.EmbedLocalImages` for data URIs.
- **Windows 10 1809+ stays supported** (as the README says). The app is designed and tested on Windows 11, and Windows 10 keeps working with WPF-UI's own fallbacks (no Mica). Don't introduce Windows 11-only APIs without a fallback.
- **Keep it light.**
  - No new runtime dependencies without a reason worth writing in PLAN.md.
  - Web libraries are vendored, at pinned versions, in `Assets/Preview/vendor/`. They're never loaded from a CDN at runtime.
- **The preview is a native window (HWND airspace).**
  - Nothing WPF can be drawn over it: no popups, toasts or overlay dialogs on top of the preview.
  - Use the command bar, a separate window, or the editor side instead.
- **Untrusted markdown.** Keep the preview's CSP (no inline scripts), and keep the `doc.local` path-containment check in `PreviewView`.
- **Never lose user text.** Changes to session, backup or save logic need a test or a verified run where you close and reopen the app.
- **Shortcuts are defined once.** They live in `Window.InputBindings` or come from `AddKeyBinding(...)`. `MainWindow.OnPreviewKeyDown` replays them while the preview has focus, so don't add a second copy.

## Build, test, release

```powershell
dotnet build
dotnet test
dotnet run --project src/LightMarkdownWriter -- file.md   # --theme=light|dark|system overrides the theme setting
```

**Verifying a change:** `dotnet test` must pass. UI changes are checked in the running app.

**Release, with the workflow** (13.1; its first run is still pending): bump `<Version>`, commit and push, then `git tag -a vX.Y.Z -m "vX.Y.Z"` and `git push origin vX.Y.Z`. The tag sets the version (stamped into the csproj on the runner; a forgotten bump only warns), and the workflow creates a **draft** release. To rebuild an existing tag without moving it: Actions → Release → Run workflow (or `gh workflow run release.yml -f tag=vX.Y.Z`); smoke-test the downloaded files, edit the notes, then publish the draft. If the workflow fails, use the manual steps.

**Release by hand** (fallback):
1. Bump `<Version>` in `src/LightMarkdownWriter/LightMarkdownWriter.csproj`, then commit and push.
2. **Portable exe:** run `dotnet publish src/LightMarkdownWriter -p:PublishProfile=win-x64`. This produces `artifacts/publish/LightMarkdownWriter.exe` (framework-dependent).
3. **Installer:** run `./installer/build-installer.ps1`. It needs Inno Setup 6, and produces `artifacts/installer/LightMarkdownWriter-Setup.exe` (self-contained) plus `.sha256`.
4. Create `SHA256SUMS.txt` covering both files, in the format `<sha256>  <file name>`.
5. Smoke-test both: run the exe from an empty folder, then install, open a `.md` file and uninstall.
6. Tag the commit the files were built from: `git tag -a vX.Y.Z <commit>`. The exe's ProductVersion carries `+<commit>`.
7. Push the tag, then run `gh release create vX.Y.Z <portable exe> <setup exe> SHA256SUMS.txt --notes-file ...`.

The site links to `/releases/latest/download/LightMarkdownWriter-Setup.exe` (main button) and `.../LightMarkdownWriter.exe` (portable), so both assets must keep those exact file names.

**Installer rules:** the installer's registry entries must mirror `Services/FileAssociationService.cs` (same keys and command format), so the in-app status stays right. Never change the `AppId` GUID in `installer/LightMarkdownWriter.iss`.

**Store build:** `./store/build-msix.ps1` writes `artifacts/store/LightMarkdownWriter-<version>-x64.msix`. Add `-Install` to install it for testing (needs Developer Mode). Behaviour that differs in the Store build checks `PackageIdentity.IsPackaged`: there's no update check, and no Register/Remove for file associations (the manifest declares them). Store policy forbids pointing users to updates outside the Store, so keep it that way.

**Git:** commit straight to `main` with Conventional Commits (`feat:`, `fix:`, `docs:`…). No Co-Authored-By trailers.

## Where to look

- Before adding or changing a data entity (document, session, settings), a service, or how the app, preview page and WebView2 talk to each other, read `.claude/knowledge/architecture.md`.
- Before writing new code in an area you haven't touched this session, read `.claude/knowledge/conventions.md`. It also lists hard-won gotchas (xshd rules, airspace, WebView2 mappings, testing tricks).
- Before working on a feature, find its owning code in `.claude/knowledge/features.md`.
- For *why* something was built a certain way, read `PLAN.md`.

## Team rules

<!-- manual:start -->
<!-- manual:end -->

## Keeping this context current

> In any change that alters the data schema, adds, removes, or renames a project or module, moves a feature to different code, or makes an architecture decision, update CLAUDE.md and the files in `.claude/knowledge/` in the same change, without being asked. When the change records an architecture decision, write the decision and its reason into the knowledge files. Before finishing such a change, re-read the affected sections and confirm they still match the code. Stale context is a bug.

Here, "data schema" includes `session.json`, `settings.json`, the session/backup format, and the messages exchanged with `preview.js`.
