"""Generate reproducible accounts from a saved catalog or project Excel tables."""
import argparse
from dataclasses import asdict
import hashlib
import importlib.util
import json
from pathlib import Path
import sys
from datetime import datetime

from p10_pvp_rl.account_simulator import AccountConfig, AccountSimulator

REPO = Path(__file__).resolve().parents[3]


def export_catalog(table_dir=None):
    # Reuse the project's table reader instead of maintaining a second Excel parser.
    path = REPO / '.agents/skills/p10-external-table/scripts/table.py'
    spec = importlib.util.spec_from_file_location('p10_account_table_reader', path)
    module = importlib.util.module_from_spec(spec)
    original_stdout = sys.stdout
    try:
        spec.loader.exec_module(module)
    finally:
        if sys.stdout is not original_stdout:
            sys.stdout.detach()
            sys.stdout = original_stdout
    if table_dir:
        module.TABLE_DIR = str(Path(table_dir).resolve())
    tables, sources = {}, {}
    for name in ('Hero', 'HeroLvUp', 'HeroStarUp', 'P10BattleUnit', 'Equipment', 'EquipmentSet'):
        filename = module._resolve(name)
        source = Path(module.TABLE_DIR) / filename
        before = hashlib.sha256(source.read_bytes()).hexdigest()
        _, rows = module._load(filename)
        headers, data = module._split(rows)
        fields, _, _ = module._fields_types_notes(headers)
        tables[name] = [dict(zip(fields, row)) for row in data]
        if hashlib.sha256(source.read_bytes()).hexdigest() != before:
            raise ValueError(f'Table changed while reading: {source}')
        sources[name] = dict(path=str(source), sha256=before)
    def costs(value):
        result = {}
        for pair in value.split('|'):
            if pair and pair != '0':
                item, amount = pair.split('#')
                result[item] = result.get(item, 0)+int(amount)
        return result
    units = {r['Key']: int(r['ChaseType']) for r in tables['P10BattleUnit']}
    sets = {r['SetID'] for r in tables['EquipmentSet'] if r['SetID']}
    return dict(schema_version=1, sources=sources,
        heroes=[dict(heroId=int(r['Id']), name=r['Name'], quality=int(r['Qua']),
                     maxStar=int(r['MaxStar']), chaseType=units.get(r['Id'], 0))
                for r in tables['Hero']],
        levels=[dict(quality=int(r['Qua']), level=int(r['Lv']), cost=costs(r['CostRes']),
                     isAdvance=r['IsAdvance']=='1', extraProperty=r['ExtraProperty'])
                for r in tables['HeroLvUp']],
        stars=[dict(quality=int(r['Qua']), star=int(r['StarLv']), maxLevel=int(r['MaxLevel']),
                    extraProperty=r['ExtraProperty']) for r in tables['HeroStarUp']],
        equipment=[dict(equipmentId=int(r['Id']), slot=int(r['EquipType']),
                        maxLevel=int(r['MaxLevel']), setId=r['SetID'],
                        validSet=not r['SetID'] or r['SetID'] in sets)
                   for r in tables['Equipment']])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--catalog', type=Path, help='Reuse exported catalog (no openpyxl required)')
    parser.add_argument('--table-dir', type=Path)
    parser.add_argument('--snapshot', type=Path, help='Read an existing bytes snapshot entirely in Python')
    parser.add_argument('--output', type=Path, help='New directory under Research/PVP; defaults to Data/accounts/<timestamp>')
    parser.add_argument('--seed', type=int, default=20261127)
    parser.add_argument('--count', type=int, default=2)
    parser.add_argument('--stage', type=int, choices=(20, 30, 40))
    parser.add_argument('--food-budget', type=int, help='Base food budget before variation')
    parser.add_argument('--budget-variation', type=float, default=.10)
    parser.add_argument('--main-share', type=float, default=.80)
    args = parser.parse_args()
    if args.count < 1:
        parser.error('--count must be positive')
    if sum(bool(x) for x in (args.catalog,args.table_dir,args.snapshot))>1:
        parser.error('--catalog, --table-dir and --snapshot are mutually exclusive')
    research_root=REPO/'Research/PVP'
    args.output=(args.output or research_root/'Data/accounts'/datetime.now().strftime('%Y%m%d_%H%M%S_%f')).resolve()
    if not args.output.is_relative_to(research_root.resolve()):
        parser.error('Account output must stay under Research/PVP')
    cfg = AccountConfig(food_budget=args.food_budget, budget_variation=args.budget_variation,
                        main_share=args.main_share)
    cfg.validate()
    if args.snapshot:
        from p10_pvp_rl.account_catalog import export_snapshot_catalog
        catalog=export_snapshot_catalog(args.snapshot,REPO)
    else:
        catalog = json.loads(args.catalog.read_text(encoding='utf-8')) if args.catalog else export_catalog(args.table_dir)
    simulator = AccountSimulator(catalog, cfg)
    args.output.mkdir(parents=True, exist_ok=False)
    def save(name, value):
        (args.output/name).write_text(json.dumps(value, ensure_ascii=False, indent=2), encoding='utf-8')
    save('catalog.json', catalog)
    save('config.json', dict(config=asdict(cfg), seed=args.seed, count=args.count, stage=args.stage,
                             simulator_version=simulator.VERSION, python=sys.version))
    summary = []
    report = ['# 随机账号', '', '食物限制培养；其他升级资源按需供应并记账。未执行战斗。', '']
    with (args.output/'accounts.jsonl').open('w', encoding='utf-8') as out:
        for i in range(args.count):
            account = simulator.generate(args.seed+i, args.stage)
            out.write(json.dumps(account, ensure_ascii=False)+'\n')
            summary.append({k:account[k] for k in ('account_id','seed','stage','food_budget',
                                                  'food_spent','food_remaining','supplied_resources')})
            report.extend([f'## 账号 {i+1}（seed={account["seed"]}，目标阶段 {account["stage"]}）', '',
                           f'食物预算 {account["food_budget"]:,}；已花费 {account["food_spent"]:,}；'
                           f'剩余 {account["food_remaining"]:,}；纯水需求 {account["supplied_resources"].get("4",0):,}。', '',
                           '| 英雄 | 培养组 | 星级 | 等级 | 武器 / 衣服 / 头盔 / 鞋（ID#强化） |',
                           '|---|---|---:|---:|---|'])
            for h in account['candidates']:
                equipment = ' / '.join(f'{e["equipment_id"]}#{e["enhance_level"]}' for e in h['equipment'])
                group = '主力' if h['hero_id'] in account['main_hero_ids'] else '替补'
                name = simulator.heroes[h['hero_id']].get('name',str(h['hero_id']))
                report.append(f'| {name} ({h["hero_id"]}) | {group} | {h["star"]} | {h["level"]} | {equipment} |')
            report.append('')
    save('summary.json', summary)
    (args.output/'report.md').write_text('\n'.join(report)+'\n',encoding='utf-8')
    print(f'OUTPUT={args.output.resolve()}')
    print(f'Generated {args.count} accounts; four equipment slots per hero; no battles executed.')


if __name__ == '__main__':
    main()
