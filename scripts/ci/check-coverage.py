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


def canon_filename(path):
    """Map coverlet's per-project filename styles to one key.

    Parallel test modules emit the same source file in different styles:
    project-relative (Autonogrammer.Harness.Rpc/OmpRpcClient.cs), repo-relative
    (src/...), or absolute with the leading slash stripped
    (home/runner/work/example/example/src/...). Without canonicalization the same
    line counts once per style and the union deflates toward zero.
    """
    normalized = path.replace("\\", "/").lstrip("/")
    for marker in ("/src/", "/tests/"):
        index = normalized.find(marker)
        if index >= 0:
            return normalized[index + len(marker):]
    for prefix in ("src/", "tests/"):
        if normalized.startswith(prefix):
            return normalized[len(prefix):]
    return normalized

def load_levels(paths):
    """Merge per-project Cobertura reports into per-assembly line coverage.

    Lines covered in any report count as covered. Filenames are canonicalized
    (see canon_filename); the same source file arrives in several styles
    (project-relative, repo-relative, absolute, bare, or relative to the
    project directory), so within one package a path merges into the unique
    known path it suffix-matches. An ambiguous path keeps its own key rather
    than merging wrongly.
    """
    parsed = []
    groups = {}
    for path in paths:
        root = ET.parse(path).getroot()
        parsed.append(root)
        for package in root.iter("package"):
            name = package.get("name", "")
            for cls in package.iter("class"):
                filename = canon_filename(cls.get("filename", ""))
                base = filename.rsplit("/", 1)[-1]
                groups.setdefault((name, base), set()).add(filename)

    def resolve(name, filename):
        candidates = groups.get((name, filename.rsplit("/", 1)[-1]), set())
        if len(candidates) <= 1 or filename not in candidates:
            return filename
        maximal = [c for c in candidates
                   if not any(o != c and o.endswith("/" + c) for o in candidates)]
        if len(maximal) == 1:
            target = maximal[0]
            if filename == target or target.endswith("/" + filename):
                return target
        return filename

    hits = {}
    for root in parsed:
        for package in root.iter("package"):
            name = package.get("name", "")
            for cls in package.iter("class"):
                filename = resolve(name, canon_filename(cls.get("filename", "")))
                for line in cls.iter("line"):
                    key = (name, filename, line.get("number", ""))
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
