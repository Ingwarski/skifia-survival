"""Bind the interaction trial to the same validated site and patrol paths."""
if __package__:
    from .site_layout import build
else:
    from site_layout import build


def prepare(data):
    scene = build(data)
    layout = data["placements_and_paths"]
    paths = layout["actors"]
    world = data["initial_world"]
    sites = {s["id"]: [s["east_m"], s["south_m"]] for s in layout["sites"]}
    chest = world["storage"]["interaction_m"]
    origins = dict(yard=sites["harbour"], home=sites["home"], storage=chest, lid=chest,
                   door=world["door"]["position_m"], machine=world["workshop"]["position_m"],
                   car=sites["jetty"])
    scene["anchors"] = [dict(group=k, x=x, z=z) for k, (x, z) in origins.items()]
    dx, dz = world["patrols"]["guards"]["end_offset_m"]
    routes = [((x, z), (x + dx, z + dz)) for x, z in paths["guard"]] + paths["wildlife_paths"]
    scene["paths"] = [dict(x=x, y=z, z=u, w=v) for (x, z), (u, v) in routes]
    scene["seed"] = world["seed"]
    return scene
