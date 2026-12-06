import copy
import json
import numpy as np
import pytest
import torch
from gymnasium import spaces
from level_challenge.config import REPO, digest, write_json
from level_challenge.observation_gains import GainEncoder, METRICS, NETWORK, gain_values
from level_challenge.contracts import encoder_for
from level_challenge.policy import CandidatePolicy
from Audit.build_gain_reference import derive, DEFINITION
from test_database_input import fixture
from test_v3 import tensor


def test_paired_denominators_and_dot_excluded_from_total():
    def case(total,dot):return dict(valid=True,metrics={s:dict(totalDps=total,dot=dot) for s in ('self','team')})
    cases=dict(root=case(100,10),before=case(200,20),after=case(250,25))
    r=dict(ownerKind='hero',pairedN=1,pairs=[dict(before='before',after='after',baseline='root')])
    out=derive(r,cases,{'dot':{'include':False}})
    m=out['gainRatios']['self']['totalDps']
    assert m['absolute']==.45 and m['relative']==.225
    cases['root']['metrics']['self']['totalDps']=0
    assert derive(r,cases,{})['gainRatios']['self']['totalDps']['absolute'] is None


def test_ratio_validity_and_relevance():
    r=dict(pairedN=30,metricRelevance={'dot':dict(include=True,reason='DOT mechanism')},
           gainRatios={'self':{'dot':dict(absolute=0.,relative=-.2,absoluteN=30,relativeN=30)}})
    assert gain_values(r,'self','dot')==[0.]*4
    r['metricRelevance']['dot']['include']=False
    assert gain_values(r,'self','dot')==[0.]*4
    r['metricRelevance']['dot']['include']=True
    r['gainRatios']['self']['dot']['absoluteN']=29
    with pytest.raises(ValueError,match='coverage'):gain_values(r,'self','dot')


@pytest.mark.parametrize('absolute,relative',[(-.1,.2),(.2,-.1),(-.1,-.2),(None,-.2)])
def test_all_negative_metrics_are_masked_even_without_precomputed_masks(absolute,relative):
    r=dict(pairedN=30,metricRelevance={'magic':dict(include=True,reason='confirmed')},
           gainRatios={'team':{'magic':dict(absolute=absolute,relative=relative,absoluteN=30,relativeN=30)}})
    assert gain_values(r,'team','magic')==[0.]*4


def test_all_exported_negative_channels_have_reason_and_zero_encoding():
    library=json.loads((REPO/'Analysis/Data/Latest/derived/skill_gain_reference_v4_draft.json').read_text(encoding='utf-8'))
    count=0
    for r in library['records']:
        for scope in ('self','team'):
            for metric,m in r['gainRatios'][scope].items():
                if any(m.get(f) is not None and m[f]<0 for f in ('absolute','relative')):
                    count+=1
                    assert r['inputMasks'][scope][metric]['include'] is False
                    assert '全局规则' in r['inputMasks'][scope][metric]['reason']
                    assert gain_values(r,scope,metric)==[0.]*4
    assert count>0


def test_nominal_support_ignores_actual_hp_and_armor_changes():
    def case(heal,armor,actual):
        return dict(valid=True,metrics={s:dict(totalDps=100,nominalHeal=heal,nominalArmor=armor,
            effectiveHeal=actual,armorGiven=actual) for s in ('self','team')})
    cases=dict(root=case(10,20,0),before=case(10,20,0),after=case(40,60,0))
    r=dict(ownerKind='hero',pairedN=1,pairs=[dict(before='before',after='after',baseline='root')])
    result=derive(r,cases,{})['gainRatios']['self']
    assert result['nominalHeal']['relative']==.3
    assert result['nominalArmor']['relative']==.4
    cases['after']['metrics']['self']['effectiveHeal']=999
    cases['after']['metrics']['self']['armorGiven']=999
    assert derive(r,cases,{})['gainRatios']['self']==result


def test_pairwise_mean_and_missing_root_are_not_ratio_of_means():
    def case(v):return dict(valid=True,metrics={s:dict(totalDps=v,dot=0) for s in ('self','team')})
    cases=dict(r1=case(100),b1=case(200),a1=case(250),r2=case(200),b2=case(400),a2=case(450))
    r=dict(ownerKind='hero',pairedN=2,pairs=[dict(baseline='r1',before='b1',after='a1'),dict(baseline='r2',before='b2',after='a2')])
    m=derive(r,cases,{})['gainRatios']['self']['totalDps']
    assert m['absolute']==.375 and m['relative']==.1875
    cases['r2']['valid']=False
    m=derive(r,cases,{})['gainRatios']['self']['totalDps']
    assert m['absolute'] is None and m['absoluteN']==1
    assert m['relative']==.1875


