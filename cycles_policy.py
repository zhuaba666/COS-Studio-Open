import bpy
def gpu(s):
 prefs=bpy.context.preferences.addons['cycles'].preferences
 prefs.compute_device_type='OPTIX'
 prefs.refresh_devices()
 for d in prefs.devices:d.use=d.type=='OPTIX'
 cards=[d.name for d in prefs.devices if d.use]
 if not cards:raise RuntimeError('OptiX GPU required')
 s.render.engine='CYCLES';s.cycles.device='GPU'
 s.cycles.use_denoising=True;s.cycles.denoiser='OPTIX';s.cycles.denoising_use_gpu=True
 s.view_settings.view_transform='AgX'
 print('CYCLES OPTIX GPU DENOISE AgX',cards)
def finish(s):
 gpu(s)
 for ob in s.objects:
  if ob.type!='MESH' or ob.parent==s.camera:continue
  if not any(m.type=='BEVEL' for m in ob.modifiers):
   m=ob.modifiers.new('Edge radius','BEVEL');m.width=min(.002,min(ob.dimensions)*.02);m.segments=3
  mat=ob.active_material
  if mat.get('aged'):continue
  mat['aged']=True
  nodes=mat.node_tree.nodes;link=mat.node_tree.links.new
  bs=nodes.get('Principled BSDF')
  tex=nodes.new('ShaderNodeTexCoord')
  noise=nodes.new('ShaderNodeTexNoise');noise.inputs['Scale'].default_value=37
  link(tex.outputs['Object'],noise.inputs['Vector'])
  rough=nodes.new('ShaderNodeMapRange');r=bs.inputs['Roughness'].default_value
  rough.inputs['To Min'].default_value=max(.03,r-.13);rough.inputs['To Max'].default_value=min(1,r+.17)
  link(noise.outputs[0],rough.inputs[0]);link(rough.outputs[0],bs.inputs['Roughness'])
  # Recessed seam bands near the bounds of each piece plus fine wear.
  xyz=nodes.new('ShaderNodeSeparateXYZ');link(tex.outputs['Generated'],xyz.inputs[0])
  def calc(op,a,b):
   node=nodes.new('ShaderNodeMath');node.operation=op;link(a,node.inputs[0])
   if isinstance(b,float):node.inputs[1].default_value=b
   else:link(b,node.inputs[1])
   return node.outputs[0]
  bands=[]
  for axis in xyz.outputs:
   dist=calc('ABSOLUTE',calc('SUBTRACT',axis,.5),0.)
   bands.append(calc('LESS_THAN',calc('ABSOLUTE',calc('SUBTRACT',dist,.455),0.),.004))
  seam=calc('MAXIMUM',bands[0],calc('MAXIMUM',bands[1],bands[2]))
  bump=nodes.new('ShaderNodeBump');bump.inputs['Strength'].default_value=.38;bump.inputs['Distance'].default_value=.002
  link(calc('SUBTRACT',calc('MULTIPLY',noise.outputs[0],.16),seam),bump.inputs['Height'])
  link(bump.outputs[0],bs.inputs['Normal'])
 s.view_layers[0].use_pass_z=True;s.render.use_compositing=True
 t=bpy.data.node_groups.new('Depth and bloom','CompositorNodeTree');s.compositing_node_group=t
 t.interface.new_socket(name='Image',in_out='OUTPUT',socket_type='NodeSocketColor')
 src=t.nodes.new('CompositorNodeRLayers');src.scene=s
 depth=t.nodes.new('CompositorNodeDefocus');depth.use_zbuffer=True;depth.f_stop=4;depth.blur_max=10
 s.camera.data.dof.focus_distance=(s.camera.location.length)
 glare=t.nodes.new('CompositorNodeGlare');glare.inputs['Type'].default_value='Bloom';glare.inputs['Strength'].default_value=.12
 out=t.nodes.new('NodeGroupOutput')
 for i,n in enumerate([src,depth,glare,out]):n.location=(i*300,0)
 t.links.new(src.outputs['Image'],depth.inputs['Image']);t.links.new(src.outputs['Depth'],depth.inputs['Z'])
 t.links.new(depth.outputs[0],glare.inputs['Image']);t.links.new(glare.outputs[0],out.inputs[0])
