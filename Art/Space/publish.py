"""Blender background build. Local vertices remain in metres even on the scaled model sheet."""
from pathlib import Path
import bpy,sys,re,math,struct,json,zlib,hashlib,importlib
import numpy as np
here=Path(__file__).resolve().parent
sys.path[:0]=[str(here),str(here.parent/'Haven')]
from yard import Part,PALETTE,code,METAL,GLAZE,LAMP
from mathutils import Vector

def pigment(name):
    def linear(channel):
        c=int(channel,16)/255
        return c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4
    col=PALETTE[name]
    m=bpy.data.materials.new(name)
    m.diffuse_color=tuple(linear(col[i:i+2]) for i in (0,2,4))+(1.,)
    if not m.node_tree:m.use_nodes=True
    ports=m.node_tree.nodes['Principled BSDF'].inputs
    ports['Base Color'].default_value=m.diffuse_color
    ports['Metallic'].default_value=.54 if name in METAL else .08
    ports['Roughness'].default_value=.22 if name in GLAZE else .38 if name in METAL else .54
    if name in LAMP:
        ports['Emission Color'].default_value=m.diffuse_color
        ports['Emission Strength'].default_value=1.2
    return m

def make_sheet(module,names):
    assert not bpy.data.filepath and bpy.app.background
    scene=bpy.context.scene
    for ob in list(scene.objects):bpy.data.objects.remove(ob,do_unlink=True)
    bpy.context.preferences.filepaths.save_version=0
    mats={n:pigment(n) for n in PALETTE}
    scene['Editing']='Edit linked local geometry in Edit Mode. Sheet spacing and object scale are ignored. Godot uses local axes and scene joints.'
    scene.name=module.__name__
    columns=math.ceil(math.sqrt(len(names)*1.5))
    for lod,label in [(2,'01 · Near'),(1,'02 · Medium'),(0,'03 · Distant')]:
        collection=bpy.data.collections.new(label)
        scene.collection.children.link(collection)
        for rank,key in enumerate(names):
            ident=key+'_L'+str(lod)
            g=Part()
            module.build(g,key,lod)
            vertices=[];faces=[];tags=[]
            for group,(v,f,t) in g.groups.items():
                base=len(vertices)
                vertices.extend(v)
                faces.extend([i+base for i in polygon] for polygon in f)
                tags.extend(t)
            if not faces:raise ValueError('empty '+ident)
            mesh=bpy.data.meshes.new(ident)
            mesh.from_pydata(vertices,[],faces)
            paints=list(dict.fromkeys(tags))
            for n in paints:mesh.materials.append(mats[n])
            ids={n:i for i,n in enumerate(paints)}
            mesh.polygons.foreach_set('material_index',[ids[n] for n in tags])
            mesh.update()
            if mesh.validate(verbose=True):raise ValueError(ident)
            mesh.shade_smooth()
            mesh.set_sharp_from_angle(angle=.54)
            ob=bpy.data.objects.new(ident,mesh)
            ob['SpaceArt']=ident
            collection.objects.link(ob)
            bb=np.array(vertices)
            centre=(bb.max(axis=0)+bb.min(axis=0))*.5
            size=3.15/max(np.ptp(bb,axis=0))
            ob.scale=Vector((size,)*3)
            ob.location=Vector(((rank%columns-(columns-1)/2)*4,(math.ceil(len(names)/columns)/2-.5-rank//columns)*4,0))-Vector(centre)*size
        collection.hide_viewport=lod!=2
        collection.hide_render=lod!=2
    for area in bpy.context.screen.areas:
        if area.type=='VIEW_3D':
            space=area.spaces.active
            space.region_3d.view_distance=columns*2.7
            space.region_3d.view_perspective='ORTHO'
            space.shading.color_type='MATERIAL'
            space.overlay.show_floor=False
            space.overlay.show_axis_x=space.overlay.show_axis_y=False
    bpy.ops.wm.save_as_mainfile(filepath=str(folder/(stem+'.blend')),compress=True)

def bake(path,expected):
    # Read the shipping geometry back from the GLB. The usual run-time glTF node
    # hierarchy is intentionally omitted: animation and addresses belong to Godot.
    raw=path.read_bytes()
    magic,ver,size,length,kind=struct.unpack_from('<4sIII4s',raw)
    assert (magic,ver,size,kind)==(b'glTF',2,len(raw),b'JSON')
    doc=json.loads(raw[20:20+length])
    buf=memoryview(raw)[28+length:]
    def read(idx):
        a=doc['accessors'][idx]; v=doc['bufferViews'][a['bufferView']]
        fmt={5121:'u1',5123:'<u2',5125:'<u4',5126:'<f4'}[a['componentType']]
        n={'SCALAR':1,'VEC3':3}[a['type']]
        assert 'byteStride' not in v and v['buffer']==0
        return np.frombuffer(buf,dtype=fmt,count=n*a['count'],offset=v.get('byteOffset',0)+a.get('byteOffset',0)).reshape(-1,n)
    chunks={}; records={};blob=bytearray()
    for node in doc['nodes']:
        name=node['name']
        assert name in expected and name not in records,name
        positions=[];normals=[];colors=[];faces=[];base=0
        for prim in doc['meshes'][node['mesh']]['primitives']:
            assert prim.get('mode',4)==4
            mat=doc['materials'][prim['material']]['name']
            pigment=bytes.fromhex(PALETTE[mat])+bytes([round(255*code(mat))])
            v=read(prim['attributes']['POSITION']);n=read(prim['attributes']['NORMAL'])
            idx=read(prim['indices']).astype('<i4').reshape(-1,3)
            assert len(v)==len(n) and len(idx) and np.isfinite(v).all() and np.isfinite(n).all(),name
            assert idx.min()>=0 and idx.max()<len(v) and np.abs(np.linalg.norm(n,axis=1)-1).max()<.01,name
            u,w,t=idx.T
            area=np.cross(v[w]-v[u],v[t]-v[u])
            align=np.sum(area*(n[u]+n[w]+n[t]),axis=1)
            if np.any(align<=0) or np.min(np.linalg.norm(area,axis=1))<1e-10:
                raise ValueError((name,mat,'invalid normal/degenerate',float(align.min()),float(np.min(np.linalg.norm(area,axis=1)))))
            faces.append(idx[:,[0,2,1]]+base)
            positions.append(v);normals.append(n);colors.append(pigment*len(v))
            base+=len(v)
        verts=np.vstack(positions)
        tris=np.vstack(faces)
        block=verts.tobytes()+np.vstack(normals).tobytes()+b''.join(colors)+tris.tobytes()
        digest=hashlib.sha256(block).hexdigest()
        if digest not in chunks:
            data=zlib.compress(block,5)
            chunks[digest]=(len(blob),len(data));blob+=data
        start,length=chunks[digest]
        records[name]=dict(vertices=base,triangles=len(tris),offset=start,size=length,
            low=verts.min(axis=0).tolist(),high=verts.max(axis=0).tolist(),sha256=digest)
    assert set(records)==expected,expected-set(records)
    head=bytearray(struct.pack('<4sI',b'ART1',len(records)))
    for name,row in sorted(records.items()):
        key=name.encode('ascii')
        assert len(key)<127
        head+=bytes([len(key)])+key+struct.pack('<4i',*(row[k] for k in ['vertices','triangles','offset','size']))
    (folder/(stem+'.spa')).write_bytes(head+blob)
    (folder/(stem+'.json')).write_text(json.dumps(dict(blender=bpy.app.version_string,glb=hashlib.sha256(raw).hexdigest(),
            groups=len(chunks),parts=records),indent=1,sort_keys=True),encoding='utf8')
    print('SPACE_BAKE_OK',stem,len(records),'unique',len(chunks),'bytes',len(blob),'triangles',*[sum(v['triangles'] for k,v in records.items() if k.endswith(str(i))) for i in range(3)])

stem,out=sys.argv[sys.argv.index('--')+1:]
folder=Path(out)
module=importlib.import_module(stem)
names=list(module.keys())
assert len(names)==len(set(names)) and all(re.fullmatch('[A-Za-z][A-Za-z_0-9]+',n) for n in names)
if not bpy.data.filepath:make_sheet(module,names)
expected={k+'_L'+str(d) for d in range(3) for k in names}
for col in bpy.data.collections:col.hide_viewport=col.hide_render=False
bpy.context.view_layer.update()
bpy.ops.object.select_all(action='DESELECT')
for ob in bpy.context.scene.objects:
    if 'SpaceArt' in ob:
        assert ob.name==ob['SpaceArt'] and ob.name in expected and ob.type=='MESH',ob.name
        ob.hide_set(False);ob.select_set(True)
glb=folder/(stem+'.glb')
assert 'FINISHED' in bpy.ops.export_scene.gltf(filepath=str(glb),export_format='GLB',use_selection=True,export_yup=True,
    export_normals=True,export_texcoords=False,export_cameras=False,export_lights=False,export_animations=False,export_apply=True)
bake(glb,expected)
