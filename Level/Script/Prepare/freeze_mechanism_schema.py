"""Freeze the wide-mechanism field schema from real conversions.

The conversion builder *discovers* fields while it runs; that discovery is audit evidence,
never a training contract. This script promotes a real audit run into an immutable manifest
that the builder must then satisfy. Freezing is a deliberate, reviewable act: re-run it only
when the converter gains new mechanisms.

Two sources, and both are needed:
  catalog registry   the static inventory: definitions that exist but a given decision may
                     never reach. Freezing from this alone was the first bug: per-decision
                     graphs emit kinds (SkillInstance, CandidateEffects, AcquisitionHistory)
                     and relations (definition, acquiredSelection) the catalog never shows,
                     so every real decision failed containment.
  per-decision logs  raw/<stage>_first/protocol.ndjson: what 139 real decisions actually emit,
                     which node kinds occurred, and how much capacity they used.

`required` cannot be guessed from one run. A field is frozen as required for a kind only when
it was present on every node of that kind in *every* decision that contained that kind. That
is the same rule the runtime registry applies locally, raised to the whole sample.

Outputs
  configs/mechanism_fields.json   exactly the nine keys Python's validate_graph_schema requires
  configs/mechanism_capacity.json per-decision measurement + the derivation rule behind capacities

Usage
  python -B Research/Level/Script/Prepare/freeze_mechanism_schema.py
  python -B Research/Level/Script/Prepare/freeze_mechanism_schema.py --run <run-id> --check
"""

# Allow direct execution with category-qualified imports.
import sys as _sys
from pathlib import Path as _Path
_script_root = str(_Path(__file__).resolve().parents[1])
if _script_root not in _sys.path:
    _sys.path.insert(0, _script_root)

import argparse
import json
import sys
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
RESULTS = ROOT.parents[2] / 'out/BattleLab/level_challenge/results/_local'
SCHEMA_PATH = ROOT / 'configs/mechanism_fields.json'
CAPACITY_PATH = ROOT / 'configs/mechanism_capacity.json'
LAYERS = 3
# capacity = smallest power of two that still leaves 1.5x headroom over the measured
# per-decision maximum. Powers of two keep padding predictable across schema bumps.
HEADROOM = 1.5
MIN_CAPACITY = 256

# Hand-declared fields: not discovered by the converter, so they cannot come from any
# observed registry. Each names its Core source and stays optional, so a decision that
# legitimately has no persistent state does not fail the required-field check.
MANUAL_CATEGORIES = {
    # FsBattleBuffCacheService.Entry.Scope: 0 none, 1 ally, 2 enemy, 3 all.
    'persistentScope': dict(values=['all', 'ally', 'enemy', 'none'],
                            source='FsBattleBuffCacheService.Entry.Scope (0 none / 1 ally / 2 enemy / 3 all)',
                            kinds=['EventEffect'], required=False),
}
MANUAL_NUMERIC = {}

# Converter branches covered by Core comparison tests but absent from the sampled
# first-choice trajectories. Declare vocabulary, never synthetic occupancy evidence.
DECLARED_NODE_KINDS = {'SelectionMembershipRule'}
DECLARED_EDGE_KINDS = {'matchesPickedSelection', 'matchesPickedSelectionInverse'}


def declare_converter_vocabulary(vocabulary):
    vocabulary['nodeKinds'].update(DECLARED_NODE_KINDS)
    vocabulary['edgeKinds'].update(DECLARED_EDGE_KINDS)
    entry = vocabulary['categories'].setdefault('selectionMembershipMode', empty_field())
    entry['kinds'].add('SelectionMembershipRule')
    entry['values'].add('AnyOf')
    entry['sources'].add('Declared converter branch: P10Ext.ContainsSsKey exact OR stripped SS_; '
                         'Core comparison: HistoryAndOwnerContract.cs')


def latest_run(explicit=None):
    if explicit:
        return RESULTS / explicit
    candidates = sorted(RESULTS.glob('*mechanism_conversion_audit_*'))
    usable = [run for run in candidates if list((run / 'raw').glob('*_first/protocol.ndjson'))]
    if not usable:
        raise SystemExit('no audit run carries per-decision protocol logs')
    return usable[-1]


def empty_field(**extra):
    field = dict(kinds=set(), sources=set(), values=set())
    field.update(extra)
    return field


