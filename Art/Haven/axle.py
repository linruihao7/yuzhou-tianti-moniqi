"""Haven wheel, local +Y axle. The fixed trunk and the wheel export separately."""

from math import cos, sin, tau


def _point(angle, r, y=0, x=0):
    c, s = cos(angle), sin(angle)
    return (r * s + x * c, y, r * c - x * s)


def _turn(g, profile, mat, n):
    """Lathe a closed counterclockwise (radius, height) section about Y."""
    m = len(profile)
    vertices = [_point(i * tau / n, r, y) for i in range(n) for r, y in profile]
    faces = []
    for i in range(n):
        a, b = i * m, ((i + 1) % n) * m
        for j in range(m):
            k = (j + 1) % m
            faces.append((a + j, b + j, b + k, a + k))
    g.mesh(vertices, faces, mat)


def _rail(g, angle, sections, mat, chamfer=.34):
    """Sweep octagonal or rectangular ribs from the hub out to the rim.

    Each station gives radial distance, lateral and vertical offsets, then
    half width and half height. The end faces close the cut ends of each rib.
    """
    d = 1 - chamfer
    corners = ((-d, -1), (d, -1), (1, -d), (1, d), (d, 1), (-d, 1), (-1, d), (-1, -d))
    if not chamfer:
        corners = ((-1, -1), (1, -1), (1, 1), (-1, 1))
    m = len(corners)
    points = [_point(angle, r, y + v * h, x + u * w)
              for r, x, y, w, h in sections for u, v in corners]
    end = len(points) - m
    faces = [tuple(reversed(range(m))), tuple(range(end, end + m))]
    for i in range(0, end, m):
        for j in range(m):
            k = (j + 1) % m
            faces.append((i + j, i + k, i + m + k, i + m + j))
    g.mesh(points, faces, mat)


def _stator(g, garden, level):
    # Lower shafts plug into the recessed underside of the preceding wheel.
    # The uppermost one instead meets the original station at Y=2.19.
    top = 2.34 if level == 0 else 5.65
    g.part("Keel")
    g.cyl((0, -1.42, 0), (0, top, 0), .77, "slate", n=32)
    g.cyl((0, -.99, 0), (0, .99, 0), 1.29, "steel", n=40)
    g.cyl((0, -1.52, 0), (0, -1.39, 0), .59, "titanium", n=32, r2=.79)
    for i in range(8):
        a = i * tau / 8
        g.cyl(_point(a, .80, 1.32), _point(a, .80, top - .08),
              .114 if i % 2 else .155, "copper" if i % 2 else "pearl", n=8)
    g.part("Induction")
    for sign in (-1, 1):
        # Outer lips only reach over the rotor above and below its running gap.
        g.ring((0, sign * 1.09, 0), (0, 1, 0), .74, 1.63, .18, "ink", n=40)
        g.ring((0, sign * 1.11, 0), (0, 1, 0), 1.57, 1.68, .12, "brass", n=40)
        g.cyl((0, sign * 1.16, 0), (0, sign * 1.46, 0), 1.52, "porcelain", n=40, r2=1.08)
        g.ring((0, sign * 1.45, 0), (0, 1, 0), .86, 1.12, .105, "teal" if garden else "brass", n=32)
        for k in range(12):
            a = tau * k / 12
            g.beam(_point(a, 1.11, sign * 1.44), _point(a, 1.5, sign * 1.18), .09,
                   "titanium" if k % 3 else "brass")
    g.part("ServiceTrunk")
    for y in ([1.79] if not level else [1.89, 3.5, 5.11]):
        g.ring((0, y, 0), (0, 1, 0), .75, 1.02, .20, "titanium", n=24)
        g.ring((0, y, 0), (0, 1, 0), .98, 1.04, .072, "mint" if garden else "honey", n=24)
    if level:
        for i in range(8):
            a, b = i * tau / 8, (i + 1) * tau / 8
            for y in (1.89, 3.5):
                g.beam(_point(a, .95, y), _point(b, .95, y + 1.61), .086, "steel")


