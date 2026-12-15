# Art/Sandbox/Scripts/build_3d_fleets_and_panorama.py
# Blender 5.2.1 LTS | Background execution | No external dependencies
# Requires celestials.blend and celestials_check.json from the first script.
# Source prepared for the specified Blender environment; execution is unverified.

import bpy
import bmesh
import sys
import json
import math
import random
import struct
from pathlib import Path
from math import pi, tau, sin, cos, radians
from mathutils import Vector, Matrix, Euler

repo_root = sys.argv[sys.argv.index("--") + 1]
ROOT = Path(repo_root).resolve() / "Art" / "Sandbox" / "Review" / "3D"
GLB = ROOT / "glb"
RENDERS = ROOT / "renders"
LIBRARY = ROOT / "celestials.blend"
CHECK = ROOT / "celestials_check.json"

for directory in (ROOT, GLB, RENDERS):
    directory.mkdir(parents=True, exist_ok=True)

if not LIBRARY.is_file() or not CHECK.is_file():
    raise FileNotFoundError("Run build_3d_celestials.py successfully first")

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.name = "Six Paths Observatory"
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
scene.view_settings.exposure = -.28
scene.unit_settings.system = "METRIC"

V = Vector
Z = V((0, 0, 1))
ZERO = V((0, 0, 0))
I = Matrix.Identity(3)
rng = random.Random(285109)
assets = {}
celestials = {}
current = None
display = None

PATHS = ("Conventional", "Mechanical", "Psionic",
         "Genetic", "Digital", "Ecological")
CELESTIALS = ("Star_Main", "BlackHole_Singularity", "Dyson_Megastructure",
              "Planet_HomeWorld", "Planet_RockyColony",
              "Planet_GasGiant", "Planet_IceWorld")


def color(value):
    h = value.lstrip("#")
    rgb = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(x / 12.92 if x <= .04045 else
                 ((x + .055) / 1.055) ** 2.4 for x in rgb) + (1,)


def mat(name, base, metal=0, rough=.4, emit=None, power=0, alpha=1):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bs = nt.nodes.new("ShaderNodeBsdfPrincipled")
    out.location = (360, 0)
    nt.links.new(bs.outputs[0], out.inputs[0])
    for key, value in (("Base Color", color(base)), ("Metallic", metal),
                       ("Roughness", rough), ("Alpha", alpha),
                       ("Specular IOR Level", .38), ("Coat Weight", .12)):
        bs.inputs[key].default_value = value
    if emit:
        bs.inputs["Emission Color"].default_value = color(emit)
        bs.inputs["Emission Strength"].default_value = power
    if alpha < 1:
        if hasattr(m, "surface_render_method"):
            m.surface_render_method = "BLENDED"
        if hasattr(m, "use_transparency_overlap"):
            m.use_transparency_overlap = False
        m.use_backface_culling = True
    m.diffuse_color = (*color(base)[:3], alpha)
    return m


def glow(name, c, power=2.5, alpha=1):
    return mat(name, c, .08, .29, c, power, alpha)


ivory = mat("Pearl ceramic", "E9E3D5", .48, .28)
gold = mat("Orichalcum", "EAB953", .8, .25)
steel = mat("Blue steel", "687D95", .78, .34)
armor = mat("Heavy iron", "3D4A5E", .77, .39)
black = mat("Obsidian", "101D35", .64, .24)
copper = mat("Cast copper", "C27736", .76, .32)
blue = mat("Photovoltaic indigo", "174C84", .53, .23, "176DD4", .29)
cyan = glow("Fusion cyan", "37E7FF", 3.4)
ion = glow("Ion blue", "428BFF", 2.8)
orange = glow("Foundry orange", "FF7318", 3.1)
yellow = glow("Hot filament", "FFE593", 3.2)
violet = glow("Psionic violet", "B84DFF", 2.35)
lilac = mat("Amethyst", "7E39B8", .25, .19, "A655FF", .95)
pink = glow("Spore magenta", "FF4DA6", 1.85)
green = glow("Living emerald", "60EF75", 1.45)
shell = mat("Chitin", "513763", .22, .35)
bone = mat("Carapace ridges", "A68BAC", .27, .42)
leaf = mat("Chlorophyll", "299A57", .16, .41, "287F3F", .23)
lime = mat("Sunlit leaf", "8CD858", .13, .4, "68C348", .22)
glass = mat("Biosphere glass", "77D9E8", .09, .14, "64CFDE", .16, .23)
frost = mat("Cryogenic armor", "ACDFEF", .34, .23, "72DEFF", .25)
indigo = glow("Data violet", "7761FF", 2.3)


def R(x=0, y=0, z=0):
    return Euler(tuple(map(radians, (x, y, z))), "XYZ").to_matrix()


def radial(a, r=1, z=0):
    return V((r * cos(a), r * sin(a), z))


def begin(name):
    global current
    current = bpy.data.collections.new(name)
    current.use_fake_user = True
    scene.collection.children.link(current)
    assets[name] = current


