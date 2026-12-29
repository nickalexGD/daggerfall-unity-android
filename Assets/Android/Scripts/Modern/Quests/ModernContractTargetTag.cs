// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Marks a spawned foe as belonging to a specific modern contract (hideout / camp).
    /// Kill credit uses this tag instead of dungeon location matching.
    /// </summary>
    public class ModernContractTargetTag : MonoBehaviour
    {
        public string ContractId;
        /// <summary>Named stakeout boss (completes NightfallStakeout when defeated).</summary>
        public bool IsNamedTarget;
        /// <summary>Escort / guard for specialist or stakeout (increments GuardsKilled).</summary>
        public bool IsGuard;

        public void Bind(string contractId)
        {
            ContractId = contractId ?? string.Empty;
            IsNamedTarget = false;
            IsGuard = false;
        }

        public void Bind(string contractId, bool namedTarget, bool guard)
        {
            ContractId = contractId ?? string.Empty;
            IsNamedTarget = namedTarget;
            IsGuard = guard;
        }
    }
}