def _rotor(g, count, band):
    g.part("Flywheel")
    _turn(g, [(1.39, -.88), (1.91, -.88), (2.23, -.64), (2.23, .64),
              (1.91, .88), (1.39, .88)], "titanium", 56)
    g.ring((0, 0, 0), (0, 1, 0), 2.15, 2.30, .80, "slate", n=56)
    for sign in (-1, 1):
        g.ring((0, sign * .88, 0), (0, 1, 0), 1.56, 1.93, .102, "brass", n=56)
        g.ring((0, sign * .625, 0), (0, 1, 0), 2.08, 2.28, .14, "porcelain", n=56)
    for i in range(2 * count):
        a = tau * (i + .5) / (2 * count)
        g.cyl(_point(a, 2.25, -.6), _point(a, 2.25, .6), .135, band, n=8)


def _rim(g, radius, sectors, band):
    g.part("RimChords")
    # Both rings land on the ceramic shoulders. Keep the sightline through
    # the inward-facing window clear of cross braces except at the seams.
    r, steps = radius - 1.49, 4 * sectors
    for s in (-1, 1):
        y = s * .84
        _turn(g, [(r - .25, y - .095), (r - .14, y - .20), (r + .22, y - .20),
                  (r + .22, y + .20), (r - .14, y + .20), (r - .25, y + .095)],
              "steel", steps)
        g.ring((0, y + s * .195, 0), (0, 1, 0), r - .105, r + .135, .072, "brass", n=steps)
    g.part("RimNodes")
    for j in range(sectors):
        a = j * tau / sectors
        for s in (-1, 1):
            _rail(g, a, [(r + .12, 0, s * .84, .65, .18),
                         (r + .55, 0, s * .84, .46, .148)], "pearl", 0)
        b = a + .5 * tau / sectors
        g.beam(_point(b, r, -.84), _point(b, r, .84), .22, band)
        # Open construction bays on the first wheel expose the diagonal web.
        if sectors == 16 and j % 8 in (3, 4, 5):
            for s in (-1, 1):
                g.beam(_point(a - tau / 32, r, s * .84), _point(a, r - .14, 0), .135, "pearl")
                g.beam(_point(a, r - .14, 0), _point(b, r, s * .84), .135, "pearl")
            g.cyl(_point(a, r - .14, -.83), _point(a, r - .14, .83), .21, "brass", n=8)


def _bypass(g, radius, band):
    # Three bays per gap on wheel one. The lighter bypass follows the original
    # lock centreline while leaving the top and bottom of the truss open.
    g.part("ExposedConduits")
    r, step = radius + .12, tau / 16
    for j in (3, 4, 5, 11, 12, 13):
        a = j * step
        for k in range(-2, 2):
            u, v = a + k * step / 4, a + (k + 1) * step / 4
            g.cyl(_point(u, r), _point(v, r), .255, "titanium", n=12)
        for k in (-2, -1, 0, 1):
            u = a + k * step / 4
            g.cyl(_point(u, r, 0, -.082), _point(u, r, 0, .082), .30,
                  "brass" if k % 2 else band, n=12)
        # Deeper saddles at bay centres form two triangular load paths.
        for s in (-1, 1):
            _rail(g, a, [(radius - .99, 0, .84*s, .39, .132),
                         (radius - .72, 0, .79*s, .284, .122),
                         (r, 0, .22*s, .21, .147)], "porcelain")
            for hand in (-1, 1):
                g.beam(_point(a, r, .15*s, .135*hand),
                       _point(a + hand*step*.5, radius - 1.49, .84*s), .109, "steel")
        # Each span ends at the exposed airlock of the adjacent habitat.
        if j % 8 != 4:
            side = j % 8 - 4
            u = a + side * step * .5
            g.cyl(_point(u, r, 0, -.37*side), _point(u, r, 0, .08*side),
                  .277, "slate", n=16, r2=.51)
            g.ring(_point(u, r, 0, -.058*side), _point(u, 0, 0, 1), .37, .51, .087,
                   "brass", n=16)


