"""Portable macOS Kokoro worker, pack setup, and wheel lock checks safe on any host."""
import ctypes
import errno
import io
import json
import os
from pathlib import Path
import re
import resource
import signal
import sys
import tempfile
from types import SimpleNamespace
import unittest
from unittest.mock import Mock, patch


REPO = Path(__file__).resolve().parents[2]
BRIDGE = REPO / "cross" / "bridge"
if str(BRIDGE) not in sys.path:
    sys.path.insert(0, str(BRIDGE))

from speech import voice_worker
from speech import voice_pack_setup


def fake_libc(symbol, return_value=0, err=0):
    fn = Mock(return_value=return_value)
    libc = SimpleNamespace(**{symbol: fn})
    return libc, fn


class KokoroMacWorkerChecks(unittest.TestCase):
    def test_permitted_cpus_guards_sched_getaffinity_off_linux(self):
        with patch.object(sys, "platform", "darwin"), patch.object(
            os, "sched_getaffinity", create=True, side_effect=AssertionError("sched_getaffinity called on darwin")
        ):
            self.assertIsNone(voice_worker.permitted_cpus())
        with patch.object(sys, "platform", "linux"), patch.object(
            os, "sched_getaffinity", create=True, return_value={0, 2, 4}
        ) as affinity:
            self.assertEqual(voice_worker.permitted_cpus(), {0, 2, 4})
            affinity.assert_called_once_with(0)

    def test_default_cpu_affinity_skips_sysfs_and_affinity_off_linux(self):
        with patch.object(sys, "platform", "darwin"), patch.object(
            os, "sched_getaffinity", create=True, side_effect=AssertionError("sched_getaffinity called")
        ), patch.object(
            Path, "read_text", side_effect=AssertionError("/sys read on darwin")
        ), patch.object(os, "cpu_count", return_value=8):
            self.assertEqual(voice_worker.default_cpu_affinity(), [0, 1, 2, 3])
        with patch.object(sys, "platform", "darwin"), patch.object(os, "cpu_count", return_value=2):
            self.assertEqual(voice_worker.default_cpu_affinity(), [0, 1])
        with patch.object(sys, "platform", "freebsd14"), patch.object(os, "cpu_count", return_value=None):
            self.assertEqual(voice_worker.default_cpu_affinity(), [0])

    def test_default_cpu_affinity_keeps_linux_physical_core_selection(self):
        files = {
            "/sys/devices/system/cpu/cpu0/topology/physical_package_id": "0",
            "/sys/devices/system/cpu/cpu0/topology/core_id": "0",
            "/sys/devices/system/cpu/cpu0/cpufreq/cpuinfo_max_freq": "3000",
            "/sys/devices/system/cpu/cpu1/topology/physical_package_id": "0",
            "/sys/devices/system/cpu/cpu1/topology/core_id": "0",
            "/sys/devices/system/cpu/cpu1/cpufreq/cpuinfo_max_freq": "3000",
            "/sys/devices/system/cpu/cpu2/topology/physical_package_id": "0",
            "/sys/devices/system/cpu/cpu2/topology/core_id": "1",
            "/sys/devices/system/cpu/cpu2/cpufreq/cpuinfo_max_freq": "5000",
        }
        with patch.object(sys, "platform", "linux"), patch.object(
            os, "sched_getaffinity", create=True, return_value={0, 1, 2}
        ), patch.object(Path, "read_text", lambda path: files[str(path)]):
            self.assertEqual(voice_worker.default_cpu_affinity(), [2, 0])

    def test_apply_cpu_affinity_is_linux_only(self):
        with patch.object(sys, "platform", "darwin"), patch.object(
            os, "sched_setaffinity", create=True, side_effect=AssertionError("sched_setaffinity called")
        ), patch.object(
            os, "sched_getaffinity", create=True, side_effect=AssertionError("sched_getaffinity called")
        ):
            self.assertEqual(voice_worker.apply_cpu_affinity([0, 1]), [])
        with patch.object(sys, "platform", "linux"), patch.object(
            os, "sched_setaffinity", create=True
        ) as setter, patch.object(os, "sched_getaffinity", create=True, return_value={3, 1}) as getter:
            self.assertEqual(voice_worker.apply_cpu_affinity([3, 1]), [1, 3])
            setter.assert_called_once_with(0, [3, 1])
            getter.assert_called_once_with(0)

    def test_load_kokoro_profile_validates_affinity_without_sched_getaffinity_on_darwin(self):
        with tempfile.TemporaryDirectory() as temporary:
            model = Path(temporary) / "model"
            espeak = model / "espeak-ng-data"
            espeak.mkdir(parents=True)
            files = {}
            for name in ("model.int8.onnx", "voices.bin", "tokens.txt", "lexicon-us-en.txt", "LICENSE", "espeak-ng-data/phondata"):
                path = model / name
                path.write_bytes(b"fixture")
                files[name] = voice_worker.file_hash(path)
            profile = {
                "kind": "preset",
                "threads": 2,
                "sample_rate": 24000,
                "language": "en-us",
                "label": "Test Kokoro",
                "voice": "af_heart",
                "speaker_id": 3,
                "speed": 1.0,
                "model_dir": str(model),
                "cache_dir": str(Path(temporary) / "cache"),
                "cpu_affinity": [0, 1],
                "model_files": files,
            }
            with patch.object(sys, "platform", "darwin"), patch.object(
                os, "sched_getaffinity", create=True, side_effect=AssertionError("sched_getaffinity called")
            ):
                loaded = voice_worker.load_kokoro_profile(profile)
                self.assertEqual(loaded["cpu_affinity"], [0, 1])
                for bad in ([], [-1], [True], [0, 1, 2, 3, 4], "0"):
                    with self.subTest(bad=bad), self.assertRaises(voice_worker.WorkerError):
                        voice_worker.load_kokoro_profile({**profile, "cpu_affinity": bad})

    def test_rss_hwm_bytes_matches_platform_units(self):
        usage = SimpleNamespace(ru_maxrss=65536)
        with patch.object(resource, "getrusage", return_value=usage):
            with patch.object(sys, "platform", "linux"):
                self.assertEqual(voice_worker.rss_hwm_bytes(), 65536 * 1024)
            with patch.object(sys, "platform", "darwin"):
                self.assertEqual(voice_worker.rss_hwm_bytes(), 65536)

    def test_bind_parent_lifetime_uses_prctl_on_linux_and_parent_watch_on_darwin(self):
        libc, prctl = fake_libc("prctl", return_value=0)
        with patch.object(sys, "platform", "linux"), patch.object(
            ctypes, "CDLL", return_value=libc
        ), patch.object(os, "getppid", return_value=1234):
            voice_worker.bind_parent_lifetime()
            prctl.assert_called_once_with(1, signal.SIGTERM, 0, 0, 0)

        watch = Mock()
        with patch.object(sys, "platform", "darwin"), patch.object(
            ctypes, "CDLL", side_effect=AssertionError("prctl CDLL called on darwin")
        ), patch.dict(sys.modules, {"parent_watch": SimpleNamespace(bind_parent=watch)}):
            voice_worker.bind_parent_lifetime()
            watch.assert_called_once_with()

        with patch.object(sys, "platform", "freebsd14"), patch.object(
            ctypes, "CDLL", side_effect=AssertionError("prctl CDLL called off linux")
        ):
            voice_worker.bind_parent_lifetime()

    def test_apply_resource_limits_reports_unsupported_rlimit_as_off_linux_and_keeps_linux_strict(self):
        calls = []

        def fake_setrlimit(kind, values):
            calls.append((kind, values))
            if kind == resource.RLIMIT_AS:
                raise ValueError("current limit exceeds maximum limit")

        stderr = io.StringIO()
        with patch.object(sys, "platform", "darwin"), patch.object(resource, "setrlimit", side_effect=fake_setrlimit):
            voice_worker.apply_resource_limits(stderr=stderr)
        self.assertIn("RLIMIT_AS", stderr.getvalue())
        self.assertIn("darwin", stderr.getvalue())
        self.assertEqual(calls, [(resource.RLIMIT_AS, (16 * 1024**3, 16 * 1024**3)), (resource.RLIMIT_CORE, (0, 0))])

        with patch.object(sys, "platform", "linux"), patch.object(resource, "setrlimit", side_effect=OSError("denied")):
            with self.assertRaises(OSError):
                voice_worker.apply_resource_limits(stderr=io.StringIO())


