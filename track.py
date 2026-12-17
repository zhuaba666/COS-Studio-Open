"""Constant focal length, static feature scene. Translation units are one shot baseline."""
from pathlib import Path
import cv2 as cv,numpy as np,json,sys
from scipy.optimize import least_squares
def require(ok,msg):
 if not ok:raise ValueError(msg)
def solve(points,w,h,refined):
 a,b=points[0],points[-1]
 require(len(a)>=36,'Too few tracks')
 F,mask=cv.findFundamentalMat(a,b,cv.USAC_MAGSAC,1.2,.999,5000)
 require(F is not None and mask.sum()>=32,'No reliable fundamental matrix')
 def K(f):return np.array([[f,0,w/2],[0,f,h/2],[0,0,1.]])
 # Share one lens over several baselines. A nearly sideways first/last
 # motion alone can leave the focal length unobservable.
 matrices=[F]
 keys=np.unique(np.linspace(0,len(points)-1,min(9,len(points)),dtype=int))
 for j,lo in enumerate(keys):
  for hi in keys[j+2:]:
   if lo==0 and hi==len(points)-1:continue
   fmat,inliers=cv.findFundamentalMat(points[lo],points[hi],cv.USAC_MAGSAC,1.2,.999,5000)
   if fmat is not None and inliers.sum()>=max(32,.6*len(a)):matrices.append(fmat)
 def err(f):
  k=K(float(f[0]));sv=np.linalg.svd(k.T@np.asarray(matrices)@k,compute_uv=False)
  return (sv[:,0]-sv[:,1])/np.maximum(sv[:,0],1e-12)
 lens=min((least_squares(err,[w*guess],bounds=(.3*w,3*w),loss='soft_l1',f_scale=.01) for guess in (.5,1.,2.)),key=lambda v:v.cost)
 f=lens.x[0];k=K(f)
 print('Focal baselines',len(matrices),'mm',36*f/w,'residual',np.median(lens.fun))
 require(.305*w<f<2.99*w and np.median(lens.fun)<.04,'Focal estimate unstable')
 H,hm=cv.findHomography(a,b,cv.RANSAC,2.)
 require(hm is not None and hm.sum()<.93*len(a),'Planar or pure rotation: translation ambiguous')
 points=refined;a,b=points[0],points[-1]
 E,em=cv.findEssentialMat(a,b,k,method=cv.RANSAC,prob=.999,threshold=1.2)
 require(E is not None and E.shape==(3,3),'Unreliable essential matrix')
 _,R,t,m=cv.recoverPose(E,a,b,k,mask=em)
 keep=m.ravel()>0;require(keep.sum()>=28,'Insufficient parallax')
 pts=points[:,keep,:].astype(float)
 xyz=cv.triangulatePoints(k@np.eye(3,4),k@np.c_[R,t],pts[0].T,pts[-1].T)
 X=(xyz[:3]/xyz[3]).T.copy()
 require(np.median(X[:,2])<45,'Depth unstable')
 flip=np.diag([1.,-1.,-1.,1.]);poses=[];errors=[]
 from scipy.sparse import lil_matrix
 from scipy.spatial.transform import Rotation
 # Robust sparse bundle adjustment. Fix the first pose and keep baseline scale.
 seed=[]
 for i,x in enumerate(pts):
  if not i:continue
  ok,r,v,idx=cv.solvePnPRansac(X,x,k,None,reprojectionError=6.,iterationsCount=500)
  require(ok and len(idx)>max(18,.4*len(X)),'Insufficient PnP seed support at '+str(i))
  seed.extend([*r.ravel(),*v.ravel()])
 N=len(pts);M=len(X);split=6*(N-1)
 require(N*M<250000,'Split long shots before bundle adjustment')
 rows=np.arange(N*M*2);J=lil_matrix((len(rows)+1,split+3*M),dtype=np.int8)
 for q in range(3):J[rows,split+3*((rows//2)%M)+q]=1
 sub=rows[2*M:]
 for q in range(6):J[sub,6*(sub//(2*M)-1)+q]=1
 J[-1,split-3:split]=1
 def unpack(vec):
  cam=np.vstack([np.zeros(6),vec[:split].reshape(-1,6)])
  return Rotation.from_rotvec(cam[:,:3]).as_matrix(),cam[:,3:],vec[split:].reshape(-1,3)
 def reproj(vec):
  rot,tr,xyz=unpack(vec)
  Y=xyz@rot.transpose(0,2,1)+tr[:,None,:]
  pix=Y[:,:,:2]*f/np.maximum(Y[:,:,2:],.001)+[w/2,h/2]
  return np.r_[(pix-pts).ravel(),100*(np.linalg.norm(tr[-1])-1)]
 warm=least_squares(reproj,np.r_[seed,X.ravel()],jac_sparsity=J.tocsr(),x_scale='jac',max_nfev=20)
 fit=least_squares(reproj,warm.x,jac_sparsity=J.tocsr(),loss='soft_l1',f_scale=1.5,x_scale='jac',ftol=1e-6,max_nfev=180)
 rot,tr,X=unpack(fit.x)
 errors2=np.linalg.norm(reproj(fit.x)[:-1].reshape(N,M,2),axis=2)
 print('BA',fit.nfev,fit.message,'worst median',np.median(errors2,axis=1).max())
 require(fit.success and np.isfinite(fit.x).all(),'Bundle adjustment did not converge')
 require((X[:,2]>0).mean()>.95,"Behind-camera solutions")
 for i,error in enumerate(errors2):
  require(np.median(error)<1.8 and (error<2.5).mean()>.55,'Excessive reprojection error at '+str(i))
  errors.append(float(np.median(error)))
  mat=np.eye(4);mat[:3,:]=np.c_[rot[i],tr[i]]
  poses.append(flip@np.linalg.inv(mat)@flip)
 inv=np.linalg.inv(poses[0])
 return dict(lens=float(36*f/w),poses=[(inv@m).tolist() for m in poses],errors=errors,tracks=len(X))
def scan(path,out):
 cap=cv.VideoCapture(path);fps=cap.get(cv.CAP_PROP_FPS)
 require(0<fps<=240,'Invalid fps')
 prev=None;shots=[];n=0
 while True:
  ok,frame=cap.read()
  if not ok:break
  small=cv.resize(frame,(96,54),interpolation=cv.INTER_AREA)
  if prev is None or cv.absdiff(prev,small).mean()>42:shots.append(n)
  prev=small;n+=1
 require(n>=3 and n>=int(cap.get(cv.CAP_PROP_FRAME_COUNT))-1,'Empty or incomplete clip')
 cap.release();cap=cv.VideoCapture(path);manifest=[]
 for j,(start,end) in enumerate(zip(shots,shots[1:]+[n])):
  require(end-start>=3,'Shot shorter than three frames')
  d=out/('Shot%03d'%(j+1));d.mkdir()
  keys=[0,(end-start)//2,end-start-1];tracks=[];aligned=[]
  for i in range(end-start):
   ok,frame=cap.read();require(ok,'Decode failure')
   H,W=frame.shape[:2];ratio=720/min(H,W);w,h=round(W*ratio),round(H*ratio)
   require(max(w,h)<=3840,'Unsupported aspect')
   frame=cv.resize(frame,(w,h))
   if i in keys:cv.imencode('.png',frame)[1].tofile(str(d/('ref%d.png'%keys.index(i))))
   gray=cv.cvtColor(frame,cv.COLOR_BGR2GRAY)
   if i==0:
    x=cv.goodFeaturesToTrack(gray,1400,.003,8);require(x is not None,'No corners')
    valid=np.ones(len(x),bool)
   else:
    y,st,_=cv.calcOpticalFlowPyrLK(old,gray,x,None,winSize=(31,31),maxLevel=4)
    back,st2,_=cv.calcOpticalFlowPyrLK(gray,old,y,None,winSize=(31,31),maxLevel=4)
    valid&=(st.ravel()>0)&(st2.ravel()>0)&(np.linalg.norm(back-x,axis=2).ravel()<1.2)
    x=y
   if not i:first=gray;aligned.append(x.reshape(-1,2))
   else:
    # Reacquire long-lived features in the first image to suppress cumulative drift.
    initial=tracks[0].reshape(-1,1,2)
    corrected,good,_=cv.calcOpticalFlowPyrLK(first,gray,initial,x.copy(),winSize=(17,17),maxLevel=1,flags=cv.OPTFLOW_USE_INITIAL_FLOW)
    confident=(good.ravel()>0)&(np.linalg.norm(corrected-x,axis=2).ravel()<8)
    updated=x.copy();updated[confident]=corrected[confident];aligned.append(updated.reshape(-1,2))
   tracks.append(x.reshape(-1,2));old=gray
  solution=solve(np.asarray(tracks)[:,valid],w,h,np.asarray(aligned)[:,valid])
  solution.update(width=W,height=H,testW=w,testH=h,keys=keys,fps=fps,start=start)
  (d/'track.json').write_text(json.dumps(solution))
  manifest.append(d.name)
 (out/'shots.json').write_text(json.dumps(manifest))
if __name__=='__main__':scan(sys.argv[1],Path.cwd())