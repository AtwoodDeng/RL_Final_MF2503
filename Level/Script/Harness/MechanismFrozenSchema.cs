using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace P10Battle.Harness.Mechanisms
{
    /// <summary>
    /// The training gate for the wide mechanism graph.
    ///
    /// Before this existed the builder discovered its own field vocabulary at run time and
    /// unconditionally reported RegistryNotFrozen, so MechanismGraph.Status could never leave
    /// "Incomplete" and no decision could ever reach the encoder. Readiness was therefore not a
    /// measurement, it was a constant.
    ///
    /// Now readiness is a decision recorded in two committed files:
    ///   configs/mechanism_fields.json   the frozen field/kind/capacity contract
    ///   configs/mechanism_pending.json  every remaining blocker, with status and evidence
    /// The builder fills and validates against that contract instead of inventing it, and it
    /// reports "Complete" only when the observed graph fits the contract and no blocker is open.
    /// Nothing here decides that a blocker is unimportant; that stays a human call in the JSON.
    /// </summary>
    public sealed class MechanismGate
    {
        const string SchemaEnv = "P10_MECHANISM_SCHEMA";
        const string PendingEnv = "P10_MECHANISM_PENDING";
        static readonly string[] ConfigCandidates =
        {
            Path.Combine("configs", "mechanism_fields.json"),
            Path.Combine("Research", "Level", "Script", "configs", "mechanism_fields.json"),
        };
        static MechanismGate resolved;
        static bool resolveAttempted;

        sealed class FieldSpec
        {
            public string Unit, Scale, Source;
            public string[] Kinds;
            public string[] Values;
            public bool Required;
        }

        sealed class PendingCheck
        {
            public string Id, Code, Status, Title, Evidence, CountSource;
        }

        readonly Dictionary<string, FieldSpec> categories = new Dictionary<string, FieldSpec>(StringComparer.Ordinal);
        readonly Dictionary<string, FieldSpec> numericFields = new Dictionary<string, FieldSpec>(StringComparer.Ordinal);
        readonly HashSet<string> nodeKinds = new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> edgeKinds = new HashSet<string>(StringComparer.Ordinal);
        readonly List<PendingCheck> checks = new List<PendingCheck>();

        public int NodeCapacity { get; }
        public int EdgeCapacity { get; }
        public int GroupCapacity { get; }
        public string SchemaPath { get; }
        public string PendingPath { get; }
        public string SchemaSha256 { get; private set; }
        public string PendingSha256 { get; private set; }
        public bool Frozen => true;
        public IReadOnlyList<string> OpenIds => checks.Where(IsOpen).Select(x => x.Id ?? x.Code).ToList();
        public int OpenCount => checks.Count(IsOpen);
        public int CheckCount => checks.Count;
        public int NodeKinds => nodeKinds.Count;
        public int EdgeKinds => edgeKinds.Count;
        public int Categories => categories.Count;
        public int NumericFields => numericFields.Count;

        MechanismGate(string schemaPath, string pendingPath, JsonDocument schema, JsonDocument pending)
        {
            SchemaPath = schemaPath ?? "<inline>";
            PendingPath = pendingPath ?? "<inline>";
            var root = schema.RootElement;
            foreach (var name in root.GetProperty("nodeKinds").EnumerateArray()) nodeKinds.Add(name.GetString());
            foreach (var name in root.GetProperty("edgeKinds").EnumerateArray()) edgeKinds.Add(name.GetString());
            foreach (var pair in root.GetProperty("categories").EnumerateObject()) categories[pair.Name] = ReadField(pair.Value, withValues: true);
            foreach (var pair in root.GetProperty("numericFields").EnumerateObject()) numericFields[pair.Name] = ReadField(pair.Value, withValues: false);
            var capacities = root.GetProperty("capacities");
            NodeCapacity = capacities.GetProperty("nodes").GetInt32();
            EdgeCapacity = capacities.GetProperty("edges").GetInt32();
            GroupCapacity = capacities.GetProperty("groups").GetInt32();
            if (pending != null)
                foreach (var row in pending.RootElement.GetProperty("checks").EnumerateArray())
                    checks.Add(new PendingCheck
                    {
                        Id = Text(row, "id"), Code = Text(row, "code"), Status = Text(row, "status"),
                        Title = Text(row, "title"), Evidence = Text(row, "evidence"), CountSource = Text(row, "countSource"),
                    });
        }

        static string Text(JsonElement row, string name) =>
            row.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

        static FieldSpec ReadField(JsonElement spec, bool withValues) => new FieldSpec
        {
            Unit = Text(spec, "unit"), Scale = Text(spec, "scale"), Source = Text(spec, "source"),
            Kinds = spec.TryGetProperty("kinds", out var kinds) ? kinds.EnumerateArray().Select(x => x.GetString()).ToArray() : Array.Empty<string>(),
            Values = withValues && spec.TryGetProperty("values", out var values)
                ? values.EnumerateArray().Select(x => x.GetString()).ToArray() : null,
            Required = spec.TryGetProperty("required", out var required) && required.ValueKind == JsonValueKind.True,
        };

        /// <summary>Resolve once from the environment. Null means "no frozen contract", which keeps the old behaviour.</summary>
        public static MechanismGate Resolve()
        {
            if (resolveAttempted) return resolved;
            resolveAttempted = true;
            var configured = Environment.GetEnvironmentVariable(SchemaEnv);
            if (!string.IsNullOrEmpty(configured))
            {
                if (configured.Equals("none", StringComparison.OrdinalIgnoreCase)) return resolved = null;
                var pendingConfigured = Environment.GetEnvironmentVariable(PendingEnv);
                return resolved = Load(configured, pendingConfigured ?? Sibling(configured));
            }
            foreach (var candidate in Candidates())
                return resolved = Load(candidate, Environment.GetEnvironmentVariable(PendingEnv) ?? Sibling(candidate));
            return resolved = null;
        }

        static string Sibling(string schemaPath) =>
            Path.Combine(Path.GetDirectoryName(schemaPath) ?? ".", "mechanism_pending.json");

        static IEnumerable<string> Candidates()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
            {
                var directory = string.IsNullOrEmpty(start) ? null : new DirectoryInfo(start);
                for (int depth = 0; directory != null && depth < 10; depth++, directory = directory.Parent)
                    foreach (var relative in ConfigCandidates)
                    {
                        var path = Path.GetFullPath(Path.Combine(directory.FullName, relative));
                        if (seen.Add(path) && File.Exists(path)) yield return path;
                    }
            }
        }

        /// <summary>Load a frozen contract. A malformed contract throws: silence would hide a wrong freeze.</summary>
        public static MechanismGate Load(string schemaPath, string pendingPath)
        {
            if (string.IsNullOrWhiteSpace(schemaPath) || !File.Exists(schemaPath) ||
                string.IsNullOrWhiteSpace(pendingPath) || !File.Exists(pendingPath))
                throw new MechanismException("InvalidMechanismGate", pendingPath ?? schemaPath,
                    "Production gate requires both schema and pending files");
            try
            {
                schemaPath = Path.GetFullPath(schemaPath); pendingPath = Path.GetFullPath(pendingPath);
                byte[] schemaBytes = File.ReadAllBytes(schemaPath), pendingBytes = File.ReadAllBytes(pendingPath);
                using var schema = JsonDocument.Parse(schemaBytes);
                using var pending = JsonDocument.Parse(pendingBytes);
                string hash = MechanismGateEvidence.Hash(schemaBytes);
                MechanismGateEvidence.Validate(pending.RootElement, pendingPath, hash);
                return new MechanismGate(schemaPath, pendingPath, schema, pending) {
                    SchemaSha256 = hash, PendingSha256 = MechanismGateEvidence.Hash(pendingBytes)
                };
            }
            catch (Exception e) when (e is JsonException || e is IOException || e is UnauthorizedAccessException ||
                e is KeyNotFoundException || e is InvalidOperationException || e is FormatException || e is ArgumentException)
            {
                throw new MechanismException("InvalidMechanismGate", pendingPath, e.Message);
            }
        }

        /// <summary>Build an in-memory gate for tests and audits.</summary>
        internal static MechanismGate FromJsonForTests(string schemaJson, string pendingJson = null)
        {
            using var schema = JsonDocument.Parse(schemaJson);
            using var pending = pendingJson == null ? null : JsonDocument.Parse(pendingJson);
            return new MechanismGate(null, null, schema, pending);
        }

        bool IsOpen(PendingCheck check) =>
            !string.Equals(check.Status, "verified", StringComparison.Ordinal);

        /// <summary>
        /// Compare one decision's observed registry and occupancy against the frozen contract.
        /// Every violation is reported as an issue, so the graph stays Incomplete instead of
        /// silently degrading to an empty, apparently valid vector.
        /// </summary>
        public void Verify(MechanismGraph graph, MechanismRegistry observed,
            Action<string, string, string> issue)
        {
            foreach (var kind in observed.NodeKinds)
                if (!nodeKinds.Contains(kind))
                    issue("UnregisteredField", "nodeKinds", "Node kind is not in the frozen contract: " + kind);
            foreach (var kind in observed.EdgeKinds)
                if (!edgeKinds.Contains(kind))
                    issue("UnregisteredField", "edgeKinds", "Edge kind is not in the frozen contract: " + kind);

            foreach (var pair in observed.Categories)
            {
                if (!categories.TryGetValue(pair.Key, out var spec))
                {
                    issue("UnregisteredField", pair.Key, "Category is not in the frozen contract");
                    continue;
                }
                foreach (var value in pair.Value.Values ?? Array.Empty<string>())
                    if (spec.Values != null && !spec.Values.Contains(value))
                        issue("UnregisteredField", pair.Key, "Category value is not frozen: " + value);
                foreach (var kind in pair.Value.Kinds)
                    if (!ObservedFieldApplies(spec, kind))
                        issue("RequiredFieldDrift", pair.Key, "Frozen contract does not apply this field to " + kind);
            }

            foreach (var pair in observed.NumericFields)
            {
                if (!numericFields.TryGetValue(pair.Key, out var spec))
                {
                    issue("UnregisteredField", pair.Key, "Numeric field is not in the frozen contract");
                    continue;
                }
                if (!string.Equals(pair.Value.Unit, spec.Unit, StringComparison.Ordinal) ||
                    !string.Equals(pair.Value.Scale, spec.Scale, StringComparison.Ordinal))
                    issue("RegistryConflict", pair.Key,
                        $"Unit/scale drift: observed {pair.Value.Unit}/{pair.Value.Scale}, frozen {spec.Unit}/{spec.Scale}");
            }

            // Validate actual node values, not whether at least one sibling happened
            // to register the field. This matches Python's per-node fill_graph rules.
            foreach (var node in graph.Nodes)
            {
                foreach (var pair in numericFields)
                {
                    bool applies = ObservedFieldApplies(pair.Value, node.Kind);
                    if (applies && pair.Value.Required && !node.Values.ContainsKey(pair.Key))
                        issue("RequiredFieldMissing", pair.Key, "Required numeric field absent on node kind " + node.Kind);
                    if (!applies && node.Values.ContainsKey(pair.Key))
                        issue("RequiredFieldDrift", pair.Key, "Numeric field is inapplicable to " + node.Kind);
                }
                foreach (var pair in categories)
                {
                    bool applies = ObservedFieldApplies(pair.Value, node.Kind);
                    if (applies && pair.Value.Required && !node.Categories.ContainsKey(pair.Key))
                        issue("RequiredFieldMissing", pair.Key, "Required category absent on node kind " + node.Kind);
                    if (!applies && node.Categories.ContainsKey(pair.Key))
                        issue("RequiredFieldDrift", pair.Key, "Category is inapplicable to " + node.Kind);
                }
            }

            if (graph.Nodes.Count > NodeCapacity)
                issue("CapacityExceeded", "nodes", $"{graph.Nodes.Count} > frozen {NodeCapacity}");
            if (graph.Edges.Count > EdgeCapacity)
                issue("CapacityExceeded", "edges", $"{graph.Edges.Count} > frozen {EdgeCapacity}");
            if (graph.Groups.Count > GroupCapacity)
                issue("CapacityExceeded", "groups", $"{graph.Groups.Count} > frozen {GroupCapacity}");

            foreach (var check in checks.Where(IsOpen))
                issue(check.Code ?? "MechanismGateOpen:" + check.Id, "pending",
                    check.Id + ": " + check.Title + " — " + (check.Evidence ?? "no evidence recorded"));
        }

        static bool ObservedFieldApplies(FieldSpec spec, string kind) =>
            spec.Kinds == null || spec.Kinds.Length == 0 ||
            spec.Kinds.Contains("*") || spec.Kinds.Contains(kind, StringComparer.Ordinal);

        public string Describe() =>
            $"{Path.GetFileName(SchemaPath)} kinds={nodeKinds.Count}/{edgeKinds.Count} " +
            $"categories={categories.Count} numeric={numericFields.Count} " +
            $"capacities={NodeCapacity}/{EdgeCapacity}/{GroupCapacity} open={OpenCount}/{CheckCount} " +
            $"schemaSha256={SchemaSha256 ?? "test"} pendingSha256={PendingSha256 ?? "test"}";
    }
}
