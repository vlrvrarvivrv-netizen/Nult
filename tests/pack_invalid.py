from pathlib import Path
import subprocess, sys, tempfile, unittest


class TestPack(unittest.TestCase):
    def test_invalid_hash(self):
        for flags,compact in [([],False),(['-O'],False),([],True),(['-O'],True)]:
            with self.subTest(flags=flags), tempfile.TemporaryDirectory() as d:
                root=Path(d)
                (root/'payload').mkdir()
                for name in ['payload/nult-core-IQ3_XS.gguf','payload/nult-core-v2.gguf','payload/nult-vision-f16.gguf','Nult-Inner.exe']:
                    (root/name).write_bytes(b'x')
                (root/'mcc').write_text('echo stub > Stub.exe')
                p=subprocess.run([sys.executable,*flags,str(Path('pack.py').resolve())]+(['--compact'] if compact else []),
                                 cwd=d,capture_output=True)
                self.assertNotEqual(p.returncode,0)
                self.assertIn(b'SHA-256',p.stderr)
                self.assertFalse((root/'Bundle.cs').exists())


if __name__=='__main__':
    unittest.main()
