# Art/Sandbox/Scripts/build_3d_celestials.py
# Blender 5.2.1 LTS | Background execution | No external dependencies
# Run before build_3d_fleets_and_panorama.py.
# Source prepared for the specified Blender environment; execution is unverified.

import bpy
import bmesh
import sys
import json
import math
import random
import struct
from pathlib import Path
from math import sin, cos, pi, tau, exp, sqrt, radians, atan2, asin
from mathutils import Vector, Matrix, Euler, noise

repo_root = sys.argv[sys.argv.index("--") + 1]
ROOT = Path(repo_root).resolve() / "Art" / "Sandbox" / "Review" / "3D"
GLB = ROOT / "glb"
RENDERS = ROOT / "renders"

for directory in (ROOT, GLB, RENDERS):
    directory.mkdir(parents=True, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.name = "Celestial Observatory"
scene.render.engine = "BLENDER_EEVEE"
scene.eevee.taa_render_samples = 24
scene.render.resolution_x = 1920
scene.render.resolution_y = 1080
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = "PNG"
scene.render.image_settings.color_mode = "RGBA"
scene.render.film_transparent = False
scene.render.use_file_extension = True
scene.view_settings.view_transform = "AgX"
scene.view_settings.exposure = -0.35
scene.unit_settings.system = "METRIC"

rng = random.Random(742913)
noise.seed_set(742913)
V = Vector
Z = V((0, 0, 1))
X = V((1, 0, 0))
Y = V((0, 1, 0))
ORIGIN = V((0, 0, 0))
assets = {}
materials = {}
current = None


def color(value):
    h = value.lstrip("#")
    rgb = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(v / 12.92 if v <= .04045 else
                 ((v + .055) / 1.055) ** 2.4 for v in rgb) + (1,)


def mat(name, base, metallic=0, rough=.48, emission=None,
        strength=0, alpha=1, fresnel=False):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    out.location = (420, 0)
    nt.links.new(bsdf.outputs[0], out.inputs[0])
    inp = bsdf.inputs
    inp["Base Color"].default_value = color(base)
    inp["Metallic"].default_value = metallic
    inp["Roughness"].default_value = rough
    inp["Specular IOR Level"].default_value = .32
    inp["Alpha"].default_value = alpha
    if emission:
        inp["Emission Color"].default_value = color(emission)
        inp["Emission Strength"].default_value = strength
    if alpha < 1 or fresnel:
        if hasattr(m, "surface_render_method"):
            m.surface_render_method = "BLENDED"
        if hasattr(m, "use_transparency_overlap"):
            m.use_transparency_overlap = False
        m.use_backface_culling = True
    if fresnel:
        facing = nt.nodes.new("ShaderNodeLayerWeight")
        ramp = nt.nodes.new("ShaderNodeValToRGB")
        facing.location = (-620, -180)
        ramp.location = (-390, -180)
        ramp.color_ramp.elements[0].color = (.008, .008, .008, 1)
        ramp.color_ramp.elements[1].color = (alpha, alpha, alpha, 1)
        mid = ramp.color_ramp.elements.new(.65)
        mid.color = (.035, .035, .035, 1)
        nt.links.new(facing.outputs["Facing"], ramp.inputs[0])
        nt.links.new(ramp.outputs["Color"], inp["Alpha"])
    m.diffuse_color = (*color(base)[:3], alpha)
    materials[name] = m
    return m


def glow(name, hue, power=2.0, alpha=1):
    return mat(name, hue, .08, .32, hue, power, alpha)


def begin(name):
    global current
    current = bpy.data.collections.new(name)
    scene.collection.children.link(current)
    current.use_fake_user = True
    assets[name] = current
    return current


def finish():
    global current
    current = None


def rot(x=0, y=0, z=0):
    return Euler((radians(x), radians(y), radians(z)), "XYZ").to_matrix()


def radial(a, r=1, z=0):
    return V((r * cos(a), r * sin(a), z))


def normal_basis(n):
    n = V(n).normalized()
    u = n.cross(Z if abs(n.z) < .92 else X).normalized()
    return u, n.cross(u).normalized()


def publish(name, bm, mats, smooth=False, p=(0, 0, 0), R=None):
    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    if isinstance(mats, bpy.types.Material):
        mats = [mats]
    for material in mats:
        mesh.materials.append(material)
    if smooth:
        for poly in mesh.polygons:
            poly.use_smooth = True
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    current.objects.link(obj)
    obj.location = p
    if R is not None:
        obj.rotation_mode = "QUATERNION"
        obj.rotation_quaternion = R.to_quaternion()
    return obj


def sphere(name, p, size, mats, sub=3, sculpt=None, paint=None,
           smooth=True, R=None):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1)
    scale = V((size,) * 3 if isinstance(size, (float, int)) else size)
    if sculpt:
        for v in bm.verts:
            n = v.co.normalized()
            v.co = n * sculpt(n)
    if paint:
        for face in bm.faces:
            n = face.calc_center_median().normalized()
            face.material_index = paint(n)
    for v in bm.verts:
        v.co = V(tuple(v.co[i] * scale[i] for i in range(3)))
    return publish(name, bm, mats, smooth, p, R)


