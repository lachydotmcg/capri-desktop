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
- **Derive the shared surface from the csproj; never trust prose.** Run `grep '<Compile Include="../app/' cross/Capri.Cross.csproj` to see the live linked file list (`98` on `8ba24d1f`).
- **Linked `app/` files must compile as both C# 5 and `net10.0`.** No `$"..."` interpolation, `?.`, `nameof`, or `=>` members. Verify edits locally with Roslyn `LanguageVersion.CSharp5` syntax checks — Linux Roslyn and Wine Mono without `Windows.winmd` miss `net48` `csc.exe` semantic/scope errors such as `CS0136` shadowing in large methods (`app/Capri.cs`), so check enclosing-method local uniqueness and confirm Windows CI on `app/` edits.
- **No code comments.** Do not add C# comments and preserve existing ones; match plain naming and layout around you.
- **Add a smoke check** for anything new she does. New feature classes register static `Checks(List<string> checks)` sections (`NiriDesktop.Checks`, `MacFingers`) rather than inline blocks.
- **No unapproved network calls, tracking or endpoints.** Route every outbound connection through `NetGate` (`ci/check-net-gate.ps1`, CI-only on Linux hosts where `pwsh` is absent unless installed); keys stay on the user's PC.
- **Her look is strict.** Art, faces and animations require maintainer approval first, always in their own slice.
- **Commit voice:** lowercase, no prefix, no period — usually `she ...`, sometimes `her ...` or `the ...` for docs and repo chores. Never add `Co-Authored-By` or AI attribution.

## Known Impossibles

Document these instead of scheduling them as parity work:

- **Wayland without a compositor-specific backend:** no foreign-window geometry, global overlays, or global hotkeys. Hyprland, KWin and niri have backends; GNOME falls back to screen edges (`BareDesk`) and runs mouse/keyboard jobs via `/dev/uinput` (`cross/Fingers.cs`) when udev permissions allow; `labwc` stays passive-overlay only (`BareDesk`).
- **Virtual microphone drivers:** VB-CABLE is Windows-only. macOS needs BlackHole and Linux needs a PipeWire sink (both user-installed).
- **Real macOS behavior claims** without a named tester who can grant Accessibility and Screen Recording.

## Repo Patterns (`v1.0.4`)

