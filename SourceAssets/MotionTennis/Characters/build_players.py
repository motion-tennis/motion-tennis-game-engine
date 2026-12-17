"""Original Motion Tennis character assets. Run with Blender --background --python.

Creates assets only; does not launch Unity or execute acceptance/deformation tests.
Source coordinates: x right, y up, z forward (metres). Blender export source: x right, z up, +y forward.
"""
import bpy
import json
import math
import shutil
import struct
import sys
import uuid
import zlib
from pathlib import Path
from mathutils import Vector, Quaternion

SOURCE = Path(__file__).resolve().parent
PROJECT = SOURCE.parents[2]
ART = PROJECT / "Assets/MotionTennis/Art/Characters"
EXPORTS = SOURCE / "GeneratedExports"
MODELS = ART / "Resources/MotionTennis/Players"
TEXTURES = ART / "Textures"
for folder in (EXPORTS, MODELS, TEXTURES):
    folder.mkdir(parents=True, exist_ok=True)

def guid(name):
    return uuid.uuid5(uuid.NAMESPACE_URL, "motion-tennis-original-athletes-v1/" + name).hex

def meta(path, importer="DefaultImporter", extra=""):
    target = Path(str(path) + ".meta")
    if not target.exists():
        if importer == "TextureImporter":
            extra = "  textureType: 0\n  textureShape: 1\n" + extra
        target.write_text(f"fileFormatVersion: 2\nguid: {guid(str(path.relative_to(PROJECT)))}\n{importer}:\n  externalObjects: {{}}\n{extra}", encoding="utf-8")

def B(p):
    # Artist modelling frame -> Blender data. The positive basis probes remain the import contract.
    return Vector((p[0], p[2], p[1]))

PALETTE = {
    "paper": "F6F3EB", "ink": "142F3A", "teal": "37AAA5", "coral": "EE9C82",
    "ball": "E0EF58", "sole": "314A51", "white": "FFFEFA", "skin_base": "CF9A77",
    "skin_a1": "E6B595", "skin_a2": "B97953", "skin_b1": "754A38", "skin_b2": "D69B73",
    "hair_a1": "44312A", "hair_a2": "272C31", "hair_b1": "242326", "hair_b2": "794B31"
}
CELLS = []
GRID = 64
SIZE = 2048
CELL = SIZE // GRID

def island(color):
    index = len(CELLS)
    if index >= GRID * GRID:
        raise RuntimeError("Atlas island allocation exhausted; enlarge its grid deliberately.")
    CELLS.append(PALETTE.get(color, color))
    x, y = index % GRID, index // GRID
    pad = 3
    return ((x * CELL + pad) / SIZE, (y * CELL + pad) / SIZE,
            (CELL - 2 * pad) / SIZE, (CELL - 2 * pad) / SIZE)

def normalized(weights):
    values = {k: v for k, v in weights.items() if v > .00001}
    total = sum(values.values())
    return {k: v / total for k, v in values.items()}

def blend(a, b, t):
    t = max(0, min(1, t))
    return normalized({a: 1 - t, b: t}) if a != b else {a: 1}

