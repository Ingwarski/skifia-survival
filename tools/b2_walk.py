"""Capture-free B2 movement sequence. The native harness owns foreground input and heat checks."""
from datetime import datetime, timezone
import os
import time


# Start standing at spawn, facing west. Keep one input process alive from the
# stationary control through the final aim. Mouse deltas use the M1 trial scale.
PHASES = (
    ("stationary", ("wait:8",)),
    ("straight", ("walk:w:3", "walk:s:3") * 3),
    ("doorway", ("walk:w:3", "look:-2572:455", "walk:d:0.18", "walk:w:0.463",
                 "look:-698:9", "look:-264:-40", "wait:3")),
)


def run(*, walk, look, wait, clock=time.time):
    """Use the same guarded callbacks as manual probes. Return all timestamps after cooling down.

    The caller must check the game identity and focus for every input, release
    held keys on interruption and reject the run if any callback raises.
    """
    driver = os.getpid()
    pending = []
    wait(3)
    for _, sequence in PHASES:
        pending.append((clock(), "done label:measure"))
        for command in sequence:
            kind, *args = command.split(":")
            pending.append((clock(), "start " + command))
            if kind == "walk":
                walk(args[0], float(args[1]))
            elif kind == "look":
                look(int(args[0]), int(args[1]))
            else:
                wait(float(args[0]))
            pending.append((clock(), "done " + command))
        pending.append((clock(), "done label:endmeasure"))
        wait(3)
    return [dict(event=event, driver_pid=driver, epoch=t,
                 utc=datetime.fromtimestamp(t, timezone.utc).isoformat(timespec="milliseconds"))
            for t, event in pending]


def validate(rows):
    """Require the complete command stream, including the matching end of each input."""
    expected = []
    for _, sequence in PHASES:
        expected.append("done label:measure")
        for command in sequence:
            expected.extend(("start " + command, "done " + command))
        expected.append("done label:endmeasure")
    if [row["event"] for row in rows] != expected:
        raise ValueError("Incomplete or unexpected movement sequence")
    pid = rows[0].get("driver_pid")
    if type(pid) is not int or pid <= 0 or any(row.get("driver_pid") != pid for row in rows):
        raise ValueError("Movement requires one recorded driver")
    for a, b in zip(rows, rows[1:]):
        elapsed = b["epoch"] - a["epoch"]
        if a["event"].startswith(("start walk:", "start wait:")):
            duration = float(a["event"].split(":")[-1])
            if elapsed + .01 < duration:
                raise ValueError("Short movement command")
