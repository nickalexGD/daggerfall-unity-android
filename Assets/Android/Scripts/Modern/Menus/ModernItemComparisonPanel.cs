// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Legacy stub. The Phase 1 side-by-side LOOT/SELECTED vs EQUIPPED comparison card
    /// lives in <see cref="InventoryGamepadNav"/> (ParentPanel letterbox / dock strip) so it
    /// never overlaps INFO/EQUIP/REMOVE or the classic itemInfoPanel.
    /// Kept so existing scene/bootstrap references remain harmless no-ops.
    /// </summary>
    public class ModernItemComparisonPanel : MonoBehaviour
    {
        void Update()
        {
            // Intentionally empty — InventoryGamepadNav owns the comparison card.
        }
    }
}
