"""Inspect existing V3 sources without treating sampled occupancy as capacity proof."""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import json
from collections import Counter,defaultdict
from pathlib import Path
from level_challenge.config import artifact_path,write_json
from level_challenge.schema_v3 import HEROES

def analyze(root):
    types=Counter();fields=defaultdict(Counter);refs=Counter();heroes=set();states=0;missing=[]
    def walk(value,path):
        if isinstance(value,dict):
            for key,item in value.items():walk(item,path+'.'+key)
        elif isinstance(value,list):
            fields[path]['list']+=1
            for item in value:walk(item,path+'[]')
        else:
            fields[path][type(value).__name__]+=1
            if isinstance(value,str) and (value.startswith('[') or value.startswith(('SKI_','BUF_','BUFR_','SKIG_','BMO_'))):
                refs[path]+=1
    for file in sorted(Path(root).glob('*/protocol.ndjson')):
        for line in file.read_text(encoding='utf-8-sig').splitlines():
            message=json.loads(line)
            if message.get('type')!='decision':continue
            data=message['data']
            if data.get('schemaVersion')!=3:raise ValueError('Requires original V3 protocol')
            states+=1;heroes.update(u['unitId'] for u in data['team'])
            for source in data['mechanisms']['audit']['installedSources']:
                if not source['found']:missing.append({'file':str(file),'key':source['key']})
                types[source['parameterType']]+=1
                walk(source['data'],source['parameterType'] or 'Missing')
    return dict(decisions=states,observedHeroes=sorted(heroes),unobservedHeroes=sorted(set(HEROES)-heroes),
                parameterTypes=dict(types),fields={k:dict(v) for k,v in sorted(fields.items())},
                rawConfigOrReferenceFields=dict(sorted(refs.items())),missingSources=missing,
                capacityProven=False,referenceClosureComplete=False,trainingEligible=False,
                scope='Sampled source inventory only. Raw Key/config values remain audit-only; no vocabulary is fitted.')

def main():
    p=argparse.ArgumentParser();p.add_argument('--raw',required=True);p.add_argument('--output',required=True);a=p.parse_args()
    output=artifact_path(a.output)
    if output.exists():raise ValueError('Do not overwrite a source audit')
    report=analyze(a.raw);write_json(output,report)
    print(json.dumps({k:report[k] for k in ('decisions','observedHeroes','unobservedHeroes','parameterTypes','trainingEligible')}))

if __name__=='__main__':main()
