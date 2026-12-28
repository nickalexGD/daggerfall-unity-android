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

        public void Bind(string contractId)
        {
            ContractId = contractId ?? string.Empty;
        }
    }
}
