import sys,json
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]))
from Calibration.tune_mixed30 import c,decode
out=Path(sys.argv[1])
def rows(name):return {k:decode(v,c.migration.fields_for(name)) for k,v in c.migration.records((out/'snapshot'/(name+'.bytes')).read_bytes()).items()}
units=rows('P10BattleUnit')
for unit in units.values():
    if str(unit.get('Key')) in ['784102006','784102002']:
        print('UNIT',json.dumps(unit,ensure_ascii=False))
skills=rows('P10BattleSkill');params=rows('P10BattleSkillParameter')
for name,table in [('SKILL',skills),('PARAM',params),('BUFF',rows('P10BattleBuff'))]:
    for row in table.values():
        if row.get('Key') in ['SKI_nurse_atk','SKI_nurse_atk_heal']:print(name,json.dumps(row,ensure_ascii=False))
s=c.read(out/'raw/668301/validation02/T18/4527356/summary.json')
print('FIGHT',rows('P10BattleEventFight')[668301010])
for r in rows('P10BattleBuff').values():
    if 'mad' in r['Key'].lower() or 'berserk' in r['Key'].lower():print('MADBUFF',json.dumps(r,ensure_ascii=False))
print('LAST WAVES',json.dumps(s['battleWaves'][-2:],ensure_ascii=False));print('KEYS',list(s))
for key in ['finalState','units','unitStates','unitSnapshots','endUnits','finalUnits']:
    if key in s:print(key,json.dumps(s[key],ensure_ascii=False))
