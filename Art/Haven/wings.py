"""Rotating suburbs in the wheel's own frame. The hull socket faces +Z."""
from math import cos, sin, tau


Y, Z = (0, 1, 0), (0, 0, 1)


def _loft(g, rings, mat):
    """Closed sections, listed anticlockwise as seen from the last section."""
    n = len(rings[0])
    end = n * (len(rings) - 1)
    faces = [tuple(reversed(range(n))), tuple(range(end, end + n))]
    for i in range(0, end, n):
        for j in range(n):
            a, b = i + j, i + (j + 1) % n
            faces.append((a, b, b + n, a + n))
    g.mesh([v for ring in rings for v in ring], faces, mat)


def _pod(g, x, y, sections, mat, corner=.32):
    # Rounded octagonal sections keep a wide flat landing for handrails.
    c = 1 - corner
    outline = ((1, c), (c, 1), (-c, 1), (-1, c),
               (-1, -c), (-c, -1), (c, -1), (1, -c))
    _loft(g, [[(x + u * w, y + v * h, z) for u, v in outline]
              for z, w, h in sections], mat)


def _dome(g, x, z, r, floor, rise, ribs, steps, glass):
    # The glass and the mullions share their meridian samples. Stop short
    # of the pole so the oculus has a flat seat and no sliver triangles.
    angles = [1.40 * j / steps for j in range(steps + 1)]
    def point(a, b):
        return (x + r * cos(a) * cos(b), floor + rise * sin(b),
                z - r * sin(a) * cos(b))
    n = ribs * 3
    _loft(g, [[point(tau * i / n, b) for i in range(n)] for b in angles], glass)
    for i in range(ribs):
        a = tau * i / ribs
        for b, c in zip(angles, angles[1:]):
            g.beam(point(a, b), point(a, c), .034 * r, "brass" if i % 2 else "pearl")
    # Two real horizontal maintenance bands break up the large panes.
    for j in ([1, 4] if steps>5 else [1]):
        b=angles[j]
        y=floor+rise*sin(b)
        radius=r*cos(b)
        g.ring((x,y,z),Y,radius-.019,radius+.014,.024,"brass" if j==1 else "titanium",n)
    if steps>5:
        for i in range(ribs):
            p=point(tau*i/ribs,angles[1])
            g.cyl((p[0],p[1]-.064,p[2]),(p[0],p[1]+.065,p[2]),.038,"steel",6)
            g.cyl((p[0],p[1]+.063,p[2]),(p[0],p[1]+.076,p[2]),.027,"honey",6)
    top = floor + rise
    g.cyl((x, top - .06, z), (x, top + .018, z), r * .205, "brass", 12, r * .163)
    g.cyl((x, top + .012, z), (x, top + .046, z), r * .126, "mint", 12)


