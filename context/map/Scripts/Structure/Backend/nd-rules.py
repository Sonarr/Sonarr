"""NDepend's own cycle rules for the active areas, from the issues export (ndepend/run-ndepend.ps1 issues).

  ND1400 "Avoid namespaces mutually dependent": issues per (lower namespace -> higher namespace) pair,
         aggregated to areas like the territory map; inside one area the namespaces are kept.
  ND1401 "Avoid namespaces dependency cycles": every cycle with its size.

Usage: python -I nd-rules.py <IssueCheck.json> [--areas "Core/A,Core/B"]
"""
import json
import os
import re
import sys
from collections import Counter

sys.dont_write_bytecode = True  # no __pycache__ in the scripts folder
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))  # python -I drops the script directory
from cycleslib import parse_areas  # noqa: E402

d = json.load(open(sys.argv[1], encoding="utf-8-sig"))
ACTIVE = parse_areas(sys.argv)


def ns_area(ns):
    p = ns.split(".")
    if p[:2] in (["NzbDrone", "Core"], ["NzbDrone", "Common"]):
        return f"{p[1]}/" + (p[2] if len(p) > 2 else "(root)")
    return ns


pairs = Counter()
for i in d["issues"]:
    if i["ruleId"] != "ND1400":
        continue
    m = re.search(r"parent \*namespace ([\w.]+)\* is at lower level than the \*namespace ([\w.]+)\*", i["explanation"])
    if not m:
        continue
    lo, hi = m.groups()
    a, b = ns_area(lo), ns_area(hi)
    if a in ACTIVE or b in ACTIVE:
        pairs[(lo, hi) if a == b else (a, b)] += 1
print(f"ND1400 issues touching {', '.join(ACTIVE)}: {sum(pairs.values())}")
for (lo, hi), n in pairs.most_common():
    print(f"  {n:4d}  {lo.replace('NzbDrone.Core.', '')}  (lower) uses  {hi.replace('NzbDrone.Core.', '')}")

print("\nND1401 cycles:")
for i in d["issues"]:
    if i["ruleId"] == "ND1401":
        m = re.search(r"The \*(\d+) namespaces (.*?)(?: and (\d+) other namespaces)?\* form", i["explanation"])
        size = int(m.group(1)) + int(m.group(3) or 0) if m else "?"
        print(f"  {size:>4}  {i['assembly']:15s} {i['codeElement']}")
