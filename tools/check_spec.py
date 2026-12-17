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


def check_scene_budgets(name, source):
    frames = re.findall(r"^\| [^|]+ \| (\d+) \| (\d+) \|$", source, re.M)
    require(frames == [("60", "50"), ("60", "45"), ("50", "40"), ("45", "30")],
            f"{name} scene budgets differ from Q200")


def numbers(text):
    """Compare numeric commitments across languages despite decimal punctuation."""
    return Counter(v.replace(",", ".") for v in re.findall(r"\d+(?:[.,]\d+)?", text))


def check_editions():
    product = root / "docs/product"
    english = read(product / "PRODUCT_IDEA_AND_GAME_VISION.md")
    ukrainian = read(product / "VISION_UK.md")
    require(LIMIT == 10_000_000_000, "Reconcile the installation cap with Q200")
    for name, source, unit in [("English", english, "GB"), ("Ukrainian", ukrainian, "ГБ")]:
        require(source.startswith("# Скіфія\n"), f"{name} title changed")
        require(f"≤ 10 {unit}" in source, f"{name} installation cap missing")
        check_scene_budgets(name, source)
    require(numbers(english.split("###", 1)[-1]) == numbers(ukrainian.split("###", 1)[-1]),
            "Check numeric parity in the two editions")


def check_game_design():
    """Compare chapter-level commitments. Translation quality needs editorial review."""
    folder = root / "docs/game-design"
    pattern = r'^<a id="gdd-(\d{2})"></a>\n\n## \1 · (.+)$'
    editions = []
    for name, other, test, proposal in [
        ("GDD.md", "GDD_UK.md", "Native check", "Proposal"),
        ("GDD_UK.md", "GDD.md", "Перевірка на Mac", "Пропозиція"),
    ]:
        source = read(folder / name)
        index, *pieces = re.split(pattern, source, flags=re.M)
        require(pieces[::3] == [f"{n:02}" for n in range(1, 17)],
                f"{name} chapter numbering or anchors changed")
        require('<a id="contents"></a>' in index, f"{name} has no contents anchor")
        chapters = {}
        for number, title, body in zip(pieces[::3], pieces[1::3], pieces[2::3]):
            label = f"{name} chapter {number}"
            require(f"[{number} · {title}](#gdd-{number})" in index,
                    f"{label} missing from contents")
            require(f"]({other}#gdd-{number})" in body and "](#contents)" in body,
                    f"{label} missing navigation")
            require(body.count(f"**{test}.**") == 1, f"{label} needs a native check")
            refs = re.findall(r"^\*Q[^\n]+\*$", body, re.M)
            require(len(refs) == 1, f"{label} needs decision references")
            chapters[number] = {
                "references": refs,
                "headings": body.count("\n### "),
                "table columns": [row.count("|") for row in body.splitlines() if row.startswith("|")],
                "proposals": body.count(f"**{proposal}.**"),
                "numbers": [v.replace(",", ".") for v in re.findall(r"\d+(?:[.,]\d+)?", body)],
            }
        editions.append(chapters)
    english, ukrainian = editions
    for number in sorted(english.keys() & ukrainian.keys()):
        for key in english[number]:
            require(english[number][key] == ukrainian[number][key],
                    f"GDD chapter {number} needs review for {key}")
    print(f"Compared {len(english)} game design chapters in English and Ukrainian")


def check_engine_protocol():
    folder = root / "docs/testing"
    pattern = r'^<a id="eval-(\d{2})"></a>\n\n## \1 · (.+)$'
    files = ("ENGINE_EVALUATION_PROTOCOL.md", "ENGINE_EVALUATION_PROTOCOL_UK.md")
    editions = []
    for name, other in zip(files, reversed(files)):
        source = read(folder / name)
        check_scene_budgets(name, source)
        index, *pieces = re.split(pattern, source, flags=re.M)
        require(pieces[::3] == [f"{n:02}" for n in range(1, 11)],
                f"{name} section numbering or anchors changed")
        require('<a id="contents"></a>' in index, f"{name} has no contents anchor")
        sections = {}
        for number, title, body in zip(pieces[::3], pieces[1::3], pieces[2::3]):
            label = f"{name} section {number}"
            require(f"[{number} · {title}](#eval-{number})" in index,
                    f"{label} missing from contents")
            require(f"]({other}#eval-{number})" in body and "](#contents)" in body,
                    f"{label} missing navigation")
            links = re.findall(r"\]\(([^)]+)\)", body)
            sections[number] = {
                "numbers": numbers(body),
                "table columns": [row.count("|") for row in body.splitlines() if row.startswith("|")],
                "links": Counter(link.replace(files[1], files[0]).replace("GDD_UK.md", "GDD.md")
                                 for link in links),
                "commands": re.findall(r"^```(?:sh|bash|zsh|shell)\n(.*?)^```$", body, re.M | re.S),
            }
        editions.append(sections)
    english, ukrainian = editions
    for number in sorted(english.keys() & ukrainian.keys()):
        for key in english[number]:
            require(english[number][key] == ukrainian[number][key],
                    f"Engine protocol section {number} needs review for {key}")
    print(f"Compared {len(english)} engine evaluation sections in English and Ukrainian")


if __name__ == "__main__":
    check_links()
    check_register()
    check_editions()
    check_game_design()
    check_engine_protocol()
    if failures:
        sys.exit("\n".join(failures))
    print("Specification checks passed. No engine or gameplay exercised.")
