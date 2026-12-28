"""List facts in FACTS.md that are due for a check.

Usage: python -I scripts/check_facts.py [--today YYYY-MM-DD] [--strict]

Every table row that ends in two dates (checked, check again) counts as a fact.
With --strict the exit code is 1 if something is overdue.
"""

import argparse
import datetime
import pathlib
import re
import sys

ROW = re.compile(r"^\|(?P<fact>.+?)\|.*\|\s*(?P<checked>\d{4}-\d\d-\d\d)\s*\|\s*(?P<due>\d{4}-\d\d-\d\d)\s*\|\s*$")


def read_facts(text):
    """Return (line number, fact, checked, due). Raise ValueError for rows without valid dates."""
    facts = []
    for number, line in enumerate(text.splitlines(), 1):
        if not line.startswith("|") or line.startswith(("|---", "| Fact ")):
            continue
        match = ROW.match(line)
        if not match:
            raise ValueError(f"FACTS.md:{number}: the row must end with two dates")
        checked = datetime.date.fromisoformat(match["checked"])
        due = datetime.date.fromisoformat(match["due"])
        if due <= checked:
            raise ValueError(f"FACTS.md:{number}: 'check again' must be after 'checked'")
        facts.append((number, match["fact"].strip(), checked, due))
    if not facts:
        raise ValueError("FACTS.md: no facts found")
    return facts


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--today", type=datetime.date.fromisoformat, default=datetime.date.today())
    parser.add_argument("--strict", action="store_true")
    args = parser.parse_args()

    path = pathlib.Path(__file__).resolve().parent.parent / "FACTS.md"
    try:
        facts = read_facts(path.read_text(encoding="utf-8"))
    except ValueError as error:
        print(error)
        return 2

    overdue = [fact for fact in facts if fact[3] <= args.today]
    for number, fact, checked, due in sorted(overdue, key=lambda f: f[3]):
        print(f"FACTS.md:{number}: due {due}, last checked {checked}: {fact[:90]}")
    print(f"{len(facts)} facts, {len(overdue)} due for a check")
    return 1 if overdue and args.strict else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