def mesh(name, bm, m, p=ZERO, A=I, smooth=False):
    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    data = bpy.data.meshes.new(name)
    bm.to_mesh(data)
    bm.free()
    for material in (m if isinstance(m, (list, tuple)) else [m]):
        data.materials.append(material)
    if smooth:
        for poly in data.polygons:
            poly.use_smooth = True
    data.update()
    obj = bpy.data.objects.new(name, data)
    current.objects.link(obj)
    obj.location = p
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = A.to_quaternion()
    return obj


def box(name, p, size, m, A=I, bevel=.035):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.scale(bm, vec=V(size), verts=list(bm.verts))
    if bevel:
        bmesh.ops.bevel(bm, geom=list(bm.edges),
                        offset=min(bevel, min(size) * .28),
                        segments=2, affect="EDGES")
    return mesh(name, bm, m, p, A)


def orb(name, p, size, m, A=I, sub=3, smooth=True):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1)
    size = (size,) * 3 if isinstance(size, (int, float)) else size
    bmesh.ops.scale(bm, vec=V(size), verts=list(bm.verts))
    return mesh(name, bm, m, p, A, smooth)


def beam(name, a, b, r, m, r2=None, sides=12):
    a, b = V(a), V(b)
    d = b - a
    if d.length < 1e-7:
        raise ValueError(name)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=sides,
                          radius1=r, radius2=r if r2 is None else r2,
                          depth=d.length)
    return mesh(name, bm, m, (a + b) / 2,
                Z.rotation_difference(d.normalized()).to_matrix())


def ring(name, p, radius, thickness, m, A=I, segments=72, sides=10):
    bm = bmesh.new()
    rows = []
    for i in range(segments):
        a = tau * i / segments
        rows.append([bm.verts.new(radial(a, radius + thickness * cos(tau * j / sides),
                                         thickness * sin(tau * j / sides)))
                     for j in range(sides)])
    for i, row in enumerate(rows):
        nxt = rows[(i + 1) % segments]
        for j in range(sides):
            k = (j + 1) % sides
            bm.faces.new((row[j], row[k], nxt[k], nxt[j]))
    return mesh(name, bm, m, p, A, True)


def hull(name, stations, m, p=ZERO, A=I, facets=8, smooth=False):
    bm = bmesh.new()
    rows = []
    for x, w, h, z in stations:
        row = []
        for j in range(facets):
            a = tau * (j + .5) / facets
            row.append(bm.verts.new((x, w * cos(a), z + h * sin(a))))
        rows.append(row)
    for row, nxt in zip(rows, rows[1:]):
        for j in range(facets):
            k = (j + 1) % facets
            bm.faces.new((row[j], row[k], nxt[k], nxt[j]))
    bm.faces.new(tuple(reversed(rows[0])))
    bm.faces.new(tuple(rows[-1]))
    return mesh(name, bm, m, p, A, smooth)


def crystal(name, p, radius, height, m, A=I, sides=6):
    bm = bmesh.new()
    top = bm.verts.new((0, 0, height * .61))
    bottom = bm.verts.new((0, 0, -height * .39))
    row = [bm.verts.new(radial(tau * i / sides, radius)) for i in range(sides)]
    for i in range(sides):
        j = (i + 1) % sides
        bm.faces.new((top, row[i], row[j]))
        bm.faces.new((bottom, row[j], row[i]))
    return mesh(name, bm, m, p, A)


def tendril(name, points, radius, m):
    pts = [V(p) for p in points]
    for i, (a, b) in enumerate(zip(pts, pts[1:])):
        t = i / (len(pts) - 1)
        r = radius * (1 - .85 * t)
        beam(name, a, b, r, m, max(.004, r - radius * .85 / (len(pts) - 1)), 9)
        if i:
            orb(name + " joint", a, r * 1.02, m, sub=2)


def engine(p, size=1, hue=cyan):
    p = V(p)
    axis = V((-1, 0, 0))
    beam("Engine casing", p, p + axis * (.34 * size),
         .23 * size, armor, .27 * size, 20)
    q = p + axis * (.345 * size)
    ring("Thruster bell", q, .235 * size, .038 * size, steel, R(0, 90), 32)
    beam("Luminous exhaust", q, q + axis * (.055 * size),
         .205 * size, hue, .18 * size, 20)
    beam("Plasma plume", q + axis * (.05 * size), q + axis * (.52 * size),
         .13 * size, hue, .018 * size, 16)


def solar(p, width, depth, A=I):
    p = V(p)
    box("Array frame", p, (width, depth, .065), gold, A, .012)
    for j in range(4):
        for k in range(2):
            q = p + A @ V(((j - 1.5) * width / 4, (k - .5) * depth / 2, .042))
            box("Solar tile", q, (width * .226, depth * .44, .027),
                blue, A, .004)


