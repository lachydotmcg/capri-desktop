---
name: capri-parity
description: "Trigger: Capri parity, port Windows app/ features to cross/ on macOS or Linux, Mainframe, Wayland, smoke, repo quality. Ship capability parity, tech migration, and repo infrastructure in verified fork PRs."
metadata:
  author: "danielxxomg"
  version: "1.3"
---

# Capri Parity

Capri ships two implementations: `app/` (Windows, .NET Framework 4.8, C# 5, WinForms/GDI+/WinRT) and `cross/` (.NET 10, Avalonia, macOS + Linux), sharing logic via `<Compile Include="../app/..." />` in `cross/Capri.Cross.csproj`. Parity means the same capability, rebuilt natively — never move the Windows implementation across.

## Activation Contract

- Fires when a Capri capability must reach macOS or Linux, when working in `cross/` or shared `app/` files, when a settings row must exist in both apps, or when Wayland/migration gaps are planned or implemented.
- Does not fire for `site/`, `worker/`, art, or unrelated C#.
- Anchor: both `app/Capri.cs` and `cross/Capri.Cross.csproj` must exist. Otherwise stop; this is not the Capri repo.

## Hard Rules

- **Port the capability, not the implementation.** No WinForms, GDI+, UIAutomation, WinRT or `user32` code in shared files. Rebuild native UI in Avalonia.
- **Derive the shared surface from the csproj; never trust prose.** Run `grep '<Compile Include="../app/' cross/Capri.Cross.csproj` (`86` linked files on `v1.0.3` `f809caf5`).
- **Linked `app/` files must compile as both C# 5 and `net10.0`.** No `$"..."` interpolation, `?.`, `nameof`, or `=>` members. Verify edits locally with Roslyn `LanguageVersion.CSharp5` syntax checks.
- **No code comments.** Do not add C# comments and preserve existing ones; match plain naming and layout around you.
- **Add a smoke check** for anything new she does. New feature classes register static `Checks(List<string> checks)` sections (`NiriDesktop.Checks`, `MacFingers`) rather than inline blocks.
- **No unapproved network calls, tracking or endpoints.** Route every outbound connection through `NetGate` (`ci/check-net-gate.ps1`); keys stay on the user's PC.
- **Her look is strict.** Art, faces and animations require maintainer approval first, always in their own slice.
- **Commit voice:** lowercase, no prefix, no period — usually `she ...`, sometimes `her ...` or `the ...` for docs and repo chores. Never add `Co-Authored-By` or AI attribution.

## Known Impossibles

Document these instead of scheduling them as parity work:

- **Wayland without a compositor-specific backend:** no foreign-window geometry, global overlays, or global hotkeys. Hyprland, KWin and niri have backends; GNOME falls back to screen edges (`BareDesk`) and runs mouse/keyboard jobs via `/dev/uinput` (`cross/Fingers.cs`) when udev permissions allow; `labwc` stays passive-overlay only (`BareDesk`).
- **Virtual microphone drivers:** VB-CABLE is Windows-only. macOS needs BlackHole and Linux needs a PipeWire sink (both user-installed).
- **Real macOS behavior claims** without a named tester who can grant Accessibility and Screen Recording.

## Repo Patterns (`v1.0.3`)

- **Settings persistence:** new `cross/` settings belong in BOTH `[DataContract]` classes (`Settings` and `NewSettings` in `cross/Pet.cs`) with copy-forward in `Newest` and recovery in `Kept` so older builds rewriting `cross.json` do not drop `cross-new.json` fields.
- **Off-compositor determinism:** strip desktop session variables before headless tests (`unset WAYLAND_DISPLAY HYPRLAND_INSTANCE_SIGNATURE DISPLAY DBUS_SESSION_BUS_ADDRESS` + serial `xvfb-run`, matching `ci/check-linux.sh`). Never run parallel `Xvfb` smoke jobs against a shared profile or display.
- **Test layout & bridges:** standalone test suites live in `tests/<name>/` with source-linked files and local `Stubs.cs` (C# 5, package-free for `app/` core checks). Expose internals only via existing `*Access.cs` bridges (`cross/BrainProviderAccess.cs`), never extra `InternalsVisibleTo` entries.
- **Off-Hyprland screen lock:** `Limbs.SessionLocked()` reads `LockedHint` (never `IdleHint`); unknown lock state never bars listening (`cross/Pet.NameListening.cs`).

## Master Parity & Tech-Migration Guardrails

- **Tier-1 Parity Scope:** focus `cross/` parity on essential capabilities (voice/Kokoro `#428`, Wayland/Mac desktop & computer-use `#445`/`#434`, Omarchy switch `#142`, i18n `#231`/`#112`, updater, core Settings/`CapriCare`/Remote) rather than chasing Windows-only novelty/minigame/vision modules (`MainframeGlassCasino`, `MainframeGlassPad`, `WindowPlay`, `ChessReview`, `BlockPlacer`/NanoDet).
- **PR `#578` Freeze:** do not edit `#445`, `#433`–`#435`, or `cross/{Desk,KWin,NiriDesktop,Limbs,LinuxRoutes,ComputerJobs}.cs` until fork PR `#578` is resolved upstream.
- **Wave 1–3 Tech Migration:**
  - *Wave 1:* unify `cross/bridge/` + `tools/*.lock` + CI onto **Python 3.11** (preserving dormant `openwakeword`/`tflite-runtime` per `docs/NAME_LISTENING.md:51`), replace `portal_open.py` with `Tmds.DBus.Protocol`, consolidate shared C# duplication targets behind equivalence tests, and keep docs/skills truthful.
  - *Wave 2:* evaluate `Avalonia 11.3.22 -> 12.2` (`Avalonia.Wayland`) cleanly alongside post-`#578` Wayland `#445` (avoid throwaway XWayland shims).
  - *Wave 3:* defer Rust `cdylib`+WASM (`RemoteCrypto`, `capri-input.c`) until after `#298` PR 2 closes; keep NativeAOT deferred while Roslyn in-process code mods (`cross/ModCompiler.cs`) remain; verify OpenAI `/v1/audio/speech` (`6 Jan 2027`) & Fish Audio sunset inside the Voice wave (`docs/voice-provider-lifetimes.md`).
- **Code hygiene:** do not add `async void` methods, empty `catch {}` blocks, or untimed `Regex` calls on untrusted or unbounded inputs.

## Contribution & Workflow Gates

- **Implement cleanly first, substantiate, and notify:** do not stall aligned parity, bugfix, or migration slices waiting on pre-code maintainer RFCs. Build the scoped slice locally, run full verification, and notify/justify the design, diffs, and evidence clearly to the maintainer in the issue/PR (respecting separate art/face/animation approval).
- **Upstream read-only & fork discipline:** inspect `git remote -v`; push only to `fork`, and never execute a push, force-push, issue close, comment, or PR creation without explicit user authorization for that action/ref.
- **Templates & PR slicing:** check `.github/ISSUE_TEMPLATE/` and `.github/PULL_REQUEST_TEMPLATE.md`. Keep one behavior per commit and one capability per PR; report `git diff --stat` and justify size (`Refs #N` per slice, `Closes #N` only on the last).
- **Public reference boundary:** never reference external repositories' issue trackers, internal tooling, or review processes in `capri-desktop` issues/PRs/comments, and never link Capri work back into external trackers. Cite same-repo `#N`, commits, and PR authors normally; cite Discord thread IDs when Discord is the sole evidence.
- **CI honesty:** CI is flaky and has merged red before. Quote exact commands and `PASS` lines (`LIMIT`/`INFO`/skipped are not passes); name red jobs explicitly; never invent receipts or real-device claims.

## Decision Gates

| Situation | Action |
|---|---|
| Capability exists only as WinForms/WinRT/GDI+ | Rebuild in Avalonia; share no widget |
| Change touches a linked shared file | Enforce C# 5 + `net10.0`; run Roslyn C# 5 syntax check; zero comment edits |
| Needs a Win32/WinRT API | Guard behind runtime OS check in `cross/Native.cs`, or declare Windows-only |
| Needs new art, animation, or face change | Separate issue, maintainer OK, separate PR |
| Needs macOS runtime verification | Seek a tester; report code-level evidence or gate it; never claim real-device pass |
| Overlaps open PR `#578` (`cross/Desk/KWin/Niri/ComputerJobs`) | Freeze edits until `#578` lands or closes |
| Issue or PR already covers it | Reuse and link `#N`; ask user before posting public comments |
| Post-close review findings arrive | Handle as ordinary follow-up work; never reopen a closed review transaction |

## Execution & Evidence Steps

1. Read `CONTRIBUTING.md`, `README.md`, `cross/Capri.Cross.csproj` link list, and `.github/workflows/` relevant to the target slice.
2. Inventory Windows, Linux, and macOS behavior plus open issues/PRs (`#578`, etc.) to avoid duplicate ports.
3. Slice cleanly: shared core -> single UI/platform surface -> polish, keeping every slice green.
4. Verify with isolated disposable profiles (`tests/<name>/`, `ci/check-linux.sh`, Roslyn C# 5 check, `dotnet build cross/Capri.Cross.csproj -c Release`, serial `xvfb-run` `--smoke` + `ci/smoke-gate.sh`, `git diff --check`, and `shellcheck` on changed scripts).
5. Report exact commit/worktree state, `git diff --stat`, commands, exit codes, quoted `PASS` lines, per-OS evidence, and unverified gaps (`Windows` CI / real `macOS` / compositor).
