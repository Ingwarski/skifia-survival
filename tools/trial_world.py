"""Prepared section 06 world for both candidates. No save files or engine dependencies."""
import json
from math import dist


def _expect(actual, expected, label):
    # Preserve distinctions such as an empty count (0) and a closed door (false).
    if json.dumps(actual, sort_keys=True) != json.dumps(expected, sort_keys=True):
        raise ValueError(f"{label} differs from the proposed timed trial")


def _point(item):
    return [item["east_m"], item["south_m"]]


def _check_sources(placements, simulation):
    """Resolve each reference against the placement order and continuous production schedule."""
    _expect(placements["seed"], 1701, "placement seed")
    route = placements["route"]
    sites = {site["id"]: _point(site) for site in placements["sites"]}
    for label, site, point in [
            ("spawn", "spawn", [786, 1280]), ("storage", None, [985, 1104]),
            ("transfer", None, [985, 1104]), ("door", None, [861, 1236]),
            ("exit", None, [861, 1236]), ("board", "jetty", [960, 1264]),
            ("park", "jetty", [960, 1264])]:
        if site:
            _expect(sites[site], point, site)
        matches = [_point(row) for row in route if row["label"] == label]
        _expect(matches, [point] * (2 if label == "spawn" else 1), label)
    actors = placements["actors"]
    _expect(actors["guard"], [[east, south] for south in (1088, 1118, 1154, 1184)
                              for east in range(888, 977, 22)], "guard spawns")
    _expect(actors["wildlife_paths"], [[[602, 1154], [582, 1136]], [[549, 1030], [557, 1062]],
                                      [[784, 1014], [795, 1041]]], "wildlife paths")
    _expect(actors["vehicle"], sites["jetty"], "vehicle spawn")
    _expect(actors["machine"], [851, 1232], "workshop spawn")
    _expect(simulation["weather_loop_s"], 600, "weather loop")
    first = simulation["segments"][0]
    _expect([first["start_s"], first["weather"]], [0, "clear_dawn"], "weather at start")
    _expect(simulation["production"], {
        "reset_between_laps": False, "tick_s": 60, "energy_per_tick": 4,
        "blanks_per_tick": 2, "fittings_per_tick": 1, "initial_energy": 360,
        "initial_blanks": 180, "output_capacity": 90,
    }, "production")


def build_world(placements, simulation):
    """One snapshot per independent trial. All coordinates are east/south metres."""
    _check_sources(placements, simulation)
    production = simulation["production"]
    actors = placements["actors"]
    return {
        "version": 1, "status": "proposed", "seed": placements["seed"],
        "scope": "offline_disposable_timed_trial", "persistent_writes": False,
        "coordinates": "east_south_m_from_northwest_project_to_ground",
        "clock": {
            "step_hz": 60, "tick": 0, "start": "first_controllable_frame",
            "lap_s": 600, "reset_between_laps": False, "pause_or_focus_loss": "freeze_and_invalidate",
            "weather": simulation["segments"][0]["weather"],
            "weather_schedule": "simulation_and_weather.json", "weather_loop_s": simulation["weather_loop_s"],
        },
        "player": {
            "id": "player", "position_m": [786, 1280], "stance": "standing", "speed_m_s": 0,
            "camera": {"yaw_deg": 244.59, "pitch_deg": -6, "vertical_fov_deg": 65},
            "held": None, "equipped": [], "scrap": 0, "scrap_capacity": 9,
            "health_pct": 100, "survival_drain": False, "damage": False,
        },
        "storage": {
            "id": "harbour_storage", "open": False, "interaction_m": [985, 1104], "scrap": 9,
            "transfer_per_lap": 1, "destination": "player", "refills": False,
        },
        "door": {"id": "home_door", "retain_handle_within_m": 2, "position_m": [861, 1236], "open": False, "locked": False},
        "vehicle": {
            "id": "vehicle", "reference": "boarding_point", "position_m": actors["vehicle"], "yaw_deg": 77,
            "occupied": False, "parked": True, "speed_m_s": 0, "condition_pct": 100,
            "cargo": [], "energy": "unlimited_trial_only", "refills": False,
        },
        "workshop": {
            "id": "machine", "position_m": actors["machine"], "enabled": True,
            "energy": production["initial_energy"], "blanks": production["initial_blanks"],
            "fittings": 0, "output_capacity": production["output_capacity"],
            "first_batch_tick": 60 * production["tick_s"], "run_when_unloaded": True, "refills": False,
        },
        "patrols": {
            "placements": "placements_and_paths.json", "order": "ids_match_source_order",
            "path": "reverse_at_endpoints", "distance": "horizontal", "start": "first_point",
            "distant": "advance_on_global_clock", "combat": False,
            "guards": {
                "source": "actors.guard", "ids": [f"guard_{i:02d}" for i in range(1, 21)],
                "end_offset_m": [2, 0], "speed_m_s": 1, "full_activity": "industrial",
            },
            "wildlife": {
                "source": "actors.wildlife_paths", "ids": [f"wildlife_{i:02d}" for i in range(1, 4)],
                "speed_m_s": 1.5, "full_activity": "dense",
            },
        },
    }


def validate_world(world, placements, simulation):
    """Reject changed rules and unresolved references even after refreshing fixture hashes."""
    try:
        expected = build_world(placements, simulation)
        if not isinstance(world, dict) or world.keys() != expected.keys():
            raise ValueError("Unexpected initial_world fields")
        for field, value in expected.items():
            _expect(world[field], value, f"initial_world.{field}")
    except (KeyError, IndexError, TypeError) as error:
        raise ValueError(f"Malformed initial world or referenced source: {error}") from error


def actor_targets(world, placements, tick):
    """Expected patrol locations at an absolute tick, independent of rendering or streaming."""
    if type(tick) is not int or tick < 0:
        raise ValueError("Expected a non-negative global tick")
    seconds = tick / world["clock"]["step_hz"]
    actors = placements["actors"]
    patrols = world["patrols"]
    dx, dy = patrols["guards"]["end_offset_m"]
    guards = [([x, y], [x + dx, y + dy]) for x, y in actors["guard"]]
    result = {}
    for group, paths in [("guards", guards), ("wildlife", actors["wildlife_paths"])]:
        travel = seconds * patrols[group]["speed_m_s"]
        for name, (start, end) in zip(patrols[group]["ids"], paths):
            length = dist(start, end)
            fraction = 1 - abs((travel % (2 * length)) / length - 1)
            result[name] = [a + fraction * (b - a) for a, b in zip(start, end)]
    return result
