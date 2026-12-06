"""Validate registered mechanism graphs, rejecting unregistered fields and overflow."""
import math
import numpy as np

def validate_graph_schema(g):
    required={'capacities','nodeKinds','categories','numericFields','edgeKinds','edgeFields','groupFields','capacityEvidence','layers'}
    if set(g)!=required: raise ValueError('Graph schema fields mismatch')
    if set(g['capacities']) != {'nodes','edges','groups'} or any(type(x)!=int or x<1 for x in g['capacities'].values()):
        raise ValueError('Positive graph capacities required')
    if not g['capacityEvidence'] or g['layers'] != 3: raise ValueError('Graph evidence/architecture required')
    for key in ('nodeKinds','edgeKinds'):
        values=g[key]
        if not values or len(set(values))!=len(values) or any(not isinstance(x,str) or not x for x in values):
            raise ValueError('Invalid graph type registry')
    for key in ('numericFields','edgeFields','groupFields'):
        for name,spec in g[key].items():
            if set(spec)!={'unit','scale','source','kinds','required'} or spec['scale'] not in ('identity','signed_log','per_mille') or not spec['source'] or not spec['unit'] or type(spec['required'])!=bool:
                raise ValueError('Numeric field needs unit, source, kinds and scaling')
            if not spec['kinds']: raise ValueError('Numeric applicability required')
    for name,spec in g['categories'].items():
        if set(spec)!={'values','source','kinds','required'} or not spec['values'] or len(set(spec['values']))!=len(spec['values']) or not spec['source'] or not spec['kinds'] or type(spec['required'])!=bool:
            raise ValueError('Category registry invalid')
    if not g['numericFields'] or not g['edgeFields'] or not g['groupFields']:
        raise ValueError('Explicit numeric/edge/group fields required')
    if 'rootInstanceCount' in g['groupFields']:
        spec=g['groupFields']['rootInstanceCount']
        if spec['scale']!='identity' or not spec['required'] or set(spec['kinds']) not in ({'*'},set(map(str,range(12)))):
            raise ValueError('rootInstanceCount requires identity scale and all groups')

def number(v):
    if isinstance(v,bool) or not isinstance(v,(int,float)) or not math.isfinite(v): raise ValueError('Invalid graph number')
    return float(v)

def vector(values, registry, kind):
    if set(values)-set(registry): raise ValueError('Unregistered mechanism numeric field')
    row=[];mask=[]
    for name,spec in sorted(registry.items()):
        applies=kind in spec['kinds'] or '*' in spec['kinds']
        if name in values and not applies: raise ValueError('Inapplicable mechanism field')
        if applies and spec['required'] and name not in values: raise ValueError('Missing required mechanism field')
        present=name in values
        v=number(values[name]) if present else 0.
        if spec['scale']=='signed_log': v=math.copysign(math.log1p(abs(v)),v)/20
        elif spec['scale']=='per_mille': v/=1000.
        row.append(v);mask.append(float(present))
    return row,mask

def fill_graph(out, raw, registry):
    if raw.get('status')!='Complete' or raw.get('unsupported'):
        raise ValueError(f"Incomplete mechanism graph: {raw.get('unsupported',[])}")
    if set(raw)-{'status','unsupported','nodes','edges','groups','audit'}: raise ValueError('Unknown graph envelope')
    nodes,edges,groups=raw['nodes'],raw['edges'],raw['groups']
    for key,items in [('nodes',nodes),('edges',edges),('groups',groups)]:
        if len(items)>registry['capacities'][key]: raise ValueError('Graph capacity exceeded: '+key)
    for i,node in enumerate(nodes):
        if set(node)!={'kind','categories','values'} or node['kind'] not in registry['nodeKinds']:
            raise ValueError('Unregistered mechanism node')
        out['node_kind'][i]=registry['nodeKinds'].index(node['kind'])+1
        out['node_mask'][i]=1
        cats=node['categories']
        if set(cats)-set(registry['categories']): raise ValueError('Unregistered mechanism category')
        flags=[]
        for j,(field,spec) in enumerate(sorted(registry['categories'].items())):
            applies=node['kind'] in spec['kinds'] or '*' in spec['kinds']
            if field in cats:
                if not applies or cats[field] not in spec['values']: raise ValueError('Invalid mechanism category')
                out['node_categories'][i,j]=spec['values'].index(cats[field])+1
            elif applies and spec['required']: raise ValueError('Missing required mechanism category')
            flags.append(float(field in cats))
        vals,numeric_flags=vector(node['values'],registry['numericFields'],node['kind'])
        out['node_values'][i]=vals
        out['node_field_mask'][i]=flags+numeric_flags
    def index(value):
        if type(value)!=int or not 0<=value<len(nodes): raise ValueError('Graph reference targets missing node')
        return value
    for i,edge in enumerate(edges):
        if set(edge)!={'source','target','kind','values'} or edge['kind'] not in registry['edgeKinds']:
            raise ValueError('Unknown mechanism relation')
        out['edge_index'][i]=[index(edge['source']),index(edge['target'])]
        out['edge_kind'][i]=registry['edgeKinds'].index(edge['kind'])+1
        vals,flags=vector(edge['values'],registry['edgeFields'],edge['kind'])
        # Edge/group metadata are required, so padding mask alone distinguishes absence.
        if not all(flags): raise ValueError('Missing edge metadata')
        out['edge_values'][i]=vals;out['edge_mask'][i]=1
    memberships=set()
    for i,group in enumerate(groups):
        if set(group)!={'node','group','values'} or type(group['group'])!=int or not 0<=group['group']<12:
            raise ValueError('Invalid mechanism group')
        out['group_nodes'][i]=index(group['node']);out['group_ids'][i]=group['group']
        membership=(group['node'],group['group'])
        if membership in memberships: raise ValueError('Duplicate mechanism group membership')
        memberships.add(membership)
        if 'rootInstanceCount' in registry['groupFields']:
            roots=number(group['values'].get('rootInstanceCount'))
            if roots<0 or not roots.is_integer(): raise ValueError('Invalid rootInstanceCount')
        vals,flags=vector(group['values'],registry['groupFields'],str(group['group']))
        if not all(flags): raise ValueError('Missing group metadata')
        out['group_values'][i]=vals;out['group_mask'][i]=1
    if any(not np.isfinite(v).all() for v in out.values()): raise ValueError('Nonfinite graph float32')
