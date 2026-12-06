import sys
import unittest
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import model_common
from double_dqn_v2.trainer import checkpoint_due
from double_dqn_v2.config import DqnConfig


class CheckpointIntervalTest(unittest.TestCase):
    def test_complete_episode_boundaries(self):
        saved = 0
        points = []
        for steps in range(6, 3073, 6):
            if checkpoint_due(steps, saved, 512):
                saved = steps
                points.append(steps)
        self.assertEqual(points, [516, 1026, 1536, 2052, 2562, 3072])

    def test_validation_save_and_resume(self):
        self.assertFalse(checkpoint_due(1020, 780, 512))
        self.assertTrue(checkpoint_due(1026, 780, 512))
        self.assertFalse(checkpoint_due(1026, 1026, 512))

    def test_invalid_interval(self):
        with self.assertRaises(ValueError):
            DqnConfig(checkpoint_every_steps=0).validate()


if __name__ == '__main__':
    unittest.main()
