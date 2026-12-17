"""Author one lap of control requests. Positions are derived only for comparison."""
from bisect import bisect_right
import json
import math

HZ = 60
LAP = 600 * HZ
# Seconds, clockwise degrees from north, degrees up. Look back at the coast,
# scan the ridge, watch the transfer, then look at the running workshop.
VIEWS = (
    (0, 244.59, -6), (18, 244, -9), (27, 214, -8), (37, 222, -2),
    (43, 268, 0), (58, 271, -2), (66, 340, -4), (85, 333, 2),
    (95, 338, -3), (100, 167, -8), (102, 167, -8), (107, 338, -4),
    (117, 338, -2), (123, 312, 4), (140, 312, 7), (148, 346, 5),
    (165, 346, 5), (173, 18, 11), (187, 18, 10), (195, 56, 12),
    (210, 56, 2), (214, 107, -12), (220, 114, -18), (232, 114, -9),
    (240, 157, -7), (256, 157, -3), (260, 117, -5), (266, 157, -3),
    (278, 157, -2), (285, 126, -4), (296, 126, 0), (304, 90, 0),
    (329, 90, -2), (337, 58, -2), (361, 58, -4), (367, 58, -21),
    (400, 58, -21), (405, 174, -3), (436, 174, -3), (444, 201, -4),
    (470, 201, -4), (474, 201, -15), (479, 77, -4), (485, 77, -4),
    (491, 49, -5), (497, 28, -4), (500, 28, -4), (505, 65, -4),
    (513, 127, -4), (520, 188, -3), (527, 223, -4), (535, 248, -4),
    (541, 262, -5), (547, 270, -6), (548, 307, -5), (549, 24, -4),
    (550, 77, -5), (554, 287, -3), (574, 284, -3),
    (575, 277, -3), (577, 326.31, -12), (579, 97, -4), (580, 97, -4),
    (582, 180, -4), (585, 241, -4), (597, 246, -3), (600, 244.59, -6),
)
EDGES = ((369, "open_storage"), (386, "take_scrap"), (400, "close_storage"),
         (475, "board"), (550, "park_exit"), (574.7, "open_in"),
         (575.35, "close_in"), (579.5, "open_out"), (580.3, "close_out"))

TOLERANCES = {
    "version": 1, "seed": 1701, "status": "proposed",
    "interval_ticks": HZ, "include_action_and_following_tick": True,
    "horizontal_m": {"idle": 0.5, "walk": 1.5, "run": 2, "swim": 2, "drive": 3},
    "precision_m": 0.5,
    "precision_windows_s_inclusive": [[0, 0], [367, 402], [474, 480], [550, 550], [574, 581]],
    "yaw_deg": 2, "pitch_deg": 2, "vertical_fov_deg": 0.2, "elapsed_s": 0.25,
    "active_actor_horizontal_m": 1,
    "exact": ["tick", "mode", "locomotion", "weather", "energy", "blanks", "fittings",
              "player_scrap", "storage_scrap", "storage_open", "door_open",
              "vehicle_occupied", "actions_done"],
}


def mode_at(second):
    if 367 <= second < 402 or 474 <= second < 480:
        return "idle"
    if 480 <= second < 550:
        return "drive"
    if 120 <= second < 300 or 550 <= second < 600:
        return "run"
    if 28 <= second < 71:
        return "swim"
    return "walk"


def parking_turn():
    """Finish facing the next departure. Steer through 167 degrees, then brake."""
    turn = []
    for i in range(11):
        yaw = math.radians(270 + 16.7*i)
        turn.append((547*HZ + 36 + 12*i, (round(5*math.sin(yaw), 8), round(-5*math.cos(yaw), 8))))
    turn.append((550*HZ, (0, 0)))
    return turn


