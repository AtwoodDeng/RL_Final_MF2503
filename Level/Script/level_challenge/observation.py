"""Schema-generated features. Audit IDs, seeds, dynamic card keys and future data never enter the network."""
import math
import numpy as np
from . import OBS_VERSION
from .config import digest

STATUSES = ["Valid", "NotApplicable", "Missing", "Unknown", "ParseError", "Unsupported"]
CATEGORIES = ["CampSkill", "JobSkill", "HeroSkill", "HeroProperty", "TeamProperty", "UpgradeBranch"]

def onehot(value, values, unknown=False):
    result = [float(value == item) for item in values]
    if unknown:
        result.append(float(value not in values))
    elif value not in values:
        raise ValueError(f"Unknown required category {value}")
    return result

def scaled(value):
    value = float(value)
    if not math.isfinite(value):
        raise ValueError("Non-finite feature")
    return math.copysign(math.log1p(abs(value)), value) / 20

def fit_schema(decisions):
    if not decisions:
        raise ValueError("No decision snapshots to build schema")
    properties, heroes, skills, templates, phases = set(), set(), set(), set(), set()
    kmax, max_effects = 0, 0
    for data in decisions:
        kmax = max(kmax, len(data["candidates"]))
        phases.add(data["progress"]["phase"])
        for unit in data["team"]:
            heroes.add(unit["unitId"])
            properties.update(unit["properties"])
            # Auto-generated installed skill IDs embed RNG seeds; never vocabulary-encode them.
            skills.update(s for s in unit.get("installedSkills") or [] if "AutoGen" not in s)
        for candidate in data["candidates"]:
            for slot in ("main", "secondary"):
                effect = candidate.get(slot)
                if not effect:
                    continue
                templates.add(effect["template"])
                max_effects = max(max_effects, len(effect["modifiers"]))
                properties.update(m["property"] for m in effect["modifiers"])
                skills.update(r["key"] for r in effect["references"] if "AutoGen" not in r["key"])
    schema = {"version": OBS_VERSION, "kmax": kmax, "maxEffects": max(1, max_effects),
              "properties": sorted(properties), "heroes": sorted(heroes), "skills": sorted(skills),
              "templates": sorted(templates), "phases": sorted(phases), "visibility": "own-team-and-current-candidates"}
    schema["fingerprint"] = digest(schema)
    return schema

