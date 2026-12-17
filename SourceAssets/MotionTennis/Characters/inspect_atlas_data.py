"""Read-only FBX/PNG data diagnosis; no rendering, posing or Unity execution."""
import bpy,json,math
from pathlib import Path
root=Path(__file__).resolve().parents[3]
art=root/"Assets/MotionTennis/Art/Characters"
bpy.ops.wm.read_factory_settings(use_empty=True)
atlas=bpy.data.images.load(str(art/"Textures/AthleteAtlas.png"))
pixels=list(atlas.pixels); width,height=atlas.size
bpy.ops.import_scene.fbx(filepath=str(art/"Resources/MotionTennis/Players/A1.fbx"))
meshes=[]
for obj in bpy.context.scene.objects:
    if obj.type!="MESH": continue
    uv=obj.data.uv_layers.active
    entries=list(uv.data) if uv else []
    values=[tuple(v.uv) for v in entries]
    colors={}
    for poly in obj.data.polygons:
        if not uv: break
        coords=[uv.data[i].uv for i in poly.loop_indices]
        u=sum(v.x for v in coords)/len(coords); v=sum(p.y for p in coords)/len(coords)
        x=min(width-1,max(0,int(u*width))); y=min(height-1,max(0,int(v*height)))
        rgb=tuple(round(pixels[(y*width+x)*4+j],3) for j in range(3))
        colors[str(rgb)]=colors.get(str(rgb),0)+1
    meshes.append(dict(name=obj.name,vertices=len(obj.data.vertices),uvLayers=len(obj.data.uv_layers),uvCount=len(entries),
        uvMin=[min(p[i] for p in values) if values else None for i in (0,1)],
        uvMax=[max(p[i] for p in values) if values else None for i in (0,1)],
        sampledFaceColors=colors,materials=[m.name if m else None for m in obj.data.materials]))
report=dict(atlasSize=[width,height],meshes=meshes,scope="FBX/PNG data only; no Unity, render or deformation checks")
dest=Path(__file__).resolve().parent/"atlas-data-diagnosis.json"
dest.write_text(json.dumps(report,indent=2),encoding="utf-8")
print("ATLAS_DATA_DIAGNOSIS "+json.dumps(report),flush=True)
