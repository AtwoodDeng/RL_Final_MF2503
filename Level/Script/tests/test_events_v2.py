"""Constructed contract tests. These are not evidence of real Core settlement or game learning."""
import copy
import json
import numpy as np
import pytest
import torch
from level_challenge import normalization as n
from level_challenge.schema import create_schema, validate_schema
from level_challenge.observation_v2 import StructuredEncoder
from level_challenge.contracts import encoder_for, verify_event_gate

def effect(kind="PropertyModify", **overrides):
    return dict(kind=kind, slot="Main", timing="Immediate", condition="Always", scope="Roster",
                property="Attack", reference="", status="Valid", targets=[0], operation=1,
                level=1, value=100, duration=0, detailsVisible=True, parameters={}, **overrides)

def decision(phase="StatChoice"):
    action = {"StatChoice":"ChooseCard", "ComboDirection":"ChooseDirection", "ComboCard":"ChooseCard",
              "AdventureChoice":"ChooseAdventure", "ScoutDecision":"ContinueScout"}[phase]
    category = "Scout" if phase == "ScoutDecision" else "Adventure" if phase == "AdventureChoice" else "HeroProperty"
    cards = [dict(actionKind=action,category=category,targetKind="None",directionType=0,targetType=0,
                  rarity=None if category in ("Scout", "Adventure") else 1,targets=[0],effects=[effect()]) for _ in range(2)]
    if phase == "ScoutDecision": cards[0].update(actionKind="StopScout",effects=[])
    return dict(schemaVersion=2,progress=dict(waveIndex=3,totalWaves=10,phase=phase),
                resources=dict(status="Valid",**{k:1 for k in n.RESOURCES}),
                team=[dict(slot=0,unitId="101",status="Valid",alive=True,level=1,star=0,hp=80,hpMax=100,
                           posRow="Front",posIndex=1,properties={p:100 if p=="HpMax" else 1 for p in n.PROPERTIES},
                           installedSkills=["attack","SS_AutoGen_ignored"])],
                candidates=[dict(candidateIndex=i,selectable=True,key=f"key{i}") for i in range(2)],mask=[True,True],
                semantic=dict(version=n.VERSION,visibilityVersion=n.VISIBILITY,eventPhase=phase,roundIndex=0,roundLimit=3,
                              directionType=0,targetType=0,targetKind="None",directionRarity=None,
                              riskProbability=.2 if phase=="ScoutDecision" else None,totalWaveVisible=True,
                              candidates=cards,banked=[],persistent=[],unsupported=[]))

def schema():
    return create_schema(["101"],["attack"],[],dict(candidates=3,effects=4,persistent=3,banked=6),
                         {k:"constructed unit fixture only; not production capacity evidence" for k in ("Stat","Combo","Adventure","Scout")},
                         ["Camp:11","Job:1"])

@pytest.mark.parametrize("representation",["A","B1"])
@pytest.mark.parametrize("phase",n.PHASES)
def test_four_event_union_fixed_shape(phase, representation):
    encoder=StructuredEncoder(schema(), representation)
    assert encoder.space.contains(encoder.encode(decision(phase)))
    assert encoder.describe()["shapes"] == StructuredEncoder(schema(),representation).describe()["shapes"]

@pytest.mark.parametrize("total,visible,ratio,valid",[(10,True,.3,True),(2,True,1.5,True),(0,True,0,False),
                                                    (-1,True,0,False),(None,True,0,False),(10,False,0,False)])
def test_wave_process_no_offset_clipping_or_log(total,visible,ratio,valid):
    d=decision(); d["progress"]["totalWaves"]=total; d["semantic"]["totalWaveVisible"]=visible
    c=n.normalize(d)["context"]
    assert c["waveIndex"]==3 and c["waveProcess"]==ratio and c["waveProcessValid"]==valid

@pytest.mark.parametrize("representation",["A","B1"])
def test_audit_keys_equipment_and_hidden_outcomes_never_enter(representation):
    d=decision("ScoutDecision"); changed=copy.deepcopy(d)
    changed.update(seed=99,episodeId="other",successQueue=[False],SkillReward=None)
    changed["semantic"]["successQueue"]=[True,True]
    changed["team"][0].update(equipmentId="different",equipmentLevel=99,entityId=999)
    changed["team"][0]["properties"].update(NoneProperty=999,TeamLucky=200)
    for c in changed["candidates"]: c["key"]="secret_seed_key"
    e=StructuredEncoder(schema(),representation)
    a,b=e.encode(d),e.encode(changed)
    for k in a: np.testing.assert_array_equal(a[k],b[k])
    assert "HpMax" not in n.UNIT_PROPERTIES and not set(n.UNIT_PROPERTIES)&n.TEAM_PROPERTIES

