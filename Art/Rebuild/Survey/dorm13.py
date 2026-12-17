"""Residence 13. Local metres, south entrance at Y=-11.5, west at -X.

The model replaces both generic residence wings. Shell is the entire distant
view. Detail is additive at close range, never a second copy of the massing.
"""
import math
from pathlib import Path

import bpy

from facade_designs import ground_bays, portal
from facade_geometry import Face, Geometry, perimeter
from facade_materials import rgb
from residence import Court

KEY = 'dorm-m'
ORANGE = 'Dorm13Orange'
LIGHT, GREY, DARK = 'Plaster', 'DormGray', 'BlueTrim'
BRONZE, METAL = 'Copper', 'Frame'
PODIUM = 4.0
ROOF = 34.5
STOREY = (ROOF - .53 - PODIUM) / 9
TERRACE = PODIUM + 8 * STOREY
UV = ((0, 0), (1, 0), (1, 1), (0, 1))


def add_material(materials):
    """The sole custom finish matches the independent FCX_Dorm13Orange.mat."""
    if ORANGE in materials:
        return
    mat = materials[LIGHT].copy()
    mat.name = 'FCX_' + ORANGE
    color = (*rgb('E78D56', linear=True), 1.)
    mat.diffuse_color = color
    tint = next(n for n in mat.node_tree.nodes if n.type == 'MIX_RGB')
    tint.inputs[2].default_value = color
    materials[ORANGE] = mat


def inset(face, depth):
    return Face(face.point(0, 0, -depth)[:2], face.point(face.length, 0, -depth)[:2])


def reveal(g, f, left, right, bottom, top, depth, mat='Shadow'):
    """Four inward-facing returns, including the visible soffit and sill."""
    opening = ((left, bottom), (right, bottom), (right, top), (left, top))
    for i, (a, h) in enumerate(opening):
        b, k = opening[(i + 1) % 4]
        g.face('Shell | returns', mat, (f.point(a, h), f.point(b, k),
                                         f.point(b, k, -depth), f.point(a, h, -depth)))


def extrusion(g, f, name, a, b, lo, hi, v, projection, vertical=False):
    """Three visible faces of a metal profile set against a pane."""
    part = 'Detail | ' + name
    f.panel(g, part, METAL, a, b, lo, hi, v + projection)
    points = ((a, lo), (b, lo), (b, hi), (a, hi))
    for i in ((1, 3) if vertical else (0, 2)):
        u, y = points[i]
        x, z = points[(i + 1) % 4]
        g.face(part, METAL, (f.point(u, y, v), f.point(x, z, v),
                             f.point(x, z, v + projection), f.point(u, y, v + projection)))


def window(g, f, a, b, lo, hi, index, *, door=False, depth=.19):
    """Continuous window recess at distance, individual aluminium lights nearby."""
    glass = 'GlassMid' if index % 13 == 0 else 'Glass' if index % 5 == 0 else 'GlassDark'
    reveal(g, f, a, b, lo, hi, depth)
    f.panel(g, 'Shell | recessed panes', glass, a, b, lo, hi, -depth, UV)
    # The shadow frame remains in the base mesh. Close profiles stand proud.
    v = .018 - depth
    for x in (a, b - .065):
        f.panel(g, 'Shell | jambs', METAL, x, x + .065, lo, hi, v)
    for z in (lo, hi - .075):
        f.panel(g, 'Shell | rails', METAL, a + .065, b - .065, z, z + .075, v)
    transom = hi - (.53 if door else .59)
    extrusion(g, f, 'fanlight', a, b, transom - .029, transom + .029, v, .044)
    widths = (.34, .68) if b - a > 2.4 else (.5,)
    for j, ratio in enumerate(widths):
        x = a + ratio * (b - a)
        extrusion(g, f, 'casements', x - .027, x + .027, lo, hi if j == 0 else transom,
                  v, .051, vertical=True)
    if door:
        x = a + .34 * (b - a) - .115
        f.bar(g, 'Detail | handles', 'Alloy', x, x + .034, lo + .87, lo + 1.16, v, v + .105)
    else:
        f.bar(g, 'Detail | flashings', 'Alloy', a - .05, b + .05, lo - .057, lo, -depth, .064)
        # Occasional partly open sliding lights, without photos or transparent decals.
        if index % 7 in (1, 2):
            start = a + (b - a) * (.34 if index % 2 else .68)
            stop = start + (b - a) * .137
            f.panel(g, 'Detail | open lights', METAL, start, stop, lo + .06, transom, v + .009)
            extrusion(g, f, 'sliding sash', stop, stop + .066, lo, transom, v + .014, .073, True)