def garden(p, radius):
    p = V(p)
    beam("Garden plinth", p - Z * .095, p, radius, ivory, radius, 32)
    ring("Garden gold rim", p, radius, .035, gold)
    orb("Oasis meadow", p, (radius * .94, radius * .94, radius * .13), leaf)
    for i in range(8):
        a = tau * i / 8
        q = p + radial(a, radius * (.38 + .23 * (i % 2)), radius * .15)
        beam("Living trunk", q, q + Z * radius * .23, radius * .035, copper)
        orb("Oasis canopy", q + Z * radius * .29,
            (radius * .145, radius * .145, radius * .22),
            lime if i % 2 else green, sub=2)
    orb("Transparent garden dome", p + Z * radius * .09,
        (radius, radius, radius * .82), glass, sub=4)


def conventional():
    begin("Warship_Conventional")
    hull("White-gold battleship", [(-2.7, .43, .35, 0), (-2.25, .71, .5, 0),
         (-.6, .77, .52, .02), (1.45, .54, .4, 0), (2.85, .105, .16, .08)], ivory)
    for s in (-1, 1):
        hull("Armored broadside", [(-2.3, .19, .24, 0), (-1.5, .31, .3, 0),
             (.93, .23, .24, 0), (2.05, .055, .1, 0)], steel, (0, s * .61, 0))
        beam("Gold sheer line", (-2.17, s * .82, .11), (1.5, s * .64, .16), .036, gold)
        solar((-1.4, s * 1.11, .05), 1.57, .77, R(s * 16))
        engine((-2.48, s * .37, -.02), .95, ion)
        for i in range(8):
            box("Port lights", (-1.85 + i * .39, s * .77, .245),
                (.17, .04, .049), cyan, bevel=.008)
    for x, z in ((-.98, .49), (.28, .49), (1.37, .37)):
        beam("Turret foundation", (x, 0, z - .12), (x, 0, z + .13), .28, armor)
        box("Twin turret", (x, 0, z + .19), (.47, .5, .22), ivory)
        for s in (-1, 1):
            beam("Twin barrel", (x + .12, s * .115, z + .23),
                 (x + .91, s * .115, z + .29), .052, steel, .036)
    box("Command deck", (-1.72, 0, .59), (.59, .53, .33), ivory)
    box("Bridge glass", (-1.43, 0, .65), (.046, .44, .1), cyan)


def mechanical():
    begin("Warship_Mechanical")
    hull("Iron dreadnought", [(-2.5, .61, .5, 0), (-1.9, .88, .73, 0),
         (1.27, .86, .68, 0), (2.26, .62, .51, 0)], armor)
    for i in range(9):
        x = -2.08 + i * .47
        box("Exposed armored rib", (x, 0, .02), (.17, 1.83, 1.27),
            steel if i % 2 else copper, bevel=.075)
        box("Heat vent", (x, 0, .676), (.085, 1.25, .053), orange)
    for s in (-1, 1):
        for i in range(3):
            x = -1.75 + i * .59
            p = V((x, s * .56, .56))
            beam("Foundry chimney", p, p + Z * .65, .16, armor, .135, 10)
            ring("Chimney lip", p + Z * .65, .14, .033, copper, segments=28)
            orb("Furnace glow", p + Z * .65, (.11, .11, .035), orange)
        for x in (-1.3, .58):
            p = V((x, s * .96, 0))
            ring("Gear rim", p, .38, .09, copper, R(90), 40)
            for j in range(12):
                a = tau * j / 12
                q = p + V((cos(a), 0, sin(a))) * .45
                box("Gear tooth", q, (.15, .16, .14), steel, R(0, -j * 30))
        engine((-2.44, s * .48, 0), 1.15, orange)
    for x, r, m in ((2.12, .54, steel), (2.45, .44, copper), (2.72, .36, black)):
        beam("Siege aperture", (x - .28, 0, 0), (x + .15, 0, 0), r, m, r, 24)
    ring("Plasma muzzle", (2.89, 0, 0), .32, .063, orange, R(0, 90))
    orb("Molten chamber", (2.89, 0, 0), (.07, .25, .25), yellow)


def psionic():
    begin("Warship_Psionic")
    hull("Cathedral nave", [(-2.55, .08, .14, .12), (-1.1, .55, .47, 0),
         (.49, .43, .46, 0), (2.75, .032, .059, .32)], ivory)
    crystal("Suspended soul core", (0, 0, .66), .42, 1.64, violet)
    for radius in (.48, .61):
        ring("Sanctum orbit", (0, 0, .6), radius, .028, gold, R(74, 18))
    for s in (-1, 1):
        for i in range(5):
            p = V((1.27 - i * .64, s * (.62 + i * .23), .12 + i * .105))
            A = R(s * 20, 58 + i * 4, -s * 12)
            crystal("Detached amethyst feather", p, .22 + i * .018,
                    1.13 + .19 * i, lilac if i % 2 else violet, A)
            crystal("Gold feather root", p - A @ Z * .38, .17, .57, gold, A)
        for i in range(3):
            p = V((-1.65 + i * .38, s * .29, .36))
            crystal("Cathedral spire", p, .126, .92 - i * .15, ivory)
            orb("Spire star", p + Z * (.57 - i * .085), .045, violet, sub=2)