def harvest_catalog(run, vocabulary):
    path = run / 'config/mechanisms/mechanism_fields.observed.json'
    if not path.is_file():
        raise SystemExit(f'missing observed registry: {path}')
    observed = json.loads(path.read_text(encoding='utf-8'))
    vocabulary['nodeKinds'].update(observed['nodeKinds'])
    vocabulary['edgeKinds'].update(observed['edgeKinds'])
    for name, spec in observed['categories'].items():
        entry = vocabulary['categories'].setdefault(name, empty_field())
        entry['kinds'].update(spec['kinds'])
        entry['sources'].update(spec.get('sources') or [])
        entry['values'].update(spec['values'])
    for name, spec in observed['numericFields'].items():
        entry = vocabulary['numericFields'].setdefault(name, empty_field())
        entry['kinds'].update(spec['kinds'])
        entry['sources'].update(spec.get('sources') or [])
        entry['unit'] = check_unit(name, entry.get('unit'), spec['unit'])
        entry['scale'] = check_scale(name, entry.get('scale'), spec['scale'])


def check_unit(name, previous, current):
    if previous is not None and previous != current:
        raise SystemExit(f'unit conflict for {name}: {previous} vs {current}')
    return current


def check_scale(name, previous, current):
    if previous is not None and previous != current:
        raise SystemExit(f'scale conflict for {name}: {previous} vs {current}')
    return current


def harvest_decisions(run, vocabulary):
    """Union every real decision and count, per field and kind, how often it was present in all nodes."""
    required_votes = Counter()               # (kind, section, name) -> decisions where it held on every such node
    kind_samples = Counter()                 # kind -> decisions containing at least one such node
    occupancy = []
    files = sorted((run / 'raw').glob('*_first/protocol.ndjson'))
    for protocol in files:
        for line in protocol.read_text(encoding='utf-8-sig').splitlines():
            message = json.loads(line)
            if message.get('type') != 'decision':
                continue
            graph = message['data']['mechanisms']
            conversion = graph['audit']['conversion']
            occupancy.append(conversion['occupancy'])
            present = Counter(node['kind'] for node in graph['nodes'])
            vocabulary['nodeKinds'].update(present)
            registry = conversion['registry']
            vocabulary['edgeKinds'].update(registry['edgeKinds'])
            for kind, count in present.items():
                kind_samples[kind] += 1
            for section, data_key, value_key in (('categories', 'categories', 'values'),
                                                ('numericFields', 'numericFields', None)):
                for name, spec in registry[data_key].items():
                    entry = vocabulary[section].setdefault(name, empty_field())
                    entry['kinds'].update(spec['kinds'])
                    entry['sources'].update(spec.get('sources') or [])
                    if value_key:
                        entry['values'].update(spec[value_key])
                    else:
                        entry['unit'] = check_unit(name, entry.get('unit'), spec['unit'])
                        entry['scale'] = check_scale(name, entry.get('scale'), spec['scale'])
                    if spec['required']:
                        # Only vote for kinds this decision actually contained; an absent kind
                        # is not evidence that the field is optional.
                        for kind in spec['kinds']:
                            if present.get(kind, 0) > 0:
                                required_votes[(kind, section, name)] += 1
    if not occupancy:
        raise SystemExit('no decisions found in the run protocol logs')
    return required_votes, kind_samples, occupancy


def field_source(sources, fallback):
    ordered = sorted(x for x in sources if x)
    if not ordered:
        return fallback
    text = '; '.join(ordered)
    if len(text) > 400:
        text = '; '.join(ordered[:3]) + f'; +{len(ordered) - 3} more'
    return text


def capacity_for(measured_max):
    target = max(MIN_CAPACITY, measured_max * HEADROOM)
    value = 1
    while value < target:
        value *= 2
    return value