def motion_track(route):
    points = [(p["t_s"], p["east_m"], p["south_m"]) for p in route]
    # Turn south *outside* the door before heading west past the building.
    points[-1:-1] = [(581, 863.7, 1236.5), (582.5, 863, 1242), (584, 858, 1246.5)]
    legs = list(zip(points, points[1:]))
    means = [((x2-x)/(end-t), (z2-z)/(end-t)) for (t,x,z), (end,x2,z2) in legs]
    rest = (0, 0)
    velocity = [rest]
    for i in range(1, len(legs)):
        before, after = means[i-1:i+1]
        if rest in (before, after) or points[i][0] in (550, 577):
            velocity.append(rest)
        else:
            velocity.append(tuple((a+b)/2 for a,b in zip(before, after)))
    velocity.append(rest)

    keys = {}

    def insert(tick, v):
        keys[tick] = dict(tick=tick, east_mps=round(v[0], 9), south_mps=round(v[1], 9),
                          mode=mode_at(tick/HZ))

    for i, ((t, x, z), (end, x2, z2)) in enumerate(legs):
        start, stop = round(t*HZ), round(end*HZ)
        insert(start, velocity[i])
        mean, end_velocity = means[i], velocity[i+1]
        if mean == rest:
            continue
        if end == 550:
            turn = parking_turn()
            for tick, v in turn:
                insert(tick, v)
            stop, end_velocity = turn[0]
            # Subtract the integral of the turn from this leg before solving its approach.
            delta = [sum((b-a)*(u[j]+v[j])/2 for (a,u),(b,v) in zip(turn, turn[1:]))
                     for j in range(2)]
            mean = [((q-p)*HZ-dx)/(stop-start) for p,q,dx in zip((x,z), (x2,z2), delta)]
        d = stop-start
        r = min(90 if mode_at(t) == "drive" else HZ, d//5)
        # Solve the two trapezoids and the plateau for the desired displacement.
        plateau = [(d*m - r*(a+b)/2)/(d-r)
                   for m,a,b in zip(mean, velocity[i], end_velocity)]
        insert(start+r, plateau)
        insert(stop-r, plateau)
        for change in (28*HZ, 71*HZ):
            if start+r < change < stop-r:
                insert(change, plateau)
    insert(LAP, rest)
    return [keys[t] for t in sorted(keys)]


def author(route):
    return dict(version=1, seed=1701, status="proposed", tick_hz=HZ, lap_ticks=LAP,
                vertical_fov_deg=65, motion=motion_track(route),
                camera=[dict(tick=t*HZ, yaw_deg=y, pitch_deg=p) for t,y,p in VIEWS],
                actions=[dict(tick=round(t*HZ), action=a) for t,a in EDGES])


def validate_replay(inputs):
    route = inputs["placements_and_paths"]["route"]
    for name, expected in (("input_and_camera_replay", author(route)),
                           ("checkpoint_tolerances", TOLERANCES)):
        if json.dumps(inputs[name], sort_keys=True) != json.dumps(expected, sort_keys=True):
            raise ValueError(f"{name} differs from the proposed replay specification")
    player = inputs["initial_world"]["player"]
    replay = inputs["input_and_camera_replay"]
    if (player["position_m"] != [route[0]["east_m"], route[0]["south_m"]] or
            any(player["camera"][k] != replay["camera"][0][k] for k in ("yaw_deg","pitch_deg")) or
            player["camera"]["vertical_fov_deg"] != replay["vertical_fov_deg"]):
        raise ValueError("Inconsistent replay start")


class Lap:
    """Independent reference for the two engine samplers, including analytic distance."""

    def __init__(self, replay, start):
        self.motion = replay["motion"]
        self.camera = replay["camera"]
        self.times = [k["tick"] for k in self.motion]
        self.turns = [k["tick"] for k in self.camera]
        self.events = {k["tick"]: k["action"] for k in replay["actions"]}
        self.xy = [start]
        for a, b in zip(self.motion, self.motion[1:]):
            self.xy.append(self._integrate(a, b, self.xy[-1], b["tick"]))

    @staticmethod
    def _integrate(a, b, xy, tick):
        dt = tick-a["tick"]
        u = dt/(b["tick"]-a["tick"])
        return [p + dt/HZ * (a[k] + 0.5*u*(b[k]-a[k]))
                for p,k in zip(xy, ("east_mps", "south_mps"))]

    def position(self, tick):
        i = min(bisect_right(self.times, tick)-1, len(self.motion)-2)
        return self._integrate(self.motion[i], self.motion[i+1], self.xy[i], tick)

    def sample(self, absolute_tick):
        if type(absolute_tick) is not int or absolute_tick < 0:
            raise ValueError("Expected nonnegative integral tick")
        tick = absolute_tick % LAP
        i = bisect_right(self.times, tick)-1
        a, b = self.motion[i:i+2]
        u = (tick+0.5-a["tick"])/(b["tick"]-a["tick"])
        sample = {k: a[k]+u*(b[k]-a[k]) for k in ("east_mps", "south_mps")}
        j = bisect_right(self.turns, tick)-1
        c, d = self.camera[j:j+2]
        v = (tick-c["tick"])/(d["tick"]-c["tick"])
        v = v*v*(3-2*v)
        arc = (d["yaw_deg"]-c["yaw_deg"]+180) % 360-180
        return dict(sample, mode=a["mode"], action=self.events.get(tick, ""),
                    yaw_deg=(c["yaw_deg"]+v*arc) % 360,
                    pitch_deg=c["pitch_deg"]+v*(d["pitch_deg"]-c["pitch_deg"]))
