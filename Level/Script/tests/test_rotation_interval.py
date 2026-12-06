"""Check scheduling without importing PPO or starting a battle."""
import ast
from pathlib import Path
import unittest


source = Path(__file__).resolve().parents[1] / 'Train/train_rotation.py'
tree = ast.parse(source.read_text(encoding='utf-8'))
function = next(node for node in tree.body if isinstance(node, ast.FunctionDef)
                and node.name == 'evaluation_steps')
scope = {}
exec(compile(ast.Module(body=[function], type_ignores=[]), str(source), 'exec'), scope)
evaluation_steps = scope['evaluation_steps']


class EvaluationIntervalTests(unittest.TestCase):
    def test_requested_run(self):
        self.assertEqual(evaluation_steps(10000, 2000, 400), [0, 2000, 4000, 6000, 8000, 10000])

    def test_legacy_default(self):
        self.assertEqual(evaluation_steps(800, None, 400), [0, 400, 800])

    def test_final_checkpoint_when_interval_does_not_divide(self):
        self.assertEqual(evaluation_steps(10000, 4000, 400), [0, 4000, 8000, 10000])

    def test_invalid_boundaries(self):
        for steps, interval in ((10000, 1250), (10001, 2000), (10000, 0), (0, 2000), (10000, -1)):
            with self.subTest(steps=steps, interval=interval), self.assertRaises(ValueError):
                evaluation_steps(steps, interval, 400)


if __name__ == '__main__':
    unittest.main()
