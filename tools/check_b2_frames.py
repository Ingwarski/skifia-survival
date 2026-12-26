"""Summarize a B2 Metal trace, counting windows by maximum on-glass interval."""
import argparse
from datetime import datetime
import json
import math
from pathlib import Path
import re
import sys

if __package__:
    from .check_island import unique_object
else:
    from check_island import unique_object


def require(condition, message):
    if not condition:
        raise ValueError(message)


def epoch(value):
    stamp = datetime.fromisoformat(value.replace("Z", "+00:00"))
    require(stamp.tzinfo is not None, "Missing time zone")
    return stamp.timestamp()


def number(value):
    require(type(value) in (int, float) and math.isfinite(value) and value >= 0, "Invalid metric")
    return value


def records(path):
    # metalperftrace writes consecutive, multiline JSON objects.
    source = path.read_text(encoding="utf-8").strip()
    decoder = json.JSONDecoder(object_pairs_hook=unique_object)
    offset = 0
    while offset < len(source):
        item, offset = decoder.raw_decode(source, offset)
        require(isinstance(item, dict), "Expected JSON object")
        yield item
        while offset < len(source) and source[offset].isspace():
            offset += 1


def actions(path, launch):
    labels, captures, starts, spans, events = [], [], [], [], []
    previous = pending = measuring = captured = None
    for entry in records(path):
        stamp = epoch(entry["utc"])
        t = number(entry.get("epoch", stamp))
        require(abs(t - stamp) <= .01 and t >= launch and (previous is None or t >= previous),
                "Inconsistent action clock")
        event = entry["event"]
        require(isinstance(event, str) and event, "Invalid event")
        events.append((t, event))
        # A fresh control helper is plausible after a gap, never certain.
        if previous is not None and t - previous > 2 and event.startswith(("start ", "enter crouch")):
            starts.append(t)
        previous = t
        if event.startswith(("start shot:", "start inspect:")):
            require(pending is None and event.split(":", 1)[1], "Invalid or overlapping captures")
            pending = t, event.split(":", 1)[1]
        elif event.startswith("shot "):
            require(pending and pending[1] == event[5:] and t > pending[0], "Unmatched capture")
            captures.append((pending[0], t))  # done shot: includes a later sleep
            captured = pending[1]
            pending = None
        elif event.startswith(("done shot:", "done inspect:")):
            require(captured == event.split(":", 1)[1], "Missing capture timestamps")
            captured = None
        elif event.startswith("done label:"):
            require(not labels or t > labels[-1], "Invalid label order")
            labels.append(t)
            if event == "done label:measure":
                require(measuring is None, "Nested measurement")
                measuring = t
            elif event == "done label:endmeasure":
                require(measuring is not None, "Unmatched endmeasure")
                spans.append((measuring, t))
                measuring = None
    require(pending is None and measuring is None and len(labels) >= 2, "Incomplete action log")
    return labels, captures, starts, spans, events


def windows(path, pid, lo, hi, captures, starts):
    previous = None
    for record in records(path):
        require(type(record["PID"]) is int and record["PID"] == pid, "Mismatched Metal PID")
        for layer in record["Layers"]:
            stats = layer["Performance Stats"]
            a, b = epoch(stats["Start Date"]), epoch(stats["End Date"])
            # Allow for millisecond rounding of adjacent trace timestamps.
            require(b > a and abs(b - a - number(stats["Total Duration (sec)"])) <= .003,
                    "Inconsistent Metal duration")
            if a >= hi or b <= lo:
                continue
            require((a <= lo if previous is None else abs(a - previous) <= .003),
                    "Missing, overlapping or unordered Metal windows")
            previous = b
            fg = stats["Frame-On-Glass Interval Stats"]
            n, ms, peak = fg["Count"], number(fg["Total (ms)"]), number(fg["Max (ms)"])
            require(type(n) is int and n > 0 and peak > 0 and peak <= ms <= n * peak + .001,
                    "Invalid on-glass metrics")
            presented = stats["Presented Frame Stats"]
            yield dict(start=a, end=b, start_utc=stats["Start Date"], end_utc=stats["End Date"],
                       intervals=n, ms=ms, max_ms=peak,
                       gpu_max_ms=number(presented["On-GPU Walltime Stats"]["Max (ms)"]),
                       drawable_wait_max_ms=number(presented["Next Drawable Wait Walltime Stats"]["Max (ms)"]),
                       capture=any(x < b and y > a for x, y in captures),
                       inferred_helper_start=any(a <= t < b for t in starts))
    require(previous is not None and previous >= hi, "Trace ends before last label")