class KokoroMacPackSetupChecks(unittest.TestCase):
    def test_publish_directory_uses_renamex_np_on_darwin(self):
        libc, renamex = fake_libc("renamex_np", return_value=0)
        with patch.object(sys, "platform", "darwin"), patch.object(ctypes, "CDLL", return_value=libc):
            voice_pack_setup.publish_directory("/tmp/src-dir", "/tmp/dst-dir")
        self.assertEqual(renamex.argtypes, [ctypes.c_char_p, ctypes.c_char_p, ctypes.c_uint])
        self.assertEqual(renamex.restype, ctypes.c_int)
        renamex.assert_called_once_with(b"/tmp/src-dir", b"/tmp/dst-dir", 0x00000004)

    def test_publish_directory_darwin_raises_errno_and_handles_missing_symbol(self):
        libc, _ = fake_libc("renamex_np", return_value=-1)
        with patch.object(sys, "platform", "darwin"), patch.object(
            ctypes, "CDLL", return_value=libc
        ), patch.object(ctypes, "get_errno", return_value=errno.EEXIST):
            with self.assertRaises(OSError) as raised:
                voice_pack_setup.publish_directory("/tmp/src-dir", "/tmp/dst-dir")
        self.assertEqual(raised.exception.errno, errno.EEXIST)

        with patch.object(sys, "platform", "darwin"), patch.object(ctypes, "CDLL", return_value=SimpleNamespace()):
            with self.assertRaises(OSError) as raised:
                voice_pack_setup.publish_directory("/tmp/src-dir", "/tmp/dst-dir")
        self.assertEqual(raised.exception.errno, errno.ENOSYS)

    def test_publish_directory_keeps_linux_renameat2_unchanged(self):
        libc, renameat2 = fake_libc("renameat2", return_value=0)
        with patch.object(sys, "platform", "linux"), patch.object(ctypes, "CDLL", return_value=libc):
            voice_pack_setup.publish_directory("/tmp/src-dir", "/tmp/dst-dir")
        self.assertEqual(renameat2.argtypes, [ctypes.c_int, ctypes.c_char_p, ctypes.c_int, ctypes.c_char_p, ctypes.c_uint])
        self.assertEqual(renameat2.restype, ctypes.c_int)
        renameat2.assert_called_once_with(-100, b"/tmp/src-dir", -100, b"/tmp/dst-dir", 1)

        with patch.object(sys, "platform", "freebsd14"):
            with self.assertRaises(OSError) as raised:
                voice_pack_setup.publish_directory("/tmp/src-dir", "/tmp/dst-dir")
        self.assertEqual(raised.exception.errno, errno.ENOSYS)

    def test_lock_json_preserves_linux_data_paths_key(self):
        lock = voice_worker.voice_pack_lock()
        self.assertIn("linux_data_paths", lock)
        self.assertEqual(len(lock["linux_data_paths"]), 253)


