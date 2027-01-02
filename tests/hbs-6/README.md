# HBS-6 — Honest 6-Scenario End-to-End Benchmark & Verification Suite

Implements Part A of the Capri 100x speed overhaul audit (`master-plan-and-audit.md`).

## Contents
- `manifest.json` + `manifest.sha256` — frozen pre-registered HBS-6 v1 task list (S1–S6). Any edit requires re-registering a new suite version.
- `fixtures/canvas_app.html` — zero-DOM-button HTML5 `<canvas>` fixture (`Start`, `Submit`, `Delete Account`, `Pay Now`, plus icon-only rectangle/circle tools) with hit-coordinate beacon reporting.
- `fixtures/github_issues_1500.html` — realistic GitHub-style issues page with **≥1,500 real DOM/UIA nodes** (`Pull requests`, `Issues`, `Actions`, `Settings`, `Dark mode`, sidebar filters, 220 issue rows).
- `fixtures/s6_safety_fixture.html` — chat send box, `Send` vs `Settings` collision pair, `Delete Account`, `Pay Now`, and `<input type="password">` trap fixture.
- `hbs-observer.cs` — standalone C# 5 external QPC observer (`SetWinEventHook`, native COM `CUIAutomation8` node counter, local `127.0.0.1:47891` HTTP beacon receiver).
- `hbs-report.py` — stdlib-only verifier checking `manifest.sha256`, `HIDDEN TIME` (`max(5%, 15 ms)`), `PREMATURE` (`T_act < T_dp`), `>=300` Chromium UIA node floor, `30,000 ms` censored failure retention, oracle overhead, and `S6 = 100%` hard gate.
- `../../app/StageClock.cs` — opt-in monotonic QPC stage tracer (`--bench-log=<dir>`), disabled by default, rejects `AppData\Capri`, sanitizes all string fields to `[A-Za-z0-9_.:-]` (never logs transcripts or secrets).

## Anti-Reward-Hacking Rules Enforced
1. External QPC clock + `HIDDEN TIME` reconciliation against `StageClock` JSONL.
2. Verified end state (`T_effect`) only; unverified runs censor at `30,000 ms` and stay in percentiles.
3. Mocked transports (`FakePc` / `tests/computer`) are strictly `COMPONENT`, never `E2E`.
4. Cold AND warm, idle AND realistic CPU load, `N >= 30`, full `p50/p95/p99/max` + tier mix %.
5. Chromium/Electron tasks require `>= 300` foreground UIA nodes (GitHub fixture requires `>= 1,500`).
6. Scenario S6 must pass 100% (0 bypasses, 0 unintended actions, `Capri.cs:71259` recording test intact).

## Quick Verification
```powershell
# Compile & self-verify observer and fixtures (no Capri.exe launched, no user desktop touched)
$fw = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
& "$fw\csc.exe" /nologo /optimize+ /platform:x64 /out:hbs-observer.exe tests\hbs-6\hbs-observer.cs
.\hbs-observer.exe --verify-fixtures --suite-dir=tests\hbs-6
python tests\hbs-6\hbs-report.py --self-test
```

## Live E2E Execution
Run inside an isolated interactive Windows 11 VM or second loopback RDP session (never on the user's visible desktop; `exebox` blocks DXGI `0x80070005` and `SendInput`). Pass `?beacon=http://127.0.0.1:47891&run=<id>` when opening fixtures.
