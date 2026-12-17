# CrazyGames 빌드(Brotli) 시험 서버: Content-Encoding: br 을 붙여 줌. python3 -I Tests/serve_br.py Builds/CrazyGames → http://localhost:4192
import http.server, sys, os
class H(http.server.SimpleHTTPRequestHandler):
    def end_headers(self):
        p=self.path.split('?')[0]
        if p.endswith('.br'): self.send_header('Content-Encoding','br')
        super().end_headers()
    def guess_type(self, path):
        if path.endswith('.wasm.br'): return 'application/wasm'
        if path.endswith('.js.br'): return 'application/javascript'
        if path.endswith('.br'): return 'application/octet-stream'
        return super().guess_type(path)
os.chdir(sys.argv[1]); http.server.ThreadingHTTPServer(('',4192),H).serve_forever()
