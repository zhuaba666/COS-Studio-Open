"""Offline RGB-D camera refinement and scan preparation. Stanford Lounge layout."""
import sys,json,cv2 as cv,numpy as np
from scipy.optimize import minimize_scalar
from scipy.ndimage import distance_transform_edt
from pathlib import Path
src,out=map(Path,sys.argv[1:3]);start,count=map(int,sys.argv[3:5]);version=13
if count<16 or count>90:raise ValueError("Select a 16-90 frame shot")
out.mkdir(exist_ok=False)
frames=list(range(start,start+count))
hold=[frames[0],frames[count//2],frames[-1]]
log=(src/'lounge_trajectory.log').read_text().splitlines()
poses={int(log[i].split()[2]):np.loadtxt(log[i+1:i+5]) for i in range(0,len(log),5)}
def load(k,i):return cv.imdecode(np.fromfile(src/k/('%06d.png'%i),np.uint8),-1)
def save(n,a):cv.imencode('.png',a)[1].tofile(out/n)
def gray(i):return cv.cvtColor(load('color',i),cv.COLOR_BGR2GRAY)
def depth(i):return load('depth',i).astype('float32')*.001
for j,i in enumerate(hold):save('ref%d.png'%j,cv.resize(load('color',i),(960,720),interpolation=cv.INTER_CUBIC))
def match(a,b):
 I,J=gray(a),gray(b)
 x=cv.goodFeaturesToTrack(I,1200,.002,6).reshape(-1,2)
 y,m,_=cv.calcOpticalFlowPyrLK(I,J,x,None,winSize=(25,25))
 z,n,_=cv.calcOpticalFlowPyrLK(J,I,y,None,winSize=(25,25))
 d=depth(a)[x[:,1].astype(int),x[:,0].astype(int)]
 ok=(m[:,0]*n[:,0]>0)&(np.linalg.norm(z-x,axis=1)<.8)&(d>.35)
 return x[ok]-[319.5,239.5],y[ok]-[319.5,239.5],d[ok],np.linalg.inv(poses[b])@poses[a]
data=[match(i,i+3) for i in frames[:-3:2] if i not in hold and i+3 not in hold]
def residual(f):
 errors=[]
 for x,y,d,T in data:
  X=np.c_[x/f,np.ones(len(x))]*d[:,None]
  Z=X@T[:3,:3].T+T[:3,3]
  errors.extend(np.linalg.norm(Z[:,:2]*f/Z[:,2:]-y,axis=1))
 return float(np.median(errors))
fit=minimize_scalar(residual,bounds=(400,700),method='bounded')
f=fit.x
if not 405<f<695 or not np.isfinite(fit.fun) or fit.fun>4:raise ValueError('Unstable calibration')
K=np.array([[f,0,0],[0,f,0],[0,0,1.]])
def refine(a,b):
 x,y,d,T=match(a,b)
 X=np.c_[x/f,np.ones(len(x))]*d[:,None]
 r=cv.Rodrigues(T[:3,:3])[0];t=T[:3,3].copy()
 ok,r,t,ids=cv.solvePnPRansac(X,y,K,None,r,t,True,iterationsCount=350,reprojectionError=2.1,flags=cv.SOLVEPNP_ITERATIVE)
 if not ok or len(ids)<18 or not np.isfinite(t).all() or np.max(np.abs(t))>1:return poses[b]
 T[:3,:3]=cv.Rodrigues(r)[0];T[:3,3]=t.ravel()
 M=poses[a]@np.linalg.inv(T)
 if not np.isfinite(M).all() or np.max(np.abs(M-poses[b]))>.06:return poses[b]
 return M if np.linalg.norm(M-poses[b])<.06 else poses[b]
anchors=sorted((set(frames[3::3])|{start-1,start+2,start+count-2,start+count//2+1})-set(hold)-{start+3,start+count//2-1})
P=[poses[i] if i in anchors else refine(min(anchors,key=lambda a:abs(i-a)),i) for i in frames]
flip=np.diag([1,-1,-1,1]);origin=np.linalg.inv(poses[start])
T=lambda p:origin@p@flip
track=dict(width=960,height=720,testW=960,testH=720,keys=[i-start for i in hold],lens=f*36/640,fps=30,poses=[T(p).tolist() for p in P],fitError=fit.fun)
(out/'track.json').write_text(json.dumps(track))
(out/'Master.json').write_text(json.dumps(dict(version=version,anchors=anchors,holdout=hold,active=[min(anchors,key=lambda a:abs(i-a)) for i in frames])))
for i in anchors:
 im=load('color',i)
 im=cv.addWeighted(im,1.08,cv.GaussianBlur(im,(5,5),1.1),-.08,0)
 lab=cv.cvtColor(im,cv.COLOR_BGR2Lab)
 lab[:,:,1:]=cv.GaussianBlur(lab[:,:,1:],(5,5),1.1)
 im=cv.cvtColor(lab,cv.COLOR_Lab2BGR)
 d=depth(i)
 d=cv.medianBlur(d,5)
 idx=distance_transform_edt(d==0,return_indices=True,return_distances=False)
 d=d[tuple(idx)]
 d=cv.bilateralFilter(d,7,.025,3)
 d=cv.GaussianBlur(d,(21,21),3.8)
 inv=1/d;sm=cv.GaussianBlur(inv,(0,0),12.5)
 d=1/(.9*sm+.1*inv)
 d=np.pad(d,26,mode='edge')
 y,x=np.mgrid[0:d.shape[0]:2,0:d.shape[1]:2];z=d[y,x]
 y=y-26;x=x-26
 X=np.stack([(x-319.5)*z/f,(y-239.5)*z/f,z,np.ones_like(z)],-1)@(origin@poses[i]).T
 # Extend sensor color beyond the frustum with other training photos, using measured world points.
 Y,Xp=np.mgrid[-26:506,-26:666]
 camera=np.stack([(Xp-319.5)*d/f,(Y-239.5)*d/f,d,np.ones_like(d)],-1)
 atlas=cv.copyMakeBorder(im,26,26,26,26,cv.BORDER_REPLICATE)
 empty=(Y<0)|(Xp<0)|(Y>=480)|(Xp>=640)
 for j in sorted(set(list(range(start-2,start+count+2)))-set(hold)-{i},key=lambda n:abs(n-i)):
  if not np.any(empty):break
  q=camera[empty]@(np.linalg.inv(poses[j])@poses[i]).T
  col=np.rint(q[:,0]*f/q[:,2]+319.5).astype(int)
  row=np.rint(q[:,1]*f/q[:,2]+239.5).astype(int)
  ok=(row>=0)&(col>=0)&(row<480)&(col<640)
  if not ok.any():continue
  tgt=np.where(empty.ravel())[0][ok]
  atlas.reshape(-1,3)[tgt]=load('color',j)[row[ok],col[ok]]
  empty.ravel()[tgt]=False
 # Smooth only overscan to avoid introducing inconsistent sensor-edge detail.
 margin=np.maximum(np.maximum(-Xp,Xp-639),np.maximum(-Y,Y-479))
 w=np.clip(margin*.22,0,1)[...,None]
 atlas=np.uint8(atlas*(1-w)+cv.GaussianBlur(atlas,(11,11),2.6)*w)
 save('scan%d.png'%i,atlas)
 uv=np.stack([(x+26.5)/692,1-(y+26.5)/532],-1)
 a=np.arange(x.size).reshape(x.shape)[:-1,:-1].ravel()
 faces=np.stack([a,a+x.shape[1],a+x.shape[1]+1,a+1],1)
 np.savez(out/('geo%d.npz'%i),xyz=X[:,:,:3].reshape(-1,3),uv=uv.reshape(-1,2),faces=faces)
print(f,fit.fun,anchors,hold)