def test_user_reviewed_channels_and_support_gates():
    library=json.loads((REPO/'Analysis/Data/Latest/derived/skill_gain_reference_v4_draft.json').read_text(encoding='utf-8'))
    records={r['card']:r for r in library['records']}
    requested={
        'SEL4_blue_pasv_II_r1':('team',['totalDps','magic','ultimate']),
        'SEL4_black_atk_r2b':('self',['physical','dot']),
        'SEL4_cat_fin_r2a':('self',['totalDps','magic','ultimate']),
        'CSL_Pass_Quantum_Plus2':('team',['totalDps','physical','magic','attack','ultimate','passive'])}
    for card,(scope,metrics) in requested.items():
        for metric in metrics:
            v=gain_values(records[card],scope,metric)
            assert v[2:]==[1.,1.] and v[0]>0 and v[1]>0,(card,metric,v)
    base,_,_=fixture()
    for card,metric in [('SEL4_idol_pasv_I_r2b','nominalHeal'),('SEL4_cannon_fin_plus','nominalArmor')]:
        r=copy.deepcopy(records[card])
        assert r['metricRelevance'][metric]['include'] is True
        assert any(gain_values(r,s,metric)[3]==1 for s in ('self','team'))
        r.update(referenceEligible=True,status='verified')
        isolated=dict(version=library['version'],published=True,defaultProfiles=library['defaultProfiles'],records=[r],supportValuation=library['supportValuation'])
        isolated['fingerprint']=digest(isolated)
        with pytest.raises(ValueError,match='Incomplete'):GainEncoder(base,isolated,'benchmark')
    assert gain_values(records['SEL4_idol_pasv_I_r2b'],'self','nominalHeal')[2]==0


def test_scope_and_manual_channel_masks():
    library=json.loads((REPO/'Analysis/Data/Latest/derived/skill_gain_reference_v4_draft.json').read_text(encoding='utf-8'))
    records={r['card']:r for r in library['records']}
    green=records['SEL4_green_atk_r2b']
    assert green['inputPolicy']['selectedScope']=='self'
    assert all(gain_values(green,'team',m)==[0.]*4 for m in METRICS)
    assert gain_values(green,'self','attack')[2:]==[1.,1.]
    bear=records['SEL4_bear_fin_r1']
    for m in METRICS:
        assert gain_values(bear,'team',m)==[0.]*4
        assert bool(any(gain_values(bear,'self',m))) == (m in ('totalDps','physical','ultimate'))
    assert bear['gainRatios']['self']['passive']['relative']>.1*bear['gainRatios']['self']['totalDps']['relative']
    nurse=records['SEL4_nurse_pasv_I_r1']
    for scope in ('self','team'):
        for m in ('totalDps','magic','physical','attack'):
            assert gain_values(nurse,scope,m)==[0.]*4
    assert gain_values(nurse,'team','ultimate')[3]==1
    idol=records['SEL4_idol_pasv_II_r2a']['gainRatios']['self']['totalDps']
    assert idol['absolute'] is None and idol['absoluteN']==2 and idol['relativeN']==4


def test_team_scope_equal_boundary_and_ten_percent_boundary():
    from Audit.skill_input_policy import apply_policy
    r=dict(card='example',ownerKind='hero',pairedN=30,metricRelevance={m:dict(include=True,reason='test') for m in METRICS},
           gainRatios={s:{m:dict(absolute=v,relative=v,absoluteN=30,relativeN=30) for m,v in zip(METRICS,[1,.5,0,.1,.3,.2,0,0,0])} for s in ('self','team')})
    result=apply_policy(r,'全队物理增伤','[TRI]{1#31#1#1#1}')
    assert result['inputPolicy']['selectedScope']=='team'
    assert all(gain_values(result,'self',m)==[0.]*4 for m in METRICS)
    assert gain_values(result,'team','attack')==[0.]*4  # exactly 10%, unmentioned
    assert gain_values(result,'team','ultimate')[3]==1  # 30%, not suppressed


def test_team_trigger_self_beneficiary_ignores_ancestor_team_description():
    from Audit.skill_input_policy import apply_policy
    library=json.loads((REPO/'Analysis/Data/Latest/derived/skill_gain_reference_v4_draft.json').read_text(encoding='utf-8'))
    r=copy.deepcopy(next(r for r in library['records'] if r['card']=='SEL4_black_pasv_II_r2b'))
    result=apply_policy(r,'友方全体的攻击速度提高','[TRI]{4#31#1#1#1}',
                        '友方单位每次造成伤害，{name}的物理增伤再提高 5%。')
    assert result['inputPolicy']['selectedScope']=='self'
    assert result['inputPolicy']['teamTrigger'] is True
    assert all(gain_values(result,'team',m)==[0.]*4 for m in METRICS)
    assert gain_values(result,'self','physical')[3]==1
    result=apply_policy(r,'全队物理增伤','[TRI]{4#31#1#1#1}','友方单位造成伤害后，全队物理增伤提高。')
    assert result['inputPolicy']['teamBenefitText'] is True
    assert result['inputPolicy']['selectedScope']!='self'