def _garden(g):
    # Leave light between the pods. The ring runs below their equators,
    # giving the observer a view through the conservatory from either side.
    z = 4.95
    g.part("Garden airlock")
    _pod(g, 0, 0, [(.96, .87, .66), (1.27, .79, .66),
                    (1.77, .46, .41), (3.84, .40, .36)], "steel")
    _pod(g, 0, 0, [(1.14, .88, .68), (1.26, .85, .68)], "brass")
    for d in (-1, 1):
        g.beam((d*.68, .03, 1.28), (d*1.92, .03, 3.13), .21, "porcelain")
        g.beam((d*.67, .19, 1.29), (d*1.88, .19, 3.11), .064, "copper")
    g.part("Water main")
    for y, inner, outer, depth, mat in (
        (-.09, 2.30, 2.87, .43, "leaf"), (.12, 2.29, 2.91, .10, "pearl"),
        (-.29, 2.26, 2.92, .13, "steel"), (-.10, 2.86, 2.90, .081, "mint"),
        (-.09, 2.20, 2.32, .15, "brass")):
        g.ring((0, y, z), Y, inner, outer, depth, mat, 48)
    for i in range(6):
        a = tau * i / 6
        x, dz = 2.56 * cos(a), 2.56 * sin(a)
        g.cyl((x*.48, -.16, z+dz*.48), (x, -.16, z+dz), .18, "pearl", 8)
        g.beam((x*.49, .065, z+dz*.49), (x, .065, z+dz), .073, "teal")
    g.part("Palm house")
    def bowl(x, dz, r, n):
        def layer(y0, y1, a, b, mat):
            g.cyl((x, y0*r, dz), (x, y1*r, dz), r*a, mat, n, r*b)
        layer(-.79, -.56, .42, .81, "teal")
        layer(-.61, -.31, .76, .97, "porcelain")
        layer(-.32, .27, .95, .97, "glass")
        layer(-.34, -.24, .99, 1.01, "brass")
        layer(.14, .31, 1.025, .94, "porcelain")
        layer(.29, .35, .95, .93, "leaf")
        layer(-.83, -.78, .29, .44, "brass")
        layer(-.84, -.82, .19, .19, "mint")
    bowl(0, z, 1.53, 36)
    _dome(g, 0, z, 1.406, .52, 1.24, 12, 7, "aqua")
    g.ring((0, -.052, z), Y, 1.44, 1.49, .055, "mint", 36)
    g.part("Seed vaults")
    for i in range(6):
        a = tau * i / 6
        x, dz = 2.56 * cos(a), z + 2.56 * sin(a)
        bowl(x, dz, .874, 16)
        _dome(g, x, dz, .80, .302, .67, 6, 4, "teal" if i % 2 else "aqua")
    g.part("Reflector petals")
    # Broad, cupped blades returning around the perimeter of each opening.
    for i in range(6):
        a = tau * (i+.5) / 6
        for side in (-1, 1):
            rings = []
            for dist, bend, width, y in ((1.41, .08, .06, .24), (2.12, .16, .13, .31),
                                         (2.70, .21, .16, .45), (3.17, .11, .071, .66),
                                         (3.35, .026, .021, .72)):
                ring = []
                for t, h in ((-1,-1), (1,-1), (1,1), (-1,1)):
                    offset = bend*side + width*t
                    ring.append((dist*cos(a)+offset*sin(a), y+h*.048,
                                 z+dist*sin(a)-offset*cos(a)))
                rings.append(ring)
            _loft(g, rings, "porcelain" if side > 0 else "pearl")
            g.beam(rings[1][2], rings[2][2], .046, "brass")
            g.beam(rings[2][2], rings[3][2], .046, "brass")
        g.cyl((2.67*cos(a), .025, z+2.67*sin(a)),
              (2.67*cos(a), .46, z+2.67*sin(a)), .15, "titanium", 8)
        g.cyl((2.67*cos(a), .45, z+2.67*sin(a)),
              (2.67*cos(a), .56, z+2.67*sin(a)), .09, "honey", 8)


def _gate(g, x):
    # A recessed pressure door sits behind the projecting capture collar.
    g.cyl((x, 0, 7.12), (x, 0, 7.54), .87, "steel", 24, .743)
    for z, inner, outer, depth, mat in (
        (7.43, .63, .90, .16, "slate"), (7.54, .62, .833, .10, "brass"),
        (7.61, .60, .77, .16, "ink"), (7.72, .575, .823, .17, "porcelain"),
        (7.82, .574, .79, .055, "brass"), (7.75, .538, .61, .053, "ice"),
        (7.56, .268, .35, .103, "titanium")):
        g.ring((x, 0, z), Z, inner, outer, depth, mat, 24)
    g.cyl((x, 0, 7.53), (x, 0, 7.562), .509, "ink", 24)
    g.cyl((x, 0, 7.55), (x, 0, 7.59), .253, "teal", 12)
    g.box((x, 0, 7.594), (.035, .46, .025), "brass")
    for i in range(8):
        a = tau * i / 8
        c, s = cos(a), sin(a)
        g.beam((x+.68*c, .68*s, 7.846), (x+.865*c, .865*s, 7.846),
               .117, "steel")
        g.cyl((x+.732*c, .732*s, 7.89), (x+.732*c, .732*s, 7.924),
              .036, "amber" if i % 2 else "honey", 8)