def balustrade(g, f, a, b, floor, *, high=False):
    """Brown metal handrail with intermediate rails and individual brackets."""
    metal = BRONZE if high else METAL
    top = floor + 1.19
    f.bar(g, 'Shell | handrails', metal, a, b, top - .067, top, -.235, -.135)
    for h in (.32, .72):
        f.bar(g, 'Detail | guard rails', metal, a, b, floor + h, floor + h + .037, -.21, -.17)
    n = max(2, math.ceil((b - a) / 1.6))
    for k in range(n + 1):
        x = a + .04 + k * (b - a - .08) / n
        f.bar(g, 'Shell | posts' if high else 'Detail | balusters', metal, x - .025, x + .025,
              floor, top - .06, -.22, -.15)


def bay(g, f, a, b, lo, hi, index, balcony):
    if balcony:
        # Recess the balcony entirely into the wing, away from the courtyard path.
        floor, soffit = lo + .19, hi - .29
        f.panel(g, 'Shell | balcony thresholds', GREY, a, b, lo, floor)
        f.panel(g, 'Shell | balcony brows', LIGHT, a, b, soffit, hi)
        reveal(g, f, a, b, floor, soffit, 1.14, GREY)
        rear = inset(f, 1.14)
        for l, r in ((a, a + .24), (b - .24, b)):
            rear.panel(g, 'Shell | balcony walls', LIGHT, l, r, floor, soffit)
        window(g, rear, a + .24, b - .24, floor, soffit, index, door=True, depth=.085)
        f.bar(g, 'Shell | balcony kerbs', GREY, a, b, floor, floor + .29, -.28, -.095)
        balustrade(g, f, a, b, floor)
        return

    sill, head = hi - STOREY + .88, hi - .46
    f.panel(g, 'Shell | spandrels', LIGHT, a, b, lo, sill)
    f.panel(g, 'Shell | spandrels', LIGHT, a, b, head, hi)
    window(g, f, a, b, sill, head, index)
    for k in range(1, 4):
        x = a + (b - a) * k / 4
        for lower, upper in ((lo, sill - .057), (head, hi)):
            f.panel(g, 'Detail | stone joints', GREY, x - .009, x + .009, lower, upper, .009)


def sunscreen(g, f, a, b, lo, hi, warm):
    """A ventilated double-storey shaft with folded bronze blades and a painted splice."""
    f.panel(g, 'Shell | shafts', METAL, a, b, lo, hi, -.12)
    reveal(g, f, a, b, lo, hi, .12, GREY)
    for i in range(7):
        x = a + (b - a) * (i + .5) / 7
        # Slightly angled blades leave a view into the darker recess.
        g.face('Detail | bronze blades', BRONZE,
               (f.point(x - .026, lo, .062), f.point(x + .026, lo, -.03),
                f.point(x + .026, hi, -.03), f.point(x - .026, hi, .062)))
        f.panel(g, 'Detail | blade noses', 'Wood', x - .044, x - .022, lo, hi, .063)
    z = (lo + hi) * .5
    for y in (lo + .87, z - .17, hi - 1.12):
        f.bar(g, 'Detail | louvre ties', 'Alloy', a, b, y, y + .04, -.09, -.055)
    f.bar(g, 'Shell | splice', ORANGE if warm else GREY, a, b, z - .29, z + .34, -.105, .085)


