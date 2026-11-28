# Microsoft Store Publishing Plan — LightMarkdownWriter

Goal: Publish **LightMarkdownWriter** for free on the Microsoft Store as an **MSIX** package so Microsoft signs it for free (no SmartScreen warnings), handles automatic updates, and makes it installable via both the Store and `winget` — while keeping existing GitHub Releases (Inno Setup installer + portable exe) working unchanged.

> **Why MSIX (not the Inno Setup `.exe`):** Submitting a raw Win32 `.exe` installer to the Store requires purchasing a commercial Authenticode code-signing certificate. Submitting an **MSIX** package lets Microsoft sign it automatically for free during certification.

## Status (2026-11-28)

| Phase | State |
|---|---|
| 1. Partner Center | **Done.** Name reserved: "Light Markdown Writer" (the manifest DisplayName matches it). The identity is in `store/identity.json`: Store ID `9NDKB7C5KLTW`, PFN `57690riechelmann.LightMarkdownWriter_gvpnmk4ykwk7y`. Still to set: pricing (Free) and markets. |
| 2. Code changes | **Done:** 2.1–2.3 and 2.6. 2.4 and 2.5 were partly checked with a Developer Mode install. |
| 3. Packaging | **Done:** `win-x64-store.pubxml`, `store/AppxManifest.xml`, `store/Assets/` (18 logos), `store/build-msix.ps1`. |
| 4. Testing | **Partly done** (manual checks on 2026-11-28 passed: install, Start, preview, PDF/HTML, Open with, Default apps, Settings). The app installs and launches from Start, restores the session, and Settings shows the Store-only version (no Updates, no Register/Remove, "(Microsoft Store)" in About). WACK: warning only (an optional test plus DPI, which is now fixed). The rest of the checklist is open. |
| 5. Listing and privacy | **Done.** `docs/privacy.html` is live. The listing (text from `store/listing.md`, four captioned screenshots from `store/screenshots/`), the IARC rating (3+), the privacy URL, the runFullTrust justification and the certification notes are all filled in Partner Center. |
| 6. Submission | **Submitted 2026-11-28: in certification.** Package 1.2.1.0, the Mermaid fix's rebuild. 1.2.0.0 couldn't be replaced in the draft with a different build of the same version, so the app moved to 1.2.1. Publishes automatically once certified. |

Build and install for testing: `./store/build-msix.ps1 -Install`. Don't double-click the `.msix`: it's unsigned on purpose (Partner Center signs it), so App Installer refuses it with 0x800B010A. `-Install` registers the staged folder instead, which needs Developer Mode but no certificate. Remove: `Get-AppxPackage *LightMarkdownWriter* | Remove-AppxPackage`.

---

## Phase 1 — Partner Center Setup

1. Open Partner Center and reserve the app name **`LightMarkdownWriter`** (or confirm availability and pick an exact display name).
2. From **Product management → Product identity**, record the exact values assigned by Partner Center (needed for `AppxManifest.xml`):
   - **Package/Identity/Name** (e.g. `<PublisherPrefix>.LightMarkdownWriter`)
   - **Package/Identity/Publisher** (`CN=...`)
   - **Publisher display name** (`Lucas Riechelmann Ramos`)
3. Set pricing to **Free** and availability to **All markets** (Windows 10/11 Desktop).

---

## Phase 2 — Code Changes for MSIX Compatibility

All Store-specific behavior should be driven by a runtime check for MSIX package identity so the same source builds cleanly for portable, Inno Setup, and Store without duplicating code.

### 2.1 Add package-identity helper (`src/LightMarkdownWriter/Services/PackageIdentity.cs`)
- Call `GetCurrentApplicationUserModelId` from `kernel32.dll` (zero NuGet dependencies):
  - Returns `ERROR_SUCCESS (0)` + the app's AUMID (`<PackageFamilyName>!App`) when running as an MSIX package.
  - Returns `APPMODEL_ERROR_NO_APPLICATION (15703)` when running unpackaged (portable or Inno Setup).
- Expose:
  - `bool IsPackaged`
  - `string? ApplicationUserModelId`

### 2.2 Disable GitHub update checks when packaged (Required by Store policy)
Microsoft Store policy prohibits MSIX apps from prompting users to download updates outside the Store.
- **`src/LightMarkdownWriter/Services/UpdateService.cs`**:
  - Short-circuit `CheckAsync(...)` to return `null` immediately when `PackageIdentity.IsPackaged` is `true` (keeping a parameter/override or helper so existing unit tests stay deterministic).
