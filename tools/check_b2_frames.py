"""Summarize a B2 Metal trace, counting windows by maximum on-glass interval."""
import argparse
from datetime import datetime
import json
import math
from pathlib import Path
import re
from statistics import median
import sys

if __package__:
    from . import b2_walk
    from .check_island import unique_object
else:
    import b2_walk
    from check_island import unique_object


REFRESH_60HZ_MS = 1000 / 60
SLOW_WINDOW_MS = 32.5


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
            skipped = stats.get("Skipped Frame Stats", {}).get("Frame Count")
            require(skipped is None or (type(skipped) is int and skipped >= 0),
                    "Invalid skipped frame count")
            late = stats.get("On-Glass Present Lateness Stats", {}).get("Max (ms)")
            yield dict(start=a, end=b, start_utc=stats["Start Date"], end_utc=stats["End Date"],
                       intervals=n, ms=ms, max_ms=peak,
                       skipped_frames=skipped,
                       on_glass_lateness_max_ms=number(late) if late is not None else None,
                       gpu_max_ms=number(presented["On-GPU Walltime Stats"]["Max (ms)"]),
                       drawable_wait_max_ms=number(presented["Next Drawable Wait Walltime Stats"]["Max (ms)"]),
                       capture=any(x < b and y > a for x, y in captures),
                       inferred_helper_start=any(a <= t < b for t in starts))
    require(previous is not None and previous >= hi, "Trace ends before last label")


def summary(rows):
    def complete_metric(key, aggregate):
        # Older traces can omit either metric. A partial total or peak would understate the result.
        values = [w.get(key) for w in rows]
        return aggregate(values) if values and None not in values else None

    n = sum(w["intervals"] for w in rows)
    ms = sum(w["ms"] for w in rows)
    # Metal reports separate maxima. They can belong to different frames in the same window.
    waits = [w for w in rows if w["drawable_wait_max_ms"] >= REFRESH_60HZ_MS]
    slow_waits = sum(w["max_ms"] >= SLOW_WINDOW_MS for w in waits)
    return dict(windows=len(rows), intervals=n, on_glass_s=round(ms / 1000, 4),
                fps=round(1000 * n / ms, 3) if rows else None,
                longest_ms=max((w["max_ms"] for w in rows), default=None),
                skipped_frames=complete_metric("skipped_frames", sum),
                on_glass_lateness_max_ms=complete_metric("on_glass_lateness_max_ms", max),
                gpu_max_ms=max((w["gpu_max_ms"] for w in rows), default=None),
                drawable_wait_max_ms=max((w["drawable_wait_max_ms"] for w in rows), default=None),
                windows_wait_ge_60hz_refresh=len(waits),
                slow_windows_wait_ge_60hz_refresh=slow_waits,
                ordinary_windows_wait_ge_60hz_refresh=len(waits) - slow_waits,
                windows_ge_32_5_ms=sum(w["max_ms"] >= SLOW_WINDOW_MS for w in rows),
                windows_ge_49_5_ms=sum(w["max_ms"] >= 49.5 for w in rows))


