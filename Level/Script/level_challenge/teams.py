"""Build independent legal per-stage rosters from an audited catalog; never truncate a six-unit team."""
import copy
from .config import validate_config, write_json

def prepare_cases(spec, catalog, output):
    stages = {row["stageId"]:row for row in catalog["stages"]}
    heroes = {row["key"]:row for row in catalog["heroes"]}
    prepared = []
    for stage_id in spec["stages"]:
        if stage_id not in stages:
            raise ValueError(f"Missing explicit stage {stage_id}; no chapter substitution")
        stage = stages[stage_id]
        if stage["warnings"] or stage["recommendedTestLevel"] is None:
            raise ValueError(f"Catalog must be resolved before preparing {stage_id}: {stage['warnings']}")
        count = stage["heroLimit"] or spec["unlimitedRosterSize"]
        variants = spec["rosters"][str(count)]
        for label, roster in variants.items():
            if len(roster) != count or len({u["unitId"] for u in roster}) != count:
                raise ValueError(f"{stage_id}/{label}: wrong count or duplicate hero")
            units = []
            for unit in roster:
                hero = heroes.get(unit["unitId"])
                if not hero or hero["chaseType"] not in (1,2):
                    raise ValueError(f"Unknown hero/position type {unit['unitId']}")
                expected = "Front" if hero["chaseType"] == 1 else "Mid"
                if unit["posRow"] != expected or unit["posIndex"] not in (1,2,3):
                    raise ValueError(f"Illegal position for {unit['unitId']}: expected {expected}")
                units.append({**unit,"useTableProperty":True,"unitKind":"hero","level":stage["recommendedTestLevel"],
                              "star":0,"equipSpecs":""})
            config = {"schemaVersion":1,"name":f"stage_{stage_id}_{label}_standard", "waveSourceMode":"stage",
                      "stageId":stage_id,"fps":spec.get("fps",30),"maxFrames":spec.get("fps",30)*spec.get("maxLogicSeconds",180),
                      "seed":spec.get("seed",12345),"waveSeed":spec.get("seed",12345),"isDuelMode":False,
                      "healingRes":1000,"layoutFile":spec["layoutFile"],"playerUnits":units,"waves":[],
                      "selectionPolicy":{"name":"first"},"battleLog":{"enabled":False}}
            validate_config(config)
            path = output / (config["name"] + ".json")
            write_json(path, config)
            prepared.append({"config":str(path),"stageId":stage_id,"roster":label,"count":count,
                             "level":stage["recommendedTestLevel"],"power":None,"powerStatus":"Unavailable",
                             "mainSceneEntryStatus":stage["mainSceneEntryStatus"]})
    return {"dataFingerprint":catalog["dataFingerprint"],"prepared":prepared,"battlesExecuted":0}
