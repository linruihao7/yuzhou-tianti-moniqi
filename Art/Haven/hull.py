"""Haven pressure modules. X follows the ring, +Y faces the gallery, +Z the city."""

from collections import defaultdict
from math import cos, pi, sin


def _skin(g, rings, paint, caps):
    """Connect CCW meridians. A paint strip can change material at each chine."""
    n = len(rings[0])
    faces = defaultdict(list)
    points = [p for ring in rings for p in ring]
    for k, band in enumerate(paint):
        for j in range(n):
            a = k * n + j
            b = k * n + (j + 1) % n
            mat = band if isinstance(band, str) else band[j]
            faces[mat].append((a, b, b + n, a + n))
    # Use a radial fan on the pressure walls, including the recessed waist.
    for start, mat in zip((0, len(points) - n), caps):
        if not mat:
            continue
        centre = len(points)
        points.append(tuple(sum(p[i] for p in points[start:start+n])/n for i in range(3)))
        for j in range(n):
            a, b = start + j, start + (j + 1) % n
            faces[mat].append((centre, a, b) if start else (centre, b, a))
    for mat, polygons in faces.items():
        ids = dict.fromkeys(i for face in polygons for i in face)
        indices = {i: k for k, i in enumerate(ids)}
        g.mesh([points[i] for i in indices],
               [tuple(indices[i] for i in face) for face in polygons], mat)


def _outline(w, h, r):
    return ((w-r, h), (-w+r, h), (-w, h-r), (-w, -h+r),
            (-w+r, -h), (w-r, -h), (w, -h+r), (w, h-r))


def _panel(g, side, x, y, w, h, bevel, layers, trim, centre, roof=False):
    """Rebated ports with a sloping outer bezel and a return down to the pane."""
    rings = []
    for depth, inset in layers:
        shape = _outline(w-inset, h-inset, min(bevel, (h-inset)*.75, (w-inset)*.75))
        if roof:
            rings.append([(x+u, side*depth, y-side*v) for u, v in shape])
        else:
            rings.append([(x+side*u, y+v, side*depth) for u, v in shape])
    _skin(g, rings, trim, (None, centre))


def _vessel(g, garden, accent):
    # Section through one shoulder, starting on the recessed equatorial window belt.
    curve = [(.54, 1.028), (.61, 1.082), (.665, 1.082), (.70, 1.111),
             (.78, 1.111), (.93, 1.083), (1.111, 1.015), (1.261, .891),
             (1.36, .722), (1.397, .53)]
    tiles = ['titanium', 'brass', 'ink', accent, 'pearl', 'porcelain',
             'aqua' if garden else 'porcelain', 'teal' if garden else 'pearl', 'steel']
    section = (curve[::-1] + [(-y, z) for y, z in curve] +
               [(-y, -z) for y, z in curve[::-1]] + [(y, -z) for y, z in curve])
    row = tiles[::-1] + ['leaf' if garden else 'ink'] + tiles + ['slate']
    # The end bands swell before stepping down onto each flexible bellows.
    end = [(1.785, 1), (1.833, 1.037), (1.927, 1.037), (1.962, 1.008),
           (2.066, .992), (2.176, .895)]
    finish = ['steel', 'porcelain', 'brass', accent, 'pearl']
    stations = [(-x, s) for x, s in end[::-1]] + end
    _skin(g, [[(x, y*s, z*s) for y, z in section] for x, s in stations],
          finish[::-1] + [row*2] + finish, ('slate', 'slate'))


def _airlocks(g, accent):
    # Closed bulkheads remain visible on either edge of an unfinished wheel.
    for s in (-1, 1):
        # Shear the tunnel towards the rim centre without tilting its end plates.
        steps = [(2.152, 0, .857), (2.252, -.036, .737), (2.574, -.148, .574)]
        loops = [[(x*s, r*cos(i*pi/6), dz+s*r*sin(i*pi/6)) for i in range(12)]
                 for x, dz, r in steps]
        _skin(g, loops, ['steel', 'ink'], (None, 'slate'))
        g.ring((2.337*s, 0, -.059), (s, 0, 0), .635, .73, .073, 'titanium', 12)
        g.ring((2.567*s, 0, -.148), (s, 0, 0), .431, .592, .092, 'brass', 12)
        g.cyl((2.566*s, 0, -.148), (2.595*s, 0, -.148), .44, accent, 12)
        g.box((2.599*s, .008, -.148), (.019, .647, .036), 'ink')
        for t in (-1, 1):
            g.box((2.181*s, t*1.013, 0), (.054, .117, .67), 'titanium')
            g.box((2.213*s, t*1.013, 0), (.019, .055, .375), 'mint')