class Geometry:
    def __init__(self):
        self.verts, self.faces, self.uv, self.weights = [], [], [], []

    def vertex(self, point, weight):
        self.verts.append(tuple(B(point)))
        self.weights.append(normalized(weight))
        return len(self.verts) - 1

    def face(self, ids, uv, tile, outward):
        p = [Vector(self.verts[i]) for i in ids]
        cross = (p[1] - p[0]).cross(p[2] - p[0])
        if cross.length_squared < 1e-16:
            return
        if cross.dot(B(outward)) < 0:
            ids, uv = list(reversed(ids)), list(reversed(uv))
        self.faces.append(ids)
        u, v, w, h = tile
        self.uv.append([(u + s * w, v + t * h) for s, t in uv])

    def surface(self, rows, centers, color, weight, cap=False):
        tile = island(color)
        n = len(rows[0])
        ids = [[self.vertex(p, weight(p)) for p in row] for row in rows]
        for r in range(len(rows) - 1):
            for j in range(n):
                k = (j + 1) % n
                q = [ids[r][j], ids[r + 1][j], ids[r + 1][k], ids[r][k]]
                center = (Vector(centers[r]) + Vector(centers[r + 1])) * .5
                out = sum((Vector(rows[rr][jj]) for rr, jj in ((r,j),(r+1,j),(r+1,k),(r,k))), Vector()) * .25 - center
                self.face(q, [(j/n,r/(len(rows)-1)),(j/n,(r+1)/(len(rows)-1)),
                              ((j+1)/n,(r+1)/(len(rows)-1)),((j+1)/n,r/(len(rows)-1))], tile, out)
        if cap:
            for end in (0, len(rows) - 1):
                cap_tile = island(color)
                center = Vector(centers[end])
                middle = self.vertex(center, weight(center))
                ring = [self.vertex(p, weight(p)) for p in rows[end]]
                out = center - Vector(centers[1 if end == 0 else -2])
                for j in range(n):
                    k = (j + 1) % n
                    self.face([middle, ring[j], ring[k]], [(.5,.5),(.5+.48*math.cos(j*2*math.pi/n),.5+.48*math.sin(j*2*math.pi/n)),
                              (.5+.48*math.cos(k*2*math.pi/n),.5+.48*math.sin(k*2*math.pi/n))], cap_tile, out)

    def ellipsoid(self, center, radius, color, bone, segments, rings):
        c, rad = Vector(center), Vector(radius)
        rows = []
        # Tiny nonzero end rings avoid duplicate pole vertices; isolated caps have separate UV islands.
        for r in range(rings + 1):
            phi = .001 + (math.pi - .002) * r / rings
            rows.append([c + Vector((rad.x*math.sin(phi)*math.cos(j*2*math.pi/segments),
                                    rad.y*math.cos(phi),rad.z*math.sin(phi)*math.sin(j*2*math.pi/segments))) for j in range(segments)])
        weight = bone if callable(bone) else lambda p: {bone: 1}
        centers = [(c.x, row[0].y, c.z) for row in rows]
        self.surface(rows, centers, color, weight, cap=True)

    def tube(self, points, radii, color, weight, segments, axis="y"):
        rows = []
        for p, radius in zip(points, radii):
            p = Vector(p)
            rows.append([p + (Vector((math.cos(j*2*math.pi/segments)*radius[0],0,math.sin(j*2*math.pi/segments)*radius[1])) if axis == "y" else
                                   Vector((0,math.cos(j*2*math.pi/segments)*radius[0],math.sin(j*2*math.pi/segments)*radius[1]))) for j in range(segments)])
        self.surface(rows, points, color, weight, cap=True)

    def object(self, name, collection, rig, material):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.verts, [], self.faces)
        mesh.update()
        layer = mesh.uv_layers.new(name="AthleteAtlasUV")
        for poly, coords in zip(mesh.polygons, self.uv):
            poly.use_smooth = True
            for loop, co in zip(poly.loop_indices, coords):
                layer.data[loop].uv = co
        obj = bpy.data.objects.new(name, mesh)
        collection.objects.link(obj)
        if rig is not None:
            obj.parent = rig.parent
            groups = {bone.name: obj.vertex_groups.new(name=bone.name) for bone in rig.data.bones if bone.use_deform}
            for i, weights in enumerate(self.weights):
                for bone, amount in weights.items():
                    groups[bone].add([i], amount, "REPLACE")
            modifier = obj.modifiers.new("Shared humanoid skin", "ARMATURE")
            modifier.object = rig
            modifier.use_deform_preserve_volume = False  # Linear skinning matches Unity's preview path.
        mesh.materials.append(material)
        mesh.calc_loop_triangles()
        obj["uv_layout"] = "Nonoverlapping rectangular surface/cap islands, unique cells in the shared atlas."
        return obj

JOINTS = [
    ("Hips", None, (0,.94,0), (0,1.04,0)),
    ("Spine", "Hips", (0,1.04,0), (0,1.21,0)),
    ("Chest", "Spine", (0,1.21,0), (0,1.34,0)),
    ("UpperChest", "Chest", (0,1.34,0), (0,1.41,0)),
    ("Neck", "UpperChest", (0,1.41,0), (0,1.50,0)),
    ("Head", "Neck", (0,1.50,0), (0,1.80,0)),
]
for side, sign in (("Left", -1), ("Right", 1)):
    JOINTS += [(side+"Shoulder", "UpperChest", (.14*sign,1.34,0), (.28*sign,1.34,0)),
               (side+"UpperArm", side+"Shoulder", (.28*sign,1.34,0), (.55*sign,1.34,0)),
               (side+"LowerArm", side+"UpperArm", (.55*sign,1.34,0), (.80*sign,1.34,0)),
               (side+"Hand", side+"LowerArm", (.80*sign,1.34,0), (.93*sign,1.34,0)),
               (side+"UpperLeg", "Hips", (.115*sign,.91,0), (.115*sign,.52,.015)),
               (side+"LowerLeg", side+"UpperLeg", (.115*sign,.52,.015), (.115*sign,.12,0)),
               (side+"Foot", side+"LowerLeg", (.115*sign,.12,0), (.115*sign,.07,.17)),
               (side+"Toes", side+"Foot", (.115*sign,.07,.17), (.115*sign,.07,.26))]