- **`src/LightMarkdownWriter/Views/SettingsWindow.xaml` & `SettingsWindow.xaml.cs`**:
  - Give the `Updates` section header and card an `x:Name` and set `Visibility = Visibility.Collapsed` when `PackageIdentity.IsPackaged` is `true` (or replace description with *"Updates are managed automatically by the Microsoft Store."*).

### 2.3 Adapt file-association UI and Default Apps link for MSIX
In MSIX, `.md` and `.markdown` associations are declared in `AppxManifest.xml` (HKCU registry writes under `Software\Classes` are virtualized and ignored by Explorer).
- **`src/LightMarkdownWriter/Services/FileAssociationService.cs`**:
  - Update `OpenDefaultAppsSettings()`: when `PackageIdentity.IsPackaged` and `PackageIdentity.ApplicationUserModelId` is non-null, launch:
    `ms-settings:defaultapps?registeredAUMID={Uri.EscapeDataString(aumid)}`
    (falling back to `ms-settings:defaultapps`).
  - Update `IsDefaultForMarkdown()`: when packaged, check whether the `.md` `UserChoice` `ProgId` starts with `AppX` and resolves to this app (or check via `AssocQueryString` / package family name) rather than only matching `LightMarkdownWriter.md`.
- **`src/LightMarkdownWriter/Views/SettingsWindow.xaml` & `SettingsWindow.xaml.cs`**:
  - When `PackageIdentity.IsPackaged` is `true`:
    - Hide `RegisterButton` and `UnregisterButton` (Windows registers/unregisters `.md` and `.markdown` automatically on MSIX install/uninstall).
    - Update `AssociationStatus.Text` to reflect whether LightMarkdownWriter is currently the default or available in *"Open with"*, directing the user to **Open Default apps**.
- Keep existing `FileAssociationService` unit tests passing unchanged (unpackaged behavior untouched).

### 2.4 Verify WebView2, single-instance, and jump list under MSIX
- **WebView2 cache (`%LOCALAPPDATA%\LightMarkdownWriter\WebView2`)**: MSIX transparently redirects `%LOCALAPPDATA%` writes into `%LOCALAPPDATA%\Packages\<PFN>\LocalCache\Local\LightMarkdownWriter\WebView2`. Verify preview rendering, PDF export, and copy-as-HTML work with no permission errors.
- **Single-instance (`Services/SingleInstance.cs`)**: Uses `Local\LightMarkdownWriter-...` mutex and `NamedPipeServerStream` (`PipeOptions.CurrentUserOnly`). Works under `runFullTrust`; verify double-clicking a second `.md` file opens a new tab in the running window and brings it to the foreground.
- **Taskbar Jump List (`Services/TaskbarJumpList.cs`)**: Verify recent files open correctly when clicked from the taskbar under MSIX; guard against any COM exception if Windows restricts jump-list paths.

