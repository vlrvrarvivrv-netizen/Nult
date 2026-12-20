import json, tempfile, unittest
from pathlib import Path
from duel import build,score

class Test(unittest.TestCase):
    def test_blind(self):
        with tempfile.TemporaryDirectory() as d:
            p=Path(d)
            for tag in ['a','b']:
                (p/tag).write_text('\n'.join(json.dumps(dict(id=i,answer=tag+'</script>')) for i in range(1,51)))
            build(p/'a',p/'b',p/'duel')
            html=(p/'duel/review.html').read_text('utf8')
            self.assertEqual(html.count('</script>'),1)
            key=json.loads((p/'duel/key.json').read_text())
            (p/'votes').write_text(json.dumps({k:'right' if s else 'left' for k,s in key.items()}))
            self.assertEqual(sum(i!="36" for i in key),49)
            result=score(p/'duel',p/'votes')
            self.assertEqual(result['neutral'],[49,0,49])
            self.assertEqual(result['total'],[50,0,50])

if __name__=='__main__':
    unittest.main()