def box(name, p, size, m, R=None, bevel=.025):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.scale(bm, vec=V(size), verts=list(bm.verts))
    if bevel:
        bmesh.ops.bevel(bm, geom=list(bm.edges),
                        offset=min(bevel, min(size) * .28),
                        segments=2, affect="EDGES")
    return publish(name, bm, m, False, p, R)


def beam(name, a, b, radius, m, end=None, sides=12):
    a, b = V(a), V(b)
    d = b - a
    if d.length < 1e-7:
        raise ValueError(name)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False,
                          segments=sides, radius1=radius,
                          radius2=radius if end is None else end,
                          depth=d.length)
    return publish(name, bm, m, False, (a + b) / 2,
                   Z.rotation_difference(d.normalized()).to_matrix())


def tube(name, points, radius, m, sides=10, closed=False):
    points = [V(p) for p in points]
    bm = bmesh.new()
    rows = []
    last_u = None
    for i, p in enumerate(points):
        prev = points[i - 1] if i or closed else p
        nxt = points[(i + 1) % len(points)] if closed or i + 1 < len(points) else p
        t = (nxt - prev).normalized()
        if last_u is None:
            u, v = normal_basis(t)
        else:
            u = last_u - t * last_u.dot(t)
            if u.length < 1e-5:
                u, _ = normal_basis(t)
            u.normalize()
            v = t.cross(u).normalized()
        last_u = u
        r = radius(i / max(1, len(points) - 1)) if callable(radius) else radius
        rows.append([bm.verts.new(p + r * (u * cos(tau * j / sides)
                     + v * sin(tau * j / sides))) for j in range(sides)])
    for i in range(len(rows) if closed else len(rows) - 1):
        a, b = rows[i], rows[(i + 1) % len(rows)]
        for j in range(sides):
            k = (j + 1) % sides
            bm.faces.new((a[j], a[k], b[k], b[j]))
    if not closed:
        bm.faces.new(tuple(reversed(rows[0])))
        bm.faces.new(tuple(rows[-1]))
    return publish(name, bm, m, True)


def ring(name, radius, width, m, R=None, p=ORIGIN, steps=128):
    R = R if R is not None else Matrix.Identity(3)
    pts = [V(p) + R @ radial(tau * i / steps, radius) for i in range(steps)]
    return tube(name, pts, width, m, 10, True)


