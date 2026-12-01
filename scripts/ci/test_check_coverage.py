"""Unit tests for scripts/ci/check-coverage.py. Run: python3 -m unittest scripts.ci.test_check_coverage."""

import importlib.util
from contextlib import redirect_stderr, redirect_stdout
import io
import pathlib
import tempfile
import unittest
from pathlib import Path

spec = importlib.util.spec_from_file_location("check_coverage", pathlib.Path(__file__).with_name("check-coverage.py"))
check_coverage = importlib.util.module_from_spec(spec)
spec.loader.exec_module(check_coverage)

COVERAGE = """<?xml version="1.0" ?>
<coverage line-rate="0.8">
  <packages>
    <package name="Autonogrammer.Harness.Rpc">
      <classes>
        <class name="A" filename="A.cs">
          <lines>
            <line number="1" hits="1"/>
            <line number="2" hits="0"/>
          </lines>
        </class>
      </classes>
    </package>
  </packages>
</coverage>
"""


class CheckCoverageTests(unittest.TestCase):
    def run_gate(self, coverage, floors):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            coverage_path = root / "cov.xml"
            coverage_path.write_text(coverage, encoding="utf-8")
            floors_path = root / "floors.txt"
            floors_path.write_text(floors, encoding="utf-8")
            out = io.StringIO()
            err = io.StringIO()
            with redirect_stdout(out), redirect_stderr(err):
                code = check_coverage.main(
                    ["--cobertura", str(coverage_path), "--floors", str(floors_path), "--report"]
                )
            return code, out.getvalue(), err.getvalue()

    def test_met_floor_passes_and_reports(self):
        code, out, _ = self.run_gate(COVERAGE, "Autonogrammer.Harness.Rpc 50\n")

        self.assertEqual(code, 0)
        self.assertIn("Autonogrammer.Harness.Rpc", out)

    def test_lines_covered_in_any_file_count_as_covered(self):
        other = COVERAGE.replace('hits="1"', 'hits="0"', 1)
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            first = root / "a.xml"
            first.write_text(COVERAGE, encoding="utf-8")
            second = root / "b.xml"
            second.write_text(other, encoding="utf-8")
            floors = root / "floors.txt"
            floors.write_text("Autonogrammer.Harness.Rpc 50\n", encoding="utf-8")
            out = io.StringIO()
            with redirect_stdout(out):
                code = check_coverage.main(
                    ["--cobertura", str(first), "--cobertura", str(second), "--floors", str(floors), "--report"]
                )
            self.assertEqual(code, 0)
            self.assertIn("Autonogrammer.Harness.Rpc", out.getvalue())

    def test_breach_fails_with_the_assembly_name(self):
        code, _, err = self.run_gate(COVERAGE, "Autonogrammer.Harness.Rpc 51\n")

        self.assertEqual(code, 1)
        self.assertIn("Autonogrammer.Harness.Rpc", err)

    def test_missing_assembly_fails(self):
        code, _, err = self.run_gate(COVERAGE, "Autonogrammer.Missing 10\n")

        self.assertEqual(code, 1)
        self.assertIn("missing from the coverage report", err)

    def test_missing_file_is_an_error(self):
        with redirect_stderr(io.StringIO()):
            code = check_coverage.main(["--cobertura", "nope.xml", "--floors", "nope.txt"])

        self.assertEqual(code, 2)


if __name__ == "__main__":
    unittest.main()
