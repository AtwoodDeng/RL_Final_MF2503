"""Read existing table snapshots in Python; never modifies Unity or BattleLab."""
import hashlib
import re
from pathlib import Path


class Reader:
    def __init__(self, data): self.data=data; self.pos=0

    def take(self, count):
        if count < 0 or self.pos+count > len(self.data): raise ValueError('Truncated table data')
        value=self.data[self.pos:self.pos+count]; self.pos+=count
        return value

    def integer(self, bits=32):
        value=0
        for shift in range(0,bits,7):
            byte=self.take(1)[0]; value|=(byte & 127)<<shift
            if not byte & 128:
                if value >= 1<<bits: raise ValueError('Invalid encoded integer')
                return value-(1<<bits) if value & (1<<(bits-1)) else value
        raise ValueError('Invalid encoded integer')

    def string(self): return self.take(self.integer()).decode('utf-8')


def read_table(snapshot, name, repo):
    schema=Path(repo)/'Assets/Scripts/DataTable'/f'DR{name}.cs'
    source=schema.read_text(encoding='utf-8-sig')
    body=source.split('ParseDataRow(byte[]',1)[1].split('GeneratePropertyArray();',1)[0]
    fields=re.findall(r'(\w+)\s*=\s*binaryReader\.(\w+)\(\);',body)
    if not fields or len(fields)!=body.count('binaryReader.Read'):
        raise ValueError(f'Unsupported table schema: {schema}')
    raw=(Path(snapshot)/f'{name}.bytes').read_bytes()
    stream=Reader(raw); rows=[]
    while stream.pos < len(raw):
        row_reader=Reader(stream.take(stream.integer())); row={}
        for field,method in fields:
            if method=='ReadString': value=row_reader.string()
            elif method=='Read7BitEncodedInt32': value=row_reader.integer(32)
            elif method=='Read7BitEncodedInt64': value=row_reader.integer(64)
            else: raise ValueError(f'Unsupported table field: {name}.{field}/{method}')
            row['Id' if field=='m_Id' else field]=value
        if row_reader.pos!=len(row_reader.data): raise ValueError(f'Table/schema mismatch: {name}')
        rows.append(row)
    return rows,dict(bytes_sha256=hashlib.sha256(raw).hexdigest(),
                     schema_sha256=hashlib.sha256(schema.read_bytes()).hexdigest())


def export_snapshot_catalog(snapshot, repo):
    tables={}; sources={}
    for name in ('Hero','HeroLvUp','HeroStarUp','P10BattleUnit','Equipment','EquipmentSet','Constants'):
        tables[name],sources[name]=read_table(snapshot,name,repo)
    def costs(value):
        result={}
        for pair in value.split('|'):
            if pair and pair!='0':
                item,amount=pair.split('#'); amount=int(amount)
                if amount<0: raise ValueError('Negative upgrade cost')
                result[item]=result.get(item,0)+amount
        return result
    units={r['Key']:r['ChaseType'] for r in tables['P10BattleUnit']}
    sets={r['SetID'] for r in tables['EquipmentSet'] if r['SetID']}
    arena=int(next(r['KeyValue'] for r in tables['Constants'] if r['KeyName']=='ARENA_BATTLE_TIME_SEC'))
    return dict(schemaVersion=1,accountCatalogVersion='python_bytes_v1',sources=sources,
        arenaTimeSeconds=arena,
        heroes=[dict(heroId=r['Id'],name=r['Name'],quality=r['Qua'],maxStar=r['MaxStar'],
                     chaseType=units.get(str(r['Id']),0)) for r in tables['Hero']],
        levels=[dict(quality=r['Qua'],level=r['Lv'],cost=costs(r['CostRes']),
                     isAdvance=r['IsAdvance']==1,extraProperty=r['ExtraProperty']) for r in tables['HeroLvUp']],
        stars=[dict(quality=r['Qua'],star=r['StarLv'],maxLevel=r['MaxLevel'],extraProperty=r['ExtraProperty'])
               for r in tables['HeroStarUp']],
        equipment=[dict(equipmentId=r['Id'],slot=r['EquipType'],maxLevel=r['MaxLevel'],setId=r['SetID'],
                        validSet=not r['SetID'] or r['SetID'] in sets) for r in tables['Equipment']])