def elevation(g, f, court_side, seed):
    """Floors 2–9. Two storeys share each graphite frame and two rooms share a screen."""
    stop = f.length - .68
    start = .68
    pitch = (stop - start) / 8
    for block in range(4):
        base = PODIUM + block * 2 * STOREY
        high = base + 2 * STOREY
        f.bar(g, 'Shell | paired floor bands', DARK, start, stop, base, base + .52, -.14, .24)
        f.bar(g, 'Detail | shadow lips', METAL, start, stop, base - .022, base + .03, .025, .215)
        for module in range(8):
            x = start + pitch * module
            mid = x + pitch / 2
            end = x + pitch
            pier = .39 if module in (1, 4, 7) else .19
            upper = base + .52
            f.bar(g, 'Shell | uprights', DARK, x, x + pier, upper, high, -.23, .19)
            if module == 7:
                f.bar(g, 'Shell | uprights', DARK, end - .19, end, upper, high, -.23, .19)
                end -= .19
            is_screen = module not in (0, 3, 7)
            half = .46 if is_screen else .25
            l, r = mid - half, mid + half
            if is_screen:
                sunscreen(g, f, l, r, upper, high, (block + module) % 3 != 0)
            else:
                f.bar(g, 'Shell | apricot fins', ORANGE if module != 3 else GREY,
                      l, r, upper, high, -.19, .057)
            for j, (a, b) in enumerate(((x + pier, l), (r, end))):
                for k in range(2):
                    lo = base + k * STOREY
                    recessed = (court_side and module in (0, 2, 3, 5, 7)) or (
                        not court_side and (module, j) in ((1, 0), (6, 1)))
                    bay(g, f, a, b, lo + (.52 if k == 0 else 0), lo + STOREY,
                        seed + 13 * block + 7 * module + j + 3 * k, recessed)
        for i in range(1, 72):
            u = start + (stop - start) * i / 72
            f.panel(g, 'Detail | fascia seams', METAL, u - .009, u + .009, base, base + .52, .248)
    # Project the edge returns slightly past the end wall, including on level 10.
    for a, b in ((-.054, start), (stop, f.length + .054)):
        f.bar(g, 'Shell | border', LIGHT, a, b, PODIUM, TERRACE, -.23, .31)
    roof_gallery(g, f, start, stop, seed)


def roof_gallery(g, f, start, stop, seed):
    deck = TERRACE + .24
    ceiling = ROOF - .53
    rear = inset(f, 2.18)
    f.bar(g, 'Shell | terrace deck', LIGHT, -.054, f.length + .054, TERRACE, deck, -2.44, .305)
    f.bar(g, 'Shell | terrace fascia', LIGHT, -.062, f.length + .062, TERRACE - .43, TERRACE, -.22, .324)
    for a, b in ((-.054, start), (stop, f.length + .054)):
        f.bar(g, 'Shell | terrace walls', LIGHT, a, b, deck, ceiling, -2.39, .305)
    balustrade(g, f, start, stop, deck, high=True)
    pitch = (stop - start) / 16
    for n in range(16):
        a, b = start + n * pitch, start + (n + 1) * pitch
        rear.panel(g, 'Shell | terrace infill', DARK, a, a + .46, deck, ceiling)
        window(g, rear, a + .46, b, deck, ceiling, n + seed, door=True, depth=.11)
        if n and n % 2 == 0:
            f.bar(g, 'Shell | terrace columns', BRONZE, a, a + .26, deck, ceiling, -1.14, -.47)
            for k in range(4):
                u = a + .35 + .115 * k
                f.bar(g, 'Detail | terrace screen', BRONZE, u, u + .052, deck, ceiling, -.75, -.55)
        f.bar(g, 'Detail | soffit seams', GREY, a, a + .038, ceiling - .032, ceiling, -2.21, .21)


