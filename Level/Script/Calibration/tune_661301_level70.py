"""Fresh isolated level 70-80 calibration, preserving verified runtime and teams."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import copy
import shutil
import struct
from datetime import datetime
from pathlib import Path
import Calibration.tune_661301_backloaded as t
c=t.c

def decode(blob,fields):
    pos=0
    def varint():
        nonlocal pos
        value=shift=0
        while True:
            b=blob[pos];pos+=1;value|=(b&127)<<shift
            if b<128:return value
            shift+=7
    varint();row={}
    for key,typ in fields:
        if typ=='ReadString':
            size=varint();row[key]=blob[pos:pos+size].decode('utf-8');pos+=size
        elif typ=='ReadSingle':row[key]=struct.unpack_from('<f',blob,pos)[0];pos+=4
        else:
            value=varint();bits=64 if typ.endswith('64') else 32
            row[key]=value-(1<<bits) if value&(1<<(bits-1)) else value
    assert pos==len(blob)
    return row

def prepare():
    source=c.BASE/'results/_local/20261204_125932_661301_backloaded'
    out=c.BASE/'results/_local'/(datetime.now().strftime('%Y%m%d_%H%M%S')+'_661301_level70_80')
    for part in ['config','raw','logs','analysis']:(out/part).mkdir(parents=True,exist_ok=False)
    c.note(out,'状态：准备中；661301怪物70–80级重新标定，20队×20种子/轮，4进程，目标15%，独立400局复核；复用已核验狂暴的最新冻结引擎。')
    for part in ['harness','snapshot']:shutil.copytree(source/part,out/part)
    for name in ['teams.json','core_source_manifest.json','FsBossMadService.cs','LevelDesign.md']:
        shutil.copy2(source/'config'/name,out/'config'/name)
    previous=c.read(source/'analysis/final.json');c.dump(out/'config/previous_final.json',previous)
    info=c.read(source/'config/stages.json')['661301']
    levels={12:70,13:73,14:75,15:78,16:80}
    path=out/'snapshot/P10BattleEventFight.bytes';records=c.migration.records(path.read_bytes())
    fields=c.migration.fields_for('P10BattleEventFight');changes={};coefs={}
    for w in info['fights']:
        key=str(w['eventId']);old=w['level'];level=levels[old];w['level']=level
        row=decode(records[w['eventId']],fields)
        assert c.migration.encode(row,fields)==records[w['eventId']]
        row['MonsterLevel']=level;changes[key]=dict(oldLevel=old,newLevel=level,wave=w['wave'])
        records[w['eventId']]=c.migration.encode(row,fields)
        coefs[key]={k:round(v*old/level,6) for k,v in previous['coefs'][key].items()}
    path.write_bytes(b''.join(records.values()))
    info['initialCoefs']=t.project(info,coefs)
    c.dump(out/'config/stages.json',{'661301':info});c.dump(out/'config/level_changes.json',changes)
    files=c.datatable._hash_dir(out/'snapshot');manifest=c.read(out/'snapshot/manifest.json')
    manifest.update(version=out.name,source=str(source/'snapshot'),sha256=c.datatable._aggregate(files),files=files,totalBytes=sum(x['size'] for x in files.values()))
    c.dump(out/'snapshot/manifest.json',manifest)
    params=c.read(source/'config/parameters.json')
    params.update(sourceRun=str(source),snapshot=str(out/'snapshot'),snapshotSha256=manifest['sha256'],monsterLevels=[w['level'] for w in info['fights']],skipPreviousPaired=True,
        initialization='previous verified coefficients * oldLevel/newLevel, heuristic only; actual tuning required',
        scriptHashes={p.name:c.migration.sha(p) for p in [Path(__file__),Path(t.__file__),Path(c.__file__)]})
    c.dump(out/'config/parameters.json',params)
    for p in [Path(__file__),Path(t.__file__),Path(c.__file__)]:shutil.copy2(p,out/'config'/p.name)
    for name,sha in params['runtimeHashes'].items():assert c.migration.sha(out/'harness'/name)==sha
    c.dump(c.SUITE/'pending_661301_level70.json',dict(path=str(out)))
    c.note(out,'状态：运行中；怪物等级70/70/73/75/75/75/78/80/80，固定事件和阵型。初值按旧新等级比估算，非实测结果；所有参数与原始输出独立归档，未写正式表。')
    return out

if __name__=='__main__':
    out=prepare();print(out,flush=True);t.run(out)