def _terminal(g):
    g.part("Forked concourse")
    _pod(g, 0, 0, [(.96, 1.83, .74), (1.35, 1.81, .76),
                    (1.89, 1.45, .54)], "steel")
    _pod(g, 0, 0, [(1.19, 1.86, .762), (1.30, 1.85, .776)], "brass")
    _pod(g, 0, 0, [(1.70, .69, .51), (2.25, .55, .45),
                    (2.63, .28, .22)], "porcelain")
    g.box((0, .48, 2.05), (.63, .086, .34), "glass", .03)
    for d in (-1, 1):
        g.cyl((d*.98, 0, 1.37), (d*2.94, 0, 4.95), .425, "slate", 12)
        for up in (-1, 1):
            g.beam((d*.57, up*.43, 1.57), (d*2.39, up*.43, 4.78), .22, "pearl")
            g.beam((d*1.55, up*.39, 1.40), (d*3.54, up*.39, 4.69), .19, "brass")
            def point(k, side):
                return (d*(1.08+.47*side+1.77*k), up*.43, 1.54+2.99*k)
            for i in range(5):
                sign = (-1)**i
                g.beam(point(i/5, sign), point((i+1)/5, -sign), .074, "steel")
        g.beam((d*.54, -.05, 2.03), (d*1.96, -.05, 5.52), .14, "copper")
    for d in (-1, 1):
        x = d*2.90
        g.part("Port apron" if d < 0 else "Starboard apron")
        _pod(g, x, 0, [(3.61, .528, .45), (4.13, 1.04, .71),
                        (4.54, 1.255, .79), (6.85, 1.255, .79),
                        (7.32, .91, .785)], "pearl")
        _pod(g, x, 0, [(4.31, 1.191, .775), (4.49, 1.26, .799)], "teal")
        _pod(g, x, 0, [(6.72, 1.272, .80), (6.85, 1.267, .80)], "brass")
        for u in (-1, 1):
            g.box((x+u*1.237, 0, 5.58), (.138, .94, 2.02), "ink", .055)
            g.box((x+u*1.307, 0, 5.60), (.078, .58, 1.93), "steel", .036)
            for j in range(6):
                g.box((x+u*1.37, 0, 4.87+j*.287), (.117, .72, .12),
                      "porcelain" if j != 1 else "amber", .035)
            g.box((x, u*.792, 5.601), (1.636, .13, 2.208), "ink", .048)
            g.box((x, u*.858, 5.591), (1.13, .04, 2.105), "glass")
            for side in (-1, 1):
                rail = x+side*.783
                g.box((rail, u*.88, 5.571), (.162, .19, 2.344), "titanium", .052)
                g.box((rail, u*.978, 5.73), (.074, .028, 1.834), "ice")
                for j in range(4):
                    g.box((x+side*.49, u*.891, 5.0+.418*j), (.095, .038, .20), "porcelain")
                for j in range(2):
                    c = 5.26 + .57*j
                    g.beam((x+side*.295, u*.886, c), (x, u*.886, c+.20), .062, "amber")
            g.box((x, u*.85, 4.292), (1.34, .36, .61), "porcelain", .126)
            g.box((x, u*.995, 4.362), (1.115, .102, .279), "glass", .037)
            g.box((x, u*1.05, 4.393), (.77, .028, .081), "honey")
            g.cyl((x+d*.91, u*.64, 6.98), (x+d*.94, u*1.20, 7.34), .066, "steel", 8)
            g.cyl((x+d*.94, u*1.19, 7.34), (x+d*.94, u*1.31, 7.34), .081, "red", 8)
        g.part("Capture collar L" if d < 0 else "Capture collar R")
        _gate(g, x)


def _terrace(g, x, y, z, side, width):
    # A bowed public gallery with a planted edge and a projecting sunshade.
    def lip(sections, mat):
        rings = []
        for height, w, radius in sections:
            ring = [(x + side*w*width*cos(i*tau/20), y + side*radius*sin(i*tau/20),
                     z + height) for i in range(11)]
            rings.append(ring)
        _loft(g, rings, mat)
    lip([(.015, .77, .29), (.11, .87, .48), (.16, .87, .48)], "porcelain")
    lip([(.157, .83, .45), (.215, .82, .439)], "leaf")
    lip([(.183, .76, .32), (.422, .72, .30)], "aqua")
    lip([(.42, .83, .37), (.465, .81, .35)], "brass")
    for i in (2, 5, 8):
        a = i*tau/20
        g.beam((x+.76*width*cos(a), y+side*.32*sin(a), z+.19),
               (x+.72*width*cos(a), y+side*.30*sin(a), z+.424), .028, "pearl")