@pytest.mark.parametrize("risk",["PropertyModify","Damage"])
@pytest.mark.parametrize("branch",["stop","success_nonfinal","success_final","failure"])
def test_scout_public_predecision_matrix(branch,risk):
    # Labels deliberately do not drive the observation. Core execution is tested separately.
    d=decision("ScoutDecision")
    d["semantic"].update(roundIndex=2 if branch=="success_final" else 1,roundLimit=3)
    d["semantic"]["banked"]=[effect()]
    risk_effect=effect(risk); risk_effect.update(slot="Risk",condition="Failure")
    if risk=="Damage": risk_effect.update(property="None",operation=None,
                                         parameters=dict(damageBasis=5,damageCount=1,damageType=3,damageTags=0))
    d["semantic"]["candidates"][1]["effects"].append(risk_effect)
    opposite=copy.deepcopy(d); d["hiddenResult"]=branch; opposite["hiddenResult"]="opposite"
    for r in ("A","B1"):
        e=StructuredEncoder(schema(),r)
        for k in e.encode(d): np.testing.assert_array_equal(e.encode(d)[k],e.encode(opposite)[k])

@pytest.mark.parametrize("representation",["A","B1"])
def test_targets_and_banked_effects_are_not_merged(representation):
    d=decision("ComboCard"); changed=copy.deepcopy(d)
    changed["semantic"]["candidates"][0]["effects"][0]["targets"]=[0,1]
    e=StructuredEncoder(schema(),representation)
    assert not np.array_equal(e.encode(d)["effects"],e.encode(changed)["effects"])
    changed["semantic"]["banked"]=[effect()]
    assert not np.array_equal(e.encode(d)["banked"],e.encode(changed)["banked"])

def test_fail_closed_and_capacity():
    e=StructuredEncoder(schema())
    d=decision(); d["semantic"]["candidates"][0]["effects"][0]["status"]="Unsupported"
    with pytest.raises(ValueError,match="Unsupported required"): e.encode(d)
    d=decision(); d["semantic"]["banked"]=[effect() for _ in range(7)]
    with pytest.raises(ValueError,match="capacity"): e.encode(d)
    d=decision(); d["team"][0]["properties"]["HpMax"]=50
    with pytest.raises(ValueError,match="HpMax"): e.encode(d)
    d=decision(); d["semantic"]["candidates"][0]["targetKind"]="Job"; d["semantic"]["candidates"][0]["targetType"]=999
    with pytest.raises(ValueError,match="category"): e.encode(d)
    d=decision(); d["team"][0]["installedSkills"].append("unknown")
    with pytest.raises(ValueError,match="skills"): e.encode(d)

def test_schema_and_representation_compatibility(tmp_path):
    s=schema(); bad=copy.deepcopy(s); bad["capacities"]["effects"]+=1
    with pytest.raises(ValueError,match="fingerprint"): validate_schema(bad)
    _,_,a=encoder_for(dict(obsVersion=n.VERSION,representation="A"),s)
    _,_,b=encoder_for(dict(obsVersion=n.VERSION,representation="B1"),s)
    assert a["representationFingerprint"]!=b["representationFingerprint"]
    path=tmp_path/"gate.json"; path.write_text("{}")
    with pytest.raises(ValueError,match="verification"): verify_event_gate(path,a,"runtime","snapshot")

@pytest.mark.parametrize("representation",["A","B1"])
def test_static_skill_tokens_history_and_public_ticket_rewards(representation):
    s=create_schema(["101"],["attack"],["skill-effect:a","skill-effect:b"],
                    schema()["capacities"],schema()["capacityEvidence"],selections=["chosen"])
    enc=StructuredEncoder(s,representation);d=decision()
    template=effect("SkillTemplate");template.update(property="None",operation=None,reference="skill-effect:a",parameters={"templateType":1})
    d["semantic"]["candidates"][0]["effects"]=[template]
    first=enc.encode(d)
    d["semantic"]["candidates"][0]["effects"][0]["reference"]="skill-effect:b"
    assert not np.array_equal(first['effects'],enc.encode(d)['effects'])
    d['semantic'].update(selected=['chosen'],teamSkills=['attack','attack'])
    assert not np.array_equal(first['history'],enc.encode(d)['history'])
    ticket=effect('TicketGain');ticket.update(property='None',operation=None,scope='TeamResource',value=10)
    d['semantic']['candidates'][0]['effects'].append(ticket)
    assert enc.space.contains(enc.encode(d))
    d['semantic']['candidates'][0]['effects'][0]['reference']='skill-effect:unknown'
    with pytest.raises(ValueError,match='Unknown effect reference'):enc.encode(d)

