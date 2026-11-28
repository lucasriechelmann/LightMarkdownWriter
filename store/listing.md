# Microsoft Store listing: Light Markdown Writer

Copy each field into Partner Center. The order follows Partner Center's pages. Language: English (United States).
This text describes the **Store edition**, so it never mentions the update check or the portable exe (the Store build has neither).

---

## Pricing and availability

- **Markets:** all markets
- **Visibility:** Public audience, discoverable in the Store
- **Pricing:** Free (no trial, no in-app purchases)
- **Release:** "As soon as possible after certification", or "Manually" if you want to check the listing first

## Properties

- **Category:** Productivity (no subcategory)
- **Privacy policy URL:** https://lucasriechelmann.github.io/LightMarkdownWriter/privacy.html
- **Website:** https://lucasriechelmann.github.io/LightMarkdownWriter/
- **Support contact info:** https://github.com/lucasriechelmann/LightMarkdownWriter/issues
- **Does this product access, collect or transmit personal information?** No
- **Product declarations:**
  - Leave "This product has been tested to meet accessibility guidelines" **unticked** until a full screen-reader pass is done. Every control has a name (a test enforces it), but nobody has gone through the app with Narrator yet.
  - Leave "Customers can install this product to alternate drives or removable storage" ticked (the default).
- **System requirements:** none to tick. The manifest already says Windows 10 1809 or later, x64.

## Age ratings (IARC questionnaire)

- **Category:** "Productivity / utility / other app"
- Answer **No** to every question: no violence, no user-to-user communication or sharing, no location sharing, no purchases, no ads, no unrestricted web access. Clicked links open the user's own browser.
- The expected rating is **3+ / Everyone** in every region.

## Store listing

### Product name
Light Markdown Writer

### Short description
A fast, light markdown editor for Windows with a live, GitHub-style preview. Tabs and unsaved text survive restarts, and everything works offline.

### Description

Light Markdown Writer is a fast, focused markdown editor for Windows. Write on the left and see the result on the right, exactly as GitHub would show it, as you type.

LIVE GITHUB-STYLE PREVIEW
• GitHub Flavored Markdown: tables, task lists, footnotes and strikethrough
• GitHub alerts (NOTE, TIP, IMPORTANT, WARNING, CAUTION)
• Highlighted code blocks with a Copy button, Mermaid diagrams, KaTeX math and emoji shortcodes
• Light and dark themes that follow Windows
• Two-way scroll sync, so the editor and the preview always show the same part of the document
• Everything is built in, so it works offline

NEVER LOSE YOUR WORK
• Close the app at any time without being asked to save: every tab, its unsaved text, caret and scroll position come back next time
• Changes made by other programs are detected. A clean tab reloads in place, and a tab with unsaved edits asks what to do
• If something unexpected happens, your tabs and text are saved first

COMFORTABLE EDITING
• Markdown syntax colours, and shortcuts for bold, italic, code, links and code blocks
• Lists continue on Enter, and Tab / Shift+Tab nest and un-nest them
• Format a messy table with one shortcut
• Paste a screenshot to save it next to the document and insert the link
• Find and replace with regular expressions, a heading outline, go to line, and recent files

EXPORT AND SHARE
• Export to a standalone HTML file or to PDF
• Copy as HTML that pastes cleanly into Outlook, Word or Teams

MADE FOR WINDOWS
• Windows 11 look with Mica, Fluent controls and your accent colour (also runs on Windows 10)
• Opens .md and .markdown files, and can be your default markdown app
• Light on resources: one window, opens in about a second

PRIVATE BY DESIGN
No account, no ads, no analytics, no telemetry. Your documents never leave your PC.

Free and open source under the MIT license: https://github.com/lucasriechelmann/LightMarkdownWriter

### What's new in this version
First release in the Microsoft Store.

### Product features (up to 20, 200 characters each)
1. Live GitHub-style preview as you type, in light or dark
2. Tables, task lists, footnotes, alerts, Mermaid diagrams, KaTeX math and highlighted code
3. Two-way scroll sync between the editor and the preview
4. Tabs and unsaved text come back after closing or a restart
5. Detects changes made to your files by other programs
6. Markdown shortcuts, smart lists, table formatting and pasting screenshots
7. Find and replace with regex, heading outline, go to line and recent files
8. Export to HTML or PDF, or copy as HTML for Outlook, Word and Teams
9. Works fully offline. No account, ads or telemetry
10. Windows 11 Fluent design with Mica; also runs on Windows 10

### Keywords (up to 7)
markdown · markdown editor · markdown preview · md editor · github markdown · mermaid · writing

### Copyright and trademark info
© 2026 Lucas Riechelmann Ramos. MIT License.

### Additional license terms
Leave empty: the Store's standard license applies, and the source code is MIT licensed.

### Screenshots
Done: `store/screenshots/1-split-light.png`, `2-split-dark.png`, `3-outline-find-dark.png` and `4-preview-light.png` (1920×1080), uploaded with these captions:
1. Write on the left, see the GitHub-style preview on the right as you type
2. Dark theme, Mermaid diagrams and KaTeX math, all working offline
3. Heading outline and find and replace
4. Preview-only view for reading

The original suggestions:
Desktop, PNG, 1920×1080 (or at least 1366×768), 1 to 10 of them. Suggested order:
1. Split view, light theme: a README-style document with a table, a code block and an alert (the hero image, like `docs/screenshot.png`)
2. Split view, dark theme: a Mermaid diagram and KaTeX math
3. Heading outline open, plus find and replace
4. Export menu, or a PDF of the same document
5. Settings with Mica

Add a short caption to each, for example "Live GitHub-style preview as you type".

### Store logos
Optional. Without them, the Store uses the logos from the package (`store/Assets/`), which is fine.

## Submission options: notes for certification

> Light Markdown Writer is a .NET 10 WPF desktop markdown editor, packaged as MSIX with the runFullTrust capability. It needs full trust because it opens and saves markdown files the user picks anywhere on the PC, detects external changes to them, and exports HTML and PDF files. The preview uses Microsoft Edge WebView2.
>
> No account or sign-in is needed: open the app and start typing, or open any .md file.
>
> The Store edition makes no network requests of its own and never offers updates outside the Store. Settings > About contains two links that open in the user's browser: the GitHub project page, and "Buy me a coffee" (buymeacoffee.com), a voluntary donation page. Nothing is sold in the app, and no features are locked.
