import os
base=os.getcwd().replace('\\','/')
src=app.createReader(base+'/Master.png')
node=app.createNode('net.sf.openfx.GradePlugin')
node.connectInput(0,src)
write=app.createWriter(base+'/Proof.png')
write.connectInput(0,node)
write.getParam('formatType').setValue(0)
app.saveProjectAs(base+'/Grade.ntp')
