import bpy,os
import sys
sys.path.insert(0,os.path.dirname(__file__))
from cycles_policy import gpu
s=bpy.context.scene
gpu(s)
assert s.camera and bpy.data.images['subject.png'].packed_file
assert bpy.data.objects['Subject | shadow and reflection'].parent==s.camera
s.render.resolution_percentage=50
s.cycles.samples=2
s.render.filepath=os.path.abspath("Recheck.png")
bpy.ops.render.render(write_still=True)
