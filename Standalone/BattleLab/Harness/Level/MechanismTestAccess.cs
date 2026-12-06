using System.Runtime.CompilerServices;

// Synthetic gates are available only to the contract-test assembly. Production
// resolves a file-backed gate with the complete pending/evidence checks.
[assembly: InternalsVisibleTo("MechanismsContract")]
