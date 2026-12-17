import bpy,sys,json,numpy as np
from pathlib import Path
base=Path(__file__).resolve().parent
sys.path.insert(0,str(base))
import motion
from cycles_policy import finish
assert not bpy.data.filepath
bpy.ops.wm.read_factory_settings(use_empty=True)
s=bpy.context.scene
motion.s=s
p=json.loads((base/'Master.json').read_text());v=p['version']
s.render.engine='CYCLES';s.cycles.samples=24;s.cycles.max_bounces=2;s.cycles.use_denoising=True
s.render.image_settings.file_format='PNG';s.render.image_settings.color_depth='16'
s.world=bpy.data.worlds.new('Ambient')
bg=s.world.node_tree.nodes.get('Background')
bg.inputs[0].default_value=(1,1,1,1);bg.inputs[1].default_value=1.12
s.view_settings.look='AgX - Medium High Contrast'
bpy.ops.object.camera_add()
cam=bpy.context.object;s.camera=cam;cam.location=(0,0,0);cam.rotation_euler=(0,0,0)
for i in p['anchors']:
 data=np.load(base/('geo%d.npz'%i));xyz,uv,faces=[data[k] for k in ['xyz','uv','faces']]
 m=bpy.data.meshes.new('Depth surface');m.from_pydata(xyz.tolist(),[],faces.tolist());m.update()
 ob=bpy.data.objects.new('Capture %d'%i,m);s.collection.objects.link(ob)
 for j,k in enumerate(p['active']):
  ob.hide_viewport=k!=i;ob.keyframe_insert(data_path='hide_viewport',frame=j+1)
  ob.hide_render=k!=i;ob.keyframe_insert(data_path='hide_render',frame=j+1)
 ob.visible_shadow=False;ob.visible_diffuse=False;ob.visible_glossy=False # Do not double light measured surfaces.
 b=ob.modifiers.new('Edge bevel','BEVEL');b.width=.00012;b.segments=2;b.angle_limit=1.13
 m.uv_layers.new().data.foreach_set('uv',uv[faces.ravel()].astype(np.float32).ravel())
 mat=bpy.data.materials.new('Measured grain %d'%i);m.materials.append(mat)
 nodes=mat.node_tree.nodes;link=mat.node_tree.links.new
 tex=nodes.new('ShaderNodeTexImage');tex.image=bpy.data.images.load(str(base/('scan%d.png'%i)));tex.image.pack()
 tex.extension='EXTEND'
 bs=nodes.get('Principled BSDF')
 bs.inputs['Roughness'].default_value=.48
 bs.inputs['IOR'].default_value=1.04
 bs.inputs['Specular IOR Level'].default_value=.01
 def power(socket,power,gain):
  g=nodes.new('ShaderNodeGamma');link(socket,g.inputs[0]);g.inputs[1].default_value=power
  a=nodes.new('ShaderNodeVectorMath');a.operation='SCALE';link(g.outputs[0],a.inputs[0]);a.inputs['Scale'].default_value=gain;return a.outputs[0]
 mix=nodes.new('ShaderNodeVectorMath');mix.operation='ADD'
 l=nodes.new('ShaderNodeRGBToBW');link(tex.outputs[0],l.inputs[0])
 lit=nodes.new('ShaderNodeVectorMath');lit.operation='SCALE'
 link(tex.outputs[0],lit.inputs[0]);link(power(l.outputs[0],5,3.3),lit.inputs['Scale'])
 link(power(tex.outputs[0],.855,.80),mix.inputs[0]);link(lit.outputs[0],mix.inputs[1])
 sat=nodes.new('ShaderNodeHueSaturation');sat.inputs['Saturation'].default_value=1
 strength=nodes.new('ShaderNodeMapRange');strength.inputs[1].default_value=.13;strength.inputs[2].default_value=.56;strength.inputs[3].default_value=.9;strength.inputs[4].default_value=1.28
 link(l.outputs[0],strength.inputs[0]);link(strength.outputs[0],sat.inputs['Saturation']);link(mix.outputs[0],sat.inputs['Color'])
 link(sat.outputs[0],bs.inputs['Base Color'])
finish(s)
s.camera.data.dof.focus_distance=.85
s.view_settings.use_curve_mapping=False
s.view_settings.look='AgX - Medium High Contrast'
for n in s.compositing_node_group.nodes:
 if n.type=='DEFOCUS':n.f_stop=10;n.blur_max=3
motion.setup(p)
