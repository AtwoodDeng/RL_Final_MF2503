"""Offline contracts for bounded monotone calibration moves (no battles)."""
import copy
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
from Calibration.tune_mixed30 import propose

def test_projection_respects_step_and_order():
    info={'fights':[{'eventId':1,'level':70},{'eventId':2,'level':70},{'eventId':3,'level':80}]}
    coefs={str(i):{'lifeCoef':.2,'attackCoef':1.0} for i in [1,2,3]}
    result={'waves':[{'eventId':1,'cumulative':1.,'target':.97,'attempted':40,'conditional':1.,'meanSeconds':15.},
                     {'eventId':2,'cumulative':.6,'target':.9,'attempted':40,'conditional':.6,'meanSeconds':20.},
                     {'eventId':3,'cumulative':.5,'target':.5,'attempted':24,'conditional':.833,'meanSeconds':10.}]}
    nxt=propose(info,coefs,result,{'steps':{},'directions':{}})
    assert nxt['1']['attackCoef']<=nxt['2']['attackCoef']
    for key in coefs:
        for field in coefs[key]:assert .85-1e-7<=nxt[key][field]/coefs[key][field]<=1.15+1e-7
    assert nxt['3']['lifeCoef']>coefs['3']['lifeCoef']
    assert nxt['3']['attackCoef']<coefs['3']['attackCoef']
    assert coefs['1']['lifeCoef']==.2

if __name__=='__main__':
    test_projection_respects_step_and_order()
    print('PASS: monotonic/step intersection; joint duration correction; input unchanged')
