#!/usr/bin/env python3
"""Fail when a listed assembly's line coverage falls below its floor.

Usage: check-coverage.py --cobertura FILE --floors FILE [--report]

The floors file holds "<AssemblyName> <floor-percent>" per line; "#" starts a
comment. The coverage file is a Cobertura XML document (coverlet or
dotnet-coverage). With --report the per-assembly levels print to stdout.
Exit 0 when every listed assembly meets its floor, 1 on a breach or when a
listed assembly is missing from the report, 2 on a missing file.
"""

import argparse
import sys
import xml.etree.ElementTree as ET


def load_floors(path):
    floors = {}
    with open(path, encoding="utf-8") as handle:
        for lineno, raw in enumerate(handle, start=1):
            line = raw.split("#", 1)[0].strip()
            if not line:
                continue
            name, _, floor = line.partition(" ")
            try:
                floors[name.strip()] = float(floor)
            except ValueError:
                raise ValueError(f"{path}:{lineno}: bad floor {floor!r}")
    return floors


def load_levels(paths):
    hits = {}
    for path in paths:
        root = ET.parse(path).getroot()
        for package in root.iter("package"):
            for cls in package.iter("class"):
                filename = cls.get("filename", "")
                for line in cls.iter("line"):
                    key = (package.get("name", ""), filename, line.get("number", ""))
                    if int(line.get("hits", "0")) > 0:
                        hits[key] = True
                    else:
                        hits.setdefault(key, False)
    totals = {}
    covered = {}
    for (name, _, _), hit in hits.items():
        totals[name] = totals.get(name, 0) + 1
        if hit:
            covered[name] = covered.get(name, 0) + 1
    return {name: 100.0 * covered.get(name, 0) / total for name, total in totals.items() if total}


def main(argv=None):
    parser = argparse.ArgumentParser(description="Enforce per-assembly coverage floors.")
    parser.add_argument("--cobertura", required=True, action="append", help="Cobertura XML report; repeat for each test project. Lines covered in any file count as covered.")
    parser.add_argument("--floors", required=True)
    parser.add_argument("--report", action="store_true")
    args = parser.parse_args(argv)

    try:
        floors = load_floors(args.floors)
    except (OSError, ValueError) as error:
        print(f"check-coverage: {error}", file=sys.stderr)
        return 2
    try:
        levels = load_levels(args.cobertura)
    except (OSError, ET.ParseError) as error:
        print(f"check-coverage: cannot read {','.join(args.cobertura)}: {error}", file=sys.stderr)
        return 2

    failures = []
    for name in sorted(floors):
        actual = levels.get(name)
        if actual is None:
            failures.append(f"{name}: missing from the coverage report")
        elif actual < floors[name]:
            failures.append(f"{name}: {actual:.1f}% below floor {floors[name]:.0f}%")
        if args.report:
            print(f"{actual if actual is not None else float('nan'):5.1f}%  {name} (floor {floors[name]:.0f}%)")

    for failure in failures:
        print(f"check-coverage: {failure}", file=sys.stderr)
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
