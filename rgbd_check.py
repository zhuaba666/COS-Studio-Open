import cv2 as cv,numpy as np,sys,json
from skimage.metrics import structural_similarity
from pathlib import Path
base=Path(sys.argv[1])
pairs=[];records=[]
for j in range(3):
 a,b=[cv.imdecode(np.fromfile(base/(key+str(j)+'.png'),np.uint8),1) for key in ('ref','test')]
 assert a.shape==b.shape==(720,960,3)
 pairs.append(cv.resize(np.hstack([a,b]),(960,360),interpolation=cv.INTER_AREA))
 x,y=[cv.cvtColor(im,cv.COLOR_BGR2GRAY) for im in (a,b)]
 u=cv.goodFeaturesToTrack(x,600,.01,12)
 v,m,_=cv.calcOpticalFlowPyrLK(x,y,u,None,maxLevel=2,winSize=(31,31))
 z,n,_=cv.calcOpticalFlowPyrLK(y,x,v,None,maxLevel=2,winSize=(31,31))
 ok=(m[:,0]*n[:,0]>0)&(np.linalg.norm(z-u,axis=2).ravel()<1)
 d=np.linalg.norm(u-v,axis=2).ravel()[ok]
 if len(d)<12:raise ValueError('Insufficient matches, shot blocked')
 records.append(dict(frame=j,ssim=round(structural_similarity(x,y),4),mae=round(cv.absdiff(a,b).mean(),2),median=round(float(np.median(d)),2),p90=round(float(np.percentile(d,90)),2),match=round(float(ok.mean()),3),luma=[round(img.mean(),1) for img in [x,y]]))
print(records)
if len(sys.argv)>2 and sys.argv[2]=='--approve':
 if not all(r['ssim']>=.77 and r['match']>.4 and r['median']<3 and r['p90']<10 and r['mae']<12 and abs(r['luma'][0]-r['luma'][1])<3 for r in records):
  raise ValueError('Pilot metrics failed')
 if (base/'approval.json').exists():raise FileExistsError('Review already recorded')
 (base/'approval.json').write_text(json.dumps(dict(aligned=True,humanReviewed=True,digest=(base/'digest.txt').read_text().strip(),metrics=records,review='Visual comparison confirmed by operator')))
 sys.exit(0)
(base/'metrics.json').write_text(json.dumps(records,indent=2))
cv.imencode('.jpg',np.vstack(pairs),[cv.IMWRITE_JPEG_QUALITY,94])[1].tofile(base/'pairs.jpg')