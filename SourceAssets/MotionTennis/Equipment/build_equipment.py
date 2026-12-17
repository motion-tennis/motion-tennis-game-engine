"""Generate original equipment assets with Blender, without starting Unity or tests."""
import bpy
import importlib.util
import json
import math
import re
import shutil
import uuid
from pathlib import Path
from mathutils import Vector

SOURCE=Path(__file__).resolve().parent
PROJECT=SOURCE.parents[2]
ART=PROJECT/"Assets/MotionTennis/Art/Equipment"
MODELS=ART/"Resources/MotionTennis/Equipment"
TEXTURES=ART/"Textures"
EXPORTS=SOURCE/"GeneratedExports"
for path in (SOURCE,MODELS,TEXTURES,EXPORTS): path.mkdir(parents=True,exist_ok=True)
spec=importlib.util.spec_from_file_location("mt_geometry",SOURCE.parent/"Characters/build_players.py")
geo=importlib.util.module_from_spec(spec); spec.loader.exec_module(geo)
geo.B=lambda p: Vector((p[0],p[2],p[1]))
geo.CELLS=[]; geo.GRID=16; geo.SIZE=1024; geo.CELL=64
geo.PALETTE.update({"strings":"CFD7CE","ball":"DFF04D","seam":"FFFEDE","seam_edge":"8A9E31"})

def identifier(path): return uuid.uuid5(uuid.NAMESPACE_URL,"motion-tennis-equipment-v1/"+str(path.relative_to(PROJECT))).hex
def meta(path,kind="DefaultImporter",extra=""):
    dest=Path(str(path)+".meta")
    if not dest.exists():
        if kind=="TextureImporter": extra="  textureType: 0\n  textureShape: 1\n"+extra
        dest.write_text(f"fileFormatVersion: 2\nguid: {identifier(path)}\n{kind}:\n  externalObjects: {{}}\n{extra}",encoding="utf-8")
def empty(name,collection,parent=None,point=(0,0,0)):
    obj=bpy.data.objects.new(name,None); collection.objects.link(obj); obj.parent=parent; obj.location=geo.B(point); obj.empty_display_size=.035
    return obj
def beam(g,a,b,radius,color,sides=12,steps=1):
    a,b=Vector(a),Vector(b); axis=(b-a).normalized()
    u=axis.cross(Vector((0,1,0)) if abs(axis.y)<.9 else Vector((1,0,0))).normalized(); v=axis.cross(u)
    points=[a+(b-a)*r/steps for r in range(steps+1)]
    rows=[[p+u*(radius*math.cos(j*2*math.pi/sides))+v*(radius*math.sin(j*2*math.pi/sides)) for j in range(sides)] for p in points]
    g.surface(rows,points,color,lambda p:{"Head":1},cap=True)
def racket(color,proxy=False):
    g=geo.Geometry(); around,cross=(16,4) if proxy else (48,8)
    rows,centers=[],[]
    for r in range(around+1):
        a=r*math.pi*2/around; center=Vector((.16*math.cos(a),0,.43+.205*math.sin(a)))
        outward=Vector((math.cos(a),0,math.sin(a)))
        rows.append([center+outward*(.012*math.cos(j*2*math.pi/cross))+Vector((0,.012*math.sin(j*2*math.pi/cross),0)) for j in range(cross)])
        centers.append(center)
    g.surface(rows,centers,color,lambda p:{"Head":1})
    for sign in (-1,1): beam(g,(0,0,.10),(sign*.103,0,.276),.012,color,8 if proxy else 12,1 if proxy else 3)
    beam(g,(0,0,-.074),(0,0,.112),.023,"ink",8 if proxy else 16,1 if proxy else 8)
    g.ellipsoid((0,0,-.080),(.028,.028,.016),color,"Head",8 if proxy else 16,4 if proxy else 6)
    if not proxy:
        for z in (-.045,-.005,.035,.075): beam(g,(0,0,z-.003),(0,0,z+.003),.0236,"sole",16)
    # Opaque coarse string bed and five broad strips stay legible without transparency/tiny cylinders.
    tile=geo.island("strings"); center=g.vertex((0,.001,.43),{"Head":1})
    edge=[]
    for j in range(around):
        a=j*2*math.pi/around; edge.append(g.vertex((.147*math.cos(a),.001,.43+.192*math.sin(a)),{"Head":1}))
    for j in range(around):
        k=(j+1)%around
        g.face([center,edge[j],edge[k]],[(.5,.5),(.5+.47*math.cos(j*2*math.pi/around),.5+.47*math.sin(j*2*math.pi/around)),
            (.5+.47*math.cos(k*2*math.pi/around),.5+.47*math.sin(k*2*math.pi/around))],tile,(0,1,0))
        # Back face uses its own island; no negative scaling or transparent string material.
    back=geo.island("strings")
    back_center=g.vertex((0,.001,.43),{"Head":1})
    back_edge=[g.vertex((.147*math.cos(j*2*math.pi/around),.001,.43+.192*math.sin(j*2*math.pi/around)),{"Head":1}) for j in range(around)]
    for j in range(around):
        k=(j+1)%around
        g.face([back_center,back_edge[j],back_edge[k]],[(.5,.5),(.5+.47*math.cos(j*2*math.pi/around),.5+.47*math.sin(j*2*math.pi/around)),
            (.5+.47*math.cos(k*2*math.pi/around),.5+.47*math.sin(k*2*math.pi/around))],back,(0,-1,0))
    if not proxy:
        for x in (-.075,0,.075):
            length=.192*math.sqrt(1-(x/.147)**2)
            g.ellipsoid((x,.0025,.43),(.005,.0015,length),"paper","Head",8,4)
        for z in (-.085,.085):
            length=.147*math.sqrt(1-(z/.192)**2)
            g.ellipsoid((0,.0025,.43+z),(length,.0015,.005),"paper","Head",8,4)
    return g