def _street(g, row):
    g.part("Garden podium")
    _pod(g, 0, 0, [(.955, 1.82, .78), (1.29, 1.999, 1.08),
                    (1.51, 1.96, 1.085)], "steel")
    _pod(g, 0, 0, [(1.36, 2.01, 1.11), (1.455, 1.99, 1.11)], "brass")
    for d in (-1, 1):
        g.part("West terraces" if d < 0 else "East terraces")
        n = (row + d + 1) % 5
        height = 3 + n
        x = 1.01*d
        y = .13*d * (-1)**row
        for k in range(height):
            z = 1.49 + k*.51
            w = .893 - .095*(k//2)
            h = .925 - .084*(k//2)
            cx = x + d*.058*(k//2)
            _pod(g, cx, y, [(z, w, h), (z+.131, w+.032, h+.031),
                            (z+.181, w+.032, h+.031)], "porcelain", .39)
            _pod(g, cx, y, [(z+.171, w-.062, h-.062), (z+.523, w-.076, h-.076)],
                 "glass" if k % 3 else "teal", .35)
            gallery = d if k == 1 else -d if k == height-1 else 0
            for sign in (-1, 1):
                if sign == gallery:
                    _terrace(g, cx, y+sign*(h-.131), z, sign, w)
                    continue
                for j in (-1, 0, 1):
                    mat = ("honey", "glass", "ice", "aqua", "brass")[(k+j+n+sign)%5]
                    g.box((cx+j*w*.353, y+sign*(h-.064), z+.342),
                          (w*.259, .038, .14), mat)
        roof = 1.49 + height*.51
        _pod(g, cx, y, [(roof, w, h), (roof+.12, w, h),
                        (roof+.24, w-.15, h-.15)], "pearl", .39)
        g.cyl((cx, y, roof+.224), (cx, y, roof+.34), w*.676, "brass", 16)
        g.cyl((cx, y, roof+.33), (cx, y, roof+.42), w*.57, "teal", 16, w*.429)
        g.ring((cx, y, roof+.352), Z, w*.55, w*.648, .036, "ink", 16)
        g.ring((cx, y, roof+.365), Z, w*.567, w*.605, .029, "honey", 16)
        if n >= 2:
            g.cyl((cx, y, roof+.41), (cx, y, roof+.95), .071, "steel", 8, .028)
            g.cyl((cx, y, roof+.92), (cx, y, roof+1.02), .046, "red", 8)
        else:
            g.cyl((cx, y, roof+.41), (cx, y, roof+.521), w*.36, "aqua", 12, w*.23)
            g.cyl((cx, y, roof+.514), (cx, y, roof+.545), w*.199, "pearl", 12)
        # Continuous outboard lift shaft and inboard bridge abutment.
        g.box((1.79*d, y, (1.51+roof)/2), (.245, .393, roof-1.46), "pearl", .082)
        g.box((1.915*d, y, (1.51+roof)/2), (.046, .157, roof-1.65), "brass")
        for k in range(height):
            g.box((1.94*d, y, 1.78+.51*k), (.033, .19, .197), "glass")
            if k == n:
                g.box((1.954*d, y, 1.78+.51*k), (.039, .118, .145), "ice")
    g.part("Skybridge")
    g.box((0, 0, 2.65), (1.16, .50, .361), "glass", .098)
    for z in (2.48, 2.82):
        g.box((0, 0, z), (1.16, .586, .078), "pearl", .025)
    for d in (-1, 1):
        g.box((0, d*.26, 2.65), (.485, .03, .095), "honey")


def build(g, form, style, variant):
    if form == "Signature" and style == 2:
        _garden(g)
    elif form == "Signature" and style == 3:
        _terminal(g)
    elif form == "Street" and style == 3:
        _street(g, variant)
    else:
        raise ValueError((form, style, variant))