### 2.5 User data under MSIX (the "never lose user text" rule)
`settings.json`, `session.json`, `backups\`, `recent.json` and `crash.log` all live in `%LOCALAPPDATA%\LightMarkdownWriter\` (`SettingsService`, `SessionService`, `RecentFilesService`, `CrashLog`). Under MSIX, new files there are redirected to the package's private `LocalCache`, which has two consequences:
- **Checked (2026-11-28, Developer Mode install):** when `%LOCALAPPDATA%\LightMarkdownWriter\` already exists, the packaged app reads **and writes** it in place. It restored the open tabs and saved `session.json` there, and nothing appeared under `Packages\<PFN>\LocalCache`. So moving from the installer or portable build to the Store build keeps tabs and settings, and uninstalling the Store app leaves that folder alone.
- **Still to check:** on a PC that never had the folder, MSIX creates it privately, and **uninstalling the Store app deletes the session and the backups of unsaved tabs**. The Inno Setup uninstaller keeps them on purpose (PLAN 13.6). Confirm this on a clean user account or a VM, and mention it in the Store FAQ.
- Changes here need a verified close-and-reopen run (CLAUDE.md rule).

### 2.6 Support link
Settings → About has a **Buy me a coffee** link (https://buymeacoffee.com/lucasriechelmann). It's a plain link that opens the browser, with no in-app purchase, so it's fine for a free non-game Store app. Mention it in the certification notes (Phase 5.3) so the reviewer isn't surprised.

---

## Phase 3 — MSIX Packaging & Build Pipeline

Windows SDK `makeappx.exe` (already installed under `C:\Program Files (x86)\Windows Kits\10\bin\10.0.26100.0\x64\`) can pack directly from a self-contained publish folder — no `.wapproj` required.

### 3.1 Add a Store publish profile (`src/LightMarkdownWriter/Properties/PublishProfiles/win-x64-store.pubxml`)
Unlike `win-x64-installer.pubxml` (which uses single-file self-extract), MSIX already compresses the package and runs files directly from `WindowsApps`:
- `Configuration = Release`
- `RuntimeIdentifier = win-x64`
- `SelfContained = true`
- `PublishSingleFile = false`
- `PublishReadyToRun = true`
- `DebugType = none`
- `PublishReferencesDocumentationFiles = false`
- `PublishDir = artifacts\store-publish\`

### 3.2 Generate MSIX visual assets (`store/Assets/`)
Done in `store/make-store-assets.ps1`, which draws every size with `New-Tile` from `tools/make-icon.ps1`. The originally planned list:
- `StoreLogo.png` (50×50, plus `scale-200` 100×100)
- `Square44x44Logo.png` (44×44, plus `scale-200` 88×88, `targetsize-24_altform-unplated` 24×24, `targetsize-48_altform-unplated` 48×48)
- `Square150x150Logo.png` (150×150, plus `scale-200` 300×300)
- `Wide310x150Logo.png` (310×150, plus `scale-200` 620×300)
- Optional document icon `MarkdownFile.png` for `.md` / `.markdown` file association

### 3.3 Add `store/AppxManifest.xml` template
Key manifest elements:
- `<Identity Name="..." Publisher="CN=..." Version="1.2.0.0" ProcessorArchitecture="x64" />`
  - **Version rule:** Must be 4 parts ending in `.0` (`<Version>.0` from `LightMarkdownWriter.csproj`), because Microsoft Store reserves the 4th segment.
- `<TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.17763.0" MaxVersionTested="10.0.26100.0" />`
  - Matches README's Windows 10 1809 minimum; `MaxVersionTested` ensures `registeredAUMID` works reliably on Windows 11.
- `<Capabilities><rescap:Capability Name="runFullTrust" /></Capabilities>`
- `<Application Id="App" Executable="LightMarkdownWriter.exe" EntryPoint="Windows.FullTrustApplication">`
- `<uap:Extension Category="windows.fileTypeAssociation">` declaring:
  - `Name="markdown"`
  - `DisplayName="Markdown document"`
  - `<uap:SupportedFileTypes>`: `.md`, `.markdown`
  - `<uap:Logo>Assets\MarkdownFile.png</uap:Logo>` (or `Assets\Square44x44Logo.png`)

### 3.4 Add `store/build-msix.ps1`
Automate the full local & release build:
1. Run `dotnet test`.
2. Read `<Version>` from `src/LightMarkdownWriter/LightMarkdownWriter.csproj` and format `<Version>.0`.
3. Run `dotnet publish src/LightMarkdownWriter -p:PublishProfile=win-x64-store`.
4. Stage `artifacts/msix-stage/`:
   - Copy publish output, `LICENSE`, and `store/Assets/`.
   - Render `AppxManifest.xml` with version + identity values.
   - Generate `resources.pri` using `makepri.exe` (if scaled/unplated assets are included).
5. Pack with `makeappx.exe pack /d artifacts/msix-stage /p artifacts/store/LightMarkdownWriter-<version>-x64.msix /o`.
6. Support optional `-LocalTestSign` flag (signs with a local self-signed dev cert via `signtool.exe` for sideloading only — **never** upload the self-signed cert requirement as a blocker; Partner Center re-signs MSIX packages automatically).

---

## Phase 4 — Local Testing & Certification Verification

Before uploading to Partner Center, sideload the locally signed `.msix` on Windows 11 and test:
- [x] Install with `./store/build-msix.ps1 -Install` (Developer Mode, no certificate). The unsigned `.msix` can't be double-clicked; see Status.
- [x] Launch from Start (listed as "Light Markdown Writer"). Still to look at closely: the title bar and taskbar icons, Mica, and light/dark theme.
- [~] Editor + WebView2 live preview work. Before submitting, go through each feature once: GFM tables, alerts, KaTeX math, Mermaid diagram, highlight.js copy button, two-way scroll sync.
- [x] Export PDF and Copy as HTML (Export HTML uses the same path).
- [~] Explorer *"Open with"* lists Light Markdown Writer for `.md`. Still to check: `.markdown`, and double-click after making it the default.
- [x] Click **Settings → Open Default apps** — verify Windows 11 opens straight to LightMarkdownWriter's Default Apps page.
- [x] Confirm **Register / Remove** buttons and **Check for updates** are hidden in Settings. No GitHub call: `UpdateService` returns before any request when packaged (covered by a test).
- [ ] Double-click a second `.md` file while running — verify single-instance opens a new tab and focuses the existing window.
- [~] Close and reopen: the session was restored and saved (2026-11-28). Still to do: the same with unsaved text.
- [x] Run **Windows App Certification Kit (WACK)** against the installed package (2026-11-28). See "WACK results" below.
- [ ] Click **Settings → Buy me a coffee** and verify it opens the page in the default browser.
- [ ] Install the Inno Setup build first, then the Store build (and the other way round). Note whether tabs and settings carry over (see 2.5).
- [ ] Uninstall and verify Start menu entry and `.md` *"Open with"* entry are cleanly removed.

