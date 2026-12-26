"""Blender 2.93.18: deterministic, welded Suzhou garden wall along the surveyed Unity route.
Run: blender -b --python build_wall.py -- west (or east, south).
"""
import bpy, bmesh, json, math, sys
from pathlib import Path
from mathutils import Vector

HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[1]
ASSETS=ROOT/'RecoveredGarden/ExportedProject/Assets/ArtPass/Walls'
ASSETS.mkdir(parents=True,exist_ok=True)
side = sys.argv[sys.argv.index('--')+1].lower() if '--' in sys.argv else 'west'
if side not in ('west','east','south'): raise ValueError('Unknown wall route')
stem = side.capitalize() + 'Wall_PCG'
prefix = '' if side == 'west' else side + '-'
lines=json.loads((HERE/'source-lines.json').read_text(encoding='utf-8')) if not prefix else []
by={int(p['path'].split('(')[-1].split(')')[0]):p for p in lines}
def intersect(a,b):
    p=Vector(a['center']);q=Vector(b['center']);u=Vector(a['direction']);v=Vector(b['direction'])
    cross=lambda x,y:x.x*y.y-x.y*y.x
    return list(p+u*(cross(q-p,v)/cross(u,v)))
route_file=HERE/(prefix+'route.json')
if not prefix and not route_file.exists():
    nodes=[max(by[15]['endpoints'],key=lambda v:v[1]),intersect(by[15],by[14]),intersect(by[14],by[13]),intersect(by[13],by[16]),min(by[16]['endpoints'],key=lambda v:v[1])]
    cfg={'sourceRoots':[by[n]['path'] for n in [15,14,13,16]],'nodesXZ':nodes,'baseY':-3.5,'eaveY':2.67,'roofPeakY':3.23,'ridgeY':3.94,'halfThickness':0.36,'eaveOverhang':0.36,'tilePitch':0.21,'tileRise':0.04,'seed':20260925,'location':'C区藕香水榭西侧围墙；原墙15、14、13、16','unityCamera':[[-14.1,2.9,-15.0],[-18.35,2.75,-16.6]]}
    route_file.write_text(json.dumps(cfg,ensure_ascii=False,indent=2),encoding='utf-8')
cfg=json.loads(route_file.read_text(encoding='utf-8'))
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
for collection in list(bpy.data.collections):
    if collection.name!='Collection':bpy.data.collections.remove(collection)
generated=bpy.data.collections.new('PCG Wall • generated');bpy.context.scene.collection.children.link(generated)
reference=bpy.data.collections.new('Original walls • reference only');bpy.context.scene.collection.children.link(reference)
guides=bpy.data.collections.new('Route • Unity world coordinates');bpy.context.scene.collection.children.link(guides)

def material(name,color,roughness=.85):
    m=bpy.data.materials.new(name);m.diffuse_color=(*color,1);m.use_nodes=True
    node=m.node_tree.nodes.get('Principled BSDF');node.inputs['Base Color'].default_value=(*color,1);node.inputs['Roughness'].default_value=roughness
    return m
plaster=material('GardenWall_Plaster',(.83,.81,.76));tile=material('GardenWall_Tile',(.12,.17,.19),.76);stone=material('GardenWall_Stone',(.24,.28,.29))
oldmat=material('Original_Wall_Atlas',(.7,.7,.7))
tex=oldmat.node_tree.nodes.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(ROOT/'RecoveredGarden/ExportedProject/Assets/Texture2D/texture_pbr_20250901_8.png'));tex.image.pack()
oldmat.node_tree.links.new(tex.outputs['Color'],oldmat.node_tree.nodes.get('Principled BSDF').inputs['Base Color'])
plaster_tex=plaster.node_tree.nodes.new('ShaderNodeTexImage');plaster_tex.image=tex.image
plaster.node_tree.links.new(plaster_tex.outputs['Color'],plaster.node_tree.nodes.get('Principled BSDF').inputs['Base Color'])
def mesh_obj(name,verts,faces,mat,coll=generated,uv=None):
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(verts,[],faces);mesh.update()
    obj=bpy.data.objects.new(name,mesh);coll.objects.link(obj);mesh.materials.append(mat)
    bm=bmesh.new();bm.from_mesh(mesh);bmesh.ops.recalc_face_normals(bm,faces=bm.faces);bm.to_mesh(mesh);bm.free()
    layer=mesh.uv_layers.new(name='UVMap')
    for poly in mesh.polygons:
        for li in poly.loop_indices:
            vi=mesh.loops[li].vertex_index;v=mesh.vertices[vi].co
            if mat.name=='GardenWall_Plaster':
                layer.data[li].uv=(.06+.48*(.5+.5*math.sin((v.x+v.y)*.1)),.25+.11*max(0,min(1,(v.z+3.5)/5.6)))
            else:layer.data[li].uv=uv[vi] if uv and len(uv)>vi else (v.x+v.y,v.z)
    return obj
