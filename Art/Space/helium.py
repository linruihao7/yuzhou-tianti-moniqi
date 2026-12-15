"""Heliostat and curved shell masters. Local X follows the orbit, -Z faces the star.
All dimensions in exhibit units. The polar aperture and construction cuts are
empty slots in the client layout, never painted onto the spherical panels.
"""
from math import pi, sin, cos


def keys():
    return ['HCollector', 'HRelay'] + ['HShell' + str(i) for i in range(8)]


def build(g, key, lod):
    if key.startswith('HShell'):
        shell(g, int(key[6:]), lod)
    elif key in ('HCollector', 'HRelay'):
        sail(g, key == 'HRelay', lod)
    else:
        raise KeyError(key)


def sail(g, relay, lod):
    # Two independent wing cassettes. Cut the corners of the pressure frame
    # rather than using a flat decal to suggest a seam between adjacent units.
    def wafer(x, w, h, z, d, cut, paint):
        a, b = w/2, h/2
        loop = [(-a+cut, -b), (a-cut, -b), (a, -b+cut), (a, b-cut),
                (a-cut, b), (-a+cut, b), (-a, b-cut), (-a, -b+cut)]
        verts = [(x+u, v, z+k*d/2) for k in (-1, 1) for u, v in loop]
        faces = [list(reversed(range(8))), list(range(8, 16))]
        for i in range(8):
            j = (i+1) % 8
            faces.append([i, j, j+8, i+8])
        g.mesh(verts, faces, paint)

    trim = 'brass' if relay else 'steel'
    for side in (-1, 1):
        x = side*.55
        g.part('Wing fore' if side > 0 else 'Wing aft')
        if lod == 0:
            g.box((x, 0, 0), (.89, 1.16, .082), 'solar')
            g.box((x, 0, .048), (.79, 1.07, .036), 'teal' if relay else 'slate')
            g.box((side*.973, 0, .027), (.049, 1.15, .073), trim)
        else:
            wafer(x, .89, 1.16, 0, .073, .082, trim)
            wafer(x, .843, 1.112, .038, .032, .067, 'teal' if relay else 'ink')
            wafer(x, .843, 1.112, -.04, .023, .067, 'solar')
            for k in (-1, 1):
                g.beam((side*.147, k*.046, .123), (side*.92, k*.492, .064),
                       .043, 'copper' if relay else 'titanium', .045)
                g.box((x, k*.535, .067), (.705, .037, .044), 'brass')
                if lod == 2:
                    # Ribbed heat exchangers sit below the truss. A pair of
                    # recessed brass manifolds link the ribs to the service keel.
                    for i in range(9):
                        g.box((x, k*(.065+i*.052), .061), (.737, .025, .013),
                              'titanium' if i % 4 == 0 else 'slate')
                    g.beam((side*.145, k*.45, .068), (side*.92, k*.49, .069),
                           .019, 'steel')
                    g.beam((side*.145, k*.459, .081), (side*.566, k*.29, .094),
                           .026, 'pearl')
                    g.box((side*.911, k*.467, .085), (.094, .084, .066), 'steel', .014)
                    g.box((side*.911, k*.467, .122), (.059, .03, .012), 'honey')
                    for i in range(3):
                        g.box((side*(.27+.252*i), k*.528, .097), (.19, .052, .029),
                              'porcelain', .008)
            if lod == 1:
                for k in (-1, 1):
                    g.box((x, k*.264, -.053), (.756, .495, .014), 'glass')
                    g.box((x, k*.267, .058), (.694, .413, .011), 'slate')
            else:
                # Stagger the blue collector tiles with expansion joints. The
                # sunward face has its own edge bus, terminals and optical head.
                for i in range(4):
                    cx = x+(i-1.5)*.193
                    for j in range(6):
                        cy = (j-2.5)*.171
                        g.box((cx, cy, -.059), (.187, .164, .02),
                              'glass' if (i+j) % 3 else 'solar', .004)
                        g.box((cx, cy, -.07), (.006, .156, .003), 'aqua')
                for k in (-1, 1):
                    g.box((x+k*.395, 0, -.063), (.014, .966, .027), 'brass')
                    g.box((x, k*.518, -.064), (.741, .014, .025), 'copper')
                    for j in range(3):
                        g.box((x+k*.395, (j-1)*.381, -.078), (.033, .058, .019), 'steel')
                g.box((x, 0, -.071), (.78, .012, .006), 'brass')
        g.box((side*.112, 0, 0), (.082, .834, .14), 'copper' if relay else 'brass')
    g.part('Keel')
    g.box((0, 0, .034), (.183, 1.249, .225), trim, .038 if lod == 2 else 0)
    g.box((0, 0, .135), (.134, .89, .096), 'porcelain' if relay else 'amber')
    if lod:
        for k in (-1, 1):
            g.box((0, k*.541, .087), (.21, .156, .163), 'slate', .025 if lod == 2 else 0)
            g.box((0, k*.554, .174), (.144, .061, .032), 'mint' if k == 1 else 'honey')
            g.box((0, k*.368, -.086), (.129, .399, .039), 'porcelain')
            if lod == 2:
                for j in range(4):
                    g.box((0, k*(.236+.056*j), .187), (.157, .019, .027), 'ink')
                for j in (-1, 1):
                    g.cyl((j*.115, k*.204, .086), (j*.115, k*.431, .086),
                          .033, 'steel', 8)
                g.cyl((0, k*.545, .045), (0, k*.642, .045), .079, 'titanium', 10, .057)
    g.part('Transfer optics')
    r = .223 if relay else .146
    if lod == 0:
        g.box((0, 0, .203), (1.91*r, 1.91*r, .135), 'honey' if relay else 'steel')
        return
    segments = 20 if lod == 2 else 8
    g.cyl((0, 0, -.052), (0, 0, -.151), .131, 'titanium', segments, .091)
    g.cyl((0, 0, -.143), (0, 0, -.168), .081, 'honey', segments)
    g.cyl((0, 0, .109), (0, 0, .23), r*.61, 'titanium', segments, r)
    g.cyl((0, 0, .223), (0, 0, .248), r*.93, 'glass', segments)
    g.cyl((0, 0, .246), (0, 0, .26), r*.48, 'mint', segments)
    if lod == 2:
        g.ring((0, 0, .24), (0, 0, 1), r*.81, r*1.02, .054, 'brass', 24)
        g.ring((0, 0, -.152), (0, 0, 1), .074, .098, .04, 'copper', 20)
        for j in range(8):
            a = pi*j/4
            g.box((r*.918*cos(a), r*.918*sin(a), .269), (.021, .021, .016), 'ice')
    if relay:
        g.cyl((0, 0, .251), (0, 0, .467), .036, 'steel', segments, .017)
        g.cyl((0, 0, .411), (0, 0, .471), .052, 'honey', segments)
        for s in (-1, 1):
            g.beam((s*.198, 0, .241), (0, 0, .429), .018, 'brass')