def ball(proxy=False):
    g=geo.Geometry(); radius=.0335
    g.ellipsoid((0,0,0),(radius,radius,radius),"ball","Head",16 if proxy else 32,10 if proxy else 20)
    count=32 if proxy else 96; tile=geo.island("seam")
    ids=[]
    def point(a):
        phi=math.pi/2+.58*math.sin(2*a)
        return Vector((math.cos(a)*math.sin(phi),math.cos(phi),math.sin(a)*math.sin(phi)))
    for i in range(count+1):
        a=i*2*math.pi/count; normal=point(a); tangent=(point(a+.0001)-point(a-.0001)).normalized(); side=normal.cross(tangent).normalized()
        ids.append([g.vertex((normal+side*sign*.036).normalized()*(radius+.00012),{"Head":1}) for sign in (-1,1)])
    for i in range(count):
        g.face([ids[i][0],ids[i+1][0],ids[i+1][1],ids[i][1]],[(i/count,0),((i+1)/count,0),((i+1)/count,1),(i/count,1)],tile,point((i+.5)*2*math.pi/count))
    return g
def soft_disc(path):
    import struct,zlib
    size=64; data=bytearray()
    for y in range(size):
        data.append(0)
        for x in range(size):
            d=math.sqrt(((x+.5)/size*2-1)**2+((y+.5)/size*2-1)**2)
            alpha=max(0,1-d*d)**2 if d<1 else 0
            data.extend((255,255,255,int(alpha*255)))
    def chunk(t,p): return struct.pack(">I",len(p))+t+p+struct.pack(">I",zlib.crc32(t+p)&0xffffffff)
    path.write_bytes(b"\x89PNG\r\n\x1a\n"+chunk(b"IHDR",struct.pack(">IIBBBBB",size,size,8,6,0,0,0))+chunk(b"IDAT",zlib.compress(data,9))+chunk(b"IEND",b""))