- **Settings persistence:** new `cross/` settings belong in BOTH `[DataContract]` classes (`Settings` and `NewSettings` in `cross/Pet.cs`) with copy-forward in `Newest` and recovery in `Kept` so older builds rewriting `cross.json` do not drop `cross-new.json` fields.
- **Off-compositor determinism:** strip desktop session variables before headless tests (`unset WAYLAND_DISPLAY HYPRLAND_INSTANCE_SIGNATURE DISPLAY DBUS_SESSION_BUS_ADDRESS` + serial `xvfb-run`, matching `ci/check-linux.sh`). Never run parallel `Xvfb` smoke jobs against a shared profile or display.
- **Test layout & bridges:** standalone test suites live in `tests/<name>/` with source-linked files and local `Stubs.cs` (C# 5, package-free for `app/` core checks). Expose internals only via existing `*Access.cs` bridges (`cross/BrainProviderAccess.cs`), never extra `InternalsVisibleTo` entries. `tests/upstream-release/run.py` runs `dotnet run` inside a `tempfile.TemporaryDirectory` outside repo `global.json` (`10.0.100`, `rollForward: latestFeature`), so it may hit host `.NET 11` if present.
- **Off-Hyprland screen lock:** `Limbs.SessionLocked()` reads `LockedHint` (never `IdleHint`); unknown lock state never bars listening (`cross/Pet.NameListening.cs`).

## Master Parity & Tech-Migration Guardrails

- **Tier-1 Parity Scope:** focus `cross/` parity on essential capabilities (voice/Kokoro `#428`, Wayland/Mac desktop & computer-use `#445`/`#434`, Omarchy switch `#142` merged in `#607`, i18n `#231`/`#112`, updater, core Settings/`CapriCare`/Remote) rather than chasing Windows-only novelty/minigame/vision modules (`MainframeGlassCasino`, `MainframeGlassPad`, `WindowPlay`, `ChessReview`, `BlockPlacer`/NanoDet).
- **Small single-capability native PRs (`#578` closed unmerged):** keep Wayland (`#445`, `#433`–`#435`), `CapriCare`, and Desktop/UI ports strictly native Avalonia in small 1-capability PRs — no WinForms/GDI+ shims, no `/bin/sh -c`, no hardcoded Wayland-only commands breaking macOS/X11.
- **Wave 1–3 Tech Migration (baseline `8ba24d1f`):**
  - *Wave 1:* Python `3.11` lock/CI unification (`#583`), `Tmds.DBus.Protocol` `OpenURI` (`#584`), `global.json` (`10.0.100`, `rollForward: latestFeature`), and `#605`–`#620` merged (`#605` `s3-pro-free`, `#606` cloud voice picker `#592`, `#607` Omarchy switch `#142`, `#608` `SystemSpeaker` macOS/Linux fallback, `#609`/`#617` KWin/niri seams, `#610`/`#616` RapidVoice core + `InspectPoint`, `#613` Fish `s1` retirement doc, `#614` decision brain core, `#612`/`#615`/`#618`/`#619` remote-alerts CI/pinned actions/`NetGate`/`AppMods` store-lock race, `#620` OpenCode Go follow-ups). Continue shared C# core extractions behind equivalence + C# 5 Roslyn + serial Xvfb checks.
  - *Wave 2:* `Avalonia 11.3.22 -> 12.2.2` core merged in `#611` (`4c09ea54`); only `Avalonia.Wayland` Phase 2B/2C remains blocked upstream alongside small native Wayland `#445` PRs (no throwaway XWayland shims).
  - *Wave 3:* Remote PC/phone switching (`#582`, closing `#298`) merged; evaluate Rust `cdylib`+WASM (`RemoteCrypto`, `capri-input.c`) after Voice parity, keep NativeAOT deferred while Roslyn code mods (`cross/ModCompiler.cs`) remain, and track Fish Audio `s1` retirement (`2026-12-31`, `#613`) plus OpenAI `/v1/audio/speech` (`2027-01-06`) in `docs/voice-provider-lifetimes.md` (no silent model switch).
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
| Change touches a linked shared file | Enforce C# 5 + `net10.0`; run Roslyn C# 5 syntax check, check enclosing-method local uniqueness, and confirm Windows CI; zero comment edits |
| Needs a Win32/WinRT API | Guard behind runtime OS check in `cross/Native.cs`, or declare Windows-only |
| Needs new art, animation, or face change | Separate issue, maintainer OK, separate PR |
| Needs macOS runtime verification | Seek a tester; report code-level evidence or gate it; never claim real-device pass |
| Native Linux/Wayland/UI feature | Keep each PR single-capability and pure Avalonia (no shims) |
| Issue or PR already covers it | Reuse and link `#N`; ask user before posting public comments |
| A Discord thread is the only evidence | Cite the thread id in the issue |

## Execution & Evidence Steps

1. Read `CONTRIBUTING.md`, `README.md`, `cross/Capri.Cross.csproj` link list, and `.github/workflows/` relevant to the target slice.
2. Inventory Windows, Linux, and macOS behavior plus open issues/PRs to avoid duplicate ports.
3. Slice cleanly: shared core -> single UI/platform surface -> polish, keeping every slice green.
4. Verify with isolated disposable profiles (`tests/<name>/`, `ci/check-linux.sh`, Roslyn C# 5 check, `ci/check-net-gate.ps1` when `pwsh` is installed — otherwise CI-only, `dotnet build cross/Capri.Cross.csproj -c Release`, serial `xvfb-run` `--smoke` + `ci/smoke-gate.sh`, `git diff --check`, and `shellcheck` on changed scripts).
5. Report exact commit/worktree state, `git diff --stat`, commands, exit codes, quoted `PASS` lines, per-OS evidence, and unverified gaps (`Windows` CI / real `macOS` / compositor).
