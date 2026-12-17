import bpy,sys,json,math,os
from mathutils import Vector
from pathlib import Path
base=Path(__file__).resolve().parent
stage=sys.argv[-1]
assert stage in ('Draft','Master') and not bpy.data.filepath
bpy.ops.wm.read_factory_settings(use_empty=True)
assert not bpy.data.objects and not bpy.data.filepath
p=json.loads((base/(stage+'.json')).read_text(encoding='utf-8-sig'))
s=bpy.context.scene
s.render.engine='CYCLES'
s.cycles.samples=4 if stage=='Draft' else 24
s.cycles.use_denoising=True
s.cycles.max_bounces=3
s.world=bpy.data.worlds.new('Ambient')
s.world.color=(.16,.18,.23)
s.render.resolution_x,s.render.resolution_y=p['width'],p['height']
s.render.resolution_percentage=100
s.render.image_settings.file_format='PNG'
s.render.image_settings.color_depth='16'
s.render.filepath='//plate.png'
s.render.use_file_extension=True
s.view_settings.view_transform='AgX'
def mat(color):
 if color in bpy.data.materials:return bpy.data.materials[color]
 m=bpy.data.materials.new(color);m.use_nodes=True
 bs=m.node_tree.nodes.get('Principled BSDF')
 bs.inputs['Base Color'].default_value=tuple((int(color[i:i+2],16)/255)**2.2 for i in (0,2,4))+(1,)
 bs.inputs['Roughness'].default_value=.54
 return m
def shape(name,kind,pos,size,color):
 if kind=='ball':bpy.ops.mesh.primitive_uv_sphere_add(location=pos)
 elif kind=='column':bpy.ops.mesh.primitive_cylinder_add(vertices=48,location=pos)
 else:bpy.ops.mesh.primitive_cube_add(location=pos)
 ob=bpy.context.object;ob.name=name;ob.dimensions=size
 bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
 ob.data.materials.append(mat(color))
 if kind!='ball':
  bevel=ob.modifiers.new('Rounded edges','BEVEL');bevel.width=min(.04,min(size)*.15);bevel.segments=3
 return ob
def box(n,pos,size,c):return shape(n,'box',pos,size,c)
box('Floor',(0,1,-.07),(30,24,.14),p['floor'])
box('Backdrop',(0,4,5),(30,.18,11),p['wall'])
if p['scene']=='office':
 for x in [-2.4,2.4]:
  box('Desk',(x,1.8,.79),(2.55,1,.085),'AA8971')
  for a in [-1,1]:box('Frame',(x+a,1.8,.38),(.075,.78,.76),'363441')
  box('Display',(x,2,1.23),(1.17,.08,.65),'273444')
  box('Stand',(x,2,.96),(.09,.09,.3),'3E424B')
 for i in range(12):box('Blind',(1.4,3.7,.8+i*.21),(4.6,.15,.155),'ECE9E2').rotation_euler.x=.32
elif p['scene']=='gallery':
 for i in [-3,-2,-1,1,2,3]:shape('Pillar','column',(i*1.6,2.7,2),(.38,.38,4),p['accent'])
sys.path.insert(0,str(base))
from structures import construct
construct(p['props'],shape)
def aim(o,target):o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler()
for name,pos,power,color in [('Key',(p['side']*3,-1,4),p['power'],p['accent']),('Fill',(-p['side']*3,1,3),p['power']*.5,'FFFFFF')]:
 bpy.ops.object.light_add(type='AREA',location=pos)
 ob=bpy.context.object;ob.name=name;ob.data.energy=power;ob.data.size=3.0
 ob.data.color=tuple(.38+.62*int(color[i:i+2],16)/255 for i in (0,2,4));aim(ob,(0,1,1))
bpy.ops.object.camera_add(location=(0,-5,p['camera']))
cam=bpy.context.object;s.camera=cam;cam.data.lens=p['lens'];aim(cam,(0,0,1.16))
if (base/'track.json').exists():
 from cycles_policy import finish
 import motion
 finish(s)
 motion.setup(p)
else:
 # Camera-aligned cutout casts real shadows but stays out of the clean plate.
 im=bpy.data.images.load(str(base/'subject.png'));im.pack()
 frame=cam.data.view_frame(scene=s);depth=(cam.location-Vector((0,0,1.16))).length
 verts=[v*(depth/abs(v.z)) for v in frame]
 mesh=bpy.data.meshes.new('Portrait');mesh.from_pydata(verts,[],[(0,1,2,3)]);mesh.update()
 uv=mesh.uv_layers.new()
 for i,v in enumerate(verts):uv.data[i].uv=(int(v.x>0),int(v.y>0))
 cut=bpy.data.objects.new('Subject | shadow and reflection',mesh);s.collection.objects.link(cut);cut.parent=cam;cut.visible_camera=False
 m=bpy.data.materials.new('Portrait alpha');m.use_nodes=True;nodes=m.node_tree.nodes;link=m.node_tree.links.new
 t=nodes.new('ShaderNodeTexImage');t.image=im;bs=nodes.get('Principled BSDF')
 link(t.outputs['Alpha'],bs.inputs['Alpha']);link(t.outputs['Color'],bs.inputs['Base Color']);mesh.materials.append(m)
 from cycles_policy import finish
 finish(s)
 front=[ob for ob in s.objects if ob.get('front')]
 for ob in front:ob.visible_camera=False
 bpy.ops.wm.save_as_mainfile(filepath=str(base/(stage+'.blend')),relative_remap=False)
 s.render.filepath=str(base/'plate.png')
 bpy.ops.render.render(write_still=True)
 if front:
  for ob in s.objects:
   if ob.type=='MESH':ob.visible_camera=bool(ob.get('front'))
  s.render.film_transparent=True
  s.render.filepath=str(base/'foreground.png')
  bpy.ops.render.render(write_still=True)