def main():
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.context.scene.unit_settings.system="METRIC"; bpy.context.scene.unit_settings.scale_length=1
    material=bpy.data.materials.new("MT_EquipmentAtlas"); material.use_nodes=True
    material.node_tree.nodes.get("Principled BSDF").inputs["Roughness"].default_value=.8
    definitions=[("RacketTeal",racket("teal")),("RacketCoral",racket("coral")),("RacketProxy",racket("ink",True)),("TennisBall",ball()),("BallProxy",ball(True))]
    records=[]; roots=[]
    for index,(name,geometry) in enumerate(definitions):
        collection=bpy.data.collections.new(name); bpy.context.scene.collection.children.link(collection)
        root=empty(name,collection); mesh=geometry.object(name+"Mesh",collection,None,material); mesh.parent=root
        for label,p in (("BasisRight_1m",(1,0,0)),("BasisUp_1m",(0,1,0)),("BasisForward_1m",(0,0,1))): empty(label,collection,root,p)
        if name.startswith("Racket"):
            for label,p in (("GripOrigin",(0,0,0)),("FaceCenter",(0,0,.43)),("FaceNormalReference",(0,.1,.43))): empty(label,collection,root,p)
        mesh.data.calc_loop_triangles(); triangles=len(mesh.data.loop_triangles)
        records.append(dict(name=name,triangles=triangles,materials=1,nominalBallRadiusM=.0335 if "Ball" in name else None,
                            gripPivotM=[0,0,0] if name.startswith("Racket") else None))
        roots.append((root,collection)); print("Generated "+name+" / triangles "+str(triangles),flush=True)
    atlas=TEXTURES/"EquipmentAtlas.png"; geo.write_atlas(atlas)
    image=bpy.data.images.load(str(atlas)); texture=material.node_tree.nodes.new("ShaderNodeTexImage"); texture.image=image
    material.node_tree.links.new(texture.outputs["Color"],material.node_tree.nodes.get("Principled BSDF").inputs["Base Color"]); image.pack()
    for index,(root,collection) in enumerate(roots):
        bpy.ops.object.select_all(action="DESELECT")
        for obj in collection.objects: obj.select_set(True)
        bpy.context.view_layer.objects.active=root
        bpy.ops.export_scene.fbx(filepath=str(EXPORTS/(root.name+".fbx")),use_selection=True,object_types={"MESH","EMPTY"},
            global_scale=1,apply_unit_scale=True,apply_scale_options="FBX_SCALE_UNITS",axis_forward="-Z",axis_up="Y",
            use_space_transform=True,bake_space_transform=False,bake_anim=False,path_mode="COPY",embed_textures=True)
        root.location=geo.B(((index-2)*.65,0,0))
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/"MotionTennisEquipment.blend"))
    meta(atlas,"TextureImporter")
    texture_guid=re.search(r"^guid: (\w+)$",Path(str(atlas)+".meta").read_text(encoding="utf-8"),re.MULTILINE).group(1)
    text=(PROJECT/"Assets/MotionTennis/Materials/Court/WarmLines.mat").read_text(encoding="utf-8").replace("m_Name: WarmLines","m_Name: MT_EquipmentAtlas")
    for prop in ("_BaseMap","_MainTex"):
        text=re.sub(r"(- "+prop+r":\s*\n\s*m_Texture: )\{fileID: 0\}",r"\g<1>{fileID: 2800000, guid: "+texture_guid+", type: 3}",text)
    for prop in ("_BaseColor","_Color"): text=re.sub(r"(- "+prop+r": )\{[^}]+\}",r"\g<1>{r: 1, g: 1, b: 1, a: 1}",text)
    mat=ART/"MT_EquipmentAtlas.mat"; mat.write_text(text,encoding="utf-8"); meta(mat,"NativeFormatImporter","  mainObjectFileID: 2100000\n")
    disc=TEXTURES/"SoftDisc.png"; soft_disc(disc); meta(disc,"TextureImporter")
    # Resources also make the soft radial texture accessible without scene-specific references.
    fxtex=MODELS/"SoftDisc.png"; shutil.copy2(disc,fxtex); meta(fxtex,"TextureImporter")
    effect_material=MODELS/"SoftEffect.mat"
    if not effect_material.exists():
        effect=text.replace("m_Name: MT_EquipmentAtlas","m_Name: SoftEffect")
        shader_guid="650dd9526735d5b46b79224bc6e94025" # Project URP Unlit shader, referenced by the Resources material.
        effect=re.sub(r"m_Shader: \{[^}]+\}","m_Shader: {fileID: 4800000, guid: "+shader_guid+", type: 3}",effect)
        disc_guid=re.search(r"^guid: (\w+)$",Path(str(fxtex)+".meta").read_text(encoding="utf-8"),re.MULTILINE).group(1)
        for prop in ("_BaseMap","_MainTex"):
            effect=re.sub(r"(- "+prop+r":\s*\n\s*m_Texture: )\{[^}]+\}",r"\g<1>{fileID: 2800000, guid: "+disc_guid+", type: 3}",effect)
        for prop,value in {"_Surface":1,"_Blend":0,"_SrcBlend":5,"_DstBlend":10,"_SrcBlendAlpha":1,"_DstBlendAlpha":10,"_ZWrite":0,"_Cull":0}.items():
            effect=re.sub(r"(- "+prop+r": )[^\r\n]+",r"\g<1>"+str(value),effect)
        effect=effect.replace("m_CustomRenderQueue: -1","m_CustomRenderQueue: 3000").replace("RenderType: Opaque","RenderType: Transparent")
        effect=re.sub(r"m_ValidKeywords:[\s\S]*?  m_InvalidKeywords:","m_ValidKeywords:\n  - _SURFACE_TYPE_TRANSPARENT\n  m_InvalidKeywords:",effect)
        effect_material.write_text(effect,encoding="utf-8"); meta(effect_material,"NativeFormatImporter","  mainObjectFileID: 2100000\n")
    for record in records:
        dest=MODELS/(record["name"]+".fbx"); shutil.copy2(EXPORTS/dest.name,dest); meta(dest,"ModelImporter")
    manifest=dict(status="generated_assets_unity_acceptance_pending",blender=bpy.app.version_string,assets=records,
        units="metres; Unity target +X right, +Y face normal/up, +Z shaft forward; grip at origin",
        sourceFrame="Blender +X right, +Z up, +Y forward; reflected Unity design coordinates (x,z,y)",
        fbx=dict(forward="-Z",up="Y",globalScale=1,applyUnitScale=True,embeddedAtlas=True),
        mountOffsets=dict(leftPositionM=[0,0,0],rightPositionM=[0,0,0],leftEulerDegrees=[0,0,0],rightEulerDegrees=[0,0,0],
            assetFacingCorrection="Derived as a proper rotation from named FBX basis probes before applying these offsets"),
        faceCenterM=[0,0,.43],ballNominalRadiusM=.0335,collisionGeometry="Not defined; production collision belongs to the Pi contract",
        atlas=dict(resolution=[1024,1024],islands=len(geo.CELLS),strings="opaque bed plus five coarse strips; no transparent/tiny-cylinder lattice"),
        verified=dict(unityImport=False,leftRightAttachment=False,twoCameraReadability=False,effectRendering=False))
    (ART/"equipment-manifest.json").write_text(json.dumps(manifest,indent=2),encoding="utf-8")
    print("MOTION_TENNIS_EQUIPMENT_GENERATED "+json.dumps(records),flush=True)
if __name__=="__main__": main()
