"""Publish the active Blender kit as reusable, locally centred glTF parts.
Edits to linked mesh data affect every copy. The first occurrence of each key is its master.
"""
from pathlib import Path
import json
import bpy
from mathutils import Vector, Matrix
import sys
sys.path.insert(0,str(Path(__file__).parent))
from yard import PALETTE,code

def publish(out):
    out=Path(out)
    objects=[ob for ob in bpy.context.scene.objects if 'library_key' in ob]
    assert len(objects)==23, len(objects)
    dest=bpy.data.collections.new('90 · GLB temporary bake')
    bpy.context.scene.collection.children.link(dest)
    baked=[]; manifest={}
    bpy.context.view_layer.update()
    dg=bpy.context.evaluated_depsgraph_get()
    for ob in objects:
        key=ob['library_key']
        vertices=[];faces=[];indices=[];slots=[]
        for child in sorted(ob.children,key=lambda c:c.name):
            if child.type!='MESH':continue
            evaluated=child.evaluated_get(dg)
            local=ob.matrix_world.inverted() @ evaluated.matrix_world
            tmp=evaluated.to_mesh()
            tmp.calc_loop_triangles()
            start=len(vertices)
            vertices.extend(tuple(local @ p.co) for p in tmp.vertices)
            for tri in tmp.loop_triangles:
                face=tuple(start+i for i in tri.vertices)
                faces.append(face)
                paint=tmp.materials[tri.material_index]
                if paint.name not in PALETTE:raise ValueError('Unmapped material '+paint.name)
                if paint not in slots: slots.append(paint)
                indices.append(slots.index(paint))
            evaluated.to_mesh_clear()
        m=bpy.data.meshes.new(key)
        m.from_pydata(vertices,[],faces)
        for mat in slots:m.materials.append(mat)
        m.polygons.foreach_set('material_index',indices)
        m.update()
        # Smooth only shallow changes of curvature, keep the machined shoulders crisp.
        m.shade_smooth()
        m.set_sharp_from_angle(angle=.54)
        assert not m.validate(verbose=True),key
        asset=bpy.data.objects.new(key,m)
        dest.objects.link(asset)
        if asset.name!=key:raise ValueError(asset.name)
        baked.append(asset)
        manifest[key]=len(faces)
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action='DESELECT')
    for item in baked:item.select_set(True)
    bpy.context.view_layer.objects.active=baked[0]
    path=out/'Haven.glb'
    result=bpy.ops.export_scene.gltf(filepath=str(path),export_format='GLB',use_selection=True,
        export_yup=True, export_normals=True, export_texcoords=False,export_cameras=False,
        export_lights=False,export_animations=False,export_materials='EXPORT',export_apply=False)
    if 'FINISHED' not in result:raise RuntimeError(result)
    metadata={'parts':manifest,'palette':{k:v+('%02x'%round(code(k)*255)) for k,v in PALETTE.items()}}
    (out/'Haven.json').write_text(json.dumps(metadata,indent=2),encoding='utf-8')
    for item in baked:
        mesh=item.data
        bpy.data.objects.remove(item,do_unlink=True)
        bpy.data.meshes.remove(mesh)
    bpy.data.collections.remove(dest)
    print('PUBLISH_OK',len(manifest),'unique triangles',sum(manifest.values()),'glb',path.stat().st_size)

if __name__=='__main__':
    import sys
    publish(Path(sys.argv[sys.argv.index('--')+1]))
