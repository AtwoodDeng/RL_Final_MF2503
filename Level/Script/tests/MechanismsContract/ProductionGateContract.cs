using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using P10Battle.Harness.Mechanisms;

static partial class Program
{
    static void RunProductionGateContract()
    {
        string dir = Path.GetFullPath(Path.Combine("out", "BattleLab", "level_challenge", "unit_tests_gate", Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(dir);
        string schema = Path.Combine(dir, "fields.json"), pending = Path.Combine(dir, "pending.json");
        File.WriteAllText(schema, Manifest("\"SkillDefinition\"", "", "", "", 8, 8, 8));
        string HashFile(string file) => MechanismGateEvidence.Hash(File.ReadAllBytes(file));
        JsonObject Ref(string file) => new() { ["path"] = Path.GetFileName(file), ["sha256"] = HashFile(file) };
        JsonObject Open()
        {
            var checks = new JsonArray();
            foreach (string id in MechanismGateEvidence.RequiredIds)
                checks.Add(new JsonObject { ["id"] = id, ["code"] = "MechanismGateOpen:" + id, ["status"] = "open" });
            return new JsonObject { ["version"] = "mechanism_pending_v1", ["checks"] = checks };
        }
        void Save(JsonObject value) => File.WriteAllText(pending, value.ToJsonString());
        Reject(() => MechanismGate.Load(schema, pending), "InvalidMechanismGate");
        Save(new JsonObject { ["version"] = "mechanism_pending_v1", ["checks"] = new JsonArray() });
        Reject(() => MechanismGate.Load(schema, pending), "InvalidMechanismGate");
        var value = Open(); value["checks"].AsArray().RemoveAt(0); Save(value);
        Reject(() => MechanismGate.Load(schema, pending), "InvalidMechanismGate");
        value = Open(); value["checks"].AsArray().Add(value["checks"][0].DeepClone()); Save(value);
        Reject(() => MechanismGate.Load(schema, pending), "InvalidMechanismGate");
        value = Open(); value["checks"][0]["status"] = "VERIFIED"; Save(value);
        Reject(() => MechanismGate.Load(schema, pending), "InvalidMechanismGate");
        value = Open(); value["checks"][0]["status"] = "verified"; Save(value);
        Reject(() => MechanismGate.Load(schema, pending), "InvalidMechanismGate");
        Save(Open());
        var open = MechanismGate.Load(schema, pending);
        Check(open.OpenCount == 6 && open.SchemaSha256 == HashFile(schema) && open.PendingSha256 == HashFile(pending),
            "Production gate preserves six open checks and hashes both files");

        string input = Path.Combine(dir, "source.txt"), result = Path.Combine(dir, "result.json"), proof = Path.Combine(dir, "proof.json");
        File.WriteAllText(input, "constructed source version"); File.WriteAllText(result, "constructed test result");
        JsonObject Proof(string id) => new() {
            ["version"] = "mechanism_evidence_v1", ["checkId"] = id, ["status"] = "PASS", ["schemaSha256"] = HashFile(schema),
            ["inputs"] = new JsonArray(Ref(input)), ["artifacts"] = new JsonArray(Ref(result))
        };
        void SignFirst(JsonObject evidence)
        {
            File.WriteAllText(proof, evidence.ToJsonString()); value = Open();
            value["checks"][0]["status"] = "verified"; value["checks"][0]["evidence"] = "Constructed test evidence only";
            value["checks"][0]["evidenceArtifact"] = Ref(proof); Save(value);
        }
        SignFirst(Proof("fieldCoverage"));
        Check(MechanismGate.Load(schema, pending).OpenCount == 5, "Valid pinned evidence closes only its own check");
        File.AppendAllText(proof, " ");
        Reject(() => MechanismGate.Load(schema, pending), "InvalidMechanismGate");
        SignFirst(Proof("runtimeVisibility"));
        Reject(() => MechanismGate.Load(schema, pending), "InvalidMechanismGate");
        var wrongSchema = Proof("fieldCoverage"); wrongSchema["schemaSha256"] = new string('0', 64); SignFirst(wrongSchema);
        Reject(() => MechanismGate.Load(schema, pending), "InvalidMechanismGate");
        var noInputs = Proof("fieldCoverage"); noInputs["inputs"] = new JsonArray(); SignFirst(noInputs);
        Reject(() => MechanismGate.Load(schema, pending), "InvalidMechanismGate");
        SignFirst(Proof("fieldCoverage")); File.AppendAllText(input, " changed");
        Reject(() => MechanismGate.Load(schema, pending), "InvalidMechanismGate");
        SignFirst(Proof("fieldCoverage")); File.AppendAllText(result, " changed");
        Reject(() => MechanismGate.Load(schema, pending), "InvalidMechanismGate");
        SignFirst(Proof("fieldCoverage")); value["checks"][0]["evidenceArtifact"]["path"] = "missing.json"; Save(value);
        Reject(() => MechanismGate.Load(schema, pending), "InvalidMechanismGate");

        // A genuine file-backed test sign-off is accepted; no production checklist is modified.
        value = Open();
        foreach (var row in value["checks"].AsArray())
        {
            string id = row["id"].GetValue<string>(); string file = Path.Combine(dir, id + ".json");
            File.WriteAllText(file, Proof(id).ToJsonString());
            row["status"] = "verified"; row["evidence"] = "Constructed test"; row["evidenceArtifact"] = Ref(file);
        }
        Save(value); var complete = CleanGraph(); complete.Finish(MechanismGate.Load(schema, pending));
        Check(complete.Graph.Status == "Complete", "File-backed six-check sign-off can complete a fitting constructed graph");

        string requiredNumeric = @"""cooldown"": { ""unit"": ""CoreCooldown"", ""scale"": ""identity"", ""source"": ""test"", ""kinds"": [""SkillDefinition""], ""required"": true }";
        string requiredCategory = @"""mode"": { ""values"": [""on""], ""source"": ""test"", ""kinds"": [""SkillDefinition""], ""required"": true }";
        var gate = MechanismGate.FromJsonForTests(Manifest("\"SkillDefinition\"", requiredNumeric, requiredCategory, "", 8, 8, 8), Pending());
        var siblings = new MechanismGraphBuilder(); int first = siblings.Node("SkillDefinition", "first"); siblings.Node("SkillDefinition", "second");
        siblings.Number(first, "cooldown", 1, "test", "CoreCooldown", "identity");
        siblings.Category(first, "mode", "on", new[] { "on" }, "test"); siblings.Finish(gate);
        Check(siblings.Issues.Any(x => x.Code == "RequiredFieldMissing" && x.Path == "cooldown"), "Sibling presence cannot hide a required numeric hole");
        Check(siblings.Issues.Any(x => x.Code == "RequiredFieldMissing" && x.Path == "mode"), "Sibling presence cannot hide a required categorical hole");
        Check(siblings.Graph.Status == "Incomplete", "Partially populated siblings cannot become Complete");

        var optional = MechanismGate.FromJsonForTests(Manifest("\"SelectionEffect\"", requiredNumeric.Replace("true", "false"), requiredCategory.Replace("true", "false"), "", 8, 8, 8), Pending());
        var wrongKind = new MechanismGraphBuilder(); int other = wrongKind.Node("SelectionEffect", "other");
        wrongKind.Number(other, "cooldown", 1, "test", "CoreCooldown", "identity");
        wrongKind.Category(other, "mode", "on", new[] { "on" }, "test"); wrongKind.Finish(optional);
        Check(wrongKind.Issues.Any(x => x.Code == "RequiredFieldDrift" && x.Path == "cooldown"), "Optional numeric applicability is enforced");
        Check(wrongKind.Issues.Any(x => x.Code == "RequiredFieldDrift" && x.Path == "mode"), "Optional category applicability is enforced");
    }
}