def shell(g, band, lod):
    # Divide the sphere into 10-degree modules. Mesh coordinates are local
    # to the centre of the curved plate. Rotate one copy 180 degrees around
    # local Z to reuse the same topology in the southern hemisphere.
    step = pi/18
    lat = (band+.5)*step
    radius = 18.

    def pt(x, y, h):
        a, b, r = x*step, lat+y*step, radius+h
        u, v, w = sin(a)*cos(b)*r, sin(b)*r, cos(a)*cos(b)*r
        return u, v*cos(lat)-w*sin(lat), v*sin(lat)+w*cos(lat)-radius

    def tile(x, y, w, h, base, top, mat):
        verts = [pt(x+i*w/2, y+j*h/2, z) for z in (base, top)
                 for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
        g.mesh(verts, [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4),
                       (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], mat)

    g.part('Hull')
    tile(0, 0, .976, .967, -.118, .093, 'titanium')
    tile(0, 0, .911, .868, -.18, -.084, 'solar')
    tile(0, 0, .921, .876, .05, .162, 'ink')
    primary = ('slate', 'teal', 'slate', 'titanium')[band % 4]
    if lod == 0:
        tile(0, .028, .797, .733, .123, .228, primary)
        tile(0, -.326, .926, .055, .151, .26, 'brass')
        tile(0, .113, .214, .336, .202, .32, 'pearl')
        return
    g.part('Radiator cassettes')
    for k in (-1, 1):
        tile(k*.231, .048, .413, .702, .11, .236, primary)
        tile(k*.232, .05, .341, .628, .19, .258, 'slate' if band % 2 else 'glass')
        tile(k*.231, .045, .291, .498, .241, .28, primary)
        tile(k*.263, -.354, .397, .064, .134, .272, 'brass')
        tile(k*.225, -.017, .395, .751, -.231, -.146, 'glass')
        tile(k*.45, 0, .039, .883, -.26, -.11, 'brass')
        if lod == 2:
            for j in range(9):
                tile(k*.237, -.173+j*.054, .246, .019, .267, .302, 'titanium')
            for j in range(4):
                for side in (-1, 1):
                    tile(k*.223+side*.089, -.29+j*.185, .169, .173,
                         -.268, -.214, 'solar' if (j+k+side) % 3 else 'aqua')
                tile(k*.252, -.354+j*.233, .428, .013, -.286, -.206, 'brass')
            for j in range(5):
                tile(k*(.11+j*.069), -.355, .046, .051, .262, .292,
                     'honey' if j == 0 else 'steel')
    g.part('Maintenance interchange')
    tile(0, .032, .114, .793, .113, .318, 'steel')
    tile(0, -.351, .122, .139, .137, .294, 'ice')
    tile(0, .083, .296, .314, .19, .374, 'pearl')
    tile(0, .083, .224, .252, .361, .397, 'slate')
    tile(0, 0, .047, .937, -.298, -.141, 'titanium')
    if lod == 2:
        c = pt(0, .083, .372)
        r = .271*cos(lat)
        g.cyl(c, (0, c[1], .466), r, 'copper', 16)
        g.cyl((0, c[1], .452), (0, c[1], .489), r*.86, 'ink', 16)
        g.ring((0, c[1], .492), (0, 0, 1), r*.48, r*.708, .046, 'mint', 20)
        for k in (-1, 1):
            tile(k*.045, .011, .011, .83, .306, .344, 'brass')
            tile(k*.297, .419, .26, .023, .139, .245, 'ice')
            tile(k*.299, .404, .224, .049, -.261, -.159, 'honey')
        for j in range(3):
            tile(0, -.233+j*.059, .061, .029, .298, .361, 'glass')
