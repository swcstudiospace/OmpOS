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


    def test_mixed_filename_styles_merge(self):
        absolute = COVERAGE.replace(
            'filename="A.cs"', 'filename="home/runner/work/example/example/src/A/A.cs"')
        bare = COVERAGE.replace('filename="A.cs"', 'filename="A.cs"')
        bare = bare.replace('number="1" hits="1"', 'number="1" hits="0"')
        bare = bare.replace('number="2" hits="0"', 'number="2" hits="1"')
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            paths = []
            for name, text in (("a.xml", absolute), ("b.xml", bare)):
                path = root / name
                path.write_text(text, encoding="utf-8")
                paths.append(str(path))
            floors = root / "floors.txt"
            floors.write_text("Autonogrammer.Harness.Rpc 100\n", encoding="utf-8")
            args = ["--floors", str(floors), "--report"]
            for path in paths:
                args = ["--cobertura", path] + args
            out = io.StringIO()
            with redirect_stdout(out):
                code = check_coverage.main(args)
            # Line 1 is hit only in the absolute style, line 2 only in the
            # bare style: the union is 100% only when styles merge.
            self.assertEqual(code, 0)
            self.assertIn("100.0%", out.getvalue())


if __name__ == "__main__":
    unittest.main()
