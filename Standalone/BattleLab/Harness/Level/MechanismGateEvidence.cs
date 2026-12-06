using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace P10Battle.Harness.Mechanisms
{
    // Validates the provenance of an explicit sign-off, not the scientific quality of
    // its conclusions. Independent signal/event checks remain separate training gates.
    internal static class MechanismGateEvidence
    {
        internal static readonly string[] RequiredIds = {
            "fieldCoverage", "runtimeVisibility", "historyAndEligibility",
            "groupBinding", "coreEffectVerification", "capacityProof"
        };

        internal static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

        internal static void Validate(JsonElement pending, string pendingPath, string schemaHash)
        {
            if (Text(pending, "version") != "mechanism_pending_v1" ||
                !pending.TryGetProperty("checks", out var rows) || rows.ValueKind != JsonValueKind.Array)
                throw Bad(pendingPath, "Expected mechanism_pending_v1 and a checks array");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in rows.EnumerateArray())
            {
                string id = Text(row, "id"), status = Text(row, "status");
                if (id == null || !RequiredIds.Contains(id) || !ids.Add(id))
                    throw Bad(pendingPath, "Unknown or duplicate check id: " + id);
                if (Text(row, "code") != "MechanismGateOpen:" + id)
                    throw Bad(pendingPath, "Check code does not match id: " + id);
                if (status != "open" && status != "blocked" && status != "verified")
                    throw Bad(pendingPath, "Unknown status for " + id + ": " + status);
                if (status == "verified") VerifyEvidence(row, id, pendingPath, schemaHash);
            }
            if (!ids.SetEquals(RequiredIds))
                throw Bad(pendingPath, "Missing required checks: " + string.Join(",", RequiredIds.Where(id => !ids.Contains(id))));
        }

        static void VerifyEvidence(JsonElement row, string id, string pendingPath, string schemaHash)
        {
            if (string.IsNullOrWhiteSpace(Text(row, "evidence")) ||
                !row.TryGetProperty("evidenceArtifact", out var reference))
                throw Bad(pendingPath, "Verified check requires a summary and evidenceArtifact: " + id);
            var (path, bytes) = ReadPinned(reference, Path.GetDirectoryName(pendingPath));
            using var document = JsonDocument.Parse(bytes);
            var proof = document.RootElement;
            if (Text(proof, "version") != "mechanism_evidence_v1" || Text(proof, "checkId") != id ||
                Text(proof, "status") != "PASS" || Text(proof, "schemaSha256") != schemaHash)
                throw Bad(path, "Evidence version, check id, verdict or schema hash mismatch: " + id);
            // Evidence must bind the source/runtime inputs AND the measured/reviewed
            // outputs. A prose sentence or an unversioned file is not a sign-off.
            foreach (string field in new[] { "inputs", "artifacts" })
            {
                if (!proof.TryGetProperty(field, out var files) || files.ValueKind != JsonValueKind.Array || files.GetArrayLength() == 0)
                    throw Bad(path, "Evidence needs nonempty " + field);
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var file in files.EnumerateArray())
                {
                    var pinned = ReadPinned(file, Path.GetDirectoryName(path));
                    if (string.Equals(path, pinned.path, StringComparison.OrdinalIgnoreCase) || !seen.Add(pinned.path))
                        throw Bad(path, "Duplicate or self-referencing evidence file");
                }
            }
        }

        static (string path, byte[] bytes) ReadPinned(JsonElement reference, string directory)
        {
            string relative = Text(reference, "path"), hash = Text(reference, "sha256");
            if (string.IsNullOrWhiteSpace(relative) || hash == null || hash.Length != 64 || !hash.All(Uri.IsHexDigit))
                throw Bad(directory, "Pinned file needs path and SHA256");
            string path = Path.GetFullPath(Path.Combine(directory, relative));
            if (!File.Exists(path)) throw Bad(path, "Evidence file does not exist");
            byte[] bytes = File.ReadAllBytes(path);
            if (!string.Equals(hash, Hash(bytes), StringComparison.OrdinalIgnoreCase))
                throw Bad(path, "Evidence file hash mismatch");
            return (path, bytes);
        }

        static string Text(JsonElement row, string name) => row.ValueKind == JsonValueKind.Object &&
            row.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        static MechanismException Bad(string path, string message) => new("InvalidMechanismGate", path, message);
    }
}