def _bays(g, garden, variant):
    for s in (-1, 1):
        for i in range(6):
            x = (i-2.5)*.58
            choice = (i*3 + variant + (1 if s > 0 else 0)) % 7
            shade = ('aqua', 'honey', 'glass', 'ice', 'honey', 'glass', 'honey')[choice]
            if garden:
                shade = ('aqua', 'mint', 'teal', 'mint', 'aqua', 'mint', 'aqua')[choice]
            _panel(g, s, x, .006 if garden else .161, .251, .464 if garden else .285,
                   .107 if garden else .079, ((1.025, 0), (1.095, .034), (1.054, .059)),
                   ('pearl' if garden else 'steel', 'slate'), shade)
            if garden:
                g.beam((x-.186, -.22, 1.067*s), (x+.186, .18, 1.067*s), .03, 'brass')
            else:
                if choice in (0, 1, 3, 6):
                    g.box((x-.048, .162, s*1.068), (.027, .474, .038), 'titanium')
                lamp = ('glass', 'honey', 'ice', 'glass', 'aqua', 'honey', 'glass')[choice]
                _panel(g, s, x, -.316, .232, .116, .046, ((1.024, 0), (1.064, .026)),
                       ('titanium',), lamp)
        for j in (-2, 0, 2):
            g.box((j*.58, 0, 1.052*s), (.049, 1.17, .079), 'brass' if garden else 'pearl')


def _conservatory(g, style, variant):
    # The transfer port carries a low, twin-ridged light well under its service rails.
    if style == 2:
        arch = [(.765*cos(pi*i/10), 1.237+.541*sin(pi*i/10)) for i in range(11)]
    else:
        half = [(.765, 1.237), (.687, 1.445), (.587, 1.547),
                (.359, 1.693), (.251, 1.693), (0, 1.525)]
        arch = half + [(-z, y) for z, y in half[-2::-1]]
    for s in (-1, 1):
        def ribs(x, lift):
            return [(x, s*(y+lift), -s*z) for z, y in arch]

        bands = [[('teal' if j in (0, 9) else
                   'leaf' if j in (1, 8) else
                   'glass' if (j+i+variant) % 6 == 0 else 'aqua')
                  for j in range(10)] + ['slate'] for i in range(6)]
        _skin(g, [ribs(i*.55, 0) for i in range(-3, 4)], bands, ('teal', 'teal'))
        for j in range(-3, 4):
            x = j*.55
            w = .056 if abs(j) == 3 else .029
            _skin(g, [ribs(x-w, .043), ribs(x+w, .043)],
                  ['porcelain' if j % 2 else 'brass'], ('steel', 'steel'))
        for z in ((0,) if style == 2 else (-.305, .305)):
            y = 1.792 if style == 2 else 1.709
            g.box((0, s*y, z), (3.47, .094, .21), 'porcelain', bevel=.032)
            g.box((0, s*(y+.045), z), (2.78, .025, .082), 'mint')


def _clerestory(g, style, variant):
    # Gallery backing on j=0 starts at Y=1.579. Keep all crown furniture below it.
    for s in (-1, 1):
        _panel(g, s, 0, 0, 1.757, .639, .237,
               ((1.314, 0), (1.459, .066), (1.478, .12), (1.411, .16)),
               ('porcelain', 'brass', 'steel'), 'ink', True)
        # Round air recycler beside the roof lights. Alternate sides by build batch.
        direction = 1 if variant % 2 else -1
        x = 1.051*direction
        g.cyl((x, s*1.403, 0), (x, s*1.495, 0), .456, 'pearl', 20, .405)
        g.ring((x, s*1.502, 0), (0, s, 0), .299, .394, .062, 'brass', 20)
        g.cyl((x, s*1.493, 0), (x, s*1.52, 0), .312, 'aqua' if style == 2 else 'glass', 16)
        if style == 3:
            for z in (-.17, -.057, .057, .17):
                g.box((x, 1.534*s, z), (.54 if abs(z) < .1 else .427, .037, .041), 'steel')
        else:
            g.cyl((x, s*1.519, 0), (x, s*1.558, 0), .169, 'mint', 12, .116)
        count = 4 if style == 2 else 3
        for i in range(count):
            x = (-1.484+(i+.5)*1.99/count)*direction
            mat = ('honey', 'glass', 'ice', 'aqua')[(i+variant)%4]
            _panel(g, s, x, 0, .93/count, .399, .083,
                   ((1.41, 0), (1.505, .034), (1.46, .062)), ('pearl', 'steel'), mat, True)
            g.box((x, 1.476*s, -.103), (1.79/count, .034, .042), 'titanium')


def build(g, form, style, variant):
    garden = form == 'Greenhouse'
    accent = 'teal' if style == 2 else 'copper'
    g.part('PressureHull')
    _vessel(g, garden, accent)
    g.part('TransferLocks')
    _airlocks(g, accent)
    g.part('WindowBays')
    _bays(g, garden, variant)
    if garden:
        g.part('WinterGardens')
        _conservatory(g, style, variant)
    else:
        g.part('RoofLanterns')
        _clerestory(g, style, variant)
