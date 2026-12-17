import http.server as h, threading,json,subprocess
seen=[]
class Handler(h.BaseHTTPRequestHandler):
 def do_POST(self):
    data=json.loads(self.rfile.read(int(self.headers['Content-Length'])))
    assert data['model']=='other-测试'
    assert 'x-api-key' not in self.headers and 'Authorization' not in self.headers
    seen.append(self.path)
    self.send_response(401 if self.path.startswith('/error') else 200)
    self.end_headers()
    t='通过'
    r={'/v1/chat/completions':dict(choices=[dict(message=dict(content=t))]),'/v1/responses':dict(output=[dict(content=[dict(text=t)])]),'/v1/messages':dict(content=[dict(text=t)])}
    self.wfile.write(json.dumps(r.get(self.path,{})).encode())
with h.HTTPServer(('127.0.0.1',14491),Handler) as server:
 threading.Thread(target=server.serve_forever,daemon=True).start()
 subprocess.run(['Tests.exe'],timeout=20,check=True)
 server.shutdown()
 assert len(seen)==4
 print('PASS',seen)