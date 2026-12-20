import collections, http.server, json, threading, time, unittest
import measure as m


class Tests(unittest.TestCase):
    def test_50_requests(self):
        rows=list(m.cases())
        self.assertEqual(collections.Counter(c['group'] for c in rows),
                         dict(code=20,logic=15,dialog=10,vision=5))
        self.assertEqual(len({c['question'] for c in rows}),50)
        profiles=json.loads((m.ROOT/'base.json').read_text('utf8'))
        received=[]
        class Handler(http.server.BaseHTTPRequestHandler):
            def log_message(self,*args):
                pass
            def do_POST(self):
                if self.headers['Authorization']!='Bearer test' or self.path!='/v1/chat/completions':
                    return self.send_error(403)
                received.append(json.loads(self.rfile.read(int(self.headers['Content-Length']))))
                self.send_response(200)
                self.end_headers()
                self.wfile.write(b'data: {"choices":[{"delta":{"role":"assistant"}}]}\n\n'
                                 b'data: {"choices":[{"delta":{"content":"OK"}}],"timings":{"predicted_per_second":12}}\n\n'
                                 b'data: {"choices":[],"usage":{"completion_tokens":1}}\n\ndata: [DONE]\n\n')
        with http.server.HTTPServer((m.HOST,0),Handler) as server:
            worker=threading.Thread(target=server.serve_forever,daemon=True)
            worker.start()
            try:
                for c in rows:
                    self.assertTrue(c['rubric'])
                    body=m.payload(c,profiles,114)
                    r=m.request(server.server_port,'test',body)
                    self.assertEqual(received[-1],body)
                    self.assertEqual((r['answer'],r['tokens'],r['tokens_s']),('OK',1,12))
                    self.assertGreater(r['ttft_ms'],0)
            finally:
                server.shutdown()
                worker.join()
        self.assertEqual(len({b['messages'][1]['content'][0]['image_url']['url'] for b in received[-5:]}),5)

    def test_cut(self):
        with self.assertRaises(EOFError):
            m.stream([b'data: {"choices":[{"delta":{"content":"partial"}}]}'],time.perf_counter())

    def test_empty(self):
        with self.assertRaises(ValueError):
            m.stream([b'data: [DONE]'],time.perf_counter())


if __name__=='__main__':
    unittest.main()