def build(run):
    vocabulary = dict(nodeKinds=set(), edgeKinds=set(), categories={}, numericFields={})
    harvest_catalog(run, vocabulary)
    required_votes, kind_samples, occupancy = harvest_decisions(run, vocabulary)
    declare_converter_vocabulary(vocabulary)

    def is_required(section, name, kinds):
        if not kinds:
            return False
        return all(kind_samples[kind] > 0 and required_votes[(kind, section, name)] == kind_samples[kind]
                   for kind in kinds)

    categories = {}
    for name, entry in sorted(vocabulary['categories'].items()):
        kinds = sorted(entry['kinds'])
        categories[name] = dict(values=sorted(entry['values']), source=field_source(entry['sources'], 'converter'),
                                kinds=kinds, required=is_required('categories', name, kinds))
    numeric = {}
    for name, entry in sorted(vocabulary['numericFields'].items()):
        kinds = sorted(entry['kinds'])
        numeric[name] = dict(unit=entry.get('unit') or 'CoreRaw', scale=entry.get('scale') or 'signed_log',
                             source=field_source(entry['sources'], 'converter'),
                             kinds=kinds, required=is_required('numericFields', name, kinds))
    for name, spec in MANUAL_CATEGORIES.items():
        if name in categories:
            raise SystemExit(f'manual category {name} duplicates an observed field; drop the manual copy')
        categories[name] = dict(spec)
    for name, spec in MANUAL_NUMERIC.items():
        if name in numeric:
            raise SystemExit(f'manual numeric field {name} duplicates an observed field; drop the manual copy')
        numeric[name] = dict(spec)

    measured = {key: max(row[key] for row in occupancy if key in row) for key in ('nodes', 'edges', 'groups')}
    median = {key: sorted(row[key] for row in occupancy if key in row)[len(occupancy) // 2]
              for key in ('nodes', 'edges', 'groups')}
    capacities = {key: capacity_for(measured[key]) for key in ('nodes', 'edges', 'groups')}
    evidence = dict(
        kind='per-decision-measured',
        run=run.name,
        decisions=len(occupancy),
        measuredMax=measured, measuredMedian=median, capacities=capacities,
        headroom=HEADROOM,
        rule='capacity = smallest power of two >= 1.5 * max observed per-decision count',
        paddingRatioAtCap={key: round(median[key] / capacities[key], 4) for key in capacities},
        requiredRule='field frozen required for a kind iff present on every node of that kind in every '
                     'decision containing that kind',
        scope='six frozen stages under the first-decision policy; not a 12-Hero event-closure proof',
    )
    manifest = dict(
        capacities=capacities,
        nodeKinds=sorted(vocabulary['nodeKinds']),
        categories=categories,
        numericFields=numeric,
        edgeKinds=sorted(vocabulary['edgeKinds']),
        edgeFields={
            name: dict(unit='ordinal', scale='identity', source='MechanismGraphBuilder.AddEdge',
                       kinds=['*'], required=True)
            for name in ('hasOrdinal', 'ordinal')
        },
        groupFields={
            'rootInstanceCount': dict(unit='instances', scale='identity',
                                      source='MechanismGraphBuilder.Group',
                                      kinds=[str(index) for index in range(12)], required=True)
        },
        capacityEvidence=evidence,
        layers=LAYERS,
    )
    return manifest, evidence


def validate(manifest):
    """Mirror normalization_v3.validate_graph_schema so a bad freeze fails here, not at training time."""
    required = {'capacities', 'nodeKinds', 'categories', 'numericFields', 'edgeKinds', 'edgeFields', 'groupFields',
                'capacityEvidence', 'layers'}
    if set(manifest) != required:
        raise SystemExit(f'manifest keys mismatch: {sorted(set(manifest) ^ required)}')
    if set(manifest['capacities']) != {'nodes', 'edges', 'groups'}:
        raise SystemExit('capacities keys mismatch')
    if manifest['layers'] != LAYERS:
        raise SystemExit(f'layers must be {LAYERS}')
    for key in ('nodeKinds', 'edgeKinds'):
        values = manifest[key]
        if not values or len(set(values)) != len(values):
            raise SystemExit(f'duplicate/empty {key}')
    for spec_set in ('categories', 'numericFields', 'edgeFields', 'groupFields'):
        if not manifest[spec_set]:
            raise SystemExit(f'empty {spec_set}')
    for name, spec in manifest['numericFields'].items():
        if set(spec) != {'unit', 'scale', 'source', 'kinds', 'required'}:
            raise SystemExit(f'numericField {name} spec keys')
        if spec['scale'] not in ('identity', 'signed_log', 'per_mille'):
            raise SystemExit(f'numericField {name} scale')
        if not spec['kinds']:
            raise SystemExit(f'numericField {name} has no applicable kind')
    for name, spec in manifest['categories'].items():
        if set(spec) != {'values', 'source', 'kinds', 'required'}:
            raise SystemExit(f'category {name} spec keys')
        if len(set(spec['values'])) != len(spec['values']):
            raise SystemExit(f'category {name} duplicate values')


def satisfiable(manifest):
    """Prove the frozen manifest can actually be filled by one legal graph.

    A manifest can be schema-valid and still be unsatisfiable: a required list that no real
    node satisfies would make every decision fail at fill time, which looks like a conversion
    bug rather than a freeze mistake. Build the smallest graph that honours every required
    field for one node kind and push it through the real validator.
    """
    import numpy as np
    sys.path.insert(0, str(ROOT))
    from level_challenge.normalization_v3 import fill_graph

    kind = sorted(manifest['nodeKinds'])[0]

    def applies(spec):
        kinds = spec['kinds']
        return '*' in kinds or kind in kinds

    categories = {name: spec['values'][0] for name, spec in manifest['categories'].items()
                  if spec['required'] and applies(spec)}
    values = {name: 0.0 for name, spec in manifest['numericFields'].items()
              if spec['required'] and applies(spec)}
    group_values = {name: 0.0 for name in manifest['groupFields']}
    raw = dict(status='Complete', unsupported=[], edges=[],
               nodes=[dict(kind=kind, categories=categories, values=values)],
               groups=[dict(node=0, group=0, values=group_values)])
    N, M, Q = 4, 4, 4
    C, F, P, G = (len(manifest[key]) for key in ('categories', 'numericFields', 'edgeFields', 'groupFields'))
    out = {
        'node_kind': np.zeros((N,), np.int64), 'node_mask': np.zeros((N,), np.float32),
        'node_categories': np.zeros((N, C), np.int64), 'node_values': np.zeros((N, F), np.float32),
        'node_field_mask': np.zeros((N, C + F), np.float32),
        'edge_index': np.zeros((M, 2), np.int64), 'edge_kind': np.zeros((M,), np.int64),
        'edge_values': np.zeros((M, P), np.float32), 'edge_mask': np.zeros((M,), np.float32),
        'group_nodes': np.zeros((Q,), np.int64), 'group_ids': np.zeros((Q,), np.int64),
        'group_values': np.zeros((Q, G), np.float32), 'group_mask': np.zeros((Q,), np.float32),
    }
    fill_graph(out, raw, manifest)
    if out['node_mask'][0] != 1:
        raise SystemExit('satisfiability probe did not fill a node')
    return kind


def main(argv=None):
    parser = argparse.ArgumentParser()
    parser.add_argument('--run', help='audit run id under out/BattleLab/level_challenge/results/_local')
    parser.add_argument('--check', action='store_true', help='validate the on-disk manifest instead of writing it')
    parser.add_argument('--print-summary', action='store_true')
    args = parser.parse_args(argv)

    if args.check:
        manifest = json.loads(SCHEMA_PATH.read_text(encoding='utf-8'))
        validate(manifest)
        capacity = json.loads(CAPACITY_PATH.read_text(encoding='utf-8'))
        kind = satisfiable(manifest)
        required = sum(1 for spec in manifest['numericFields'].values() if spec['required']) + \
                   sum(1 for spec in manifest['categories'].values() if spec['required'])
        print(f'MANIFEST OK nodeKinds={len(manifest["nodeKinds"])} edgeKinds={len(manifest["edgeKinds"])} '
              f'categories={len(manifest["categories"])} numericFields={len(manifest["numericFields"])} '
              f'requiredFields={required} capacities={manifest["capacities"]} '
              f'decisions={capacity["decisions"]} satisfiableKind={kind}')
        return 0

    run = latest_run(args.run)
    manifest, evidence = build(run)
    validate(manifest)
    SCHEMA_PATH.write_text(json.dumps(manifest, indent=1, ensure_ascii=False) + '\n', encoding='utf-8')
    CAPACITY_PATH.write_text(json.dumps(evidence, indent=1, ensure_ascii=False) + '\n', encoding='utf-8')
    if args.print_summary:
        print(json.dumps(evidence, indent=1, ensure_ascii=False))
    print(f'FROZEN from {run.name}: nodeKinds={len(manifest["nodeKinds"])} edgeKinds={len(manifest["edgeKinds"])} '
          f'categories={len(manifest["categories"])} numericFields={len(manifest["numericFields"])} '
          f'capacities={manifest["capacities"]}')
    return 0


if __name__ == '__main__':
    sys.exit(main())
