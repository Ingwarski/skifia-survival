"""Lightweight integrity checks for the versioned design baseline."""
from collections import Counter
from pathlib import Path
import re
import subprocess
import sys
from urllib.parse import unquote, urlsplit

from size_budget import LIMIT

root = Path(__file__).resolve().parents[1]
failures = []


def require(condition, message):
    if not condition:
        failures.append(message)


def read(path):
    return (root / path).read_text(encoding="utf-8")


def check_links():
    tracked = subprocess.check_output(["git", "ls-files", "-z"], cwd=root)
    names = {name for name in tracked.decode().split("\0") if name}
    markdown = sorted(name for name in names if name.endswith(".md"))
    for name in markdown:
        for link in re.findall(r"\]\(([^)]+)\)", read(name)):
            url = urlsplit(link)
            if url.scheme in ("https", "http") or not url.path:
                continue
            target = (root / name).parent / unquote(url.path)
            try:
                relative = target.resolve().relative_to(root).as_posix()
            except ValueError:
                failures.append(f"{name} links outside the repository")
                continue
            require(relative in names and target.is_file(), f"{name} broken link {link}")
    print(f"Checked local links in {len(markdown)} tracked Markdown files")


def check_register():
    rows = []
    for path in sorted((root / "docs/decisions").glob("[0-9]*.md")):
        for line in read(path).splitlines():
            if line.startswith("| Q"):
                match = re.fullmatch(r"\| Q(\d{3}) \| ([^|]+) \|", line)
                if match and match.group(2).strip():
                    rows.append(int(match.group(1)))
                else:
                    failures.append(f"Malformed row in {path.name} at {line[:8]}")
    expected = list(range(1, 205))
    require(rows == expected, "Decision IDs must run from Q001 to Q204 once in order")
    print(f"Read {len(rows)} decision rows")


def check_editions():
    product = root / "docs/product"
    english = read(product / "PRODUCT_IDEA_AND_GAME_VISION.md")
    ukrainian = read(product / "VISION_UK.md")
    require(LIMIT == 10_000_000_000, "Reconcile the installation cap with Q200")
    for name, source, unit in [("English", english, "GB"), ("Ukrainian", ukrainian, "ГБ")]:
        require(source.startswith("# Скіфія\n"), f"{name} title changed")
        require(f"≤ 10 {unit}" in source, f"{name} installation cap missing")
        frames = re.findall(r"^\| [^|]+ \| (\d+) \| (\d+) \|$", source, re.M)
        require(frames == [("60", "50"), ("60", "45"), ("50", "40"), ("45", "30")],
                f"{name} scene budgets differ from Q200")
    # Compare numeric commitments across languages despite decimal punctuation.
    def numbers(text):
        body = text.split("###", 1)[-1]
        return Counter(v.replace(",", ".") for v in re.findall(r"\d+(?:[.,]\d+)?", body))
    require(numbers(english) == numbers(ukrainian), "Check numeric parity in the two editions")


if __name__ == "__main__":
    check_links()
    check_register()
    check_editions()
    if failures:
        sys.exit("\n".join(failures))
    print("Specification checks passed. No engine or gameplay exercised.")
