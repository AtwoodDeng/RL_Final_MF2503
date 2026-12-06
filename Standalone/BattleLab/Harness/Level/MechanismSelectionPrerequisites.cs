using System;
using System.Linq;
using FrameSyncBattle;

namespace P10Battle.Harness.Mechanisms
{
    public static class MechanismSelectionPrerequisites
    {
        // These are global selection-membership predicates, not references to
        // effects that should be expanded or granted again.
        public static void Export(MechanismGraphBuilder b, MechanismDefinitionBuilder definitions,
            int selection, string config, bool classAlias, string path)
        {
            if (string.IsNullOrWhiteSpace(config)) return;
            foreach (var token in config.Split('|').Select(x => x.Trim()).Where(x => x.Length > 0 && x != "§"))
            {
                if (classAlias && token.StartsWith("SS_", StringComparison.Ordinal) && token.Length > 3)
                {
                    int any = b.Node("SelectionMembershipRule", path);
                    b.Category(any, "selectionMembershipMode", "AnyOf", new[] { "AnyOf" },
                        "P10Ext.ContainsSsKey: exact token OR stripped SS_ token");
                    b.Edge(any, definitions.Resolve("selectionIdentity", token, path), "matchesPickedSelection");
                    b.Edge(any, definitions.Resolve("selectionIdentity", token.Substring(3), path), "matchesPickedSelection");
                    b.Edge(selection, any, "requiresAllPickedSelection");
                }
                else b.Edge(selection, definitions.Resolve("selectionIdentity", token, path), "requiresAllPickedSelection");
            }
        }
    }
}
