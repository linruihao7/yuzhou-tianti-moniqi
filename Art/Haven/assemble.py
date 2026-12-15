"""Run only in a separate Blender factory scene. Read the Godot snapshot and place linked meshes."""
import sys,json,math
from pathlib import Path
import bpy
from mathutils import Matrix,Vector
sys.path.insert(0,str(Path(__file__).parent))
from yard import Part,PALETTE,METAL,GLAZE,LAMP
from publish import publish
import hull,axle,wings

def rgba(value):
    def srgb(s):
        c=int(s,16)/255
        return c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4
    return tuple(srgb(value[k:k+2]) for k in (0,2,4))+(1.,)
def paint(name,color):
    m=bpy.data.materials.new(name);m.diffuse_color=rgba(color)
    if not m.node_tree:m.use_nodes=True
    s=m.node_tree.nodes.get('Principled BSDF').inputs
    s['Base Color'].default_value=m.diffuse_color
    s['Metallic'].default_value=.48 if name in METAL else .085
    s['Roughness'].default_value=.18 if name in GLAZE else .36 if name in METAL else .52
    if name in LAMP:
        s['Emission Color'].default_value=m.diffuse_color;s['Emission Strength'].default_value=1.1
    return m

def create(name,v,f,m):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(v,[],f)
    names=list(dict.fromkeys(m))
    for n in names:mesh.materials.append(materials[n])
    slots={n:i for i,n in enumerate(names)}
    mesh.polygons.foreach_set('material_index',[slots[x] for x in m])
    mesh.update()
    if mesh.validate(verbose=True): raise ValueError(name)
    if 'Reference' not in name:
        mesh.shade_smooth()
        mesh.set_sharp_from_angle(angle=.54)
    mesh.calc_loop_triangles()
    if any(t.area<1e-10 for t in mesh.loop_triangles):raise ValueError('zero area '+name)
    return mesh

def library(key):
    form,s,v=key.split('_')
    g=Part()
    module={'Frame':axle,'Stator':axle,'Sector':hull,'Greenhouse':hull,'Signature':wings,'Street':wings}[form]
    module.build(g,form,int(s),int(v))
    return [create(key+' · '+n,vs,fs,ms) for n,(vs,fs,ms) in g.groups.items() if fs]

def reference(key,data):
    # Read original Godot triangles. These are scale references in the editable scene only.
    vv=data['v'];ff=data['f'];cc=data['colors']
    v=[(x,-z,y) for x,y,z in zip(vv[::3],vv[1::3],vv[2::3])]
    f=[(i,k,j) for i,j,k in zip(ff[::3],ff[1::3],ff[2::3])]
    mm=[]
    for i,_,_ in f:
        name='ref_'+cc[i]
        if name not in materials:materials[name]=paint(name,cc[i])
        mm.append(name)
    return [create(key+' · Reference',v,f,mm)]

def obj(name,mesh,collection,parent=None):
    ob=bpy.data.objects.new(name,mesh)
    collection.objects.link(ob);ob.parent=parent
    if mesh is None:ob.empty_display_size=.25
    return ob
def group(name):
    col=bpy.data.collections.new(name);scene.collection.children.link(col)
    return col
def look(o,at):
    o.rotation_euler=(Vector(at)-o.location).to_track_quat('-Z','Y').to_euler()

args=sys.argv[sys.argv.index('--')+1:]
source,output=map(Path,args)
assert bpy.app.background and not bpy.data.filepath and {o.name for o in bpy.context.scene.objects}=={'Cube','Camera','Light'}
output.mkdir(parents=True,exist_ok=True)
assert not (output/'Haven.blend').exists(), 'use a fresh build directory'
layout=json.loads(source.read_text(encoding='utf-8-sig'))
old=bpy.context.scene
scene=bpy.data.scenes.new('Haven • D390.6')
bpy.context.window.scene=scene
bpy.data.scenes.remove(old)
bpy.context.preferences.filepaths.save_version=0
if hasattr(bpy.context.preferences.filepaths,'file_preview_type'):
    bpy.context.preferences.filepaths.file_preview_type='NONE'
scene.unit_settings.system='METRIC';scene.frame_start=1;scene.frame_end=240;scene.render.fps=24
scene['Godot world']=layout['world'];scene['Game seconds']=str(layout['seconds'])
scene['Instructions']='Edit the mesh of any linked component. 1 unit = 1 game unit. Godot drives occupancy, motion and lighting. Only library_key designs are exported.'
materials={k:paint(k,c) for k,c in PALETTE.items()}
cols=[group(x) for x in ['00 · Original port','01 · Garden wheel','02 · Transfer wheel','03 · Residential wheel','04 · Fixed spine','05 · Camera and lights']]
root=obj('STATION',None,cols[0])
wheels=[obj('Spin L'+str(i+4),None,cols[i+1],root) for i in range(3)]
for i,w in enumerate(wheels):
    w.location.z=-7*i;w['period_days']=[29,-41,53][i]
C=Matrix.Rotation(math.pi/2,4,'X')
cache={};counts={}
for row in layout['entries']:
    key=row['key'];frm=key.split('_')[0]
    static=frm=='Stator'
    i=row['index']
    spinning=not static and row['tag'] in ('Module','Window')
    c=cols[1+i] if spinning else cols[4 if static else 0]
    first=key not in cache
    if first:cache[key]=library(key) if row['replace'] else reference(key,layout['refData'][key])
    counts[key]=counts.get(key,0)+1
    ob=obj(key+' #'+str(counts[key]).zfill(2),None,c,wheels[i] if spinning else root)
    if first and row['replace']:ob['library_key']=key
    ob['powered']=row['lit']
    a=row['matrix']; transform=C@Matrix([a[:4],a[4:8],a[8:12],[0,0,0,1]])@C.inverted()
    if spinning:transform.translation.z+=7*i
    ob.matrix_local=transform
    for m in cache[key]:obj(m.name,m,c,ob)
for w in wheels:
    driver=w.driver_add('rotation_euler',2).driver
    driver.expression='(frame-1)*'+str(2*math.pi/(24*w['period_days']))
camera=obj('Overview • 54 mm',bpy.data.cameras.new('Survey'),cols[5])
camera.data.lens=54;camera.location=(68,-90,58);look(camera,(0,0,-3))
scene.camera=camera
scene.render.resolution_x=1920;scene.render.resolution_y=1080;scene.render.resolution_percentage=100
scene.world=bpy.data.worlds.new('Space');scene.world.color=(.007,.017,.038)
for j,(loc,color,power) in enumerate([((5,-7,10),(1,.9,.75),4),((-5,2,3),(.36,.65,1),2)]):
    light=bpy.data.lights.new('Sun '+str(j),'SUN');light.energy=power;light.color=color;light.angle=.09
    o=obj(light.name,light,cols[5]);o.location=loc;look(o,(0,0,0))
scene.frame_set(1)
bpy.ops.object.select_all(action='DESELECT')
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            view=area.spaces.active;view.overlay.show_overlays=False
            view.region_3d.view_distance=86;view.region_3d.view_location=(0,0,-3)
            view.region_3d.view_rotation=camera.rotation_euler.to_quaternion()
            view.shading.color_type='MATERIAL';view.shading.show_cavity=True
print('ASSEMBLY',len(scene.objects),'objects',counts)
bpy.ops.wm.save_as_mainfile(filepath=str(output/'Haven.blend'),compress=True)
publish(output)
