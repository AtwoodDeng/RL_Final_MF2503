using System;
using System.Collections.Generic;

namespace P10Battle.Harness
{
    // These are model-visible fields. Audit IDs and RNG state must never be added here.
    public sealed class ChoiceEffect
    {
        public string Kind = "None", Slot = "Main", Timing = "Immediate", Condition = "Always";
        public string Scope = "Roster", Property = "None", Reference = "", Status = "Valid";
        public int[] Targets = Array.Empty<int>();
        public int? Operation;
        public double Level, Value, Duration;
        public bool DetailsVisible = true;
        public SortedDictionary<string, double> Parameters = new SortedDictionary<string, double>();
        // Process-local source, not wire/model data. Avoid reconstructing mechanisms
        // from V2's static definition hash for Adventure and resolved Scout rewards.
        [System.Text.Json.Serialization.JsonIgnore]
        public FrameSyncBattle.SS_SkillData? MechanismSource;
    }
    public sealed class SemanticCandidate
    {
        public string ActionKind = "ChooseCard", Category = "Unknown", TargetKind = "None";
        public int DirectionType, TargetType;
        public double? Rarity;
        public int[] Targets = Array.Empty<int>();
        public List<ChoiceEffect> Effects = new List<ChoiceEffect>();
    }
    public sealed class SemanticDecision
    {
        public string Version = "level_structured_v2", VisibilityVersion = "public_events_v2";
        public string EventPhase;
        public int RoundIndex, RoundLimit;
        public int DirectionType, TargetType;
        public string TargetKind = "None";
        public double? DirectionRarity, RiskProbability;
        // Selected public Combo entry, bound to stable roster slots. Local to V3
        // conversion so older semantic wire contracts remain unchanged.
        [System.Text.Json.Serialization.JsonIgnore]
        public int[] DirectionTargets = Array.Empty<int>();
        // TotalWave includes scheduled hidden events: it is NOT asserted player-visible here.
        public bool TotalWaveVisible;
        public List<SemanticCandidate> Candidates = new List<SemanticCandidate>();
        public List<ChoiceEffect> Banked = new List<ChoiceEffect>();
        public List<ChoiceEffect> Persistent = new List<ChoiceEffect>();
        public List<string> Selected = new List<string>();
        public List<string> TeamSkills = new List<string>();
        public List<string> Unsupported = new List<string>();
    }
}