def genetic():
    begin("Warship_Genetic")
    hull("Leviathan mantle", [(-2.42, .12, .14, -.12), (-1.44, .55, .52, 0),
         (.15, .88, .73, .07), (1.57, .71, .57, .12), (2.49, .09, .13, -.07)],
         shell, facets=16, smooth=True)
    for i in range(10):
        x = -1.9 + i * .42
        f = .38 + .59 * sin(pi * (i + 1) / 11)
        orb("Overlapping dorsal scute", (x, 0, .38 * f),
            (.47, .79 * f, .38 * f), bone if i % 3 == 0 else shell, R(0, -18))
        for s in (-1, 1):
            p = V((x, s * .78 * f, .11))
            orb("Bioluminescent spore sac", p, (.24, .18, .235),
                green if i % 3 else pink)
            beam("Chitin rib", (x - .14, s * .18, .58 * f),
                 (x + .16, s * .84 * f, -.16), .066, bone, .025)
    for s in (-1, 1):
        for k in range(3):
            pts = [(-1.5 - 1.88 * t, s * (.22 + (.78 + k * .22) * t),
                    .13 * k + .36 * sin(t * 5 + k * .62) - .15)
                   for t in (j / 10 for j in range(11))]
            tendril("Curved caudal fin", pts, .135 - k * .019, shell if k else bone)
        orb("Sensory eye", (1.97, s * .42, .22), (.23, .12, .13), pink)


def cube_frame(p, size, m, A=I, radius=.027):
    p = V(p)
    corners = [p + A @ V((size * x, size * y, size * z))
               for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)]
    for i in range(8):
        for bit in (1, 2, 4):
            j = i ^ bit
            if i < j:
                beam("Neon lattice", corners[i], corners[j], radius, m, sides=8)
    return corners


def digital():
    begin("Warship_Digital")
    cube_frame(ZERO, .68, cyan, R(17, 0, 12), .034)
    cube_frame(ZERO, .43, indigo, R(36, 24, 37), .026)
    crystal("Quantum processor", ZERO, .35, 1.08, cyan, R(23, 45))
    for s in (-1, 1):
        for i in range(4):
            p = V((-1.66 + i * 1.09, s * (.89 - .1 * i), .11 * (-1) ** i))
            A = R(0, 0, -s * (8 + i * 3))
            box("Distributed obsidian blade", p, (.92, .39, .54), black, A, .075)
            box("Data channel", p + A @ V((0, s * .205, .08)),
                (.79, .034, .066), cyan, A, .008)
            for j in range(3):
                box("Matrix bit", p + A @ V(((j - 1) * .22, 0, .29)),
                    (.135, .16, .073), indigo if j == 1 else steel, A, .012)
        crystal("Forward logic blade", (2.12, s * .42, 0), .31, 1.58, black, R(0, 90))
    for i in range(10):
        a = tau * i / 10
        crystal("Floating data shard", (1.48 * cos(a), 1.49 * sin(a), .46 + .29 * sin(3*a)),
                .095, .39, indigo if i % 2 else cyan, R(i * 17, 28, i * 36))


def petal(p, A, length, width, material):
    hull("Leaf sail", [(0, .045, .044, 0), (.29 * length, width, .089, .075),
         (.65 * length, width * .83, .063, .15), (length, .018, .023, .21)],
         material, p, A, 8)
    beam("Leaf midrib", V(p) + A @ V((0, 0, .046)),
         V(p) + A @ V((length, 0, .235)), .027, gold, .01, 8)


def ecological():
    begin("Warship_Ecological")
    hull("Symbiotic keel", [(-2.45, .17, .22, 0), (-1.33, .51, .41, 0),
         (.55, .63, .4, 0), (2.59, .06, .08, .17)], ivory)
    garden((.12, 0, .38), .67)
    for s in (-1, 1):
        for i in range(4):
            a = s * (51 + 23 * i)
            p = V((1.09 - .66 * i, s * .29, .015))
            petal(p, R(s * 9, -5 - i * 4, a), 1.47 + .23 * i,
                  .34 + i * .023, lime if i % 2 else leaf)
        engine((-2.07, s * .25, -.04), .72, green)
        for i in range(7):
            orb("Pollen beacon", (-1.42 + .43 * i, s * .48, .18),
                .043, yellow, sub=2)


