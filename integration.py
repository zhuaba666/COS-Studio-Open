import http.server as h,threading,json,subprocess
seen=[]
class Handler(h.BaseHTTPRequestHandler):
 def do_POST(self):
    data=json.loads(self.rfile.read(int(self.headers['Content-Length'])))
    assert data['model']=='test' and 'Authorization' not in self.headers and 'x-api-key' not in self.headers
    c=data['messages'][0]['content']
    assert c[1]['image_url']['url'].startswith('data:image/')
    seen.append(self.path)
    if len(seen)==2:assert 'Synthetic smoke test' in c[0]['text']
    if len(seen)>=3:assert 'data:image/jpeg' in c[1]['image_url']['url']
    t='合成测试样例' if len(seen)==1 else json.dumps(dict(scene='office',wall='BBDDEE',floor='BBBBBA',accent='FFCCAA',power=600 if len(seen)==2 else 850,camera=1.2,lens=48,side=1,contrast=2,brightness=5,regions=[dict(box=[.2,.1,.65,.36],light=4,detail=25),dict(box=[.3,.45,.72,.7],light=-4,detail=12),dict(box=[.1,.7,.9,.94],light=0,detail=12)],props=[dict(kind='box',pos=[.8,-1,.26],size=[.7,.5,.4],color='666666',foreground=True),dict(kind='arch',pos=[0,3,1.5],size=[2,.3,3],color='BB9944'),dict(kind='chair',pos=[-.7,1,.5],size=[.8,.8,1],color='443388',finish='metal',rotate=[0,0,25]),dict(kind='ball',pos=[1,2,1],size=[.4,.4,.4],color='AA99FF')]))
    if len(seen)>=3:
     assert len(c)>=6
     r={k:dict(score=8 if len(seen)<5 else 10,evidence='测试数据不可视为验收') for k in 'identity skin hair anatomy cloth lighting contact depth composition canon'.split()}
     r.update(blockers=['fixture'] if len(seen)==3 else [],next=json.loads(t))
     if len(seen)==4:r.update(tool='photoshop',lookup='合成测试样例',next={'brightness':12})
     t=json.dumps(r)
    self.send_response(200);self.end_headers()
    self.wfile.write(json.dumps(dict(choices=[dict(message=dict(content=t))])).encode())
with h.HTTPServer(('127.0.0.1',14492),Handler) as server:
 threading.Thread(target=server.serve_forever,daemon=True).start()
 try:subprocess.run(['Integration.exe'],timeout=200,check=True)
 finally:server.shutdown()
 assert len(seen)==5
 print('PASS',seen)