class ObservationEncoder:
    def __init__(self, schema):
        from gymnasium import spaces
        if schema["version"] != OBS_VERSION or schema["fingerprint"] != digest({k:v for k,v in schema.items() if k != "fingerprint"}):
            raise ValueError("Invalid observation schema/fingerprint")
        self.schema = schema
        self.kmax = schema["kmax"]
        self.p, self.h, self.s, self.t, self.phases = (schema[key] for key in ("properties", "heroes", "skills", "templates", "phases"))
        self.effect_width = 1 + len(self.p) + 6 + 3  # present, property, op, level/value/team
        self.slot_width = 1 + len(self.t)+1 + 6 + 6 + 2 + len(self.s)+1 + schema["maxEffects"]*self.effect_width
        self.team_width = 1+6 + len(self.h)+1 + 7 + len(self.p) + len(self.s)+1
        self.candidate_width = 1+6 + len(CATEGORIES)+1 + 1+6+1 + self.slot_width*2
        self.context_width = len(self.phases)+1 + 8
        self.space = spaces.Dict({
            "team": spaces.Box(-np.inf, np.inf, (6, self.team_width), np.float32),
            "candidates": spaces.Box(-np.inf, np.inf, (self.kmax, self.candidate_width), np.float32),
            "context": spaces.Box(-np.inf, np.inf, (self.context_width,), np.float32),
            "mask": spaces.Box(0, 1, (self.kmax,), np.float32),
        })

    def _skills(self, keys):
        keys = [s for s in keys if "AutoGen" not in s]
        return [float(s in keys) for s in self.s] + [float(any(s not in self.s for s in keys))]

    def _slot(self, effect, strict):
        if effect is None:
            return [0.] * self.slot_width
        if strict and effect["status"] not in ("Valid", "NotApplicable"):
            raise ValueError(f"Incomplete required effect parser: {effect['template']} / {effect['status']}")
        if strict and effect["referenceStatus"] not in ("Valid", "NotApplicable"):
            raise ValueError("Unresolved skill reference")
        if len(effect["modifiers"]) > self.schema["maxEffects"]:
            raise ValueError("Effect capacity exceeded; regenerate schema")
        result = [1.] + onehot(effect["template"], self.t, True) + onehot(effect["status"], STATUSES)
        result += onehot(effect["referenceStatus"], STATUSES) + [1., float(effect["hasReference"])]
        result += self._skills([r["key"] for r in effect["references"]])
        for modifier in effect["modifiers"]:
            if modifier["status"] != "Valid":
                raise ValueError("Unknown modifier cannot become zero effect")
            result += [1.] + onehot(modifier["property"], self.p) + onehot(modifier["opId"], list(range(6)))
            result += [scaled(modifier["level"]), scaled(modifier["rawValue"]), float(modifier["isTeamProperty"])]
        result += [0.] * ((self.schema["maxEffects"] - len(effect["modifiers"])) * self.effect_width)
        return result

    def encode(self, data, strict=True):
        if len(data["candidates"]) > self.kmax or len(data["team"]) > 6:
            raise ValueError("Candidate/roster capacity exceeded")
        team = np.zeros((6, self.team_width), dtype=np.float32)
        for unit in data["team"]:
            if strict and unit["status"] != "Valid":
                raise ValueError("Missing original roster state")
            row = [1.] + onehot(unit["status"], STATUSES) + onehot(unit["unitId"], self.h, True)
            row += [float(unit["alive"]), scaled(unit["level"]), scaled(unit["star"]),
                    scaled(unit["hp"] or 0), scaled(unit["hpMax"] or 0),
                    float(unit["posRow"] == "Front"), unit["posIndex"]/3]
            missing = set(self.p) - set(unit["properties"])
            if strict and missing:
                raise ValueError(f"Missing unit properties: {missing}")
            row += [scaled(unit["properties"].get(p, 0)) for p in self.p]
            row += self._skills(unit.get("installedSkills") or [])
            team[unit["slot"]] = row
        candidates = np.zeros((self.kmax, self.candidate_width), dtype=np.float32)
        mask = np.zeros(self.kmax, dtype=np.float32)
        for i, candidate in enumerate(data["candidates"]):
            if strict and candidate["status"] != "Valid":
                raise ValueError("Unsupported candidate/branch")
            row = [1.] + onehot(candidate["status"], STATUSES) + onehot(candidate["category"], CATEGORIES, True)
            row += [candidate["rarity"]/6]
            target = candidate.get("target")
            if "targetSlots" in candidate:
                row += [float(j in candidate["targetSlots"]) for j in range(6)]
            else:
                row += [float(any(u["slot"] == j and (target in ("ALL_PLAYER", "TEAM") or u["unitId"] == target) for u in data["team"])) for j in range(6)]
            row += [float(candidate.get("branch", False))]
            row += self._slot(candidate.get("main"), strict) + self._slot(candidate.get("secondary"), strict)
            candidates[i] = row
            mask[i] = data["mask"][i]
        progress, resources = data["progress"], data.get("resources", {})
        if strict and resources.get("status") != "Valid":
            raise ValueError("Missing resources")
        context = onehot(progress["phase"], self.phases, True)
        context += [scaled(progress["waveIndex"]), scaled(progress.get("roundIndex") or 0), float(progress["roundStatus"] == "Valid")]
        context += [scaled(resources.get(key, 0)) for key in ("level", "lucky", "exp", "refreshCount", "tickets")]
        obs = {"team": team, "candidates": candidates, "context": np.asarray(context, dtype=np.float32), "mask": mask}
        if not all(np.isfinite(v).all() for v in obs.values()):
            raise ValueError("Non-finite observation")
        return obs

    def empty(self):
        return {key: np.zeros(space.shape, dtype=np.float32) for key, space in self.space.spaces.items()}