def ark():
    begin("ColonyArk_Grand")
    box("Interstellar spine", (0, 0, 0), (7.8, .43, .46), steel, bevel=.08)
    for s in (-1, 1):
        for q in (-1, 1):
            beam("Long truss rail", (-3.46, s * .57, q * .54),
                 (3.32, s * .57, q * .54), .063, gold, sides=10)
            for i in range(12):
                x = -3.46 + i * .56
                beam("Diagonal lattice", (x, s * .57, q * .54),
                     (x + .56, s * .57, -q * .54), .028, steel, sides=8)
    for i, x in enumerate((-2.09, -.12, 1.85)):
        beam("Habitat drum %d" % (i + 1), (x - .63, 0, 0), (x + .63, 0, 0),
             .91, gold, .91, 48)
        for j in range(5):
            ring("Habitat rotation band", (x - .57 + .285 * j, 0, 0),
                 .925, .052, ivory if j % 2 == 0 else steel, R(0, 90))
        for j in range(16):
            a = tau * j / 16
            A = R(math.degrees(a))
            p = V((x, .921 * cos(a), .921 * sin(a)))
            box("Habitat window ribbon", p, (1.03, .044, .142),
                cyan if j % 3 else leaf, A, .012)
    hull("Forward ice shield", [(2.77, .47, .47, 0), (3.28, 1.14, 1.14, 0),
         (3.61, 1.19, 1.19, 0), (4.25, .19, .19, 0)], frost, facets=16)
    ring("Shield perimeter", (3.48, 0, 0), 1.18, .079, ivory, R(0, 90))
    for s in (-1, 1):
        for q in (-1, 1):
            p = V((-3.54, s * .55, q * .55))
            box("Fusion engine cradle", p, (.69, .57, .57), armor)
            engine(p - V((.26, 0, 0)), 1.21, cyan)


def conventional_station():
    begin("Station_Conventional")
    for r, w, m in ((1.82, .19, ivory), (2.02, .057, gold), (1.63, .045, cyan)):
        ring("Centrifuge wheel", ZERO, r, w, m)
    beam("Axial docking port", (0, 0, -.77), (0, 0, .89), .42, steel, .31, 24)
    for i in range(12):
        a = tau * i / 12
        A = R(0, 0, i * 30)
        beam("Wheel spoke", radial(a, .29), radial(a, 1.79), .068, steel)
        box("Habitat block", radial(a, 1.83), (.41, .62, .41), ivory, A)
        box("Observation window", radial(a, 2.044), (.031, .49, .14), cyan, A)
        if i % 3 == 0:
            beam("Docking arm", radial(a, 1.97), radial(a, 2.69), .105, gold)
            box("Docking terminal", radial(a, 2.67), (.32, .55, .35), steel, A)
            solar(radial(a + .19, 1.15, .16), .85, .42, A)


def mechanical_station():
    begin("Station_Mechanical")
    ring("Forge torus", ZERO, 1.69, .28, armor)
    ring("Molten casting track", (0, 0, .22), 1.69, .09, orange)
    for i in range(20):
        a = tau * i / 20
        A = R(0, 0, i * 18)
        box("Foundry tooth", radial(a, 1.92), (.64, .38, .53),
            copper if i % 4 == 0 else steel, A, .058)
        if i % 5 == 0:
            beam("Gantry", radial(a, 1.52, -.24), radial(a, .45, .62), .123, steel)
            box("Anvil gantry", radial(a, 1.69, .75), (.69, .56, 1.19), armor, A)
            box("Crucible slit", radial(a, 1.32, .79), (.08, .44, .69), orange, A)
    beam("Orbital crucible", (0, 0, -.87), (0, 0, .49), .48, copper, .71, 16)
    ring("Furnace rim", (0, 0, .49), .68, .095, steel)
    orb("White-hot melt", (0, 0, .5), (.59, .59, .13), yellow)


def psionic_station():
    begin("Station_Psionic")
    crystal("Floating diamond shrine", ZERO, .91, 3.55, lilac, sides=8)
    crystal("Sacred crown", (0, 0, 2.15), .32, 1.29, violet)
    for i, A in enumerate((R(18), R(-32, 13), R(68, 19))):
        r = 1.39 + .29 * i
        ring("Rune orbit", ZERO, r, .045, gold, A)
        for j in range(12):
            a = tau * j / 12
            p = A @ radial(a, r)
            crystal("Orbiting rune", p, .088, .39,
                    violet if j % 3 else ivory, A @ R(0, 22, j * 30))
    for i in range(6):
        a = tau * i / 6
        crystal("Temple pillar", radial(a, .89, -.35), .17, 1.35, ivory)
        orb("Sacred luminary", radial(a, .89, .5), .088, violet)


def genetic_station():
    begin("Station_Genetic")
    orb("Living orbital cocoon", ZERO, (1.12, 1.12, 1.85), shell, sub=4)
    for i in range(12):
        a = tau * i / 12
        pts = [radial(a + .58 * t, .31 + .87 * sin(pi * t), -1.62 + 3.24 * t)
               for t in (j / 12 for j in range(13))]
        tendril("Cocoon meridian", pts, .115, bone)
        p = radial(a, 1.13, .41 * sin(3 * a))
        orb("Incubation pod", p, (.39, .32, .61), green if i % 3 else pink,
            R(8, 13, i * 30))
        if i % 2 == 0:
            tendril("Free orbital root",
                    [radial(a + .66 * t, .61 + 1.39 * t, -.93 - .73 * sin(pi*t))
                     for t in (j / 9 for j in range(10))], .105, shell)


