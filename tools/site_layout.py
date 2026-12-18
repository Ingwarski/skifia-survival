"""Build the harbour and waterfront workshop from shared metre-scale box parts.

Coordinates are local to each named anchor, with east, up and south positive.
The car's nose points north before its yaw is applied. Only structural solids
need physics. The controller owns the car, the moving lid and the raised door.
"""
from math import isfinite


def build(data):
    layout = data["placements_and_paths"]
    world = data["initial_world"]
    sites = {s["id"]: (s["east_m"], s["south_m"]) for s in layout["sites"]}
    if (layout["seed"] != 1701 or world["seed"] != 1701 or
            sites["jetty"] != tuple(world["vehicle"]["position_m"])):
        raise ValueError("Unexpected site layout")
    parts = []
    anchor = sites["harbour"]

    # Author the quay in map coordinates, with other groups local to their
    # fixture positions. Heights here are measured from the base of a part.
    def box(group, x, base, z, w, h, d, color, solid=False):
        if group == "yard":
            x -= anchor[0]
            z -= anchor[1]
        values = (x, base + h / 2, z, w, h, d)
        if min(w, h, d) <= 0 or not all(map(isfinite, values)):
            raise ValueError("Invalid site part")
        x, y, z, w, h, d = (round(v, 4) for v in values)
        parts.append(dict(group=group, x=x, y=y, z=z, w=w, h=h, d=d,
                          color=color, solid=solid))

    iron, tar, slate = "445356", "252F32", "6A7A79"
    ochre, rust, cream = "E2A441", "984E35", "E5D9B6"
    sea, glass, light = "336864", "264755", "FFDB82"
    oak, pine, brick = "865331", "C39159", "823D30"

    def quay(*args):
        box("yard", *args)

    # Port entrance with bollards, warning hoops and a cantilevered lamp.
    for z in (1129, 1143):
        quay(878, -.3, z, 1.6, 1, 1.6, slate, True)
        quay(878, .7, z, .65, 5.6, .65, iron, True)
        for i in range(3):
            quay(878, .82 + .5*i, z, .7, .22, .7, ochre)
    quay(878, 5.8, 1136, .76, .74, 15, sea)
    quay(877.6, 6, 1136, .1, .28, 12, cream)
    quay(877.3, 6.6, 1136, 2, .12, 14.7, iron)
    for z in (1132, 1140):
        quay(876.6, 6.2, z, .38, .25, 1.3, light)

    # Quayside sheds. Clerestories, loading aprons, roll-up doors and
    # painted corner piers all face the internal service road.
    for x, z, bays, side, paint in ((903, 1101, 3, 1, sea), (934, 1103, 2, 1, rust),
                                    (917, 1169, 4, -1, rust), (961, 1167, 3, -1, sea)):
        w = 8 * bays
        face = z + side*7
        quay(x, -.22, z, w, 5.92, 14, paint, True)
        quay(x, -.18, z, w+.36, .76, 14.25, slate)
        quay(x, 5.7, z, w+.7, .28, 15.1, iron)
        quay(x, 5.98, z, w-.55, 1, 4.4, glass)
        quay(x, 6.98, z, w+.12, .18, 5, slate)
        quay(x, 3.85, face+side, w+.15, .18, 2.3, iron)
        for i in range(bays + 1):
            pier = x - w/2 + i*8
            quay(pier, .09, face, .38, 5.61, .51, cream)
            if i == bays:
                continue
            door = pier+4
            quay(door, .08, face+side*.12, 5, 3.64, .25, tar)
            quay(door, .09, face+side*.25, 4.6, 3.38, .16, slate)
            quay(door, 2.36, face+side*.35, 3.8, .54, .07, glass)
            quay(door, 4.55, face+side*.08, 2, .46, .16, light)
            quay(door, .1, face+side*1.3, 6, .14, 2.6, iron, True)
            quay(door, .1, face+side*2.62, 6, .13, .07, ochre)

    # The crane is a tall silhouette that stays readable from the ridge.
    for x in (998, 1005):
        for z in (1130, 1146):
            quay(x, -.2, z, 1.2, 1.1, 2, iron, True)
            quay(x, .9, z, .72, 12.4, .72, ochre, True)
        quay(x, 13.3, 1138, .9, 1, 17.2, ochre)
    for z in (1130, 1146):
        quay(1001.5, 12.3, z, 7, .7, .7, rust)
    quay(1001.5, 14.3, 1136, 9, .8, 2, iron)
    quay(998, 10.9, 1136, 1.9, 2.4, 2.2, glass)
    quay(998, 10.8, 1136, 2.1, .46, 2.35, ochre)
    for x in (1000, 1003):
        quay(x, 7, 1136, .06, 7.3, .06, iron)
    quay(1001.5, 6.6, 1136, 5.6, .42, 1.75, ochre)
    for i, (x, z) in enumerate(((910, 1126), (929, 1146), (955, 1101), (973, 1133),
                                (1000, 1113), (1001, 1170), (951, 1147))):
        for j in range(1 + i % 2):
            quay(x, 2.5*j, z, 6, 2.5, 2.46, (rust, sea, ochre)[(i+j) % 3], True)
            for off in (-2.9, 2.9):
                quay(x+off, 2.5*j, z, .2, 2.5, 2.54, iron)
            for off in (-1.33, 1.33):
                quay(x, 2.5*j+.65, z+off*.94, 1.8, .4, .06, cream)

    # The player stands at the fixture's interaction point looking ENE.
    # Position the chest along the sightline, with room to move past it.
    cx, cz = 1.65, -1.03
    def chest(x, y, z, *args):
        box("storage", cx+x, y, cz+z, *args)
    chest(0, 0, 0, 1.18, .13, 1.46, iron, True)
    for direction in (-1, 1):
        chest(direction*.55, .13, 0, .08, .69, 1.46, oak, True)
        chest(0, .13, direction*.69, 1.02, .69, .08, pine, True)
        chest(-.59, .06, direction*.49, .05, .76, .1, iron)
        box("lid", cx, .96, cz+direction*.49, 1.25, .04, .1, iron)
    for i in range(5):
        chest(0, .15+i*.1, .14*(i % 2), .85-.04*i, .098, .77, (slate, rust)[i % 2])
    box("lid", cx, .82, cz, 1.24, .14, 1.5, sea)
    box("lid", cx-.62, .73, cz, .06, .24, .16, ochre)

    # The workshop is entered from the east. Leave the floor as continuous
    # terrain so there is no extra contact or stair step across the sill.
    def home(*args):
        box("home", *args)
    dx, dz = (v-a for v, a in zip(world["door"]["position_m"], sites["home"]))
    for side in (-1, 1):
        home(1, -.25, side*5, 14, 3.45, .24, cream, True)
        home(1, .04, side*5, 14.1, .48, .3, sea)
        for x in (-3.6, 1, 5.6):
            home(x, 1, side*5, 2.3, 1.48, .28, glass)
            home(x, .91, side*5, 2.54, .12, .5, sea)
            home(x, 1, side*5, .095, 1.5, .32, pine)
            home(x, 1.72, side*5, 2.33, .08, .32, pine)
        edge = dz+side*1.4
        home(dx, -.25, (edge+side*5)/2, .24, 3.45, abs(side*5-edge), cream, True)
        home(dx, 0, edge+side*.1, .37, 2.78, .19, sea)
    home(-6, -.25, 0, .25, 3.45, 10, cream, True)
    home(dx, 2.65, dz, .25, .55, 2.8, sea)
    home(dx+.24, 2.85, dz, .41, .22, .73, light)
    home(1, 3.2, 0, 15.1, .27, 11.2, brick)
    home(1, 3.47, 0, 14.58, .34, 6, rust)
    home(-4.5, 3.47, 3, .72, 1.95, .72, brick)
    home(-4.5, 5.42, 3, .94, .16, .94, tar)
    box("door", 0, 0, 0, .15, 2.5, 2.78, oak, True)
    for i in range(6):
        box("door", 0, .07, (i-2.5)*.45, .17, 2.36, .424, pine)
    for y in (.2, 2.09):
        box("door", 0, y, 0, .21, .16, 2.76, iron)
    box("door", 0, 1, -.95, .36, .08, .28, ochre)

    # Cabin furniture and a wall-mounted rack of spares.
    home(4.3, .15, 3.44, 2.36, .45, 1.12, oak, True)
    home(4.3, .6, 3.44, 2.29, .22, 1.09, cream)
    home(4.64, .82, 3.44, 1.53, .08, 1.06, sea)
    home(3.51, .82, 3.44, .48, .12, .85, light)
    home(-2, 0, 2.6, 2.8, .86, 1.02, oak, True)
    home(-2, .86, 2.6, 2.95, .1, 1.21, pine)
    home(-2, .96, 2.6, .77, .03, .55, cream)
    home(-5.55, 0, 0, .65, 2.68, 4.2, oak, True)
    for level in range(4):
        home(-5.2, .22+level*.58, 0, .67, .08, 4.2, pine)
        for i in range(4):
            home(-5.22, .3+level*.58, i-1.5, .5, .35, .8, (iron, rust, sea)[(i+level) % 3])

    def mill(*args):
        box("machine", *args)
    mill(0, 0, 0, 2, .79, 1.26, iron, True)
    mill(0, .79, 0, 2.21, .14, 1.46, slate)
    mill(-.12, .93, -.41, 1.2, 1.25, .37, sea, True)
    mill(-.12, 1.74, .1, 1.2, .44, .72, sea)
    mill(-.12, 1.34, .15, .27, .4, .27, iron)
    mill(-.12, 1.23, .15, .51, .11, .46, ochre)
    mill(-.12, .93, .15, .65, .15, .53, tar)
    mill(.66, .93, 0, .39, .73, .32, rust)
    mill(.66, 1.38, .17, .29, .17, .04, light)
    for x in (-.4, 0, .4):
        mill(x, .41, .64, .31, .11, .09, ochre)

    # Open utility truck. The passenger capsule is the reference point.
    # Preserve a clear forward sector at eye level and keep visual parts
    # out of the player's collision mask while boarding and disembarking.
    def truck(*args):
        box("car", *args)
    truck(0, .31, .14, 1.86, .31, 4.24, tar)
    truck(0, .62, -1.36, 1.84, .53, 1.23, sea)
    truck(0, .62, -2, 1.02, .33, .07, iron)
    truck(0, .42, -2.03, 2, .18, .16, slate)
    truck(0, 1.94, -.1, 2, .13, 1.83, sea)
    truck(0, .62, 2.18, 1.8, .5, .12, sea)
    for side in (-1, 1):
        truck(side*.72, .8, -2, .33, .21, .09, light)
        truck(side*.74, .78, 2.25, .22, .22, .09, "CD3928")
        truck(side*.88, .62, .29, .13, .55, 3.69, sea)
        truck(side*.89, 1.17, -.76, .08, .77, .08, iron)
        truck(side*.89, 1.17, .64, .08, .77, .08, iron)
        truck(side*.48, .62, .21, .74, .33, .64, oak)
        truck(side*.48, .95, .49, .74, .62, .13, oak)
        for z in (-1.28, 1.54):
            truck(side*.88, .03, z, .31, .74, .64, tar)
            truck(side*.88, .13, z, .32, .54, .84, tar)
            truck(side*1.05, .21, z, .04, .38, .39, slate)
            truck(side*.88, .84, z, .43, .12, 1.23, sea)
    return {"parts": parts}