def chest_timing(log, spans, trace):
    """Match the first recorded panel to its aim. Metal reports a whole window."""
    frames = []
    standing_opens = set()
    pending = None
    buffered = 0
    has_cursor_detail = None
    for line in log.read_text(encoding="utf-8").splitlines():
        tag, _, fields = line.partition(" ")
        if tag not in ("UNITY_B_AIM", "UNITY_B_FRAME", "UNITY_B_FRAMES"):
            continue
        parts = fields.split()
        row = dict(part.split("=", 1) for part in parts)
        require(len(row) == len(parts), "Duplicate diagnostic field")
        if tag == "UNITY_B_AIM":
            require(pending is None, "Unmatched aim")
            pending = row
        elif tag == "UNITY_B_FRAMES":
            require(pending is None and int(row["recorded"]) == buffered and int(row["dropped"]) == 0,
                    "Incomplete or dropped F1 records")
            buffered = 0
        else:
            frame = int(row["frame"])
            require(pending is None or pending["frame"] == row["frame"], "Aim and update disagree")
            # .NET's round-trip UTC includes seven fractional digits. Python 3.9 accepts six.
            utc = row["utc"]
            require(re.fullmatch(r"\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d\.\d{7}Z", utc), "Invalid Unity UTC")
            t = epoch(utc[:-2] + "Z")
            require(not frames or (frame > frames[-1][1]["frame"] and t > frames[-1][0]),
                    "Unordered Unity updates")
            panel = row["panel"]
            require(panel in ("open", "close", "none"), "Invalid panel event")
            if pending and pending["home"] == "True":
                require(panel == "open" and pending["piece"] == "Chest", "Aim without chest open")
                if pending["crouched"] == "False":
                    standing_opens.add(frame)
            metrics = {key: number(float(row[key])) for key in
                       ("update_ms", "input_ms", "gui_ms", "cursor_ms", "save_ms")}
            # Baseline builds reported only the enclosing cursor_ms span.
            keys = {"lock_ms", "visible_ms", "lock_writes", "visible_writes"}
            detail = bool(keys.intersection(row))
            require(has_cursor_detail in (None, detail), "Inconsistent cursor diagnostics")
            has_cursor_detail = detail
            if detail:
                require(keys.issubset(row), "Incomplete cursor diagnostics")
                for op in ("lock", "visible"):
                    writes = number(int(row[op + "_writes"]))
                    elapsed = number(float(row[op + "_ms"]))
                    require(writes or not elapsed, "Cursor time without a write")
                    metrics[op + "_writes"] = writes
                    metrics[op + "_ms"] = elapsed
            frames.append((t, dict(frame=frame, utc=utc, panel=panel, gc=number(int(row["gc"])), **metrics)))
            pending = None
            buffered += 1
    require(not buffered and pending is None, "Unflushed F1 records")
    panels = [(t, r) for t, r in frames if r["panel"] != "none"]
    require(panels and panels[0][1]["panel"] == "open", "Missing first open")
    time, first = panels[0]
    begin, end = next(((a, b) for a, b in spans if a <= time < b), (None, None))
    require(begin is not None, "First open outside measurement")
    transitions = [r for t, r in panels if t < end]
    require([r["panel"] for r in transitions] == ["open", "close"] * (len(transitions) // 2),
            "Incomplete chest cycle")
    require(all(r["frame"] in standing_opens for r in transitions[::2]), "Expected standing home chest open")
    later = [r["gui_ms"] for r in transitions[2::2]]
    previous = next((r for t, r in reversed(frames) if begin <= t < time), None)
    matching = [w for w in trace if begin <= w["start"] <= time < w["end"] <= end]
    require(len(matching) == 1, "First open needs one complete Metal window")
    extra = {}
    if has_cursor_detail:
        # Keep Unity update gaps separate from Metal presentation intervals.
        slow = [r for t, r in frames if begin <= t < end and r["update_ms"] >= SLOW_WINDOW_MS]
        extra["cursor"] = dict(
            panel_lock_writes=sum(r["lock_writes"] for r in transitions),
            panel_visible_writes=sum(r["visible_writes"] for r in transitions),
            panel_lock_max_ms=max(r["lock_ms"] for r in transitions),
            panel_visible_max_ms=max(r["visible_ms"] for r in transitions),
            slow_updates=len(slow),
            slow_updates_with_writes=sum(r["lock_writes"] + r["visible_writes"] > 0 for r in slow))
    return dict(first_open=first, previous_recorded_update=previous, later_opens=len(later),
                later_gui_median_ms=median(later) if later else None, metal_window=matching[0], **extra)


def check(prefix, revision=None, require_measure=False, *, first_chest=False, movement=False):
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
    if movement:
        require(not first_chest and len(spans) == len(b2_walk.PHASES), "Expected three movement spans")
        left = next(i for i, (_, event) in enumerate(events) if event == "done label:measure")
        right = max(i for i, (_, event) in enumerate(events) if event == "done label:endmeasure")
        b2_walk.validate(list(records(path("actions")))[left:right + 1])
        require(not any(a < spans[-1][1] + 2 and b > spans[0][0] - 2 for a, b in captures),
                "Capture too close to movement")
    if path("finish").exists():
        finish, = records(path("finish"))
        require(type(finish["pid"]) is int and finish["pid"] == pid and epoch(finish["utc"]) >= labels[-1],
                "Mismatched process finish")
    require(spans or not (require_measure or first_chest), "Missing measurement")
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
        if movement:
            result["phase"] = b2_walk.PHASES[len(measurements)][0]
            result["slow_windows"] = [dict(w, events=[e for t, e in events if w["start"] <= t < w["end"]])
                                      for w in timed if w["max_ms"] >= SLOW_WINDOW_MS]
        measurements.append(result)
    gaps = [dict(**w, events=[e for t, e in events if w["start"] <= t < w["end"]])
            for w in full if w["max_ms"] >= 49.5]
    extra = {"first_chest": chest_timing(path("player.log"), spans, trace)} if first_chest else {}
    return dict(**extra, revision=revision, pid=pid, all=overall, measurements=measurements, gaps=gaps,
                capture=summary([w for w in full if w["capture"]]),
                without_capture=summary([w for w in full if not w["capture"]]),
                inferred_helper_start=summary([w for w in full if w["inferred_helper_start"]]),
                neither=summary([w for w in full if not w["capture"] and not w["inferred_helper_start"]]))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("prefix", type=Path, help="Launch path without .appstart, .actions or .metal suffix")
    parser.add_argument("--revision", help="Expected full build SHA (defaults to adjacent inputs.json)")
    parser.add_argument("--require-measure", action="store_true", help="Require a capture-free measure/endmeasure pair")
    parser.add_argument("--first-chest", action="store_true",
                        help="Match the first standing chest cycle in .player.log to a measured Metal window")
    parser.add_argument("--movement", action="store_true",
                        help="Check the uninterrupted idle, straight walk and doorway sequence")
    args = parser.parse_args()
    try:
        print(json.dumps(check(args.prefix, args.revision, args.require_measure,
                               first_chest=args.first_chest, movement=args.movement), allow_nan=False))
    except (OSError, ValueError, TypeError, KeyError, AttributeError, OverflowError) as exc:
        print(f"Invalid B2 evidence. {exc}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