def digital_station():
    begin("Station_Digital")
    outer = cube_frame(ZERO, 1.31, cyan, R(13, 21, 8), .042)
    inner = cube_frame(ZERO, .73, indigo, R(13, 21, 8), .037)
    for i, (a, b) in enumerate(zip(outer, inner)):
        beam("Hypercube dimension", a, b, .028, cyan)
        box("Corner processor", a, (.31, .31, .31), black, R(13, 21, 8))
        orb("Matrix port", a, .135, cyan, sub=2)
    box("Data singularity", ZERO, (.75, .75, .75), black, R(37, 42, 23))
    cube_frame(ZERO, .46, cyan, R(37, 42, 23))
    for i in range(18):
        a = tau * i / 18
        box("Orbiting packet", radial(a, 2.16, .56 * sin(3 * a)),
            (.105, .29, .13), cyan if i % 3 else indigo, R(0, 18, i * 20))


def ecological_station():
    begin("Station_Ecological")
    ring("Garden promenade", ZERO, 1.29, .13, ivory)
    ring("Nutrient conduit", ZERO, 1.43, .039, green)
    garden((0, 0, .04), .81)
    for i in range(10):
        a = tau * i / 10
        A = R(0, -12 if i % 2 else 4, i * 36)
        petal(radial(a, .56), A, 1.94, .43, leaf if i % 2 else lime)
        beam("Botanical spoke", radial(a, .47, -.09), radial(a, 1.73, -.09), .058, gold)
        if i % 2 == 0:
            garden(radial(a, 1.49, .17), .36)
        else:
            orb("Flower crown", radial(a, 2.16, .55), .127, pink, sub=2)


def inspect_mesh(obj):
    data = obj.data
    data.calc_loop_triangles()
    bm = bmesh.new()
    bm.from_mesh(data)
    volume = abs(bm.calc_volume(signed=True))
    bad = sum(not e.is_manifold for e in bm.edges)
    bm.free()
    pts = [obj.matrix_world @ v.co for v in data.vertices]
    finite = bool(pts) and all(math.isfinite(c) for p in pts for c in p)
    if not finite or not data.loop_triangles or not math.isfinite(volume) or volume <= 1e-13 or bad:
        raise ValueError(f"{obj.name}: finite={finite}, volume={volume}, bad_edges={bad}")
    bounds = [[fn(p[i] for p in pts) for i in range(3)] for fn in (min, max)]
    return {"mesh": obj.name, "vertices": len(pts), "triangles": len(data.loop_triangles),
            "volume": volume, "aabb": bounds, "nonmanifold_edges": bad}


def verify_glb(path):
    with path.open("rb") as f:
        magic, version, length = struct.unpack("<4sII", f.read(12))
        chunk_size, kind = struct.unpack("<I4s", f.read(8))
        doc = json.loads(f.read(chunk_size).decode("utf-8"))
    if (magic != b"glTF" or version != 2 or length != path.stat().st_size
            or length <= 20 or kind != b"JSON" or not doc.get("meshes")):
        raise ValueError(f"Invalid GLB {path}")
    return length


def audit(name, coll, export=False):
    bpy.context.view_layer.update()
    records = [inspect_mesh(o) for o in coll.objects if o.type == "MESH"]
    if not records:
        raise RuntimeError(f"Empty asset {name}")
    path = GLB / (name + ".glb")
    if export:
        bpy.ops.object.select_all(action="DESELECT")
        for obj in coll.objects:
            obj.select_set(True)
        bpy.context.view_layer.objects.active = coll.objects[0]
        result = bpy.ops.export_scene.gltf(filepath=str(path), export_format="GLB",
                                         use_selection=True, export_materials="EXPORT",
                                         export_cameras=False, export_lights=False,
                                         export_yup=True, export_animations=False)
        if "FINISHED" not in result:
            raise RuntimeError(name)
        bpy.ops.object.select_all(action="DESELECT")
    return {"name": name, "glb": "glb/" + path.name, "bytes": verify_glb(path),
            "mesh_count": len(records), "vertices": sum(x["vertices"] for x in records),
            "triangles": sum(x["triangles"] for x in records), "meshes": records}


def append_celestials():
    prior = json.loads(CHECK.read_text(encoding="utf-8"))
    if prior.get("status") != "PASS" or prior.get("asset_count") != 7:
        raise RuntimeError("Celestial validation incomplete")
    with bpy.data.libraries.load(str(LIBRARY), link=False) as (src, dst):
        missing = set(CELESTIALS) - set(src.collections)
        if missing:
            raise RuntimeError(f"Missing celestial collections: {missing}")
        dst.collections = list(CELESTIALS)
    for name, coll in zip(CELESTIALS, dst.collections):
        if coll is None:
            raise RuntimeError(name)
        coll.use_fake_user = True
        celestials[name] = coll
        scene.collection.children.link(coll)
    bpy.context.view_layer.update()


