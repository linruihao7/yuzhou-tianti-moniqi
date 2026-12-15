"""Background check on a saved editable scene, without modifying the source."""
import bpy,sys,json,math
from pathlib import Path
from mathutils import Matrix
layout=json.loads(Path(sys.argv[sys.argv.index('--')+1]).read_text(encoding='utf-8-sig'))
scene=bpy.context.scene
assert scene['Godot world']==layout['world'] and int(scene['Game seconds'])==layout['seconds']
C=Matrix.Rotation(math.pi/2,4,'X')
parts=[];counts={};masters=set();worst=0
scene.frame_set(1)
for row in layout['entries']:
    k=row['key'];counts[k]=counts.get(k,0)+1
    name=k+' #'+str(counts[k]).zfill(2)
    ob=scene.objects[name]
    assert len(ob.children)>0 and all(o.type=='MESH' for o in ob.children)
    if 'library_key' in ob: masters.add(k)
    a=row['matrix']; expected=C@Matrix([a[:4],a[4:8],a[8:12],[0,0,0,1]])@C.inverted()
    delta=max(abs(ob.matrix_world[i][j]-expected[i][j]) for i in range(4) for j in range(4))
    assert delta<.00003,(name,delta)
    worst=max(delta,worst)
    parts.append((ob,ob.matrix_world.copy()))
assert len(masters)==23
scene.frame_set(25)
for ob,initial in parts:
    parent=ob.parent
    if 'period_days' in parent:
        height=parent.location.z
        T=Matrix.Translation((0,0,height))
        expected=T@Matrix.Rotation(math.tau/parent['period_days'],4,'Z')@T.inverted()@initial
    else:
        expected=initial
    assert max(abs(ob.matrix_world[i][j]-expected[i][j]) for i in range(4) for j in range(4))<.0001,ob.name
print(f'BLEND_OK version={bpy.app.version_string} objects={len(scene.objects)} pivots={len(parts)} masters={len(masters)} max_error={worst:.8f} rotation=pass fps={scene.render.fps} frames={scene.frame_start}..{scene.frame_end} camera={scene.camera.name}')