def test_second_review_sample_and_manual_priority():
    from Report.report_skill_input_review import sample
    root=REPO/'Analysis/Data/Latest'
    source=json.loads((root/'checks/manual_review_round2/selection_source.json').read_text(encoding='utf-8'))
    pointer=json.loads((root/'database_manifest.json').read_text())
    # The pointer now names the published reference; raw measurement tables live in
    # the measured snapshot it was certified from.
    release=(root/pointer['manifest']).parent
    if pointer.get('measuredSnapshot') and not (release/'hero_cards.json').is_file():
        release=(root/pointer['measuredSnapshot']).parent
    selected=sample(release,source['seed'],source['extraCampSeed'],source['excluded'])
    assert len(selected)==20
    assert len({c['unitRef'] for c in selected[:10]})==10
    assert not ({c['key'] for c in selected}&set(source['excluded']))
    assert [c['key'] for c in selected]==[i['card']['key'] for i in source['items']]
    library=json.loads((root/'derived/skill_gain_reference_v4_draft.json').read_text(encoding='utf-8'))
    records={r['card']:r for r in library['records']}
    assert records['SEL4_baseball_atk_r2a']['metricRelevance']['dot']['include'] is False
    assert records['SEL4_black_atk_r2b']['metricRelevance']['dot']['source']=='user_review'
    assert records['SEL4_black_pasv_II_r2b']['metricRelevance']['dot']['include'] is True
    assert records['CSL_Crit_ChargeHeal']['metricRelevance']['nominalHeal']['include'] is True


def test_real_twenty_v8_cases_and_policy(tmp_path):
    path=REPO/'Analysis/Data/Latest/derived/skill_gain_reference_v4_draft.json'
    library=json.loads(path.read_text(encoding='utf-8'))
    base,_,_=fixture()
    with pytest.raises(ValueError,match='Unpublished'): GainEncoder(base,library,'benchmark')
    prior=json.loads((REPO/'Analysis/Data/Latest/checks/skill_input_20_cases.json').read_text(encoding='utf-8'))
    keys={r['card'] for r in prior['rows']}
    library['records']=[r for r in library['records'] if r['card'] in keys]
    assert len(library['records'])==20
    # Certification is assumed only for this isolated test; source file remains draft.
    library['published']=True
    for r in library['records']:r.update(referenceEligible=True,status='verified')
    library['fingerprint']=digest({k:v for k,v in library.items() if k!='fingerprint'})
    libpath=tmp_path/'test_only_library.json';write_json(libpath,library)
    encoder,_,contract=encoder_for(dict(obsVersion=base.schema['version'],representation=base.representation,
        skillDamageInput=dict(enabled=True,mode='benchmark',reference=str(libpath))),base.schema)
    assert contract['networkVersion']=='minimal_events_extra_candidate_v11'
    policy=CandidatePolicy(encoder.space,spaces.Discrete(3),lambda _:3e-4,network_version=NETWORK,representation=encoder.representation)
    rows=[]
    for r in library['records']:
        _,data,_=fixture()
        data['selectedSkills']=r['prerequisites']
        data['candidates'][0]['rawCardKey']=r['card']
        if r['ownerKind']=='hero':
            data['team'][0]['unitId']=r['subject']['unitId']
            data['candidates'][0]['target']=r['subject']['unitId']
        original=copy.deepcopy(data)
        obs=encoder.encode(data)
        assert obs['skill_reference'].shape==(3,82)
        assert obs['skill_reference'][0,:72].reshape(18,4)[:,2:].any()
        assert not obs['effects'][0].any()
        changed=copy.deepcopy(data)
        changed['semantic']['candidates'][0]['effects'][0]['value']*=100
        altered=encoder.encode(changed)
        for k in obs:np.testing.assert_array_equal(obs[k],altered[k])
        with torch.no_grad():
            for a,b in zip(policy.network(tensor(obs)),policy.network(tensor(altered))):
                assert torch.isfinite(a).all()
                torch.testing.assert_close(a,b,rtol=0,atol=0)
        assert data==original
        changed['candidates'][0]['rawCardKey']='missing'
        fallback=encoder.encode(changed)
        assert not fallback['skill_reference'][0].any()
        np.testing.assert_array_equal(fallback['effects'],base.encode(changed)['effects'])
        strict=GainEncoder(base,library,'strict').encode(data)
        assert not strict['skill_reference'].any()
        rows.append(dict(card=r['card'],owner=r['ownerKind'],passed=True,vector=obs['skill_reference'][0].tolist()))
        if r['card']=='SEL4_baseball_atk_r2a':
            for scope_offset in (0,36):
                assert not obs['skill_reference'][0,scope_offset+24:scope_offset+28].any()
    saved=tmp_path/'policy.pt';policy.save(saved)
    restored=CandidatePolicy.load(saved)
    for k,v in policy.state_dict().items():torch.testing.assert_close(v,restored.state_dict()[k],rtol=0,atol=0)
    with pytest.raises(ValueError,match='width'):
        CandidatePolicy(encoder.space,spaces.Discrete(3),lambda _:3e-4,network_version='minimal_events_database_candidate_v7',representation=encoder.representation)
    write_json(REPO/'Analysis/Data/Latest/checks/skill_input_v8_20_cases.json',dict(
        testOnly=True,constructedCandidateObservations=True,sourcePublished=False,passed=20,rows=rows))