def flanks(g, f, seed):
    """Quiet end walls with tall, staggered stair lights and thin panel joints."""
    count = 5 if f.length > 15 else 3
    pitch = (f.length - 2.8) / count
    f.wall(g, 'Shell | granite skirting', 'Foundation', -.045, .58)
    f.bar(g, 'Detail | drip edge', 'Alloy', 0, f.length, .54, .61, -.065, .055)
    for side in (0, f.length - 1.4):
        f.panel(g, 'Shell | end returns', LIGHT, side, side + 1.4, .58, ROOF - .53)
    for n in range(count):
        a = 1.4 + n * pitch
        b = a + pitch
        mid = a + pitch * .5
        last = .58
        pattern = ((2.7, 8.5), (13.1, 21.3), (24.7, 32.1)) if (n + seed) % 2 else (
            (5.3, 14.9), (18.0, 27.65))
        for lo, hi in pattern:
            l, r = mid - .29, mid + .29
            f.panel(g, 'Shell | end panels', LIGHT, a, b, last, lo)
            for start, end in ((a, l), (r, b)):
                f.panel(g, 'Shell | end panels', LIGHT, start, end, lo, hi)
            reveal(g, f, l, r, lo, hi, .28, GREY)
            f.panel(g, 'Shell | slit glazing', 'GlassDark', l, r, lo, hi, -.28, UV)
            steps = math.ceil((hi - lo) / 2.35)
            for step in range(steps + 1):
                y = lo + (hi - lo - .085) * step / steps
                f.bar(g, 'Detail | stair lights', METAL, l, r, y, y + .085, -.275, -.16)
            last = hi
        f.panel(g, 'Shell | end panels', LIGHT, a, b, last, ROOF - .53)
        for j in (0, .25, .75):
            u = a + pitch * j
            f.panel(g, 'Detail | precast joints', GREY, u, u + .016, .58, ROOF - .53, .01)
        for j in range(10):
            y = PODIUM + STOREY * j - .10
            # Keep the joint out of the glazed slots.
            for l, r in ((a, mid - .29), (mid + .29, b)):
                f.panel(g, 'Detail | floor joints', GREY, l, r, y, y + .022, .016)


def gallery_wall(g, f, bays, outer, top=TERRACE):
    """Glazed common rooms at the ends of the wings and on the connecting bar."""
    ground_bays(g, f, .58, PODIUM, GREY, pitch=3.8, panel_fraction=.78)
    run = f.length / bays
    for k in range(8):
        lo = PODIUM + STOREY * k
        hi = lo + STOREY
        f.bar(g, 'Shell | link beams', DARK, 0, f.length, lo, lo + .32, -.12, .15)
        for i in range(bays):
            a, b = i * run, (i + 1) * run
            is_orange = outer and (i in (1, 2, 3, 4)) and bays == 6
            opening = a + (.39 if is_orange else .47)
            f.bar(g, 'Shell | cross gallery fins', LIGHT if not is_orange else DARK,
                  a, opening, lo + .32, hi, -.22, .27)
            f.panel(g, 'Shell | gallery sill', ORANGE if is_orange else GREY,
                    opening, b, lo + .32, lo + 1.11)
            f.panel(g, 'Shell | gallery lintels', LIGHT, opening, b, hi - .19, hi)
            window(g, f, opening, b, lo + 1.11, hi - .19, 3 * i + k)
            if is_orange:
                f.bar(g, 'Detail | orange end trim', BRONZE, opening, b,
                      lo + .34, lo + .395, .007, .065)
            if not outer:
                f.bar(g, 'Shell | shade blade', LIGHT, opening, b, hi - .245, hi - .15, -.04, .53)
    f.bar(g, 'Shell | gallery cornice', LIGHT, 0, f.length, top - .19, top + .13, -.12, .31)