def studio():
    global current
    current = bpy.data.collections.new("Cosmic studio")
    scene.collection.children.link(current)
    world = bpy.data.worlds.new("Deep space")
    world.use_nodes = True
    nt = world.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputWorld")
    bg = nt.nodes.new("ShaderNodeBackground")
    bg.inputs[0].default_value = color("101B3A")
    bg.inputs[1].default_value = .34
    nt.links.new(bg.outputs[0], out.inputs[0])
    scene.world = world
    data = bpy.data.cameras.new("Observatory lens")
    data.type = "ORTHO"
    data.ortho_scale = 24
    data.clip_end = 180
    cam = bpy.data.objects.new("Review camera", data)
    current.objects.link(cam)
    cam.location = (0, -42, 0)
    cam.rotation_euler = (pi / 2, 0, 0)
    scene.camera = cam
    for name, loc, c, power, size in (
            ("Warm key", (-7, -11, 12), "FFE2BF", 3700, 9),
            ("Cobalt fill", (9, -9, 5), "92C5FF", 2500, 8),
            ("Cyan rim", (-9, 5, 5), "38CFFF", 4300, 7),
            ("Amber rim", (8, 5, -5), "FF9C53", 3500, 7)):
        light = bpy.data.lights.new(name, "AREA")
        light.energy, light.size, light.color = power, size, color(c)[:3]
        obj = bpy.data.objects.new(name, light)
        current.objects.link(obj)
        obj.location = loc
        obj.rotation_euler = (-V(loc)).to_track_quat("-Z", "Y").to_euler()
    palette = [glow("Starlight %d" % i, c, w) for i, (c, w) in enumerate(
        (("98B5FF", 1.3), ("FFE2AB", 2.1), ("A7EAFF", 3.1)))]
    bm = bmesh.new()
    for i in range(2100):
        x, z = rng.uniform(-12.4, 12.4), rng.uniform(-7.1, 7.1)
        if i > 1550:
            z = -.28 * x + rng.gauss(0, .72)
        p = V((x, 18, z))
        result = bmesh.ops.create_icosphere(bm, subdivisions=1,
                                            radius=.005 + .023 * rng.random() ** 7,
                                            matrix=Matrix.Translation(p))
        for v in result["verts"]:
            for f in v.link_faces:
                f.material_index = i % 3
    mesh("Milky Way starfield", bm, palette)
    current = None


def plate(name):
    global display
    if display is not None:
        display.hide_render = True
        display.hide_viewport = True
    display = bpy.data.collections.new(name)
    scene.collection.children.link(display)


def instance(name, p, scale, A=I):
    coll = assets.get(name) or celestials.get(name)
    if coll is None:
        raise KeyError(name)
    obj = bpy.data.objects.new("Display " + name, None)
    obj.instance_type = "COLLECTION"
    obj.instance_collection = coll
    display.objects.link(obj)
    obj.location = p
    obj.scale = (scale,) * 3
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = A.to_quaternion()
    return obj


def fit(name, x, z, w, h, A, depth=0):
    coll = assets.get(name) or celestials.get(name)
    points = [A @ (obj.matrix_world @ V(c))
              for obj in coll.objects for c in obj.bound_box]
    lo = V(tuple(min(p[i] for p in points) for i in range(3)))
    hi = V(tuple(max(p[i] for p in points) for i in range(3)))
    scale = min(w / (hi.x - lo.x), h / (hi.z - lo.z))
    p = V((x, depth, z)) - (lo + hi) * (.5 * scale)
    return instance(name, p, scale, A)


def render(filename):
    path = RENDERS / filename
    scene.render.filepath = str(path)
    bpy.context.view_layer.update()
    if "FINISHED" not in bpy.ops.render.render(write_still=True):
        raise RuntimeError(filename)
    if not path.is_file() or path.stat().st_size < 32:
        raise RuntimeError(f"Missing render {filename}")
    with path.open("rb") as f:
        header = f.read(24)
    if header[:8] != b"\x89PNG\r\n\x1a\n" or struct.unpack(">II", header[16:24]) != (1920, 1080):
        raise RuntimeError(f"Invalid PNG {filename}")
    return {"file": "renders/" + filename, "bytes": path.stat().st_size,
            "resolution": [1920, 1080]}


def showcase_ships():
    plate("03 | Fleet showcase")
    for i, faction in enumerate(PATHS):
        row, col = divmod(i, 3)
        x = (-8, 0, 8)[col] if row == 0 else (-9, -3, 3)[col]
        fit("Warship_" + faction, x, 3.19 if row == 0 else -3.15,
            7.08 if row == 0 else 5.48, 5.37,
            R(28, -8, -27 + i * 2))
    fit("ColonyArk_Grand", 9, -3.15, 5.55, 5.4, R(29, -11, -28))
    return render("03_fleets_6paths_showcase.png")


