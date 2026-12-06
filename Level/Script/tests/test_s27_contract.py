"""Offline tests for the S27 estimator and historical-case identity contract."""
import importlib.util
from pathlib import Path
import unittest

SOURCE = Path(__file__).resolve().parents[1] / 'Evaluate/evaluate_s27_same_pool.py'
spec = importlib.util.spec_from_file_location('s27', SOURCE)
s27 = importlib.util.module_from_spec(spec)
spec.loader.exec_module(s27)


class PairedContract(unittest.TestCase):
    def setUp(self):
        self.cases = [dict(caseId=str(i), teamId='A' if i < 3 else 'B') for i in range(4)]

    def rows(self, values):
        return {str(i): dict(status='completed' if v is not None else 'technical_failure', win=v) for i,v in enumerate(values)}

    def test_team_equal_not_micro_weight(self):
        result=s27.paired(self.cases,self.rows([1,1,1,0]),self.rows([0,0,0,1]))
        self.assertEqual(result['teamEqualDeltaPP'],0)
        self.assertEqual(result['leftOnly'],3)
        self.assertEqual(result['rightOnly'],1)

    def test_unknown_does_not_turn_into_loss(self):
        result=s27.paired(self.cases,self.rows([None,1,1,1]),self.rows([1,0,0,0]))
        self.assertEqual(result['validPairs'],3)
        self.assertEqual(result['teamEqualDeltaPP'],100)
        self.assertAlmostEqual(result['conservativeBoundsPP'][0],100*2/3)
        self.assertAlmostEqual(result['conservativeBoundsPP'][1],100*5/6)

    def test_empty_team_is_exposed(self):
        result=s27.paired(self.cases,self.rows([1,1,1,None]),self.rows([0,0,0,0]))
        self.assertEqual(result['missingTeams'],['B'])
        self.assertEqual(result['coverage'],.75)

    def test_sensitivity_retains_planned_denominator(self):
        result=s27.paired(self.cases,self.rows([1,1,1,1]),self.rows([0,0,0,0]),{'0','3'})
        self.assertEqual(result['validPairs'],2)
        self.assertEqual(result['plannedPairs'],4)
        self.assertEqual(result['coverage'],.5)

    def test_all_missing_has_no_estimate(self):
        result=s27.paired(self.cases,{}, {})
        self.assertIsNone(result['teamEqualDeltaPP'])
        self.assertIsNone(result['teamBootstrap95PP'])
        self.assertEqual(result['conservativeBoundsPP'],[-100,100])

    def test_bootstrap_is_reproducible(self):
        args=(self.cases,self.rows([1,0,1,1]),self.rows([0,1,1,0]))
        self.assertEqual(s27.paired(*args),s27.paired(*args))


if __name__ == '__main__':
    unittest.main()
