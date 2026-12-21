#!/usr/bin/env python3
"""Fills a DISPOSABLE clone with the synthetic list of specs/dashboard/run-review.md.

69 runs (66 blocked, 3 ready, 17 run IDs that appear twice) and 13 unreadable files, copied from
the evidence that `demo` and `evaluate` saved in that clone. It moves that evidence to artifacts/base.

    python3 scripts/navigation-cases.py /path/to/clone
"""
import copy
import datetime
import json
import pathlib
import shutil
import sys

if len(sys.argv) != 2:
    sys.exit(__doc__)
root = pathlib.Path(sys.argv[1]).resolve()
if root == pathlib.Path(__file__).resolve().parents[1]:
    sys.exit("Use a disposable clone, not the checkout that you work in.")
runs, base = root / "artifacts/runs", root / "artifacts/base"


def kind_of(path, evidence):
    if evidence["source"] == "imported":
        return "imported"
    if "missing" in path.name:
        return "missing"
    return "fault" if "fault" in (evidence["subject"]["variant"] or "") else "ready"


if not base.exists():
    base.mkdir()
    for path in runs.glob("*/evidence*.json"):
        path.rename(base / f"{kind_of(path, json.loads(path.read_text()))}.json")
missing = [kind for kind in ("ready", "fault", "missing", "imported") if not (base / f"{kind}.json").exists()]
if missing:
    sys.exit(f"Run demo and evaluate in the clone first. Not found: {', '.join(missing)}.")
examples = {path.stem: json.loads(path.read_text()) for path in base.glob("*.json")}
for folder in runs.glob("s-*"):
    shutil.rmtree(folder)

newest = datetime.datetime(2026, 12, 21, 14, 32, 7)
shared_id = "20261221T125807Z-0c1d2e3f"
for number in range(69):
    # From row 9 on, every third run repeats the ID and time of the one before, with the other mapping.
    repeats = 8 <= number <= 56 and number % 3 == 2
    moment = number - 1 if repeats else number
    kind = "fault"
    if number in (2, 3, 5, 24, 54) or (7 <= number <= 55 and number % 3 == 1):
        kind = "ready"
    elif number == 1 or repeats:
        kind = "missing"
    elif number == 4:
        kind = "imported"

    evidence = copy.deepcopy(examples[kind])
    at = newest - datetime.timedelta(minutes=94 if number == 1 else 47 * moment)
    evidence["runId"] = shared_id if number in (1, 2) else f"{at:%Y%m%dT%H%M%SZ}-{(moment * 2654435761) % 2**32:08x}"
    evidence["createdAtUtc"] = f"{at:%Y-%m-%dT%H:%M:%S}+00:00"
    # Three ready runs stay ready. The others without a failure become stale, except the first missing link and the import.
    if number in (0, 3, 5) or (number > 5 and kind != "fault" and number not in (24, 54)):
        evidence["subject"]["treeSha256"] = "0" * 64
    if number == 5:
        evidence["inputs"]["trxSha256"] = "1" * 64

    folder = runs / f"s-{number:02}"
    folder.mkdir(parents=True)
    (folder / "evidence.json").write_text(json.dumps(evidence, indent=2))

for number in range(1, 14):
    folder = runs / f"s-old-{number:02}"
    folder.mkdir()
    (folder / "evidence.json").write_text('{"schemaVersion": 1}')
print("69 runs and 13 unreadable files.")