source_file=HERE/(prefix+'source-walls.json')
src=json.loads(source_file.read_text(encoding='utf-8')) if source_file.exists() else {'parts':[]}
for i,p in enumerate(src['parts']):
    vv=[(v['x'],-v['z'],v['y']) for v in p['vertices']];ff=[p['triangles'][i:i+3] for i in range(0,len(p['triangles']),3)]
    if vv:mesh_obj('Reference_'+str(i),vv,ff,oldmat,reference,[(u['x'],u['y']) for u in p['uv']])
reference.hide_render=True;reference.hide_viewport=True

# All offset rings share the same miter intersection at a node. Adjacent spans
# therefore share vertices rather than overlapping independent end caps.
nodes=[Vector((p[0],-p[1])) for p in cfg['nodesXZ']]
tangents=[(b-a).normalized() for a,b in zip(nodes,nodes[1:])]
normals=[Vector((-t.y,t.x)) for t in tangents]
miters=[]
for i,p in enumerate(nodes):
    if i==0:m=normals[0]
    elif i==len(nodes)-1:m=normals[-1]
    else:
        m=(normals[i-1]+normals[i]).normalized();m=m/m.dot(normals[i])
    if m.length>3:raise ValueError('Wall turn is too sharp; add a transition node')
    miters.append(m)
def loft(name,profile,mat):
    verts=[];faces=[];n=len(profile)
    for p,m in zip(nodes,miters):
        for w,z in profile:verts.append((p.x+m.x*w,p.y+m.y*w,z))
    for i in range(len(nodes)-1):
        for j in range(n):faces.append((i*n+j,i*n+(j+1)%n,(i+1)*n+(j+1)%n,(i+1)*n+j))
    faces.extend([tuple(reversed(range(n))),tuple((len(nodes)-1)*n+j for j in range(n))])
    return mesh_obj(name,verts,faces,mat)
h=cfg['halfThickness'];e=cfg['eaveY'];r=cfg['ridgeY'];b=cfg['baseY'];w=h+cfg['eaveOverhang'];peak=cfg.get('roofPeakY',r-.19)
body=loft('Wall_Plaster',[(-h,b),(h,b),(h,e-.60),(-h,e-.60)],plaster)
loft('Wall_Skirting',[(-h-.012,b),(h+.012,b),(h+.012,.13),(-h-.012,.13)],stone)
loft('Wall_Cornice',[(-h-.035,e-.64),(h+.035,e-.64),(h+.035,e-.55),(h+.105,e-.49),(h+.105,e-.15),(h+.16,e-.10),(h+.16,e-.025),(-h-.16,e-.025),(-h-.16,e-.10),(-h-.105,e-.15),(-h-.105,e-.49),(-h-.035,e-.55)],stone)
roof=[(-w,e-.035),(w,e-.035),(w,e+.035),(.46,e+.20),(.20,peak-.06),(0,peak),(-.20,peak-.06),(-.46,e+.20),(-w,e+.035)]
loft('Wall_RoofBed',roof,tile)
loft('Wall_Ridge',[(-.11,peak-.02),(.11,peak-.02),(.11,r-.12),(.085,r-.025),(0,r),(-.085,r-.025),(-.11,r-.12)],tile)
for k,z in enumerate((peak+.06,r-.15)):
    loft('Wall_RidgeMoulding_'+str(k),[(-.124,z-.027),(.124,z-.027),(.124,z+.027),(-.124,z+.027)],stone)

# Individually curved cover tiles, with a continuous roof bed below. End tiles
# are clipped against the joint bisector planes to keep corners from overlapping.
verts=[];faces=[]
def roof_y(a):
    knots=[(0,peak),(.20,peak-.06),(.46,e+.20),(w,e+.035)]
    for (x0,y0),(x1,y1) in zip(knots,knots[1:]):
        if a<=x1:return y0+(y1-y0)*(a-x0)/(x1-x0)
    return e+.035
for seg,(p,q,t,n) in enumerate(zip(nodes,nodes[1:],tangents,normals)):
    length=(q-p).length;count=max(1,round(length/cfg['tilePitch']));step=length/count
    for j in range(count):
        for side in (-1,1):
            start=len(verts);rings=6;slices=6
            for k in range(rings):
                off=side*(.055+(w-.055)*k/(rings-1))
                for a in range(slices):
                    theta=a*math.pi/(slices-1)
                    # For each lateral offset, calculate its exact longitudinal
                    # extent between the miter cuts of this wall span.
                    lo=miters[seg].dot(t)*off;hi=length+miters[seg+1].dot(t)*off
                    long=lo+(hi-lo)*(j+.5+math.cos(theta)*.34)/count;xy=p+t*long+n*off
                    verts.append((xy.x,xy.y,roof_y(abs(off))+.012+math.sin(theta)*cfg['tileRise']))
            for k in range(rings-1):
                for a in range(slices-1):
                    z=start+k*slices+a;faces.append((z,z+1,z+1+slices,z+slices))
            # Close tile lips at the eaves so looking upward never reveals a hole.
            ids=[start+(rings-1)*slices+a for a in range(slices)]
            faces.append(tuple(ids))
cover=mesh_obj('Wall_CoverTiles',verts,faces,tile)
for p in cover.data.polygons:
    if len(p.vertices)==4 and p.normal.z<0:p.flip()
    p.use_smooth=True
