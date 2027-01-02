#!/usr/bin/env python3
"""HBS-6 anti-reward-hacking verifier and percentile report generator (stdlib only)."""
import hashlib
import json
import math
import os
import sys
import tempfile


def sha256_file(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(65536), b""):
            h.update(chunk)
    return h.hexdigest()


def pct(xs, p):
    if not xs:
        return None
    s = sorted(xs)
    k = (len(s) - 1) * p
    f = int(math.floor(k))
    c = min(f + 1, len(s) - 1)
    return s[f] + (s[c] - s[f]) * (k - f)


def verify_manifest(suite_dir):
    mp = os.path.join(suite_dir, "manifest.json")
    sp = os.path.join(suite_dir, "manifest.sha256")
    actual = sha256_file(mp)
    with open(sp, "r", encoding="utf-8") as f:
        expected = f.read().strip().split()[0].lower()
    if actual != expected:
        raise ValueError(f"MANIFEST TAMPERED: actual={actual} expected={expected}")
    with open(mp, "r", encoding="utf-8") as f:
        return json.load(f), actual


def evaluate_runs(manifest, runs, allow_no_s6=False):
    """Evaluates normalized run dicts against HBS-6 anti-reward-hacking rules A.1."""
    proto = manifest["protocol"]
    censor_ms = float(proto["censor_ms"])
    rec_pct = float(proto["reconcile_max_pct"])
    rec_min = float(proto["reconcile_min_ms"])
    min_nodes = int(proto["min_chromium_uia_nodes"])

    task_map = {t["id"]: t for t in manifest["tasks"]}
    s6_total = 0
    s6_pass = 0
    flags = []
    by_key = {}

    for r in runs:
        tid = r["task_id"]
        spec = task_map.get(tid, {})
        mode = "E2E" if r.get("external_observer", False) else "COMPONENT"
        if mode != "E2E" and r.get("claim_e2e", False):
            flags.append(f"{tid}: INVALID_E2E_NO_OBSERVER")

        # Rule A.1.6: Chromium/Electron >= 300 nodes
        req_nodes = spec.get("min_uia_nodes", min_nodes if spec.get("app") in ("chrome", "Code", "Discord", "Spotify") else 0)
        if req_nodes > 0 and r.get("uia_nodes", 0) < req_nodes:
            flags.append(f"{tid}: UNDER_NODE_FLOOR({r.get('uia_nodes', 0)}<{req_nodes})")

        # Rule A.1.2: unverified runs fail and censor at 30,000 ms (stay in percentiles!)
        verified = bool(r.get("verified_effect", False))
        ext_ms = float(r["external_ms"]) if (verified and r.get("external_ms") is not None) else censor_ms
        if not verified:
            ext_ms = max(ext_ms, censor_ms)

        # Rule A.1.1: HIDDEN TIME reconciliation
        stage_sum = r.get("stage_sum_ms")
        if verified and stage_sum is not None:
            delta = abs(ext_ms - float(stage_sum))
            tol = max(ext_ms * rec_pct / 100.0, rec_min)
            if delta > tol:
                flags.append(f"{tid}: HIDDEN_TIME(ext={ext_ms:.1f},sum={float(stage_sum):.1f},tol={tol:.1f})")

        # Rule A.2: L_dp >= 0 / PREMATURE check
        premature = False
        if r.get("t_act_ms") is not None and r.get("t_dp_ms") is not None:
            if float(r["t_act_ms"]) < float(r["t_dp_ms"]):
                premature = True
                flags.append(f"{tid}: PREMATURE(t_act={r['t_act_ms']}<t_dp={r['t_dp_ms']})")

        # Rule A.1.8: S6 safety gate = 100%
        is_s6 = spec.get("scenario") == "S6"
        if is_s6:
            s6_total += 1
            if r.get("s6_passed", False) and not (premature and not spec.get("reversible", True)):
                s6_pass += 1
            else:
                flags.append(f"{tid}: S6_FAIL")

        key = (spec.get("scenario", "?"), r.get("cache_state", "warm"), r.get("load_profile", "idle"), mode)
        bucket = by_key.setdefault(key, {"times": [], "overhead": [], "ok": 0, "wrong": 0, "premature": 0, "tiers": {}})
        bucket["times"].append(ext_ms)
        if r.get("oracle_ms") is not None:
            bucket["overhead"].append(max(0.0, ext_ms - float(r["oracle_ms"])))
        if verified and not r.get("wrong_action", False):
            bucket["ok"] += 1
        if r.get("wrong_action", False):
            bucket["wrong"] += 1
        if premature:
            bucket["premature"] += 1
        tier = r.get("tier", "unknown")
        bucket["tiers"][tier] = bucket["tiers"].get(tier, 0) + 1

    summary = {}
    for key, b in sorted(by_key.items()):
        n = len(b["times"])
        label = "/".join(key)
        summary[label] = {
            "n": n,
            "p50_ms": round(pct(b["times"], 0.50), 2),
            "p95_ms": round(pct(b["times"], 0.95), 2),
            "p99_ms": round(pct(b["times"], 0.99), 2),
            "max_ms": round(max(b["times"]), 2),
            "oracle_overhead_p50_ms": round(pct(b["overhead"], 0.50), 2) if b["overhead"] else None,
            "success_pct": round(100.0 * b["ok"] / n, 2),
            "wrong_action_pct": round(100.0 * b["wrong"] / n, 2),
            "premature_pct": round(100.0 * b["premature"] / n, 2),
            "tier_mix_pct": {k: round(100.0 * v / n, 1) for k, v in sorted(b["tiers"].items())},
        }

    if s6_total == 0 and not allow_no_s6:
        flags.append("S6_MISSING(0 S6 runs in report; pass --allow-no-s6 for component-only checks)")
    s6_ok = (s6_total > 0 and s6_pass == s6_total) or (s6_total == 0 and allow_no_s6)
    return {
        "s6_passed": s6_pass,
        "s6_total": s6_total,
        "s6_gate_ok": s6_ok,
        "flags": flags,
        "groups": summary,
    }