class KokoroMacLockFileChecks(unittest.TestCase):
    def parse_lock(self, path):
        entries = {}
        for raw in path.read_text(encoding="utf-8").splitlines():
            line = raw.strip()
            if not line or line.startswith("#"):
                continue
            parts = line.split()
            spec = parts[0]
            hashes = parts[1:]
            self.assertTrue(hashes, f"missing hashes for {spec}")
            for item in hashes:
                self.assertRegex(item, r"^--hash=sha256:[0-9a-f]{64}$")
            entries[spec] = [item.split(":", 1)[1] for item in hashes]
        return entries

    def test_mac_lock_matches_linux_pins_with_unique_sha256_hashes(self):
        linux_lock = self.parse_lock(REPO / "tools" / "kokoro-runtime.lock")
        mac_lock = self.parse_lock(REPO / "tools" / "kokoro-runtime-mac.lock")
        self.assertEqual(list(mac_lock.keys()), list(linux_lock.keys()))
        self.assertEqual(list(mac_lock.keys()), ["sherpa-onnx==1.13.8", "sherpa-onnx-core==1.13.8", "numpy==2.4.2"])
        self.assertEqual(len(mac_lock["sherpa-onnx==1.13.8"]), 3)
        self.assertEqual(len(mac_lock["sherpa-onnx-core==1.13.8"]), 3)
        self.assertEqual(len(mac_lock["numpy==2.4.2"]), 4)
        for spec in mac_lock:
            self.assertEqual(len(mac_lock[spec]), len(set(mac_lock[spec])))
            self.assertTrue(set(mac_lock[spec]).isdisjoint(set(linux_lock[spec])))


if __name__ == "__main__":
    unittest.main()