def summary(rows):
    n = sum(w["intervals"] for w in rows)
    ms = sum(w["ms"] for w in rows)
    return dict(windows=len(rows), intervals=n, on_glass_s=round(ms / 1000, 4),
                fps=round(1000 * n / ms, 3) if rows else None,
                longest_ms=max((w["max_ms"] for w in rows), default=None),
                windows_ge_32_5_ms=sum(w["max_ms"] >= 32.5 for w in rows),
                windows_ge_49_5_ms=sum(w["max_ms"] >= 49.5 for w in rows))


def check(prefix, revision=None, require_measure=False):
    def path(suffix):
        return prefix.parent / (prefix.name + "." + suffix)

    start, = records(path("appstart"))
    pid = start["pid"]
    require(type(pid) is int and pid > 0, "Invalid launch PID")
    inputs = prefix.parent / "inputs.json"
    if inputs.exists():
        manifest, = records(inputs)
        expected, = [x["revision"] for x in manifest["agents"] if x["engine"] == "unity"]
        require(revision is None or revision == expected, "Unexpected Unity manifest revision")
        revision = expected
    require(revision and re.fullmatch("[a-f0-9]{40}", revision) and start["revision"] == revision,
            "Supply a matching full Unity revision via inputs.json or --revision")
    labels, captures, starts, spans, events = actions(path("actions"), epoch(start["utc"]))
    if path("finish").exists():
        finish, = records(path("finish"))
        require(type(finish["pid"]) is int and finish["pid"] == pid and epoch(finish["utc"]) >= labels[-1],
                "Mismatched process finish")
    require(spans or not require_measure, "Missing measurement")
    lo, hi = labels[0], labels[-1]
    trace = list(windows(path("metal"), pid, lo, hi, captures, starts))

    def period(begin, end):
        full = [w for w in trace if begin <= w["start"] and w["end"] <= end]
        require(full, "No complete Metal window")
        return full, dict(first_window_utc=full[0]["start_utc"], last_window_utc=full[-1]["end_utc"],
                          including_edges_ms=max(w["max_ms"] for w in trace if w["start"] < end and w["end"] > begin),
                          **summary(full))

    full, overall = period(lo, hi)
    measurements = []
    for begin, end in spans:
        require(not any(a < end and b > begin for a, b in captures), "Capture during measurement")
        timed, result = period(begin, end)
        result["inferred_helper_windows"] = sum(w["inferred_helper_start"] for w in timed)
        measurements.append(result)
    gaps = [dict(**w, events=[e for t, e in events if w["start"] <= t < w["end"]])
            for w in full if w["max_ms"] >= 49.5]
    return dict(revision=revision, pid=pid, all=overall, measurements=measurements, gaps=gaps,
                capture=summary([w for w in full if w["capture"]]),
                without_capture=summary([w for w in full if not w["capture"]]),
                inferred_helper_start=summary([w for w in full if w["inferred_helper_start"]]),
                neither=summary([w for w in full if not w["capture"] and not w["inferred_helper_start"]]))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("prefix", type=Path, help="Launch path without .appstart, .actions or .metal suffix")
    parser.add_argument("--revision", help="Expected full build SHA (defaults to adjacent inputs.json)")
    parser.add_argument("--require-measure", action="store_true", help="Require a capture-free measure/endmeasure pair")
    args = parser.parse_args()
    try:
        print(json.dumps(check(args.prefix, args.revision, args.require_measure), allow_nan=False))
    except (OSError, ValueError, TypeError, KeyError, AttributeError, OverflowError) as exc:
        print(f"Invalid B2 evidence. {exc}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