def entrance(g, b, sign):
    # The game supplies the paving, steps/ramp, glass doors and internal lining.
    # Keep the shared 1.30 m half opening, two column axes and overhead clearance.
    z = b.front
    jamb = 1.30
    facade = Face((0, z), (b.width * .5, z))
    for side in (-1, 1):
        left, right = sorted((side * 6.95, side * b.width * .5))
        ground_bays(g, Face((left, z), (right, z)), .58, PODIUM, GREY, pitch=4.15, panel_fraction=.73)
        left, right = sorted((side * 6.95, side * jamb))
        facade.panel(g, 'Shell | portal base', 'Foundation', left, right, -.045, .58)
        facade.panel(g, 'Shell | entrance stone', LIGHT, left, right, .58, 2.96)
        x = side * jamb
        lining = [facade.point(x, y, v) for y, v in ((.56, 0), (.56, -.26), (2.96, -.26), (2.96, 0))]
        g.face('Shell | vestibule returns', 'Shadow', lining if side < 0 else lining[::-1])
        l, r = sorted((side * 5.54, side * 6.95))
        facade.bar(g, 'Shell | plaque backing', GREY, l, r, .58, PODIUM, -.014, .2)
        for y in (1.13, 3.19):
            facade.panel(g, 'Detail | stone joints', 'Shadow', l, r, y, y + .016, .209)
        for i in range(11):
            x = side * (3.99 + i * .136)
            facade.bar(g, 'Detail | vestibule fins', BRONZE, x - .031, x + .031, .58, 3.02, .002, .148)
    facade.panel(g, 'Shell | lintel', LIGHT, -6.95, 6.95, 2.96, PODIUM)
    g.face('Shell | door soffit', 'Shadow', ((-jamb, z, 2.96), (-jamb, z + .26, 2.96),
                                            (jamb, z + .26, 2.96), (jamb, z, 2.96)))

    def lettering(geo, text, origin, height, material, **options):
        chinese = text == b.chinese
        sign(geo, text, (0, origin[1], 3.78 if chinese else 3.474),
             .34 if chinese else .122, material, **options)

    portal(g, b, lettering, material=METAL, accent=GREY)
    for x in (-4.35, 4.35):
        g.prism('Detail | column insets', BRONZE, (x, b.front - 2.36, 1.68), (.29, .029, 2.64))
    g.prism('Detail | orange reveal', ORANGE, (0, b.front - 3.044, 3.22), (9.94, .038, .088))
    # Building number integrated into the stone jamb, clear of glazing.
    x = -6.245
    g.prism('Shell | number plaque', ORANGE, (x, z - .241, 2.26), (1.26, .105, 1.58), .028)
    sign(g, '13', (x, z - .312, 2.31), .72, 'SignIvory', max_span=1.11)
    g.prism('Detail | plaque edge', BRONZE, (x, z - .305, 1.61), (1.11, .04, .034))
    # Only legible at short distance. Keep the board and the canopy in the base mesh.
    g.parts['Detail | lettering'] = g.parts.pop('Shell | sculpted lettering')


def connector(g, b, court):
    x0, x1 = court.link - court.link_width / 2, b.width / 2
    y0, y1 = -b.front, court.span + b.front
    mid = (y0 + y1) * .5
    _, east, _, inner = perimeter(x0, x1, y0, y1)
    gallery_wall(g, east, 6, True)
    gallery_wall(g, inner, 6, False)
    g.prism('Shell | sun terrace', 'StoneLight', (court.link, mid, TERRACE + .05),
            (court.link_width, court.gap, .20))
    for f in (east, inner):
        f.bar(g, 'Shell | terrace kerb', GREY, 0, f.length, TERRACE + .14, TERRACE + .46, -.42, .07)
        balustrade(g, f, 0, f.length, TERRACE + .15, high=True)
    for n in range(1, 12):
        y = y0 + n * (y1 - y0) / 12
        g.prism('Detail | paver lines', GREY, (court.link, y, TERRACE + .155), (8.17, .022, .011))
    # Small plant bank fenced off from the accessible cross-terrace.
    for j in range(3):
        y = mid + (j - 1) * 2.8
        vent(g, x1 - 1.69, y, TERRACE + .15, 1.45)
    for x in (x1 - 2.9, x1 - .6):
        g.prism('Shell | screen frame', 'Alloy', (x, mid, TERRACE + .77), (.094, 8.74, 1.24))
        for j in range(11):
            g.prism('Detail | screen barges', GREY, (x - .063, mid, TERRACE + .26 + j * .1),
                    (.07, 8.7, .044))
    for i in (-1, 1):
        y = mid + i * 6.4
        x = x0 + 1.8
        g.prism('Shell | terrace seat', GREY, (x, y, TERRACE + .34), (.57, 2.7, .38))
        for j in range(5):
            g.prism('Detail | bench slats', 'Wood', (x + (j - 2) * .117, y, TERRACE + .565),
                    (.096, 2.83, .07))