def _bridge(g, angle, end, garden, band):
    start = 2.16
    span = end - start
    # Independent pressure tube, recessed glazing and terminal aprons.
    _rail(g, angle, [(start, 0, 0, .62, .56), (start + .98, 0, 0, .41, .39),
                     (end - 1.29, 0, 0, .41, .39), (end, 0, 0, .68, .57)], "slate")
    for s in (-1, 1):
        _rail(g, angle, [(start, 0, .51*s, .40, .18), (start + 1.1, 0, .39*s, .27, .094),
                         (end - 1.1, 0, .39*s, .27, .094), (end, 0, .51*s, .42, .18)], "pearl")
        lane = [(d, 0, s * .486, .098, .023) for d in (start + 1.03, end - 1.03)]
        _rail(g, angle, lane, "aqua" if garden else "brass", 0)
        for j in range(6):
            r = start + 1.08 + (span - 2.16) * j / 6
            width = (span - 2.16) / 6 - .11
            _rail(g, angle, [(d, s * .41, 0, .021, .133) for d in (r, r + width)],
                  "glass" if j % 3 == 1 else ("mint" if garden else "honey"), 0)
    _rail(g, angle, [(end - .75, 0, 0, .55, .56), (end - .33, 0, 0, .84, .96),
                     (end + .13, 0, 0, .93, .96)], band)
    _rail(g, angle, [(end - .42, 0, 0, .83, .934), (end - .30, 0, 0, .88, .981)], "brass")


def _arches(g, a, end, garden):
    # View from the pole: ecological ribs close like petals, freight ribs fork
    # into an outer pair of feet. From the side, each is a bowstring truss.
    start = 2.06
    span = end - start
    for s in (-1, 1):
        rib, trim = [], []
        for i in range(13):
            t = i / 12
            f = sin(t * tau * .5)
            base = .47 + .1 * t if garden else .47 + 1.24 * t**2
            x = s * (base + f * (.12 * span if garden else .057 * span))
            y = .37 + .39 * t + f * (.48 if garden else .26)
            r = start + t * span
            w, h = .26 - .125 * f, .29 - .154 * f
            rib.append((r, x, y, w, h))
            trim.append((r, x, y + h, w * .43, .035))
        for face in (-1, 1):
            _rail(g, a, [(r, x, y * face, w, h) for r, x, y, w, h in rib], "porcelain")
            _rail(g, a, [(r, x, y * face, w, h) for r, x, y, w, h in trim], "brass", 0)
        for i in range(0, 12, 2):
            r, x, y, _, _ = rib[i]
            r2, x2, y2, _, _ = rib[i + 2]
            sign = -1 if i % 4 else 1
            g.beam(_point(a, r, y*sign, x), _point(a, r2, -y2*sign, x2), .119, "steel")
            if i in (2, 6, 10):
                g.beam(_point(a, r, y, x), _point(a, r, -y, x), .156, "titanium")
                for face in (-1, 1):
                    g.beam(_point(a, r, y*face, x), _point(a, r, .32*face, .28*s), .117, "steel")


def build(g, form, style, variant):
    garden = style == 2
    if form == "Stator":
        _stator(g, garden, variant)
        return
    if form != "Frame":
        raise ValueError(form)
    radius, sectors = 12.7 + 5.85 * variant, 16 + 8 * variant
    count = sectors // 4
    band = "teal" if garden else "copper"
    _rotor(g, count, band)
    _rim(g, radius, sectors, band)
    if variant == 0:
        _bypass(g, radius, band)
    g.part("TransitTubes")
    for i in range(count):
        _bridge(g, i * tau / count, radius - 1.49, garden, band)
    g.part("FlyingArches")
    for i in range(count):
        _arches(g, i * tau / count, radius - 1.49, garden)