def showcase_stations():
    plate("04 | Station showcase")
    for i, faction in enumerate(PATHS):
        row, col = divmod(i, 3)
        fit("Station_" + faction, (-8, 0, 8)[col],
            3.22 if not row else -3.22, 6.8, 5.6,
            R(34 if i != 2 else 18, -12, 19 + i * 7))
    return render("04_stations_6paths_showcase.png")


def panorama():
    plate("01 | Star system panorama")
    instance("Dyson_Megastructure", (-2.18, 2, 1.15), 1.27, R(9, -8, 10))
    instance("Star_Main", (-2.18, 2, 1.15), .81)
    instance("Planet_HomeWorld", (-8.37, -.8, 1.27), 1.16, R(0, 0, -11))
    instance("Planet_GasGiant", (6.79, 1.8, .73), 1.21, R(0, -7, 0))
    instance("Planet_IceWorld", (1.82, 3.3, 4.58), .69)
    instance("Planet_RockyColony", (-7.19, 4.1, 4.93), .61)
    instance("BlackHole_Singularity", (9.1, 7.5, 4.64), .51, R(0, -13, 0))
    for i, faction in enumerate(PATHS):
        x = -9.62 + i * 3.83
        z = -3.15 - .28 * cos(i * .9)
        fit("Warship_" + faction, x, z, 3.43, 2.03,
            R(26, -10, -29 + i * 2), -3.1 - i * .18)
        fit("Station_" + faction, x + .18, -5.35 + .18 * sin(i),
            2.15, 1.76, R(36, -14, i * 23), 1.25)
    fit("ColonyArk_Grand", 2.34, -.99, 3.48, 1.54, R(21, -10, -24), -4.7)
    data = bpy.data.lights.new("Stellar radiance", "POINT")
    data.energy = 620
    data.color = color("FFA54A")[:3]
    data.shadow_soft_size = 1.5
    obj = bpy.data.objects.new("Stellar radiance", data)
    display.objects.link(obj)
    obj.location = (-2.18, .3, 1.15)
    return render("01_star_system_panorama.png")


def main():
    builders = (conventional, mechanical, psionic, genetic, digital,
                ecological, ark, conventional_station, mechanical_station,
                psionic_station, genetic_station, digital_station,
                ecological_station)
    for builder in builders:
        builder()
    expected = {"Warship_" + p for p in PATHS} | {"Station_" + p for p in PATHS}
    expected.add("ColonyArk_Grand")
    if set(assets) != expected:
        raise RuntimeError("Fleet inventory mismatch")
    bpy.context.view_layer.update()
    results = [audit(name, coll, True) for name, coll in assets.items()]
    append_celestials()
    results.extend(audit(name, coll) for name, coll in celestials.items())
    if len(results) != 20:
        raise RuntimeError("Expected twenty validated hero assets")
    for coll in list(assets.values()) + list(celestials.values()):
        scene.collection.children.unlink(coll)
    studio()
    plates = [showcase_ships(), showcase_stations(), panorama()]
    celestial_png = RENDERS / "02_celestials_closeup_grid.png"
    with celestial_png.open("rb") as f:
        header = f.read(24)
    if header[:8] != b"\x89PNG\r\n\x1a\n" or struct.unpack(">II", header[16:24]) != (1920, 1080):
        raise RuntimeError("Missing or invalid celestial review plate")
    plates.append({"file": "renders/" + celestial_png.name,
                   "bytes": celestial_png.stat().st_size, "resolution": [1920, 1080]})
    bpy.context.view_layer.update()
    if "FINISHED" not in bpy.ops.wm.save_as_mainfile(
            filepath=str(ROOT / "fleets.blend"), check_existing=False):
        raise RuntimeError("Fleet library save failed")
    report = {
        "schema": 1, "status": "PASS", "blender": bpy.app.version_string,
        "render_engine": scene.render.engine, "render_samples": 24,
        "seed": 285109, "asset_count": len(results),
        "mesh_count": sum(a["mesh_count"] for a in results),
        "vertices": sum(a["vertices"] for a in results),
        "triangles": sum(a["triangles"] for a in results),
        "glb_bytes": sum(a["bytes"] for a in results),
        "assets": sorted(results, key=lambda x: x["name"]),
        "renders": sorted(plates, key=lambda x: x["file"]),
        "libraries": ["celestials.blend", "fleets.blend"],
        "validation": {"finite_aabb": True, "positive_mesh_volume": True,
                       "manifold_edges": True, "glb_header_and_mesh_inventory": True,
                       "png_dimensions": True},
        "scope": "Automated geometry, GLB container and render-file checks only.",
        "visual_review": "Pending human approval",
        "godot_import_review": "Pending",
    }
    (ROOT / "3d_validation_report.json").write_text(
        json.dumps(report, ensure_ascii=False, indent=2, allow_nan=False),
        encoding="utf-8")
    print("SANDBOX_3D_OK", report["asset_count"], report["mesh_count"],
          report["triangles"], report["glb_bytes"])


if __name__ == "__main__":
    main()
