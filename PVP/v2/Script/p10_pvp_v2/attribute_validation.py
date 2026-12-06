"""Validate calculated entry properties against the unchanged harness CLI."""
import json
import re
import subprocess
from pathlib import Path
from .battle_config import ArenaBattleConfigBuilder
from .config import REPO

FIELDS=dict(HpMax='hp',Attack='attack',MagicAttack='magic_attack',Defend='defense',
            MagicDefend='magic_defense',CritPct='critical',CritBonus='critical_bonus',
            AttackInterval='attack_interval',AttackSpeed='attack_speed')

def validate_attributes(cfg,catalog,cases,root):
    root=Path(root);root.mkdir(parents=True,exist_ok=True);comparisons=[]
    chosen={}
    for c in cases:chosen.setdefault(c.metadata['own_account']['stage'],c)
    for stage,case in sorted(chosen.items()):
        slots=[]
        for kind in (1,2):slots.extend([i for i,h in enumerate(case.candidates) if catalog.chase_type(h.hero_id)==kind][:3])
        config=ArenaBattleConfigBuilder(cfg.battle,catalog).build(case,slots)
        folder=root/str(stage);folder.mkdir()
        source=folder/'request.json';source.write_text(json.dumps(config),encoding='utf-8')
        command=['dotnet',cfg.battle.harness,'--config',str(source),'--out',str(folder/'output'),
                 '--repo-root',str(REPO),'--datatable-dir',cfg.battle.snapshot]
        (folder/'command.json').write_text(json.dumps(command),encoding='utf-8')
        proc=subprocess.run(command,cwd=REPO,capture_output=True,text=True,encoding='utf-8',errors='replace',timeout=30,
                            creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0))
        (folder/'stdout.log').write_text(proc.stdout,encoding='utf-8')
        (folder/'stderr.log').write_text(proc.stderr,encoding='utf-8')
        if proc.returncode:raise RuntimeError(f'Harness property check failed: {proc.returncode}')
        lines=[line for line in proc.stdout.splitlines() if '[harness][attr]' in line]
        expected=[case.candidates[i] for i in slots]+case.opponent_slots
        assert len(lines)==12,(len(lines),folder)
        # Builder emits own then enemy, each in input order; additionally assert IDs.
        for line,hero in zip(lines,expected):
            fields=dict(re.findall(r'(\w+)=([^\s]+)',line))
            assert int(fields['HeroID'])==hero.hero_id
            stats=catalog.calculator.calculate(hero)
            for printed,name in FIELDS.items():
                actual=float(fields[printed]);predicted=stats[name]
                comparisons.append(dict(stage=stage,hero_id=hero.hero_id,field=name,actual=actual,predicted=predicted))
    errors=[r for r in comparisons if r['actual']!=r['predicted']]
    result=dict(comparisons=len(comparisons),mismatches=errors,rows=comparisons)
    (root/'comparison.json').write_text(json.dumps(result,indent=2),encoding='utf-8')
    assert not errors,errors[:5]
    return result
