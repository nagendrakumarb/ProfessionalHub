"""Exercise the Creator bridge with isolated packaged and stale Python modules."""

import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

BRIDGE = Path(__file__).resolve().parents[3] / "Apps" / "Creator" / "docintel_bridge.py"


class BridgeRuntimeTests(unittest.TestCase):
    def run_case(self, protocol, preload=False):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            packaged = root / "packaged"
            package = packaged / "docintel"
            package.mkdir(parents=True)
            (package / "__init__.py").write_text("", encoding="utf-8")
            (package / "csnakes_adapter.py").write_text(
                f"PDF_RAW_DIAGNOSTIC_PROTOCOL = {protocol}\n", encoding="utf-8"
            )
            (package / "source_units.py").write_text(
                "PDF_RAW_DIAGNOSTIC_PROTOCOL = 1\n", encoding="utf-8"
            )
            stale = root / "stale" / "docintel"
            stale.mkdir(parents=True)
            (stale / "__init__.py").write_text("", encoding="utf-8")
            script = (
                "import sys, runpy; "
                + (f"sys.path.insert(0, {str(stale.parent)!r}); import docintel; " if preload else "")
                + f"bridge = runpy.run_path({str(BRIDGE)!r}); "
                + f"bridge['configure_package_root']({str(packaged)!r})"
            )
            return subprocess.run(
                [sys.executable, "-I", "-c", script], capture_output=True, text=True, check=False
            )

    def test_matching_package(self):
        result = self.run_case(1)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_old_protocol_is_rejected(self):
        result = self.run_case(0)
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("Outdated Creator Python module", result.stderr)

    def test_preloaded_external_package_is_rejected(self):
        result = self.run_case(1, preload=True)
        self.assertNotEqual(result.returncode, 0)
        self.assertIn("loaded from", result.stderr)


if __name__ == "__main__":
    unittest.main()
