import numpy as np
from gymnasium import spaces
from . import normalization as n
from .schema import validate_schema
from .observation import scaled

def hot(value, values):
    if value not in values: raise ValueError(f"Unregistered category {value}")
    return [float(value == x) for x in values]

def known(value, values, allow_unknown=False):
    if value in values: return values.index(value) + 2
    if allow_unknown: return 1
    raise ValueError(f"Reference outside frozen vocabulary: {value}")

def optional(value):
    return [float(value is not None), scaled(value) if value is not None else 0.]

class StructuredEncoder:
    def __init__(self, schema, representation="A"):
        validate_schema(schema)
        if representation not in ("A", "B1"): raise ValueError("Unknown representation")
        self.schema, self.representation = schema, representation
        self.kmax = schema["capacities"]["candidates"]
        self.cap = schema["capacities"]
        self.hero_vocab, self.skill_vocab, self.ref_vocab = (schema[k] for k in ("heroes", "skills", "references"))
        # PAD=0, UNK=1; effect fields reserve N/A=2. Identities are never continuous quantities.
        self.team_width = 1 + 7 + len(n.UNIT_PROPERTIES) + len(self.skill_vocab) + 1
        self.effect_width = (1 + len(n.KINDS)+len(n.SLOTS)+len(n.TIMINGS)+len(n.CONDITIONS)+len(n.SCOPES)
                             + 6 + 1 + 3 + len(self.ref_vocab) + 1 + 2*len(n.NUMERIC_PARAMETERS)
                             + sum(1+len(v) for v in n.CATEGORY_PARAMETERS.values()) + 1+n.TAG_BITS)
        if representation == "A":
            self.team_width += len(self.hero_vocab)+1
            self.effect_width += len(n.PROPERTIES)+1 + 7
        self.candidate_width = 1+len(n.ACTIONS)+len(n.CATEGORIES)+len(n.TARGETS)+len(n.DIRECTIONS)+len(schema["targetTypes"])+6+2
        self.context_width = len(n.PHASES)+7+len(n.RESOURCES)+len(n.DIRECTIONS)+len(n.TARGETS)+len(schema["targetTypes"])+4
        mapping = {"team":(6,self.team_width), "context":(self.context_width,),
                   "candidates":(self.kmax,self.candidate_width),
                   "effects":(self.kmax,self.cap["effects"],self.effect_width),
                   "persistent":(self.cap["persistent"],self.effect_width),
                   "banked":(self.cap["banked"],self.effect_width), "mask":(self.kmax,),
                   "history":(max(1,len(schema["selections"]))+len(self.skill_vocab),)}
        self.space = spaces.Dict({k:spaces.Box(-np.inf,np.inf,shape,np.float32) for k,shape in mapping.items()})
        if representation == "B1":
            self.space.spaces["hero_tokens"] = spaces.Box(0,len(self.hero_vocab)+1,(6,),np.int64)
            for prefix,shape in (("effect",(self.kmax,self.cap["effects"])), ("persistent",(self.cap["persistent"],)), ("banked",(self.cap["banked"],))):
                self.space.spaces[prefix+"_property"] = spaces.Box(0,len(n.PROPERTIES)+2,shape,np.int64)
                self.space.spaces[prefix+"_operation"] = spaces.Box(0,8,shape,np.int64)

    def skills(self, values):
        # Do not merge several unseen gameplay skills into one UNK bit.
        if set(values)-set(self.skill_vocab): raise ValueError("Installed skills outside frozen vocabulary")
        return [float(x in values) for x in self.skill_vocab]+[0.]

    def target_type(self, item):
        # Camp/job IDs describe a category, never a continuous magnitude. Heroes bind to roster slots.
        kind = item["targetKind"]
        value = int(item["targetType"]) if kind in ("Camp", "Job") else 0
        return hot(f"{kind}:{value}", self.schema["targetTypes"])

    def effect(self, e):
        row = [1.]
        for key,values in (("kind",n.KINDS),("slot",n.SLOTS),("timing",n.TIMINGS),("condition",n.CONDITIONS),("scope",n.SCOPES)):
            row += hot(e[key],values)
        row += [float(i in e["targets"]) for i in range(6)]+[float(e["detailsVisible"])]
        row += [scaled(e[k]) for k in ("level","value","duration")]
        if e["reference"] and e["reference"] not in self.ref_vocab: raise ValueError("Unknown effect reference")
        row += [float(x == e["reference"]) for x in self.ref_vocab]+[float(not e["reference"])]
        for p in n.NUMERIC_PARAMETERS: row += optional(e["parameters"].get(p))
        for p, values in n.CATEGORY_PARAMETERS.items():
            value = e["parameters"].get(p)
            row += [float(value is not None)]+([0.]*len(values) if value is None else hot(value,values))
        tags=e["parameters"].get("damageTags")
        row += [float(tags is not None)]+[float(bool(int(tags or 0)&(1<<bit))) for bit in range(n.TAG_BITS)]
        prop = 2 if e["property"] == "None" else known(e["property"],n.PROPERTIES)+1
        op = 2 if e["operation"] is None else e["operation"]+3
        if self.representation == "A": row += hot(e["property"],["None"]+n.PROPERTIES)+hot(e["operation"],[None]+list(range(6)))
        return row,prop,op

    def encode(self, data, strict=True):
        # strict=False cannot weaken v2's public-state contract.
        s = n.normalize(data)
        out = self.empty()
        if set(s["selected"])-set(self.schema["selections"]): raise ValueError("Selection history outside frozen vocabulary")
        if set(s["teamSkills"])-set(self.skill_vocab): raise ValueError("Team host skills outside frozen vocabulary")
        history = [float(k in s["selected"]) for k in self.schema["selections"]] or [0.]
        history += [scaled(s["teamSkills"].count(k)) for k in self.skill_vocab]
        out["history"][:] = history
        for u in s["team"]:
            row = [1.,float(u["alive"]),scaled(u["level"]),scaled(u["star"]),scaled(u["hp"]),scaled(u["hpMax"]),float(u["front"]),u["position"]/3]
            row += [scaled(u["properties"][p]) for p in n.UNIT_PROPERTIES]+self.skills(u["skills"])
            token = known(u["hero"],self.hero_vocab,True)
            if self.representation == "A": row += [float(token == i+2) for i in range(len(self.hero_vocab))]+[float(token==1)]
            else: out["hero_tokens"][u["slot"]] = token
            out["team"][u["slot"]] = row
        c,e = s["context"],s["event"]
        row = hot(c["eventPhase"],n.PHASES)+[scaled(c["waveIndex"]),scaled(c["totalWave"]),float(c["totalWaveValid"]),
              c["waveProcess"],float(c["waveProcessValid"]),scaled(c["roundIndex"]),scaled(c["roundLimit"])]
        row += [scaled(c[k]) for k in n.RESOURCES]+hot(e["directionType"],n.DIRECTIONS)+hot(e["targetKind"],n.TARGETS)
        row += self.target_type(e)+optional(e["directionRarity"])
        row += [float(e["riskProbability"] is not None),e["riskProbability"] or 0.]
        out["context"][:] = row
        if len(s["candidates"]) > self.kmax: raise ValueError("Candidate capacity exceeded")
        for i,c in enumerate(s["candidates"]):
            out["candidates"][i] = [1.]+hot(c["actionKind"],n.ACTIONS)+hot(c["category"],n.CATEGORIES)+hot(c["targetKind"],n.TARGETS)+hot(c["directionType"],n.DIRECTIONS)+self.target_type(c)+[float(j in c["targets"]) for j in range(6)]+optional(c["rarity"])
            self.fill_effects(out,"effects","effect",c["effects"],i)
        self.fill_effects(out,"persistent","persistent",s["persistent"])
        self.fill_effects(out,"banked","banked",s["banked"])
        out["mask"][:len(s["mask"])] = s["mask"]
        return out

    def fill_effects(self,out,key,prefix,effects,candidate=None):
        array = out[key] if candidate is None else out[key][candidate]
        if len(effects)>len(array): raise ValueError(f"{key} capacity exceeded; frozen schema cannot expand")
        for j,e in enumerate(effects):
            row,prop,op = self.effect(e); array[j] = row
            if self.representation == "B1":
                idx = j if candidate is None else (candidate,j)
                out[prefix+"_property"][idx]=prop; out[prefix+"_operation"][idx]=op

    def empty(self):
        return {k:np.zeros(v.shape,dtype=v.dtype) for k,v in self.space.spaces.items()}

    def describe(self):
        shapes = {k:list(v.shape) for k,v in self.space.spaces.items()}
        return dict(representation=self.representation,shapes=shapes,
                    rawScalars=sum(int(np.prod(v.shape)) for v in self.space.spaces.values()),
                    fingerprint=self.schema["fingerprint"],embeddingWidths=self.schema["embeddingWidths"] if self.representation=="B1" else {})
