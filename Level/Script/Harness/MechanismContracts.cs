using System;
using System.Collections.Generic;
using System.Linq;

namespace P10Battle.Harness.Mechanisms
{
    public sealed class MechanismException : Exception
    {
        public string Code { get; }
        public string SourcePath { get; }
        public MechanismException(string code, string path, string message) : base(message)
        { Code = code; SourcePath = path; }
    }
    public sealed class MechanismIssue
    {
        public string Code, Path, Message;
    }
    public sealed class MechanismNode
    {
        public string Kind;
        public SortedDictionary<string, string> Categories = new(StringComparer.Ordinal);
        public SortedDictionary<string, double> Values = new(StringComparer.Ordinal);
    }
    public sealed class MechanismEdge
    {
        public int Source, Target;
        public string Kind;
        public SortedDictionary<string, double> Values = new(StringComparer.Ordinal);
    }
    public sealed class MechanismGroup
    {
        public int Node, Group;
        public SortedDictionary<string, double> Values = new(StringComparer.Ordinal);
    }
    public sealed class MechanismGraph
    {
        public string Status = "Incomplete";
        public List<string> Unsupported = new();
        public List<MechanismNode> Nodes = new();
        public List<MechanismEdge> Edges = new();
        public List<MechanismGroup> Groups = new();
        public object Audit;
    }
    // One builder per decision. Audit paths are not model fields.
    public sealed class MechanismGraphBuilder
    {
        public readonly MechanismGraph Graph = new();
        public readonly List<MechanismIssue> Issues = new();
        public readonly Dictionary<int, string> Sources = new();
        public readonly MechanismRegistry Registry = new();
        private readonly HashSet<(int, int)> memberships = new();

        public int Node(string kind, string source)
        {
            int id = Graph.Nodes.Count;
            Graph.Nodes.Add(new MechanismNode { Kind = kind });
            Sources[id] = source;
            Registry.NodeKind(kind);
            return id;
        }
        public void Number(int node, string name, double value, string source, string unit = "CoreRaw", string scale = "signed_log")
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new MechanismException("InvalidNumber", source, "Non-finite mechanism number");
            Registry.Numeric(name, Graph.Nodes[node].Kind, source, unit, scale);
            Graph.Nodes[node].Values.Add(name, value);
        }
        public void Category(int node, string name, string value, IEnumerable<string> domain, string source)
        {
            var values = domain.ToArray();
            if (!values.Contains(value)) throw new MechanismException("UnknownEnum", source, value);
            Registry.Category(name, Graph.Nodes[node].Kind, source, values);
            Graph.Nodes[node].Categories.Add(name, value);
        }
        public void EnumValue<T>(int node, string name, T value, string source) where T : struct, Enum
        {
            if (!Enum.IsDefined(typeof(T), value)) throw new MechanismException("UnknownEnum", source, value.ToString());
            Category(node, name, value.ToString(), Enum.GetNames(typeof(T)), source);
        }
        public void FlagValue<T>(int node, string prefix, T value, string source) where T : struct, Enum
        {
            ulong bits = Convert.ToUInt64(value), allowed = 0;
            foreach (T flag in Enum.GetValues(typeof(T))) allowed |= Convert.ToUInt64(flag);
            if ((bits & ~allowed) != 0) throw new MechanismException("UnknownEnum", source, "Unknown flag bits");
            foreach (T flag in Enum.GetValues(typeof(T)))
            {
                ulong bit = Convert.ToUInt64(flag);
                if (bit != 0 && (bit & (bit - 1)) == 0)
                    Number(node, prefix + "." + flag, (bits & bit) != 0 ? 1 : 0, source, "boolean", "identity");
            }
        }
        public void Edge(int source, int target, string kind, int? ordinal = null)
        {
            if (source < 0 || target < 0 || source >= Graph.Nodes.Count || target >= Graph.Nodes.Count)
                throw new MechanismException("DanglingReference", kind, "Invalid local node index");
            AddEdge(source, target, kind, ordinal);
            AddEdge(target, source, kind + "Inverse", ordinal);
        }
        private void AddEdge(int source, int target, string kind, int? ordinal)
        {
            Registry.Relation(kind);
            Graph.Edges.Add(new MechanismEdge { Source = source, Target = target, Kind = kind,
                Values = new() { ["hasOrdinal"] = ordinal.HasValue ? 1 : 0, ["ordinal"] = ordinal ?? 0 } });
        }
        public void Group(int node, int group, bool root)
        {
            if (group < 0 || group > 11 || node < 0 || node >= Graph.Nodes.Count)
                throw new MechanismException("InvalidGroup", "groups", "Invalid member");
            if (!memberships.Add((node, group)))
            {
                if (root) Graph.Groups.Single(x => x.Node == node && x.Group == group).Values["rootInstanceCount"] = 1;
                return;
            }
            Graph.Groups.Add(new MechanismGroup { Node = node, Group = group,
                Values = new() { ["rootInstanceCount"] = root ? 1 : 0 } });
        }
        public void Issue(string code, string path, string message)
        { Issues.Add(new MechanismIssue { Code = code, Path = path, Message = message }); }
        /// <summary>
        /// Close the graph. "Complete" is a positive claim, so it needs positive evidence: a
        /// frozen contract must be loaded, the observed field/kind vocabulary must fit it,
        /// occupancy must fit its capacities, and no registered blocker may still be open.
        /// Without a contract the graph stays Incomplete for that stated reason, which is what
        /// the audit path wants.
        /// </summary>
        public void Finish(MechanismGate gate)
        {
            Gate = gate;
            if (gate == null)
                Issue("RegistryNotFrozen", "schema",
                    "No frozen mechanism field contract loaded; point P10_MECHANISM_SCHEMA at configs/mechanism_fields.json");
            else gate.Verify(Graph, Registry, (code, path, message) => Issue(code, path, message));
            Graph.Unsupported = Issues.Select(x => x.Code + ": " + x.Message)
                .Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
            Graph.Status = Issues.Count == 0 ? "Complete" : "Incomplete";
        }
        public MechanismGate Gate { get; private set; }
        public void Try(string path, Action action)
        {
            try { action(); }
            catch (MechanismException e) { Issue(e.Code, e.SourcePath.StartsWith(path, StringComparison.Ordinal)
                ? e.SourcePath : path + " -> " + e.SourcePath, e.Message); }
            catch (FormatException e) { Issue("MalformedConfig", path, e.Message); }
            catch (OverflowException e) { Issue("InvalidNumber", path, e.Message); }
        }
    }
}
