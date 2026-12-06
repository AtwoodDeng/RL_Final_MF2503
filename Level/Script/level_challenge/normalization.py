"""Public-state projection for all four event families. No equipment, IDs or RNG features."""
import math

VERSION = "level_structured_v2"
VISIBILITY = "public_events_v2"
EFFECT_VERSION = "typed_effects_v2"
PHASES = ["StatChoice", "ComboDirection", "ComboCard", "AdventureChoice", "ScoutDecision"]
ACTIONS = ["ChooseCard", "ChooseDirection", "ChooseAdventure", "ContinueScout", "StopScout"]
CATEGORIES = ["CampSkill", "JobSkill", "HeroSkill", "HeroProperty", "TeamProperty", "UpgradeBranch", "Adventure", "Scout", "Unknown"]
KINDS = ["None", "PropertyModify", "SkillGrant", "Damage", "DeferredBuff", "EnemyAdd", "FightInsert", "SkillOffer", "ItemDrop", "Hidden", "SkillTemplate", "TicketGain"]
SLOTS = ["Main", "Secondary", "Positive", "Negative", "Reward", "Risk"]
TIMINGS = ["Immediate", "Settlement", "NextFight", "FutureFights"]
CONDITIONS = ["Always", "Success", "Failure"]
SCOPES = ["Roster", "TeamResource", "Enemy", "0", "1", "2", "3"]
TARGETS = ["None", "Hero", "Camp", "Job"]
DIRECTIONS = [0, 11, 12, 21, 22, 31, 32]
PARAMETERS = ["damageBasis", "damageCount", "damageType", "damageTags", "position", "obtainType", "obtainCategory", "count", "skillFilter", "templateType", "rarity", "grantCount"]
CATEGORY_PARAMETERS = {"damageBasis":list(range(11))+[12,13,101,102,103,104,105,111,112,113],
                       "damageType":[1,2,3],"obtainType":[0,1,2,3],"obtainCategory":[-1,0,1,2,3,4],"skillFilter":[0,1],"templateType":list(range(1,12))}
NUMERIC_PARAMETERS = ["damageCount","position","count","rarity","grantCount"]
TAG_BITS = 13
TEAM_PROPERTIES = {"TeamLucky", "TeamExperience", "TeamLevel", "ExpGainPct", "TeamRefreshCount", "LuckyUpOptionCount", "LuckyUpMaxLevel"}
PROPERTIES = sorted("AccuratePct AllDefPct AllDmgPct Attack AttackInterval AttackRange AttackSpdPct CauseHealPct CriticalBonusPct CriticalPct CriticalPctDef Defend DodgePct EffectAccuratePct EffectDefPct ExpGainPct GetHealPct HpMax Level LuckyUpMaxLevel LuckyUpOptionCount MagicAttack MagicDefPct MagicDefend MagicDmgPct MoveSpeed MpMax MpRecoverRate PhysicsDefPct PhysicsDmgPct Star TeamExperience TeamLevel TeamLucky TeamRefreshCount".split())
UNIT_PROPERTIES = [p for p in PROPERTIES if p not in TEAM_PROPERTIES and p != "HpMax"]
RESOURCES = ["level", "lucky", "exp", "refreshCount", "tickets", "expGainPct", "luckyOptionCountBonus", "luckyMaxLevelBonus"]

def number(value):
    if value is None or isinstance(value, bool):
        raise ValueError("Missing/boolean numeric field")
    value = float(value)
    if not math.isfinite(value):
        raise ValueError("Nonfinite numeric field")
    return value

def boolean(value):
    if type(value) is not bool: raise ValueError("Expected boolean mask/visibility")
    return value

def enum(value, values):
    if value not in values:
        raise ValueError(f"Unsupported category: {value}")
    return value

def slots(values):
    values = list(values)
    if len(values) != len(set(values)) or any(type(i) is not int or not 0 <= i < 6 for i in values):
        raise ValueError("Invalid target slots")
    return values

def effect(raw):
    if raw["status"] != "Valid":
        raise ValueError(f"Unsupported required effect: {raw['kind']} / {raw['status']}")
    # Explicit whitelist; audit keys, source IDs and hidden result fields cannot pass through.
    result = {k: enum(raw[k], values) for k, values in (("kind", KINDS), ("slot", SLOTS),
              ("timing", TIMINGS), ("condition", CONDITIONS), ("scope", SCOPES))}
    result.update(targets=slots(raw["targets"]), detailsVisible=boolean(raw["detailsVisible"]))
    result.update({k: number(raw[k]) for k in ("level", "value", "duration")})
    result["property"] = enum(raw["property"], ["None"] + PROPERTIES)
    result["operation"] = enum(raw["operation"], [None] + list(range(6)))
    result["reference"] = raw["reference"]
    if not isinstance(result["reference"], str) or "AutoGen" in result["reference"]:
        raise ValueError("Unresolved dynamic reference")
    parameters = raw["parameters"]
    if set(parameters) - set(PARAMETERS):
        raise ValueError("Unregistered effect parameter")
    result["parameters"] = {k: number(v) for k, v in parameters.items()}
    for k, choices in CATEGORY_PARAMETERS.items():
        if k in result["parameters"]: enum(result["parameters"][k],choices)
    tags=result["parameters"].get("damageTags",0)
    if tags != int(tags) or not 0 <= tags < 2**TAG_BITS: raise ValueError("Unsupported damage tag bits")
    if result["kind"] == "PropertyModify" and (result["property"] == "None" or result["operation"] is None):
        raise ValueError("Incomplete property operation")
    required = {"Damage":{"damageBasis","damageCount","damageType","damageTags"},
                "SkillOffer":{"obtainType","obtainCategory","count","skillFilter"}}.get(result["kind"],set())
    if not required.issubset(parameters): raise ValueError("Incomplete typed effect parameters")
    if result["kind"] == "SkillTemplate" and (not result["reference"].startswith("skill-effect:") or "templateType" not in parameters):
        raise ValueError("Missing static skill definition")
    return result

