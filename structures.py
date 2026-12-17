# Geometry modules authored in metres. Local origin is centred in the supplied bounds.
import bpy,math
from mathutils import Vector,Euler
def construct(props,shape):
 for i,item in enumerate(props):
  pos=Vector(item['pos']);scale=Vector(item['size']);kind=item['kind'];color=item['color']
  rot=Euler(tuple(map(math.radians,item['rotate']))).to_matrix()
  group=bpy.data.collections.new('%03d %s'%(i,kind))
  bpy.context.scene.collection.children.link(group)
  def part(k,offset,size,c=color,angle=(0,0,0),finish=None):
   obj=shape(kind,k,pos+rot@(Vector(offset)*scale),Vector(size)*scale,c)
   for collection in list(obj.users_collection):collection.objects.unlink(obj)
   group.objects.link(obj)
   if item['foreground']:obj['front']=True
   obj.rotation_euler=(rot@Euler(angle).to_matrix()).to_euler()
   style=finish or item['finish']
   if style!='matte':
    key=c+'-'+style
    if key not in bpy.data.materials:
     m=obj.data.materials[0].copy();m.name=key;bs=m.node_tree.nodes.get('Principled BSDF')
     if style=='metal':bs.inputs['Metallic'].default_value=.87;bs.inputs['Roughness'].default_value=.24
     if style=='glass':bs.inputs['Transmission Weight'].default_value=.96;bs.inputs['Roughness'].default_value=.08
     if style=='glow':bs.inputs['Emission Color'].default_value=bs.inputs['Base Color'].default_value;bs.inputs['Emission Strength'].default_value=3.5
    obj.data.materials[0]=bpy.data.materials[key]
   return obj
  def box(o,s,*a):return part('box',o,s,*a)
  if kind=='arch':
   for sign in [-1,1]:box((sign*.455,0,-.185),(.09,1,.63))
   for j in range(24):
    a=math.pi*(j+.5)/24
    dx=-.455*scale.x*math.sin(a);dz=.37*scale.z*math.cos(a)
    box((.455*math.cos(a),0,.13+.37*math.sin(a)),(math.hypot(dx,dz)*.142/scale.x,1,.09*scale.x/scale.z),color,(0,-math.atan2(dz,dx),0))
  elif kind=='window':
   box((0,0,0),(.99,.15,.99),'C8E7FA',(0,0,0),'glow')
   for x in [-.49,-.166,.166,.49]:box((x,0,0),(.025,1,1))
   for z in [-.49,.15,.49]:box((0,0,z),(1,1,.022))
  elif kind=='shelf':
   for x in [-.48,.48]:box((x,0,0),(.04,1,1))
   for j in range(5):
    box((0,0,j*.24-.48),(1,1,.025))
    if j<4:
     for k in range(7):box((-.4+k*.085,0,j*.24-.38),(.074,.7,.15+.012*(k%4)),['655E61','A98E72','668089'][k%3])
  elif kind=='stairs':
   for j in range(10):box((0,-.45+j*.1,-.45+j*.05),(1,.1,.1+j*.1))
  elif kind=='chair':
   part('column',(0,0,-.25),(.09,.09,.36),'565963',(0,0,0),'metal')
   for j in range(5):
    a=math.tau*j/5
    box((.21*math.cos(a),.21*math.sin(a),-.42),(.43,.06,.04),'32353C',(0,0,a))
    part('ball',(.4*math.cos(a),.4*math.sin(a),-.46),(.09,.09,.08),'23242C')
   box((0,0,-.055),(.81,.76,.07));box((0,.36,.22),(.78,.08,.54),color,(-.12,0,0))
   for x in [-.39,.39]:
    box((x,0,.04),(.035,.05,.24));box((x,0,.16),(.09,.46,.03))
  else:part(kind,(0,0,0),(1,1,1))