def arm_weights(side, p):
    x = abs(p[0])
    if x < .33:
        return blend("UpperChest", side+"UpperArm", (x-.19)/.14)
    if x < .63:
        return blend(side+"UpperArm", side+"LowerArm", (x-.48)/.13)
    return blend(side+"LowerArm", side+"Hand", (x-.75)/.12)

def leg_weights(side, p):
    y = p[1]
    if y > .83:
        return blend(side+"UpperLeg", "Hips", (y-.83)/.18)
    if y > .42:
        return blend(side+"LowerLeg", side+"UpperLeg", (y-.45)/.15)
    return blend(side+"Foot", side+"LowerLeg", (y-.11)/.13)

def torso_weights(p):
    y = p[1]
    if y < 1.10: return blend("Hips", "Spine", (y-.93)/.17)
    if y < 1.27: return blend("Spine", "Chest", (y-1.10)/.17)
    return blend("Chest", "UpperChest", (y-1.27)/.10)

VARIANTS = [
    dict(id="Base", name="Reusable Base", skin="skin_base", hair="hair_a1", team="paper", style="base"),
    dict(id="A1", name="Side Sweep", skin="skin_a1", hair="hair_a1", team="teal", style="sweep"),
    dict(id="A2", name="Visor Tail", skin="skin_a2", hair="hair_a2", team="teal", style="visor"),
    dict(id="B1", name="High Puff", skin="skin_b1", hair="hair_b1", team="coral", style="puff"),
    dict(id="B2", name="Sport Bob", skin="skin_b2", hair="hair_b2", team="coral", style="bob")]

