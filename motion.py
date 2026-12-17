import bpy,json,sys,hashlib
from pathlib import Path
from mathutils import Matrix
base=Path(__file__).resolve().parent
s=bpy.context.scene
sys.path.insert(0,str(base))
from cycles_policy import gpu
def digest():
 h=hashlib.sha256()
 for n in ['Camera.blend','track.json','Master.json','motion.py','cycles_policy.py','scene.py','structures.py']+['ref%d.png'%i for i in range(3)]+['test%d.png'%i for i in range(3)]:
  h.update((base/n).read_bytes())
 return h.hexdigest()
def setup(p):
 track=json.loads((base/'track.json').read_text(encoding='utf-8-sig'))
 c=s.camera;bpy.context.view_layer.update()
 start=c.matrix_world.copy()
 c.data.sensor_fit='HORIZONTAL';c.data.sensor_width=36;c.data.lens=track['lens']*p.get('lensFactor',1)
 c.rotation_mode='QUATERNION'
 s.frame_start=1;s.frame_end=len(track['poses']);s.render.fps=round(track['fps']);s.render.fps_base=s.render.fps/track['fps']
 last=None
 for i,pose in enumerate(track['poses']):
  m=Matrix(pose);m.translation*=p.get('scale',1)
  c.matrix_world=start@m
  if last:c.rotation_quaternion.make_compatible(last)
  last=c.rotation_quaternion.copy()
  for key in ['location','rotation_quaternion']:c.keyframe_insert(data_path=key,frame=i+1)
 s.render.resolution_x=track['width'];s.render.resolution_y=track['height']
 s.render.filepath='//frames/'
 bpy.ops.wm.save_as_mainfile(filepath=str(base/'Camera.blend'))
 s.render.resolution_x=track['testW'];s.render.resolution_y=track['testH']
 for j,k in enumerate(track['keys']):
  s.frame_set(k+1);s.render.filepath=str(base/('test%d.png'%j));bpy.ops.render.render(write_still=True)
 (base/'digest.txt').write_text(digest())
if __name__=='__main__':
 approval=json.loads((base/'approval.json').read_text(encoding='utf-8-sig'))
 if approval.get('digest')!=digest() or approval.get('aligned') is not True or approval.get('humanReviewed') is not True:
  raise RuntimeError('Human preview approval missing or stale')
 gpu(s)
 out=base/'frames';out.mkdir()
 for frame in range(s.frame_start,s.frame_end+1):
  s.frame_set(frame);s.render.filepath=str(out/('%06d.png'%frame));bpy.ops.render.render(write_still=True)