@pytest.mark.parametrize("representation",["A","B1"])
def test_network_permutation_mask_and_save_load(representation,tmp_path):
    from level_challenge.networks_v2 import StructuredNetwork
    from level_challenge.policy import CandidatePolicy
    e=StructuredEncoder(schema(),representation)
    values=e.encode(decision()); values["mask"][:]=[0,1,0]
    obs={k:torch.as_tensor(v[None]) for k,v in values.items()}
    net=StructuredNetwork(e.space.spaces)
    logits,value=net(obs)
    perm=[1,0,2]; shuffled=dict(obs)
    for k in ("candidates","effects","effect_property","effect_operation","mask"):
        if k in shuffled: shuffled[k]=obs[k][:,perm]
    other_logits,other_value=net(shuffled)
    torch.testing.assert_close(other_logits,logits[:,perm]); torch.testing.assert_close(value,other_value)
    import gymnasium as gym
    policy=CandidatePolicy(e.space,gym.spaces.Discrete(3),lambda _:3e-4)
    distribution=policy.get_distribution(obs,action_masks=values["mask"][None].astype(bool))
    assert distribution.distribution.probs[0,1]==1
    path=tmp_path/"policy.pt"; policy.save(path); loaded=CandidatePolicy.load(path)
    for old,new in zip(policy.network(obs),loaded.network(obs)): torch.testing.assert_close(old,new)

@pytest.mark.parametrize("representation",["A","B1"])
def test_v2_ppo_update_in_constructed_environment(representation,tmp_path):
    import gymnasium as gym
    from sb3_contrib import MaskablePPO
    from level_challenge.policy import CandidatePolicy
    class FixtureEnv(gym.Env):
        def __init__(self):
            self.encoder=StructuredEncoder(schema(),representation)
            self.observation_space=self.encoder.space
            self.action_space=gym.spaces.Discrete(3)
        def action_masks(self): return np.array([True,True,False])
        def reset(self,*,seed=None,options=None):
            super().reset(seed=seed)
            self.obs=self.encoder.encode(decision("ScoutDecision"))
            return self.obs,{}
        def step(self,action):
            assert action in (0,1)
            return self.obs,float(action==1),True,False,{}
    env=FixtureEnv()
    model=MaskablePPO(CandidatePolicy,env,n_steps=4,batch_size=4,n_epochs=1,device="cpu",seed=7)
    before=[p.detach().clone() for p in model.policy.network.parameters()]
    model.learn(8)
    assert any(not torch.equal(x,y) for x,y in zip(before,model.policy.network.parameters()))
    path=tmp_path/"ppo.zip";model.save(path);loaded=MaskablePPO.load(path)
    obs,_=env.reset(); tensor,_=model.policy.obs_to_tensor(obs)
    for x,y in zip(model.policy.network(tensor),loaded.policy.network(tensor)): torch.testing.assert_close(x,y)

def test_signal_review_rejects_reused_seeds(tmp_path):
    from level_challenge.signal_confirmation import confirm_signal
    raw=dict(obsVersion=n.VERSION,runtimeHash="r",harnessSha256="h",snapshotManifestHash="s",schemaFingerprint="f",seeds=[1])
    path=tmp_path/"audit.json";path.write_text(json.dumps(raw))
    with pytest.raises(ValueError,match="disjoint"):
        confirm_signal(dict(screeningAudit=path,confirmationAudit=path))

def test_independent_signal_confirmation_with_equal_aggregate_rates(tmp_path):
    from level_challenge.signal_confirmation import confirm_signal
    from level_challenge.contracts import EVENT_CHECKS
    common=dict(obsVersion=n.VERSION,runtimeHash="r",harnessSha256="h",snapshotManifestHash="s",schemaFingerprint="f")
    case=dict(configIdentity="c",completedPairedSeeds=10,attempts=20,invalidAttempts=0,minChoiceDecisions=1,
              pairedDisagreements=2,winRateDelta=0)
    first=tmp_path/"first.json"; second=tmp_path/"second.json"; gate=tmp_path/"events.json"
    first.write_text(json.dumps(dict(common,seeds=list(range(10)),cases=[case],schemaErrors=[])))
    second.write_text(json.dumps(dict(common,seeds=list(range(10,20)),cases=[case],schemaErrors=[])))
    gate.write_text(json.dumps(dict(common,visibilityVersion=n.VISIBILITY,effectSchemaVersion=n.EFFECT_VERSION,
                                   checks={k:dict(status="PASS",evidence="constructed fixture") for k in EVENT_CHECKS})))
    spec=dict(screeningAudit=str(first),confirmationAudit=str(second),eventVerification=str(gate))
    assert confirm_signal(spec)["cases"][0]["eligible"]
    case["invalidAttempts"]=2
    second.write_text(json.dumps(dict(common,seeds=list(range(10,20)),cases=[case],schemaErrors=[])))
    assert not confirm_signal(spec)["cases"][0]["eligible"]
