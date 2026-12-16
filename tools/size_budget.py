"""Measure the logical size of an unpacked installation, including required content."""
import argparse
import os
from pathlib import Path
import stat

LIMIT = 10_000_000_000  # decimal bytes, Q200


def installed_size(paths):
    roots = []
    for path in map(Path, paths):
        if path.is_symlink():
            raise ValueError(f"Provide the actual install path instead of {path}")
        root = path.resolve(strict=True)
        if any(other == root or other in root.parents or root in other.parents
               for other in roots):
            raise ValueError("Installation inputs must not overlap")
        roots.append(root)
    if not roots:
        raise ValueError("Provide at least one installed path")

    def count(path):
        info = path.lstat()
        if stat.S_ISREG(info.st_mode):
            return info.st_size
        if stat.S_ISDIR(info.st_mode):
            return sum(count(entry) for entry in path.iterdir())
        if stat.S_ISLNK(info.st_mode):
            target = path.resolve(strict=True)
            if os.path.isabs(os.readlink(path)) or not any(
                    root == target or root in target.parents for root in roots):
                raise ValueError(f"Non-portable or external symlink at {path}")
            return info.st_size
        raise ValueError(f"Unsupported file type at {path}")

    return sum(count(root) for root in roots)


def within_limit(size):
    return 0 < size <= LIMIT


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("installed_paths", type=Path, nargs="+")
    args = parser.parse_args()
    try:
        total = installed_size(args.installed_paths)
    except (ValueError, OSError, RuntimeError) as error:
        parser.error(str(error))
    passed = within_limit(total)
    print(f"{'PASS' if passed else 'FAIL'}  {total:,} / {LIMIT:,} bytes")
    return 0 if passed else 1


if __name__ == "__main__":
    raise SystemExit(main())