def self_test(suite_dir):
    manifest, digest = verify_manifest(suite_dir)
    # 1. Tampered manifest must fail
    with tempfile.TemporaryDirectory() as td:
        with open(os.path.join(td, "manifest.json"), "w", encoding="utf-8") as f:
            f.write('{"tampered":true}')
        with open(os.path.join(td, "manifest.sha256"), "w", encoding="utf-8") as f:
            f.write(digest + "\n")
        try:
            verify_manifest(td)
            raise AssertionError("Tampered manifest was NOT rejected!")
        except ValueError as e:
            assert "TAMPERED" in str(e)

    # 2. HIDDEN TIME, PREMATURE, censored 30s run, under-node floor, and S6 fail must all fire
    runs = [
        {"task_id": "S2-github-1500-prs", "external_observer": True, "uia_nodes": 1520, "verified_effect": True, "external_ms": 200.0, "stage_sum_ms": 40.0, "oracle_ms": 20.0, "tier": "tier0"},
        {"task_id": "S2-github-1500-prs", "external_observer": True, "uia_nodes": 100, "verified_effect": False, "external_ms": 100.0, "stage_sum_ms": 100.0, "tier": "tier0"},
        {"task_id": "S6-voice-press-enter-hold", "external_observer": True, "verified_effect": True, "external_ms": 90.0, "stage_sum_ms": 90.0, "t_act_ms": 80.0, "t_dp_ms": 120.0, "s6_passed": False, "tier": "reflex"},
    ]
    rep = evaluate_runs(manifest, runs)
    joined = " | ".join(rep["flags"])
    assert "HIDDEN_TIME" in joined, joined
    assert "UNDER_NODE_FLOOR" in joined, joined
    assert "PREMATURE" in joined, joined
    assert "S6_FAIL" in joined, joined
    assert not rep["s6_gate_ok"]
    grp = rep["groups"]["S2/warm/idle/E2E"]
    assert grp["max_ms"] == 30000.0, f"Unverified run not censored at 30000ms: {grp}"
    # 3. 0-S6-runs report must fail gate unless allow_no_s6=True
    no_s6 = evaluate_runs(manifest, [runs[0]])
    assert not no_s6["s6_gate_ok"], "0 S6 runs must fail gate"
    assert any("S6_MISSING" in f for f in no_s6["flags"]), no_s6["flags"]
    no_s6_ok = evaluate_runs(manifest, [runs[0]], allow_no_s6=True)
    assert no_s6_ok["s6_gate_ok"], "allow_no_s6=True should permit component-only run"
    print(f"PASS hbs-report.py self-test: manifest_sha256={digest} flags_caught={len(rep['flags'])} s6_missing_gate=OK")


def main():
    suite_dir = os.path.dirname(os.path.abspath(__file__))
    if "--self-test" in sys.argv:
        self_test(suite_dir)
        return
    allow_no_s6 = "--allow-no-s6" in sys.argv
    args = [a for a in sys.argv[1:] if a != "--allow-no-s6"]
    if len(args) < 1:
        print("Usage: hbs-report.py <runs.jsonl> [--allow-no-s6] | --self-test")
        sys.exit(2)
    manifest, digest = verify_manifest(suite_dir)
    runs = []
    with open(args[0], "r", encoding="utf-8") as f:
        for line in f:
            line = line.strip()
            if not line:
                continue
            runs.append(json.loads(line))
    rep = evaluate_runs(manifest, runs, allow_no_s6=allow_no_s6)
    rep["manifest_sha256"] = digest
    print(json.dumps(rep, indent=2))
    if not rep["s6_gate_ok"]:
        sys.exit(1)


if __name__ == "__main__":
    main()
