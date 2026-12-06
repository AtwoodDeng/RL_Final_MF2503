using System;
using System.Collections.Generic;
using System.Linq;

namespace P10Battle.Harness.Mechanisms
{
    // Describes explicit converter output, never fits a vocabulary from game IDs.
    // Observed fields are audit evidence only until static closure/capacities pass.
    public sealed class MechanismRegistry
    {
        public sealed class Field
        {
            public string Unit, Scale;
            public SortedSet<string> Sources = new(StringComparer.Ordinal), Kinds = new(StringComparer.Ordinal);
            public string[] Values;
            public Dictionary<string, int> Occurrences = new();
        }
        public readonly SortedSet<string> NodeKinds = new(StringComparer.Ordinal), EdgeKinds = new(StringComparer.Ordinal);
        public readonly SortedDictionary<string, Field> NumericFields = new(StringComparer.Ordinal), Categories = new(StringComparer.Ordinal);
        private readonly Dictionary<string, int> nodeCounts = new();
        public void NodeKind(string kind)
        { NodeKinds.Add(kind); nodeCounts[kind] = nodeCounts.TryGetValue(kind, out int n) ? n + 1 : 1; }
        private static void Seen(Field field, string kind)
        { field.Occurrences[kind] = field.Occurrences.TryGetValue(kind, out int n) ? n + 1 : 1; }
        private bool Required(Field field) => field.Kinds.All(k => field.Occurrences[k] == nodeCounts[k]);
        public void Relation(string kind) => EdgeKinds.Add(kind);
        public void Numeric(string name, string kind, string source, string unit, string scale)
        {
            if (!NumericFields.TryGetValue(name, out var f)) NumericFields.Add(name, f = new Field { Unit = unit, Scale = scale });
            if (f.Unit != unit || f.Scale != scale) throw new MechanismException("RegistryConflict", source, name);
            f.Sources.Add(source); f.Kinds.Add(kind);
            Seen(f, kind);
        }
        public void Category(string name, string kind, string source, string[] values)
        {
            var ordered = values.OrderBy(x => x, StringComparer.Ordinal).ToArray();
            if (!Categories.TryGetValue(name, out var f)) Categories.Add(name, f = new Field { Values = ordered });
            if (!f.Values.SequenceEqual(ordered)) throw new MechanismException("RegistryConflict", source, name);
            f.Sources.Add(source); f.Kinds.Add(kind);
            Seen(f, kind);
        }
        public object Export() => new {
            status = "ObservedNotFrozen", nodeKinds = NodeKinds, edgeKinds = EdgeKinds,
            categories = Categories.ToDictionary(x => x.Key, x => new {
                values = x.Value.Values, sources = x.Value.Sources, kinds = x.Value.Kinds, required = Required(x.Value) }),
            numericFields = NumericFields.ToDictionary(x => x.Key, x => new {
                unit = x.Value.Unit, scale = x.Value.Scale, sources = x.Value.Sources, kinds = x.Value.Kinds, required = Required(x.Value) }),
            edgeFields = new[] { "hasOrdinal", "ordinal" }, groupFields = new[] { "rootInstanceCount" }
        };
    }
}