def vent(g, x, y, base, size):
    """Louvred exhaust cowl with a raised weather cap."""
    g.prism('Shell | cowl foot', GREY, (x, y, base + .125), (size, size, .25))
    g.prism('Shell | vents', METAL, (x, y, base + .53), (.79 * size, .79 * size, .56))
    g.prism('Shell | cowl caps', LIGHT, (x, y, base + .88), (size, size, .14))
    for i in range(3):
        g.prism('Detail | vent blades', 'Alloy', (x, y, base + .35 + i * .15),
                (.9 * size, .9 * size, .052))


def thermal_array(g, x, y, base, count):
    """South-facing thermal collectors with a manifold, feet and insulated return."""
    span = count * 1.74
    low, high = base + .24, base + 1.15
    left, right = x - span * .5, x + span * .5
    for dy, h in ((-1.12, low), (1.12, high)):
        g.prism('Shell | plant rail', 'Alloy', (x, y + dy, h - .11), (span + .14, .13, .16))
        for j in range(count + 1):
            u = left + j * 1.74
            g.prism('Detail | collector legs', 'Alloy', (u, y + dy, (base + h - .12) / 2),
                    (.087, .13, h - base - .12))
            g.prism('Detail | plant pads', GREY, (u, y + dy, base + .058), (.27, .39, .116))
    for j in range(count):
        a = left + j * 1.74
        b = a + 1.68
        g.sheet('Shell | solar collectors', METAL,
                [(a, y - 1.12, low), (b, y - 1.12, low), (b, y + 1.12, high), (a, y + 1.12, high)], .075)
        for u in (a, b - .046):
            g.sheet('Detail | collector trims', 'Alloy', [(u, y - 1.12, low + .022),
                    (u + .046, y - 1.12, low + .022), (u + .046, y + 1.12, high + .022),
                    (u, y + 1.12, high + .022)], .047)
        for k in range(8):
            u = a + .11 + k * .192
            g.face('Detail | absorber strips', DARK, ((u, y - 1.12, low + .009),
                   (u + .13, y - 1.12, low + .009), (u + .13, y + 1.12, high + .009),
                   (u, y + 1.12, high + .009)))
    for dz, r, mat in ((0, .096, 'Alloy'), (-.26, .053, BRONZE)):
        g.rod('Detail | manifold', mat, (left - .19, y + 1.16, high + dz),
              (right + .12, y + 1.16, high + dz), r)
    g.rod('Detail | downlead', 'Alloy', (left - .19, y + 1.16, high),
          (left - .19, y + 1.16, base), .083)


