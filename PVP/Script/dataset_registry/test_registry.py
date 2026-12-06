import json
import sys
import tempfile
import unittest
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from dataset_registry.registry import sha, load, transition_shards


class RegistryTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)
        (self.root / 'payload').write_text('original')
        self.manifest = dict(schema='pvp_dataset_v1', files={'payload': sha(self.root / 'payload')})
        self.publish()

    def tearDown(self):
        self.temp.cleanup()

    def publish(self):
        (self.root / 'manifest.json').write_text(json.dumps(self.manifest))
        (self.root / 'READY').write_text(sha(self.root / 'manifest.json'))

    def test_payload_tampering(self):
        load(self.root)
        (self.root / 'payload').write_text('changed')
        with self.assertRaises(ValueError):
            load(self.root)

    def test_manifest_tampering(self):
        (self.root / 'manifest.json').write_text('{}')
        with self.assertRaises(ValueError):
            load(self.root)

    def test_path_escape(self):
        self.manifest['files'] = {'../outside': 'anything'}
        self.publish()
        with self.assertRaises(ValueError):
            load(self.root)

    def test_test_split_refused(self):
        with self.assertRaises(ValueError):
            transition_shards(self.root, 'test')


if __name__ == '__main__':
    unittest.main()