def annulus(name, inner, outer, thick, mats, R=None, warp=None,
            steps=192, bands=8):
    bm = bmesh.new()
    grid = []
    for i in range(steps):
        a = tau * i / steps
        column = []
        for j in range(bands + 1):
            t = j / bands
            r = inner + (outer - inner) * t
            h = warp(a, t) if warp else 0
            column.append([bm.verts.new(radial(a, r, h + s * thick / 2))
                           for s in (-1, 1)])
        grid.append(column)
    for i in range(steps):
        a, b = grid[i], grid[(i + 1) % steps]
        for j in range(bands):
            for s in (0, 1):
                f = bm.faces.new((a[j][s], b[j][s],
                                  b[j + 1][s], a[j + 1][s]))
                f.material_index = min(len(mats) - 1, j * len(mats) // bands)
        for j in (0, bands):
            f = bm.faces.new((a[j][0], a[j][1], b[j][1], b[j][0]))
            f.material_index = 0 if not j else len(mats) - 1
    return publish(name, bm, mats, False, ORIGIN, R)


def N(n, frequency, offset=(0, 0, 0)):
    return noise.noise(V(n) * frequency + V(offset), noise_basis="PERLIN_NEW")


def bands_index(value, boundaries):
    return sum(value > x for x in boundaries)


gold = mat("Brushed solar gold", "DCA34D", .82, .27)
brass = mat("Pale electrum", "FFE0A2", .72, .24)
steel = mat("Orbital titanium", "536C86", .81, .32)
dark = mat("Midnight composite", "15283D", .68, .36)
cyan = glow("Ion cyan", "37E7FF", 3.2)
amber = glow("Beacon amber", "FFAB32", 2.8)
white = glow("Photon ivory", "FFF1BE", 3.8)
purple = glow("Violet plasma", "9049FF", 2.6)
iceblue = glow("Glacial radiance", "5EEFFF", 2.3)


def build_star():
    begin("Star_Main")
    tones = [glow("Photosphere %02d" % i, c, s) for i, (c, s) in enumerate([
        ("9D260B", .75), ("D63B0D", .94), ("F45B10", 1.08),
        ("FF8618", 1.24), ("FFAC32", 1.48), ("FFD66D", 1.72),
        ("FFE9A0", 2.05)])]

    def convection(n):
        return (.54 * N(n, 3.5) + .3 * N(n, 12, (3, 7, 1))
                + .22 * N(n, 31) + .12 * N(n, 65))

    sphere("Convective photosphere", ORIGIN, 1.52, tones, 7,
           lambda n: 1 + .042 * convection(n) + .007 * N(n, 52),
           lambda n: bands_index(convection(n),
                                 (-.28, -.15, -.046, .06, .16, .29)))
    corona = mat("Corona scattering", "FF7621", 0, .8,
                 "FF7A1B", 1.3, .37, True)
    sphere("Detached solar corona", ORIGIN, 1.68, corona, 5)
    plasma = glow("Prominence scarlet", "FF4812", 2.4)
    for i in range(6):
        a = tau * i / 6 + .17
        n = V((cos(a), -.19 + .12 * sin(i * 3), sin(a))).normalized()
        u = V((-sin(a), 0, cos(a)))
        v = n.cross(u)
        length = .36 + .055 * (i % 3)
        height = .45 + .105 * ((i * 5) % 4)
        for strand in range(3):
            pts = []
            for j in range(49):
                t = j / 48
                q = pi * t
                pts.append(n * (1.415 + height * sin(q) ** .78)
                           + u * (length * cos(q) + .05 * sin(2 * q))
                           + v * (.14 * sin(2 * q) + (strand - 1) * .047
                                  + .025 * sin(7 * q + strand)))
            tube("Prominence %02d filament %d" % (i + 1, strand + 1),
                 pts, lambda t: .017 + .018 * sin(pi * t),
                 (plasma, amber, tones[5])[strand], 9)
    for i in range(42):
        a = tau * i / 42
        n = V((cos(a), rng.uniform(-.45, .45), sin(a))).normalized()
        beam("Chromosphere flare", n * 1.49,
             n * rng.uniform(1.55, 1.665), .018, tones[4], .003, 6)
    finish()


def build_black_hole():
    begin("BlackHole_Singularity")
    black = mat("Event horizon", "000000", 0, 1)
    bs = next(n for n in black.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bs.inputs["Specular IOR Level"].default_value = 0
    sphere("Event horizon core", ORIGIN, .87, black, 5)
    ring("Photon lens", .948, .045, white, rot(83, 0, 0))
    ring("Secondary photon lens", 1.007, .013, amber, rot(83, 0, 0))
    disk = [glow("Accretion %d" % i, c, s, a)
            for i, (c, s, a) in enumerate([
                ("FFF0A4", 3.4, .98), ("FFAC30", 2.6, .96),
                ("FF6328", 1.9, .88), ("D93D9F", 1.5, .78),
                ("8C48FF", 1.6, .63), ("5041D8", 1.1, .42)])]
    R = rot(13, -12, 8)
    annulus("Warped accretion sheet", .91, 2.58, .036, disk, R,
            lambda a, t: .11 * t * sin(3 * a - 8 * t)
            + .09 * t * cos(a + 4 * t), 256, 30)
    for i in range(12):
        pts = []
        for j in range(112):
            t = j / 111
            a = tau * i / 12 + 5.3 * t + .15 * sin(8 * t)
            r = .97 + t * (1.63 + .1 * sin(i * 2))
            h = .07 + .11 * t * sin(3 * a - 8 * t) + .09 * t * cos(a + 4 * t)
            pts.append(R @ radial(a, r, h + .03 * sin(10 * t + i)))
        for k in range(3):
            tube("Spiral stream %02d-%d" % (i, k),
                 pts[k * 37:k * 37 + 38],
                 lambda t: .014 + .016 * sin(pi * t),
                 disk[min(5, 2 * k + i % 2)], 8)
    for side in (-1, 1):
        axis = Z * side
        beam("Jet sheath", axis * .78, axis * 3.35, .23,
             glow("Jet haze %d" % side, "627FFF", 1.55, .24), .045, 32)
        beam("Jet spine", axis * .77, axis * 3.42, .072, iceblue, .012, 18)
        for k in range(3):
            pts = []
            for j in range(64):
                t = j / 63
                pts.append(radial(t * 13 + k * tau / 3, .17 * (1 - .74 * t),
                                  side * (.81 + 2.49 * t)))
            tube("Helical jet braid", pts, .014, purple if k else cyan, 7)
        for j in range(5):
            ring("Jet compression knot", .17 - .022 * j, .012,
                 white if j == 0 else cyan, p=axis * (1.03 + .43 * j), steps=48)
    finish()


def build_dyson():
    begin("Dyson_Megastructure")
    collector = mat("Sapphire photovoltaic cells", "104B69",
                    .57, .2, "137895", .36)
    for k, R in enumerate((rot(33, 17, 12), rot(-30, -20, -13))):
        for r, w, m in ((2.06, .084, dark), (2.2, .07, steel),
                        (2.27, .025, gold), (1.98, .021, cyan)):
            ring("Truss rail %d" % k, r, w, m, R)
        for i in range(36):
            a = tau * i / 36
            A = R @ rot(0, 0, math.degrees(a))
            box("Segmented armor", R @ radial(a, 2.13),
                (.24, .31, .15), brass if i % 6 == 0 else steel, A, .025)
            beam("Lattice brace", R @ radial(a, 1.98, -.05),
                 R @ radial(a + tau / 36, 2.24, .065), .026, gold, sides=8)
            if i % 2 == 0:
                index = k * 18 + i // 2
                B = A @ rot(-22 + (index * 17) % 45, 9 * sin(i), 0)
                p = R @ radial(a, 2.52)
                beam("Sail pivot", R @ radial(a, 2.16), p, .044, steel)
                box("Collector sail %02d" % (index + 1), p,
                    (.52, .59, .066), gold, B, .018)
                for s in (-1, 1):
                    box("Collector cell bed", p + B @ V((0, 0, .04 * s)),
                        (.45, .515, .019), collector, B, .004)
                    for j in (-1, 0, 1):
                        box("Collector busbar",
                            p + B @ V((j * .127, 0, .053 * s)),
                            (.012, .5, .009), brass, B, .002)
                box("Sail energy edge", p + B @ V((.247, 0, 0)),
                    (.027, .53, .085), cyan, B, .005)
        for i in range(4):
            a = tau * i / 4 + k * .31
            A = R @ rot(0, 0, math.degrees(a))
            p = R @ radial(a, 2.12)
            for s in (-1, 1):
                beam("Pylon buttress", R @ radial(a + s * .14, 2.09),
                     p + R @ Z * .42, .052, brass)
                beam("Inward energy truss", R @ radial(a + s * .12, 2.01),
                     R @ radial(a, 1.27), .034, steel)
            box("Conduit tower %02d" % (k * 4 + i + 1),
                p + R @ Z * .28, (.23, .23, .75), gold, A, .036)
            box("Pylon luminous crown", p + R @ Z * .68,
                (.19, .19, .16), cyan, A)
            beam("Focusing conduit", R @ radial(a, 1.29),
                 R @ radial(a, .91), .016, cyan)
            sphere("Conduit node", R @ radial(a, 1.29), .093, amber, 2)
    finish()


def build_home():
    begin("Planet_HomeWorld")
    biomes = [
        mat("Abyssal ocean", "083361", .18, .21),
        mat("Open blue ocean", "11689B", .14, .25),
        mat("Turquoise shelf", "22BDB8", .1, .3),
        mat("Honey sand", "E8C37A", 0, .74),
        mat("Verdant plains", "4F9D51", 0, .72),
        mat("Highland forest", "246043", 0, .79),
        mat("Granite range", "8E9387", .08, .8),
        mat("Alpine snow", "EBF9FF", 0, .53)]

    def elevation(n):
        return (.76 * N(n, 1.9, (4, 2, 7)) + .33 * N(n, 4.6)
                + .135 * N(n, 12) + .065 * N(n, 31) + .035)

    def relief(n):
        h = elevation(n)
        ridge = (1 - abs(N(n, 15))) ** 5
        return 1 + max(-.018, h * .045) + max(0, h) * (.1 + .105 * ridge)

    def biome(n):
        h = elevation(n)
        if h > .12 and abs(n.z) + h * .32 > .92:
            return 7
        return bands_index(h, (-.18, -.055, .003, .041, .19, .34, .475))

    sphere("Continental lithosphere", ORIGIN, 1.64, biomes, 7,
           relief, biome, True)
    cloud = [mat("Cloud veil %d" % i, "E9F7FF", 0, .9,
                 "C3EAFF", .13, alpha=a) for i, a in enumerate((.001, .13, .34, .68))]

    def cloud_band(n):
        q = V((n.x + .21 * sin(n.z * 10), n.y, n.z * 2.6))
        return bands_index(N(q, 3.6) + .3 * N(q, 11), (.12, .235, .37))

    sphere("Wispy detached clouds", ORIGIN, 1.84, cloud, 6,
           lambda n: 1 + .004 * N(n, 8), cloud_band)
    atmosphere = mat("Blue atmospheric Fresnel", "3288FF", 0, .7,
                     "3F9CFF", 1.3, .54, True)
    sphere("Atmospheric scattering", ORIGIN, 1.89, atmosphere, 5)
    R = rot(27, -21, 8)
    ring("Orbital telemetry gold", 2.18, .025, gold, R)
    ring("Orbital telemetry cyan", 2.225, .011, cyan, R)
    for i in range(12):
        a = tau * i / 12
        box("Telemetry satellite", R @ radial(a, 2.2),
            (.085, .15, .074), brass, R @ rot(0, 0, i * 30), .013)
        sphere("Telemetry pulse", R @ radial(a, 2.25), .038, cyan, 2)
    finish()


def build_rock():
    begin("Planet_RockyColony")
    rock = [mat("Regolith %d" % i, c, .07, .83) for i, c in enumerate(
        ("382D34", "584247", "846358", "A97B61", "CE9E77", "E3BD92"))]
    craters = []
    for i in range(25):
        a, z = rng.uniform(0, tau), rng.uniform(-.92, .92)
        craters.append((radial(a, sqrt(1 - z*z), z), rng.uniform(.058, .245)))

    def terrain(n):
        h = .05 * N(n, 4) + .019 * N(n, 19) + .009 * N(n, 43)
        canyon = abs(n.z + .22 * sin(3.4 * n.x + 2 * n.y) + .055 * N(n, 7))
        h -= .063 * exp(-(canyon / .034) ** 2)
        for center, radius in craters:
            d = (n - center).length / radius
            if d < 1.5:
                h += radius * (.16 * exp(-((d - 1) / .145) ** 2)
                               - .35 * exp(-(d / .71) ** 4))
        return h

    sphere("Impact basins and canyon crust", ORIGIN, 1.57, rock, 7,
           lambda n: 1 + terrain(n),
           lambda n: bands_index(terrain(n) + .035 * N(n, 6),
                                 (-.045, -.018, .001, .021, .047)), False)
    for i in range(12):
        center = V((rng.uniform(-.85, .85), -1, rng.uniform(-.8, .8))).normalized()
        u, v = normal_basis(center)
        for j in range(15):
            n = (center + u * rng.gauss(0, .042) + v * rng.gauss(0, .039)).normalized()
            p = n * (1.57 * (1 + terrain(n)) + .014)
            sphere("Colony light cluster", p, rng.uniform(.008, .022),
                   cyan if j % 5 == 0 else amber, 2)
    R = rot(29, 9, 0)
    for i in range(4):
        a = tau * i / 4 + .43
        n = R @ radial(a)
        A = Z.rotation_difference(n).to_matrix()
        p = n * 1.92
        beam("Orbital shield tower", p - n * .17, p + n * .19, .077, steel, .047)
        ring("Beacon collar", .112, .018, gold, A, p, 32)
        sphere("Shield beacon", p + n * .21, .065, cyan, 3)
        for s in (-1, 1):
            box("Beacon stabilizer", p + A @ V((s * .15, 0, 0)),
                (.18, .069, .035), brass, A, .009)
    finish()


def build_giant():
    begin("Planet_GasGiant")
    hues = ("7A3B2B", "A75131", "BC7544", "D99754", "EFB477",
            "F2CD99", "FFE3B8", "E8C396", "B86D46", "8E4532")
    clouds = [mat("Jovian weather %02d" % i, c, .025, .61)
              for i, c in enumerate(hues)]

    def weather(n):
        d = ((n.x - .33) / .37) ** 2 + ((n.z + .23) / .19) ** 2
        swirl = .16 * exp(-d) * sin(atan2(n.z + .23, n.x - .33) * 2 + d * 8)
        return n.z + .025 * N(n, 5) + .015 * N(n, 17) + swirl * max(0, -n.y)

    def stripe(n):
        q = weather(n)
        f = .49 + .24 * sin(29 * q) + .15 * sin(64 * q + 1.6) + .1 * N(n, 22)
        return max(0, min(9, int(f * 10)))

    sphere("Oblate zonal atmosphere", ORIGIN, (1.69, 1.69, 1.46), clouds, 7,
           lambda n: 1 + .009 * sin(60 * weather(n)) + .005 * N(n, 21),
           stripe)
    center = V((.34, -.92, -.21)).normalized()
    u, v = normal_basis(center)
    for i in range(5):
        pts = []
        for j in range(96):
            a = tau * j / 96
            n = (center + u * (.30 - i * .047) * cos(a)
                 + v * (.145 - i * .024) * sin(a)).normalized()
            pts.append(V((n.x * 1.71, n.y * 1.71, n.z * 1.48)))
        tube("Great storm spiral wall", pts, .022,
             clouds[(2, 7, 1, 5, 0)[i]], 9, True)
    R = rot(23, -12, 5)
    for i, (inner, outer, c, alpha) in enumerate([
            (2.02, 2.38, "C89772", .48),
            (2.42, 2.78, "E5BF89", .68),
            (2.93, 3.34, "BFD8E8", .55)]):
        shades = [mat("Ring %d strata %d" % (i, j), c, .16, .57,
                      c, .075, alpha * f) for j, f in enumerate((.65, 1, .8, .52))]
        annulus("Planetary ring %d" % (i + 1), inner, outer, .018,
                shades, R, steps=192, bands=12)
    for i in range(60):
        a = tau * (i + rng.uniform(-.32, .32)) / 60
        r = rng.choice((rng.uniform(2.09, 2.74), rng.uniform(2.99, 3.39)))
        p = R @ radial(a, r, rng.uniform(-.075, .075))
        size = rng.uniform(.023, .078)
        sphere("Ring moonlet %02d" % (i + 1), p, (size, size * .77, size * .87),
               clouds[5 if i % 3 else 8], 2,
               lambda n: 1 + .24 * N(n, 3), smooth=False)
    finish()


def build_ice():
    begin("Planet_IceWorld")
    crust = [iceblue] + [mat("Ice plate %d" % i, c, .09, .37)
                         for i, c in enumerate(("277DA3", "62B5D1",
                                                "A1D9EA", "CDF3FF", "EAFBFF"))]
    seeds = [V((rng.uniform(-1, 1), rng.uniform(-1, 1),
                rng.uniform(-1, 1))).normalized() for _ in range(24)]

    def fissure(n):
        q = (n + V((N(n, 5), N(n, 5, (7, 0, 0)),
                    N(n, 5, (0, 7, 0)))) * .042).normalized()
        first, second = -2, -2
        for seed in seeds:
            d = seed.dot(q)
            if d > first:
                first, second = d, first
            elif d > second:
                second = d
        return first - second

    def frozen(n):
        return 1 + .035 * N(n, 7) + .017 * N(n, 23) - .055 * exp(-fissure(n) / .009)

    def ice_slot(n):
        d = fissure(n)
        if d < .005:
            return 0
        if d < .014:
            return 1
        return 2 + bands_index(N(n, 4) + .35 * N(n, 13), (-.22, .01, .24))

    sphere("Fractured cryosphere", ORIGIN, 1.62, crust, 7,
           frozen, ice_slot, False)
    for side in (-1, 1):
        for i in range(28):
            a = rng.uniform(0, tau)
            r = rng.uniform(.025, .38)
            n = radial(a, r, side * sqrt(1 - r*r))
            start = n * 1.54
            tip = n * rng.uniform(1.73, 2.01) + radial(a + 1, .053)
            beam("Polar crystal spire", start, tip,
                 rng.uniform(.046, .115), crust[rng.randrange(2, 6)], .004, 6)
    frost = mat("Frost scattering", "9CDEFF", 0, .68, "70CFFF", .74, .42, True)
    sphere("Frost atmosphere", ORIGIN, 1.76, frost, 5)
    finish()


def validate_object(obj):
    mesh = obj.data
    mesh.calc_loop_triangles()
    bm = bmesh.new()
    bm.from_mesh(mesh)
    volume = abs(bm.calc_volume(signed=True))
    bad_edges = sum(not e.is_manifold for e in bm.edges)
    bm.free()
    points = [obj.matrix_world @ v.co for v in mesh.vertices]
    if not points or not all(math.isfinite(c) for p in points for c in p):
        raise ValueError(f"{obj.name}: empty or non-finite geometry")
    lo = [min(p[i] for p in points) for i in range(3)]
    hi = [max(p[i] for p in points) for i in range(3)]
    if not mesh.loop_triangles or not math.isfinite(volume) or volume <= 1e-13 or bad_edges:
        raise ValueError(f"{obj.name}: volume={volume}, nonmanifold={bad_edges}")
    return {"mesh": obj.name, "vertices": len(points),
            "triangles": len(mesh.loop_triangles), "volume": volume,
            "aabb": [lo, hi], "nonmanifold_edges": bad_edges}


def export_asset(name, collection):
    bpy.context.view_layer.update()
    records = [validate_object(o) for o in collection.objects if o.type == "MESH"]
    if not records:
        raise ValueError(name)
    bpy.ops.object.select_all(action="DESELECT")
    for o in collection.objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = collection.objects[0]
    path = GLB / (name + ".glb")
    result = bpy.ops.export_scene.gltf(filepath=str(path), export_format="GLB",
                                     use_selection=True, export_materials="EXPORT",
                                     export_cameras=False, export_lights=False,
                                     export_yup=True, export_animations=False)
    if "FINISHED" not in result:
        raise RuntimeError(f"Export failed: {name}")
    with path.open("rb") as f:
        magic, version, length = struct.unpack("<4sII", f.read(12))
    if magic != b"glTF" or version != 2 or length != path.stat().st_size or length <= 20:
        raise ValueError(f"Invalid GLB: {name}")
    bpy.ops.object.select_all(action="DESELECT")
    return {"name": name, "glb": "glb/" + path.name, "bytes": length,
            "mesh_count": len(records), "vertices": sum(r["vertices"] for r in records),
            "triangles": sum(r["triangles"] for r in records), "meshes": records}


def studio():
    global current
    current = bpy.data.collections.new("Observatory studio")
    scene.collection.children.link(current)
    world = bpy.data.worlds.new("Midnight sky")
    world.use_nodes = True
    nt = world.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputWorld")
    bg = nt.nodes.new("ShaderNodeBackground")
    bg.inputs[0].default_value = color("101B38")
    bg.inputs[1].default_value = .32
    nt.links.new(bg.outputs[0], out.inputs[0])
    scene.world = world
    camera = bpy.data.cameras.new("Gallery lens")
    cam = bpy.data.objects.new("Gallery camera", camera)
    current.objects.link(cam)
    cam.location = (0, -40, 0)
    cam.rotation_euler = (pi / 2, 0, 0)
    camera.type = "ORTHO"
    camera.ortho_scale = 24
    camera.clip_end = 150
    scene.camera = cam
    for name, loc, hue, power, size in [
            ("Solar key", (-8, -10, 12), "FFE0B5", 3100, 9),
            ("Arctic fill", (10, -7, 4), "8DCBFF", 2100, 8),
            ("Cyan edge", (-5, 6, 7), "48BFFF", 4100, 7),
            ("Copper edge", (9, 4, -5), "FF9350", 2800, 6)]:
        data = bpy.data.lights.new(name, "AREA")
        data.energy, data.size, data.color = power, size, color(hue)[:3]
        obj = bpy.data.objects.new(name, data)
        current.objects.link(obj)
        obj.location = loc
        obj.rotation_euler = (-V(loc)).to_track_quat("-Z", "Y").to_euler()
    stars = [glow("Sky star %d" % i, c, s) for i, (c, s) in enumerate(
        (("9DB7FF", 1.6), ("FFE8C0", 2.4), ("B6EDFF", 3.6)))]
    bm = bmesh.new()
    sky_rng = random.Random(17431)
    for i in range(1550):
        p = V((sky_rng.uniform(-12.5, 12.5), 15, sky_rng.uniform(-7.1, 7.1)))
        r = .005 + .021 * sky_rng.random() ** 6
        result = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=r,
                                            matrix=Matrix.Translation(p))
        for vertex in result["verts"]:
            for face in vertex.link_faces:
                face.material_index = i % 3
    publish("Distant starfield", bm, stars)
    current = None


def instance(name, coll, p, scale, R=None):
    obj = bpy.data.objects.new(name, None)
    obj.instance_type = "COLLECTION"
    obj.instance_collection = coll
    scene.collection.objects.link(obj)
    obj.location = p
    obj.scale = (scale,) * 3
    if R is not None:
        obj.rotation_mode = "QUATERNION"
        obj.rotation_quaternion = R.to_quaternion()
    return obj


def fit(name, x, z, width, height, R=None):
    R = R if R is not None else Matrix.Identity(3)
    coll = assets[name]
    points = [R @ (o.matrix_world @ V(c)) for o in coll.objects for c in o.bound_box]
    lo = V(tuple(min(p[i] for p in points) for i in range(3)))
    hi = V(tuple(max(p[i] for p in points) for i in range(3)))
    s = min(width / (hi.x - lo.x), height / (hi.z - lo.z))
    center = (lo + hi) / 2
    p = V((x, 0, z)) - center * s
    instance("Display " + name, coll, p, s, R)
    return p, s


def main():
    for builder in (build_star, build_black_hole, build_dyson, build_home,
                    build_rock, build_giant, build_ice):
        builder()
    bpy.context.view_layer.update()
    report = [export_asset(name, coll) for name, coll in assets.items()]
    if len(report) != 7:
        raise RuntimeError("Incomplete celestial inventory")
    for coll in assets.values():
        scene.collection.children.unlink(coll)
    studio()
    fit("Star_Main", -9, 3.25, 5.15, 5.45)
    fit("BlackHole_Singularity", -3, 3.25, 5.35, 5.63)
    p, s = fit("Dyson_Megastructure", 3, 3.25, 5.43, 5.48)
    instance("Preview miniature stellar core", assets["Star_Main"], p, s * .46)
    fit("Planet_HomeWorld", 9, 3.25, 5.32, 5.4)
    fit("Planet_RockyColony", -7.6, -3.1, 5.8, 5.52)
    fit("Planet_GasGiant", 0, -3.1, 8.1, 5.52)
    fit("Planet_IceWorld", 7.6, -3.1, 5.8, 5.52)
    bpy.context.view_layer.update()
    path = RENDERS / "02_celestials_closeup_grid.png"
    scene.render.filepath = str(path)
    if "FINISHED" not in bpy.ops.wm.save_as_mainfile(
            filepath=str(ROOT / "celestials.blend"), check_existing=False):
        raise RuntimeError("Could not save celestial library")
    if "FINISHED" not in bpy.ops.render.render(write_still=True):
        raise RuntimeError("Celestial rendering failed")
    if not path.exists() or not path.stat().st_size:
        raise RuntimeError("Missing celestial review plate")
    payload = {"schema": 1, "blender": bpy.app.version_string, "seed": 742913,
               "status": "PASS", "asset_count": len(report), "assets": report,
               "render": "renders/" + path.name, "resolution": [1920, 1080],
               "notes": ["Dyson preview star is a studio instance only.",
                         "Fresnel scattering uses a Blender shader with scalar GLB alpha fallback."]}
    (ROOT / "celestials_check.json").write_text(
        json.dumps(payload, ensure_ascii=False, indent=2, allow_nan=False),
        encoding="utf-8")
    print("CELESTIALS_OK", len(report), sum(r["triangles"] for r in report))


if __name__ == "__main__":
    main()