---

### WACK results (2026-11-28)

Run from an admin PowerShell against the `-Install` copy:

```powershell
& "C:\Program Files (x86)\Windows Kits\10\App Certification Kit\appcert.exe" reset
& "C:\Program Files (x86)\Windows Kits\10\App Certification Kit\appcert.exe" test -packagefullname 57690riechelmann.LightMarkdownWriter_1.2.0.0_x64__gvpnmk4ykwk7y -reportoutputpath C:\Git\LightMarkdownWriter\artifacts\store\wack-report.xml
```

The overall result was **WARNING** (not failed). 21 tests passed.
- **Blocked executables: FAIL, but optional** (`OPTIONAL="TRUE"`). It flags any mention of `cmd`, `reg`, `bash` and so on inside the .NET, WPF, AvalonEdit and Markdig DLLs, and every `Process.Start`. That's a known false alarm for full-trust desktop apps and doesn't block certification. The app's own `Process.Start` calls only open links, folders and Settings pages, through the shell.
- **DPI awareness: WARNING, fixed.** The exe had no per-monitor DPI declaration. `src/LightMarkdownWriter/app.manifest` now declares PerMonitorV2. After the change, Windows reports the running process as PerMonitorV2, and the window renders correctly.
- **To do:** rerun WACK once before submitting, to confirm the DPI warning is gone.

## Phase 5 — Store Listing Assets & Privacy Policy

1. **Privacy Policy (`docs/privacy.html`)**:
   - Add a short, clear static page served via existing GitHub Pages (`https://lucasriechelmann.github.io/LightMarkdownWriter/privacy.html`):
     - States that the app collects no analytics or telemetry, has no account, and stores all settings and backups locally on the user's device.
     - **It must not say "zero network requests."** The preview loads remote images that a document links to (the CSP allows `img-src https: http:`), and the support link opens the browser. Say instead that the app makes no network requests of its own in the Store build (the update check is off), and that images a document links to are loaded from their hosts, the same as in a browser.
2. **Screenshots** (1366×768 or 1920×1080 PNG):
   - Reuse/refresh `docs/screenshot.png` (side-by-side editor + GitHub preview) and add 2–3 more (dark mode with Mermaid/KaTeX, heading outline/find-replace, Settings with Windows 11 Mica).
3. **Store listing copy**:
   - **Category:** Productivity (or Developer tools)
   - **Short description:** Fast, native Windows 11 Markdown editor with live GitHub-style preview, offline Mermaid/KaTeX, and crash-safe tabs.
   - **Keywords (up to 7):** `markdown`, `markdown editor`, `markdown preview`, `github markdown`, `md editor`, `mermaid`, `writing`
   - **Notes for certification:** Mention that `runFullTrust` is used because this is a .NET 10 WPF desktop editor that opens/saves user-selected local `.md` files and exports HTML/PDF. Also mention that Settings → About links to an external donation page (Buy Me a Coffee), and that nothing is sold in the app.
4. **Age rating:** Complete the IARC questionnaire (no user-generated online content, no purchases, no ads → Everyone / 3+).

---

## Phase 6 — Submit & Ongoing Releases

1. Upload `artifacts/store/LightMarkdownWriter-<version>-x64.msix` in Partner Center and submit for certification (typically 1–3 business days).
2. Once live, add a **"Get it from Microsoft"** badge to `README.md` and `docs/index.html` alongside the GitHub Releases links.
3. For future releases:
   - Bump `<Version>` in `src/LightMarkdownWriter/LightMarkdownWriter.csproj`.
   - Build GitHub Release (`installer/build-installer.ps1` + portable exe) and Store MSIX (`store/build-msix.ps1`).
   - Upload the new `.msix` in Partner Center (or later automate via `msstore-cli`).