def roof_plant(g, b, y, north):
    half = b.width * .5
    base = ROOF - .24
    g.prism('Shell | zinc deck', 'RoofZinc', (0, y, base - .145), (b.width, b.depth, .29))
    for i, f in enumerate(perimeter(-half, half, y + b.front, y - b.front)):
        f.bar(g, 'Shell | parapet', LIGHT, 0, f.length, base - .29, ROOF, -.22, .33)
        f.bar(g, 'Detail | folded coping', 'Alloy', 0, f.length, ROOF, ROOF + .061, -.25, .36)
        if i % 2 == 0:
            for k in range(1, 70):
                u = f.length * k / 70
                f.panel(g, 'Detail | coping joints', GREY, u, u + .021, base - .29, ROOF, .343)
    # Raised service way separates the uncluttered southern roof field from the collectors.
    g.prism('Shell | service way', GREY, (0, y - 1.12, base + .085), (67.9, 1.35, .17))
    for dy in (-1.72, -.52):
        g.prism('Detail | kerbs', LIGHT, (0, y + dy, base + .21), (67.98, .115, .14))
    for x in (-25.9, 24.45):
        h = 2.21 if (x > 0) == north else 1.78
        width = 8.1 if x < 0 else 10.9
        g.prism('Shell | lift penthouse', GREY, (x, y + 4.59, base + h * .5),
                (width, 8.41, h), .1)
        g.prism('Shell | plant cap', LIGHT, (x, y + 4.59, base + h + .088),
                (width + .41, 8.7, .176), .07)
        g.prism('Shell | plant door', METAL, (x - 1.8, y + .37, base + .48 * h),
                (1.22, .101, .96 * h))
        g.prism('Detail | door reveal', 'Alloy', (x - 1.8, y + .308, base + .46 * h),
                (1.02, .051, .86 * h))
        g.prism('Shell | intake', METAL, (x + 1.44, y + .376, base + .56 * h), (3.13, .083, 1.13))
        for k in range(7):
            g.prism('Detail | plant louvres', 'Alloy', (x + 1.44, y + .25, base + .56 * h - .46 + k * .15),
                    (3.04, .22, .055))
        if north == (x < 0):
            vent(g, x + 1.7, y + 6.3, base + h + .176, 1.41)
        else:
            # Storage cylinder and two cradles alongside the stair bulkhead.
            v = y + 4.77
            g.rod('Shell | tank', 'Alloy', (x - 2.36, v, base + h + .92),
                  (x + 2.36, v, base + h + .92), .62, 16)
            for dx in (-1.72, 1.72):
                g.prism('Detail | saddles', METAL, (x + dx, v, base + h + .4), (.21, 1.13, .45))
                g.rod('Detail | tank straps', GREY, (x + dx - .065, v, base + h + .92),
                      (x + dx + .065, v, base + h + .92), .652, 16)
    for n in range(9):
        vent(g, (n - 4) * 7.41, y - 2.51, base, .98)
    for x in (-15.54, -7.94, 7.94, 15.54):
        vent(g, x, y + .41, base, 1.12)
    thermal_array(g, -10.95, y + 4.75, base, 7 if north else 8)
    thermal_array(g, 9.74, y + 4.75, base, 8 if north else 6)
    # Roof expansion joint turns around the centre access hatch.
    for side in (-1, 1):
        g.prism('Detail | roof joints', GREY, (side * 1.12, y + side * 5.65, base + .06), (.33, 8.08, .12))
    g.prism('Detail | hatch', LIGHT, (1.08, y - 4.63, base + .16), (1.49, 2.08, .32))
    g.prism('Detail | hatch cover', METAL, (1.08, y - 4.63, base + .37), (1.57, 2.16, .1))