def normalize(data):
    s = data["semantic"]
    if data["schemaVersion"] != 2 or s["version"] != VERSION or s["visibilityVersion"] != VISIBILITY:
        raise ValueError("Incompatible public-state schema")
    if s["unsupported"]:
        raise ValueError(f"Unsupported state: {s['unsupported']}")
    phase = enum(s["eventPhase"], PHASES)
    progress, resources = data["progress"], data["resources"]
    if resources["status"] != "Valid":
        raise ValueError("Missing live resources")
    wave = number(progress["waveIndex"])
    visible = boolean(s["totalWaveVisible"])
    total = number(progress["totalWaves"]) if visible and progress.get("totalWaves") is not None else 0.
    valid = visible and total > 0
    context = dict(eventPhase=phase, waveIndex=wave, totalWave=total if visible else 0.,
                   totalWaveValid=visible and progress.get("totalWaves") is not None,
                   waveProcess=wave/total if valid else 0., waveProcessValid=valid,
                   roundIndex=number(s["roundIndex"]), roundLimit=number(s["roundLimit"]))
    if context["roundIndex"] < 0 or context["roundLimit"] < 1 or context["roundIndex"] >= context["roundLimit"]:
        raise ValueError("Invalid event round")
    context.update({k: number(resources[k]) for k in RESOURCES})
    event = {"directionType": enum(s["directionType"], DIRECTIONS), "targetKind": enum(s["targetKind"], TARGETS),
             "targetType": number(s["targetType"]), "directionRarity": s["directionRarity"], "riskProbability": s["riskProbability"]}
    if event["targetType"] != int(event["targetType"]): raise ValueError("Noninteger event target category")
    for key in ("directionRarity", "riskProbability"):
        if event[key] is not None: event[key] = number(event[key])
    if phase == "ScoutDecision" and (event["riskProbability"] is None or not 0 <= event["riskProbability"] <= 1):
        raise ValueError("Missing/invalid public risk probability")
    team = []
    for u in data["team"]:
        if u["status"] != "Valid": raise ValueError("Missing roster state")
        props = u["properties"]
        if number(u["hpMax"]) != number(props["HpMax"]): raise ValueError("HpMax source mismatch")
        skills = [key for key in u["installedSkills"] or [] if "AutoGen" not in key]
        team.append(dict(slot=slots([u["slot"]])[0], hero=u["unitId"], alive=bool(u["alive"]),
                         level=number(u["level"]), star=number(u["star"]), hp=number(u["hp"]), hpMax=number(u["hpMax"]),
                         front=u["posRow"] == "Front", position=number(u["posIndex"]),
                         properties={p: number(props[p]) for p in UNIT_PROPERTIES}, skills=sorted(set(skills))))
    if len({u["slot"] for u in team}) != len(team): raise ValueError("Duplicate roster slot")
    if not team: raise ValueError("Missing roster")
    candidates = []
    if len(s["candidates"]) != len(data["mask"]) or len(data["candidates"]) != len(data["mask"]) or not any(data["mask"]):
        raise ValueError("Candidate/mask mismatch")
    for i, c in enumerate(s["candidates"]):
        boolean(data["mask"][i])
        if number(c["targetType"]) != int(c["targetType"]): raise ValueError("Noninteger target category")
        audit = data["candidates"][i]
        if audit["candidateIndex"] != i or audit["selectable"] != data["mask"][i]: raise ValueError("Misaligned action")
        candidates.append(dict(actionKind=enum(c["actionKind"], ACTIONS), category=enum(c["category"], CATEGORIES),
                               targetKind=enum(c["targetKind"], TARGETS), directionType=enum(c["directionType"], DIRECTIONS),
                               targetType=number(c["targetType"]), targets=slots(c["targets"]),
                               rarity=None if c["rarity"] is None else number(c["rarity"]), effects=[effect(e) for e in c["effects"]]))
    return dict(team=team, context=context, event=event, candidates=candidates, mask=[bool(m) for m in data["mask"]],
                banked=[effect(e) for e in s["banked"]], persistent=[effect(e) for e in s["persistent"]],
                selected=list(s.get("selected", [])), teamSkills=list(s.get("teamSkills", [])))