def character_geometry(v, lod):
    g = Geometry()
    seg, rings = ((24, 16), (16, 9), (10, 5))[lod]
    detail_seg, detail_rings = ((12, 8), (10, 5), (8, 4))[lod]
    skin, team, hair = v["skin"], v["team"], v["hair"]
    # Athletic trunk: wider shoulders, compact pelvis; garment pieces are independently editable.
    pts, radii = [], []
    for r in range(rings + 1):
        t = r/rings
        pts.append((0,.94+.45*t,0))
        radii.append((.19+.055*math.sin(t*math.pi*.7), .13+.022*math.sin(t*math.pi)))
    g.tube(pts, radii, team, torso_weights, seg)
    g.ellipsoid((0,.91,0),(.225,.135,.145),"ink","Hips",seg,max(5,rings//2))
    # Neck, head and ears retain friendly neutral facial features rather than a branded avatar face.
    g.tube([(0,1.37,0),(0,1.49,0)],[(.067,.064),(.071,.064)],skin,lambda p: {"Neck":1}, detail_seg)
    g.ellipsoid((0,1.57,0),(.171,.224,.165),skin,"Head",seg+8,rings+4)
    for sign in (-1,1):
        g.ellipsoid((sign*.169,1.575,0),(.029,.044,.026),skin,"Head",detail_seg,detail_rings)
        g.ellipsoid((sign*.063,1.615,.153),(.029,.018,.012),"white","Head",detail_seg,detail_rings)
        g.ellipsoid((sign*.063,1.614,.165),(.011,.013,.006),"ink","Head",detail_seg,detail_rings)
        g.ellipsoid((sign*.063,1.652,.148),(.032,.006,.007),hair,"Head",detail_seg,max(4,detail_rings//2))
    g.ellipsoid((0,1.565,.163),(.025,.031,.023),skin,"Head",detail_seg,detail_rings)
    for sign in (-1,0,1):
        g.ellipsoid((sign*.020,1.507+abs(sign)*.004,.158),(.014,.004,.004),"ink","Head",8,4)
    for side, sign in (("Left",-1),("Right",1)):
        # Multiple loops across elbow/knee and graded weights permit smooth hinge deformation.
        for start, stop, color, radius in ((.215,.415,team,.092),(.405,.815,skin,.074)):
            samples = max(5, rings if start > .3 else rings//2)
            p, rad = [], []
            for r in range(samples+1):
                x = start + (stop-start)*r/samples
                p.append((sign*x,1.34,0))
                factor = 1 - .40*max(0,(x-.4)/.415)
                rad.append((radius*factor,radius*factor*.9))
            g.tube(p,rad,color,lambda p,s=side: arm_weights(s,p),seg,"x")
        g.ellipsoid((sign*.866,1.34,.012),(.073,.046,.057),skin,lambda p,s=side: arm_weights(s,p),seg,max(6,rings//2))
        g.ellipsoid((sign*.844,1.303,.047),(.035,.024,.026),skin,side+"Hand",detail_seg,detail_rings)
        p, rad = [], []
        for r in range(rings+1):
            y = .14+.60*r/rings
            p.append((sign*.115,y,.015*math.exp(-((y-.52)/.13)**2)))
            width = .052 + .031*(y-.14)/.6
            rad.append((width,width*.94))
        g.tube(p,rad,skin,lambda p,s=side: leg_weights(s,p),seg)
        g.tube([(sign*.115,.62+.32*r/max(4,rings//2),0) for r in range(max(4,rings//2)+1)],
               [(.105+.018*r/max(4,rings//2),.118) for r in range(max(4,rings//2)+1)],"ink",lambda p,s=side: leg_weights(s,p),seg)
        sock_top = .36 if v["style"] == "visor" else .255
        g.tube([(sign*.115,.125,0),(sign*.115,sock_top,0)],[(.059,.060),(.067,.064)],"paper",lambda p,s=side: leg_weights(s,p),seg)
        g.tube([(sign*.115,sock_top-.026,0),(sign*.115,sock_top-.007,0)],[(.068,.065),(.068,.065)],team,lambda p,s=side: leg_weights(s,p),detail_seg)
        foot_weight = lambda p,s=side: blend(s+"Foot",s+"Toes",(p[2]-.1)/.14)
        g.ellipsoid((sign*.115,.030,.083),(.098,.030,.195),"sole",foot_weight,seg,max(5,rings//2))
        g.ellipsoid((sign*.115,.085,.075),(.094,.063,.176),"paper",foot_weight,seg,max(6,rings//2+2))
        g.ellipsoid((sign*.115,.105,-.050),(.073,.025,.023),team,side+"Foot",detail_seg,detail_rings)
        # Wrist accessories differ by variant; no slot text is painted into the atlas.
        if v["style"] in ("puff","visor") or (v["style"] == "sweep" and sign == 1) or (v["style"] == "bob" and sign == -1):
            g.tube([(sign*.742,1.34,0),(sign*.786,1.34,0)],[(.054,.051),(.050,.048)],"paper",lambda p,s=side: arm_weights(s,p),detail_seg,"x")
    if v["style"] != "base":
        # Hair cap has a high forehead edge and lower nape, preserving unobscured eyes.
        rows, centers = [], []
        for r in range(max(5,rings//2)+1):
            row = []
            for j in range(seg):
                theta = j*2*math.pi/seg
                maximum = 1.5 - .50*math.sin(theta) + (.24 if v["style"] == "bob" else 0)*max(0,1-math.sin(theta))*.5
                phi = .002 + maximum*r/max(5,rings//2)
                row.append((.178*math.sin(phi)*math.cos(theta),1.57+.231*math.cos(phi),.174*math.sin(phi)*math.sin(theta)))
            rows.append(row); centers.append((0,1.57,0))
        g.surface(rows,centers,hair,lambda p:{"Head":1})
    if v["style"] == "sweep":
        for x,y,z in ((-.09,1.785,.01),(-.035,1.805,.055),(.035,1.785,.09)):
            g.ellipsoid((x,y,z),(.080,.066,.070),hair,"Head",detail_seg,detail_rings)
        g.ellipsoid((-.13,1.29,.145),(.025,.10,.018),"paper","Chest",detail_seg,detail_rings)
    elif v["style"] == "visor":
        g.ellipsoid((0,1.699,.135),(.182,.024,.145),team,"Head",seg,max(4,rings//2))
        g.ellipsoid((0,1.66,-.20),(.080,.075,.09),hair,"Head",detail_seg,detail_rings)
        g.ellipsoid((0,1.59,-.267),(.067,.115,.065),hair,"Head",detail_seg,detail_rings)
        g.ellipsoid((0,1.653,-.223),(.077,.025,.073),"paper","Head",detail_seg,detail_rings)
    elif v["style"] == "puff":
        for i in range(5):
            a=i*2*math.pi/5
            g.ellipsoid((.07*math.cos(a),1.845,.07*math.sin(a)-.02),(.084,.086,.080),hair,"Head",detail_seg,detail_rings)
        g.ellipsoid((0,1.90,-.025),(.084,.071,.080),hair,"Head",detail_seg,detail_rings)
        g.ellipsoid((0,1.687,.02),(.183,.020,.178),"paper","Head",seg,5)
    elif v["style"] == "bob":
        for sign in (-1,1):
            g.ellipsoid((sign*.153,1.53,-.043),(.043,.106,.112),hair,"Head",detail_seg,detail_rings)
        g.ellipsoid((.159,1.643,.055),(.014,.016,.045),"ball","Head",detail_seg,detail_rings)
        for sign in (-1,1):
            g.ellipsoid((sign*.065,1.375,.130),(.067,.025,.045),"paper","UpperChest",detail_seg,detail_rings)
    return g

def empty(name, collection, parent=None, location=(0,0,0)):
    obj = bpy.data.objects.new(name,None); collection.objects.link(obj)
    obj.parent=parent; obj.location=B(location); obj.empty_display_size=.06
    return obj

def rig_object(collection, parent, data=None):
    rig=bpy.data.objects.new("Rig",data or bpy.data.armatures.new("MotionTennisSharedHumanoid"))
    collection.objects.link(rig); rig.parent=parent; rig.show_in_front=True
    if data is not None: return rig
    bpy.context.view_layer.objects.active=rig; rig.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    for name,p,head,tail in JOINTS:
        bone=rig.data.edit_bones.new(name); bone.head=B(head); bone.tail=B(tail)
        if p: bone.parent=rig.data.edit_bones[p]
        bone.use_connect=False
        bone.align_roll(B((0,0,1)))
    bpy.ops.object.mode_set(mode="OBJECT"); rig.select_set(False)
    return rig

def parent_to_bone(obj, rig, name, world_position, forward=None):
    obj.parent=rig; obj.parent_type="BONE"; obj.parent_bone=name
    # Bone-parent space is at the bone tail. Explicitly derive rather than guessing its axes.
    bone=rig.data.bones[name]
    tail_shift=Vector((0,bone.length,0))
    local=bone.matrix_local.inverted() @ B(world_position)
    obj.location=local-tail_shift
    if forward is not None:
        world_q=B(forward).to_track_quat("Y","Z")
        obj.rotation_mode="QUATERNION"
        obj.rotation_quaternion=bone.matrix_local.to_quaternion().inverted() @ world_q

def write_atlas(path):
    pixels=bytearray(bytes.fromhex(PALETTE["paper"])+b"\xff")*(SIZE*SIZE)
    for index,color in enumerate(CELLS):
        x,y=index%GRID*CELL,index//GRID*CELL
        row=(bytes.fromhex(color)+b"\xff")*CELL
        # UV origin is bottom left; PNG row zero is top.
        for r in range(CELL):
            offset=((SIZE-1-y-r)*SIZE+x)*4
            pixels[offset:offset+CELL*4]=row
    def chunk(kind,data): return struct.pack(">I",len(data))+kind+data+struct.pack(">I",zlib.crc32(kind+data)&0xffffffff)
    scan=b"".join(b"\0"+pixels[y*SIZE*4:(y+1)*SIZE*4] for y in range(SIZE))
    path.write_bytes(b"\x89PNG\r\n\x1a\n"+chunk(b"IHDR",struct.pack(">IIBBBBB",SIZE,SIZE,8,6,0,0,0))+chunk(b"IDAT",zlib.compress(scan,9))+chunk(b"IEND",b""))

def create_pose_assets(rig):
    poses={"Reference_T":{},"Ready":{"RightUpperArm":(0,0,-55),"LeftUpperArm":(0,0,55)},
           "Overhead_Right":{"RightUpperArm":(0,0,72),"RightLowerArm":(0,-25,0)},
           "Overhead_Left":{"LeftUpperArm":(0,0,-72),"LeftLowerArm":(0,25,0)},
           "Forehand_Right":{"RightUpperArm":(0,-45,-20),"RightLowerArm":(0,-30,0)},
           "Backhand_Right":{"RightUpperArm":(0,75,-20),"RightLowerArm":(0,-55,0)}}
    # Pose coordinates are joint-local, not anatomical production animation clips.
    for name, rotations in poses.items():
        rig.animation_data_clear()
        for pb in rig.pose.bones:
            pb.rotation_mode="QUATERNION"; pb.rotation_quaternion=Quaternion()
            if pb.name in rotations:
                x,y,z=rotations[pb.name]
                pb.rotation_quaternion=Quaternion((0,0,1),math.radians(z)) @ Quaternion((0,1,0),math.radians(y)) @ Quaternion((1,0,0),math.radians(x))
            pb.keyframe_insert(data_path="rotation_quaternion",frame=1)
        action=rig.animation_data.action; action.name="MT_Pose_"+name; action.use_fake_user=True
        action.asset_mark()
    rig.animation_data_clear()
    for pb in rig.pose.bones: pb.rotation_quaternion=Quaternion()

def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene=bpy.context.scene
    scene.unit_settings.system="METRIC"; scene.unit_settings.scale_length=1
    material=bpy.data.materials.new("MT_AthleteAtlas"); material.use_nodes=True
    bsdf=material.node_tree.nodes.get("Principled BSDF"); bsdf.inputs["Roughness"].default_value=.82
    shared_data=None; records=[]; all_roots=[]
    for idx,v in enumerate(VARIANTS):
        collection=bpy.data.collections.new("MT_"+v["id"]+"_"+v["name"].replace(" ","_")); scene.collection.children.link(collection)
        root=empty(v["id"],collection); root["variant"]=v["name"]; root["status"]="Rigged source; Unity acceptance pending"
        visual=empty("Visual",collection,root); rig=rig_object(collection,visual,shared_data)
        if shared_data is None: shared_data=rig.data
        meshes=[]; counts=[]
        for lod in range(3):
            geo=character_geometry(v,lod)
            obj=geo.object(v["id"]+"_Body_LOD"+str(lod),collection,rig,material)
            obj.hide_render=lod>0; obj.hide_set(lod>0)
            meshes.append(obj); counts.append(len(obj.data.loop_triangles))
        for side,sign in (("Left",-1),("Right",1)):
            grip=empty(side+"HandGrip",collection)
            parent_to_bone(grip,rig,side+"Hand",(sign*.86,1.34,.025),(sign,0,0))
        reference=empty("NeutralTorso",collection)
        parent_to_bone(reference,rig,"Chest",(0,1.27,0))
        patch=empty("ReplaceableIdentityPatch",collection)
        parent_to_bone(patch,rig,"Chest",(0,1.27,.166),(0,0,1))
        empty("NameplateAnchor",collection,visual,(0,2.1,0))
        empty("BasisRight_1m",collection,visual,(1,0,0))
        empty("BasisUp_1m",collection,visual,(0,1,0))
        empty("BasisForward_1m",collection,visual,(0,0,1))
        bpy.context.view_layer.update()
        # Export all LODs and the one selected rig at foot origin. No baked animations or leaf bones.
        bpy.ops.object.select_all(action="DESELECT")
        for obj in collection.objects:
            obj.hide_set(False); obj.select_set(True)
        bpy.context.view_layer.objects.active=rig
        target=EXPORTS/(v["id"]+".fbx")
        bpy.ops.export_scene.fbx(filepath=str(target),use_selection=True,object_types={"ARMATURE","MESH","EMPTY"},
            apply_unit_scale=True,apply_scale_options="FBX_SCALE_UNITS",global_scale=1,
            axis_forward="-Z",axis_up="Y",use_space_transform=True,bake_space_transform=False,
            add_leaf_bones=False,primary_bone_axis="Y",secondary_bone_axis="X",
            armature_nodetype="NULL",use_armature_deform_only=False,bake_anim=False,path_mode="RELATIVE",embed_textures=False)
        for lod,obj in enumerate(meshes): obj.hide_set(lod>0)
        root.location=B(((idx-2.5)*1.6,0,0) if idx>0 else (0,0,-2.8))
        if idx==0: create_pose_assets(rig)
        records.append(dict(slot=v["id"],name=v["name"],style=v["style"],triangles=counts,skinnedMaterialSlots=1,
                            fbx="Resources/MotionTennis/Players/"+v["id"]+".fbx",baseHeightMetres=1.794,
                            heightWithHairMetres=round(meshes[0].dimensions.z,4)))
        all_roots.append(root)
        print("Generated " + v["id"] + " triangles=" + str(counts), flush=True)
    racket_collection=bpy.data.collections.new("Separate_Racket"); scene.collection.children.link(racket_collection)
    racket_geo=Geometry()
    racket_geo.ellipsoid((0,0,.11),(.025,.025,.11),"ink","Head",12,8)
    racket_geo.ellipsoid((0,0,.25),(.018,.018,.10),"paper","Head",12,8)
    hoop,centers=[],[]
    for r in range(41):
        a=r*math.pi*2/40; c=Vector((.18*math.cos(a),0,.54+.24*math.sin(a)))
        normal=Vector((math.cos(a),0,math.sin(a)))
        hoop.append([c+normal*(.012*math.cos(j*2*math.pi/8))+Vector((0,.012*math.sin(j*2*math.pi/8),0)) for j in range(8)])
        centers.append(c)
    racket_geo.surface(hoop,centers,"ball",lambda p:{"Head":1})
    for x in (-.12,-.06,0,.06,.12):
        half=.24*math.sqrt(1-(x/.18)**2)
        racket_geo.ellipsoid((x,0,.54),(.002,.002,half),"paper","Head",8,4)
    for z in (-.16,-.08,0,.08,.16):
        half=.18*math.sqrt(1-(z/.24)**2)
        racket_geo.ellipsoid((0,0,.54+z),(half,.002,.002),"paper","Head",8,4)
    racket=racket_geo.object("SeparateRacket",racket_collection,None,material)
    bpy.ops.object.select_all(action="DESELECT"); racket.select_set(True); bpy.context.view_layer.objects.active=racket
    bpy.ops.export_scene.fbx(filepath=str(EXPORTS/"SeparateRacket.fbx"),use_selection=True,object_types={"MESH"},
        apply_unit_scale=True,apply_scale_options="FBX_SCALE_UNITS",global_scale=1,axis_forward="-Z",axis_up="Y",
        use_space_transform=True,bake_space_transform=False,bake_anim=False,path_mode="RELATIVE")
    racket.location=B((0,0,1.5))
    atlas=TEXTURES/"AthleteAtlas.png"; write_atlas(atlas)
    image=bpy.data.images.load(str(atlas)); image.colorspace_settings.name="sRGB"
    texture=material.node_tree.nodes.new("ShaderNodeTexImage"); texture.image=image
    material.node_tree.links.new(texture.outputs["Color"],bsdf.inputs["Base Color"])
    image.pack()
    # Final FBX pass includes the now-complete atlas. Embedding keeps the exports portable
    # when copied from SourceAssets into Unity's Resources tree.
    for root,v in zip(all_roots,VARIANTS):
        location=root.location.copy(); root.location=(0,0,0)
        collection=root.users_collection[0]
        hidden={obj:obj.hide_get() for obj in collection.objects}
        bpy.ops.object.select_all(action="DESELECT")
        for obj in collection.objects: obj.hide_set(False); obj.select_set(True)
        bpy.context.view_layer.objects.active=next(obj for obj in collection.objects if obj.type=="ARMATURE")
        bpy.context.view_layer.update()
        bpy.ops.export_scene.fbx(filepath=str(EXPORTS/(v["id"]+".fbx")),use_selection=True,object_types={"ARMATURE","MESH","EMPTY"},
            apply_unit_scale=True,apply_scale_options="FBX_SCALE_UNITS",global_scale=1,
            axis_forward="-Z",axis_up="Y",use_space_transform=True,bake_space_transform=False,
            add_leaf_bones=False,primary_bone_axis="Y",secondary_bone_axis="X",
            armature_nodetype="NULL",use_armature_deform_only=False,bake_anim=False,path_mode="COPY",embed_textures=True)
        root.location=location
        for obj,state in hidden.items(): obj.hide_set(state)
    bpy.ops.object.select_all(action="DESELECT"); racket.select_set(True); bpy.context.view_layer.objects.active=racket
    racket.location=(0,0,0); bpy.context.view_layer.update()
    bpy.ops.export_scene.fbx(filepath=str(EXPORTS/"SeparateRacket.fbx"),use_selection=True,object_types={"MESH"},
        apply_unit_scale=True,apply_scale_options="FBX_SCALE_UNITS",global_scale=1,axis_forward="-Z",axis_up="Y",
        use_space_transform=True,bake_space_transform=False,bake_anim=False,path_mode="COPY",embed_textures=True)
    racket.location=B((0,0,1.5))
    # Blender source opens as a four-athlete line-up, with the reusable base behind it.
    for area in bpy.context.screen.areas if bpy.context.screen else []:
        if area.type=="VIEW_3D":
            area.spaces.active.shading.type="MATERIAL"
    bpy.ops.object.select_all(action="DESELECT")
    all_roots[2].select_set(True); bpy.context.view_layer.objects.active=all_roots[2]
    scene["MotionTennis"]="Original asset family. T-pose reference. Pose assets are proposals; acceptance belongs to the user."
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/"MotionTennisPlayers.blend"))
    meta(atlas,"TextureImporter")
    # Reuse the project's actual URP/Lit material serialization and shader reference.
    import re
    text=(PROJECT/"Assets/MotionTennis/Materials/Court/WarmLines.mat").read_text(encoding="utf-8")
    text=text.replace("m_Name: WarmLines","m_Name: MT_AthleteAtlas")
    # Unity may have generated metadata while the new texture was being written.
    texture_guid=re.search(r"^guid: (\w+)$",Path(str(atlas)+".meta").read_text(encoding="utf-8"),re.MULTILINE).group(1)
    for prop in ("_BaseMap","_MainTex"):
        text=re.sub(r"(- "+prop+r":\s*\n\s*m_Texture: )\{fileID: 0\}",r"\g<1>{fileID: 2800000, guid: "+texture_guid+", type: 3}",text)
    for prop in ("_BaseColor","_Color"):
        text=re.sub(r"(- "+prop+r": )\{[^}]+\}",r"\g<1>{r: 1, g: 1, b: 1, a: 1}",text)
    mat_path=ART/"MT_AthleteAtlas.mat"; mat_path.write_text(text,encoding="utf-8")
    meta(mat_path,"NativeFormatImporter","  mainObjectFileID: 2100000\n")
    # Copy complete exports only after the external Unity material/atlas exist.
    for record in records:
        shutil.copy2(EXPORTS/(record["slot"]+".fbx"),MODELS/(record["slot"]+".fbx"))
        meta(MODELS/(record["slot"]+".fbx"),"ModelImporter")
    shutil.copy2(EXPORTS/"SeparateRacket.fbx",MODELS/"SeparateRacket.fbx")
    meta(MODELS/"SeparateRacket.fbx","ModelImporter")
    manifest=dict(status="generated_rigged_assets_unity_acceptance_pending",blender=bpy.app.version_string,
        editableSource="SourceAssets/MotionTennis/Characters/MotionTennisPlayers.blend",variants=records,
        skeleton=[dict(name=n,parent=p,head=list(h),tail=list(t)) for n,p,h,t in JOINTS],
        sourceFrame="Blender RH metres: +X right, +Z up, +Y face forward; modelling (x,y,z) -> (x,z,y); roots at feet; unit scales one. Verify named basis probes in Unity.",
        export=dict(format="FBX",forward="-Z",up="Y",scale=1,applyUnitScale=True,bakeSpaceTransform=False,leafBones=False,animationBaking=False,embeddedAtlas=True),
        atlas=dict(path="Textures/AthleteAtlas.png",resolution=[SIZE,SIZE],colorSpace="sRGB",islands=len(CELLS),grid=GRID,paddingPixels=3),
        unityImportVerified=False,deformationVerified=False,teamCameraReadabilityVerified=False,
        limits="No Unity run, visual/deformation acceptance, animation retargeting or performance claim. Pose assets are editable proposals.")
    (ART/"character-manifest.json").write_text(json.dumps(manifest,indent=2),encoding="utf-8")
    print("MOTION_TENNIS_GENERATED "+json.dumps(dict(variants=records,atlasIslands=len(CELLS))))

if __name__=="__main__": main()