def wing(g, b, court, north):
    y = court.span if north else 0
    half = b.width * .5
    join = half - court.link_width
    south, east, back, west = perimeter(-half, half, y + b.front, y - b.front)
    outer = back if north else south
    inner = Face((-half, y + b.front), (join, y + b.front)) if north else Face(
        (join, y - b.front), (-half, y - b.front))
    if north:  # The south podium and its doorway are built together in entrance().
        ground_bays(g, outer, .58, PODIUM, GREY, pitch=4.15, panel_fraction=.73)
    ground_bays(g, inner, .58, PODIUM, GREY, pitch=4.19, panel_fraction=.74)
    elevation(g, outer, False, int(north) + 3)
    elevation(g, inner, True, int(north) + 8)
    flanks(g, west, int(north))
    # The east end is partly opaque, partly glazed, continuing into the link.
    pivot = (half, y)
    solid, lit = Face(east.start, pivot), Face(pivot, east.end)
    if north:
        solid, lit = lit, solid
    flanks(g, solid, int(north) + 1)
    gallery_wall(g, lit, 3, True)
    lit.wall(g, 'Shell | end panel', LIGHT, TERRACE + .13, ROOF - .53)
    # Both shared terraces open to the tenth-storey access gallery.
    opening = Face(inner.end, south.end) if north else Face(back.start, inner.start)
    opening.panel(g, 'Shell | lift surround', GREY, 0, 1.47, TERRACE, ROOF - .53)
    opening.panel(g, 'Shell | lift surround', GREY, 1.47, 7.6, TERRACE + 2.75, ROOF - .53)
    opening.panel(g, 'Shell | lift surround', GREY, 7.6, 9, TERRACE, ROOF - .53)
    window(g, opening, 1.47, 7.6, TERRACE, TERRACE + 2.75, 0, door=True)


def model(b, sign):
    court = Court(b.id, b.width, b.depth)
    if (b.id, b.width, b.depth, b.height, court.span, court.link, court.gap) != (
            KEY, 69., 23., ROOF, 46., 30., 23.):
        raise ValueError('Residence 13 requires the 69 × 23 × 34.5 layout, span 46, east link 30')
    geo = Geometry()

    def assemble(name, make, *args):
        unit = Geometry()
        make(unit, *args)
        for part, faces in unit.parts.items():
            layer, kind = part.split(' | ', 1)
            geo.parts[f'{layer} | {name} · {kind}'] = faces

    for north, name in ((False, 'South'), (True, 'North')):
        assemble(name, wing, b, court, north)
        assemble(name + ' roof', roof_plant, b, court.span if north else 0, north)
    assemble('East link', connector, b, court)
    assemble('Lobby', entrance, b, sign)
    return geo


def update_only(path: Path, b, arch):
    """Edit the existing authoring collection in place. Never rebuild its neighbours."""
    bpy.ops.wm.open_mainfile(filepath=str(path), use_scripts=False)
    bpy.context.preferences.filepaths.save_version = 0
    scene = bpy.context.scene
    collection = bpy.data.collections['FCX_' + KEY]
    origin, = (o for o in collection.objects if o.get('Building ID') == KEY)
    meshes = [obj for obj in collection.objects if obj.type == 'MESH' and obj.parent == origin]
    if not meshes or any(len(obj.users_collection) != 1 for obj in meshes):
        raise ValueError('Unexpected dorm-m mesh ownership')
    if any(bpy.data.objects.get(n) for n in ('Shell', 'Fittings', 'FCX_' + KEY)):
        raise ValueError('FBX export names are already taken in the authoring file')

    materials = {m.name[4:]: m for m in bpy.data.materials if m.name.startswith('FCX_')}
    add_material(materials)
    g = model(b, arch.sign_sculptor(None))
    for obj in meshes:
        mesh = obj.data
        bpy.data.objects.remove(obj, do_unlink=True)
        if not mesh.users:
            bpy.data.meshes.remove(mesh)
    origin['CampusLayout dimensions (W/D/H)'] = (b.width, b.depth, b.height)
    origin['CampusLayout yaw'] = b.yaw
    origin.rotation_euler.z = -math.radians(b.yaw)
    for name, faces in sorted(g.parts.items()):
        obj = g.object_for(name, faces, materials, collection)
        obj.parent = origin
    counts, slots = arch.export_building(scene, b, g, materials)
    if set(counts) != {'Shell', 'Fittings'} or min(counts.values()) <= 0:
        raise ValueError(f'Invalid LOD components: {counts}')
    bpy.context.view_layer.objects.active = origin
    bpy.ops.wm.save_as_mainfile(filepath=str(path), compress=True)
    print('DORM13', counts, 'materials', slots, 'authoring parts', len(g.parts), flush=True)