cover.data.update()
cover.data.use_auto_smooth=True;cover.data.auto_smooth_angle=math.radians(45)

# A discreet stone termination at the two boundaries gives the retained next
# wall a solid return instead of another floating decorative tile end.
for index in (0,len(nodes)-1):
    p=nodes[index];t=tangents[0 if index==0 else -1];n=normals[0 if index==0 else -1]
    vv=[(p.x+t.x*x+n.x*y,p.y+t.y*x+n.y*y,z) for z in (b,e) for x,y in [(-.13,-h-.035),(.13,-h-.035),(.13,h+.035),(-.13,h+.035)]]
    mesh_obj('Wall_Termination_'+str(index),vv,[(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],plaster)

curve=bpy.data.curves.new('Surveyed wall centerline','CURVE');curve.dimensions='3D';poly=curve.splines.new('POLY');poly.points.add(len(nodes)-1)
for v,p in zip(poly.points,nodes):v.co=(p.x,p.y,0,1)
pathobj=bpy.data.objects.new('WallRoute_EDIT_'+route_file.name,curve);guides.objects.link(pathobj);pathobj.hide_render=True
for i,p in enumerate(nodes):
    obj=bpy.data.objects.new('CP_%02d'%i,None);obj.location=(p.x,p.y,0);obj.empty_display_size=.25;guides.objects.link(obj);obj.hide_render=True

# Keep a standalone Blender source, route controls, the surveyed original, and
# the actual generator together. Only generated meshes are exported to Unity.
bpy.data.texts.load(str(Path(__file__).resolve()))
bpy.data.texts.new('README').write('Original reference collection is hidden. Generated walls preserve surveyed center lines. Edit the corresponding route JSON and rerun build_wall.py. Unity coordinates are X/Y-up/Z; Blender uses X/-Z/Y. Do not export reference objects.\n')
bpy.ops.object.select_all(action='DESELECT')
# Unity's FBX importer also mirrors X when converting handedness. Bake that
# conversion into export copies; the Blender working scene stays unmirrored.
copies=[];names=[]
for obj in list(generated.objects):
    name=obj.name;names.append((obj,name));obj.name='Source_'+name
    duplicate=obj.copy();duplicate.data=obj.data.copy();duplicate.name=name;generated.objects.link(duplicate)
    for v in duplicate.data.vertices:v.co.x=-v.co.x
    for p in duplicate.data.polygons:p.flip()
    duplicate.data.update();duplicate.select_set(True);copies.append(duplicate)
bpy.context.view_layer.objects.active=copies[0]
bpy.ops.export_scene.fbx(filepath=str(ASSETS/(stem+'.fbx')),use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,bake_anim=False,use_mesh_modifiers=True,add_leaf_bones=False,path_mode='AUTO')
for duplicate in copies:bpy.data.objects.remove(duplicate,do_unlink=True)
for obj,name in names:obj.name=name
bpy.context.view_layer.objects.active=body

# Neutral lighting preview from inside the garden, without changing game lighting.
scene=bpy.context.scene;scene.render.engine='BLENDER_EEVEE';scene.eevee.use_gtao=True;scene.eevee.gtao_distance=3;scene.eevee.use_soft_shadows=True
scene.world.color=(.5,.5,.5);scene.view_settings.view_transform='Standard';scene.view_settings.look='Medium High Contrast';scene.view_settings.exposure=0;scene.view_settings.gamma=1
light=bpy.data.lights.new('Soft daylight','AREA');light.energy=2200;light.size=20;obj=bpy.data.objects.new('Soft daylight',light);scene.collection.objects.link(obj);obj.location=(-6,20,15)
sun=bpy.data.lights.new('Sun','SUN');sun.energy=2;obj=bpy.data.objects.new('Sun',sun);scene.collection.objects.link(obj);obj.rotation_euler=(.45,-.5,-.6)
cam_data=bpy.data.cameras.new('Wall review');cam=bpy.data.objects.new('Wall review',cam_data);scene.collection.objects.link(cam);scene.camera=cam
cam.location=(-11,24,7);target=Vector((-18.3,17,2.7));cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler();cam_data.lens=34
scene.render.resolution_x=1600;scene.render.resolution_y=1000;scene.render.resolution_percentage=100
scene.render.filepath=str(HERE/(prefix+'blender-wall-preview.png'));scene.render.image_settings.file_format='PNG'
bpy.ops.wm.save_as_mainfile(filepath=str(HERE/(stem+'.blend')))

summary={'objects':len(generated.objects),'vertices':sum(len(o.data.vertices) for o in generated.objects),'triangles':sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in generated.objects),'routeNodes':cfg['nodesXZ'],'sharedMiterJoints':len(nodes)-2,'sourceRoots':cfg['sourceRoots'],'lengthMeters':sum((b-a).length for a,b in zip(nodes,nodes[1:]))}
(HERE/(prefix+'generation-report.json')).write_text(json.dumps(summary,ensure_ascii=False,indent=2),encoding='utf-8');print('WALL_PCG_DONE',json.dumps(summary,ensure_ascii=False))
