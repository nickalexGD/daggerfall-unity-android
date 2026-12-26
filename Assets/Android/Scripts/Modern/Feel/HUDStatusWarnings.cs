// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Silent-killer HUD warning pills (disease / poison / low gear / overencumbered)
    /// plus gentle town-arrival reminders. Throttled polling, zero per-frame allocations
    /// in the steady state. Scaled via FoldableLayoutAdapter for Z Fold 8.
    /// </summary>
    public class HUDStatusWarnings : MonoBehaviour
    {
        public static HUDStatusWarnings Instance { get; private set; }

        const float PollInterval = 0.75f;
        const int LowGearThresholdPercent = 25;

        static readonly Color ColorDiseased = new Color(0xB8 / 255f, 0x32 / 255f, 0x32 / 255f, 0.92f);
        static readonly Color ColorPoisoned = new Color(0x2F / 255f, 0x8F / 255f, 0x46 / 255f, 0.92f);
        static readonly Color ColorLowGear = new Color(0xC9 / 255f, 0x8A / 255f, 0x2B / 255f, 0.92f);
        static readonly Color ColorOverencumbered = new Color(0xB8 / 255f, 0x73 / 255f, 0x33 / 255f, 0.92f);

        // Armor + weapon equip slots worth durability checks
        static readonly EquipSlots[] GearSlots =
        {
            EquipSlots.Head,
            EquipSlots.RightArm,
            EquipSlots.LeftArm,
            EquipSlots.ChestArmor,
            EquipSlots.Gloves,
            EquipSlots.LegsArmor,
            EquipSlots.Feet,
            EquipSlots.RightHand,
            EquipSlots.LeftHand,
        };

        float nextPoll;
        bool diseased;
        bool poisoned;
        bool lowGear;
        bool overencumbered;
        string lowGearItemName = string.Empty;

        bool wasDiseased;
        bool wasPoisoned;
        bool wasLowGear;

        // Town reminder: fire once per location-rect entry while warning active
        int lastTownReminderMapId = int.MinValue;
        bool townReminderArmed;

        GUIStyle pillStyle;
        Texture2D pixel;

        void Awake()
        {
            Instance = this;
            pixel = Texture2D.whiteTexture;
        }

        void OnEnable()
        {
            PlayerGPS.OnEnterLocationRect += OnEnterLocationRect;
            PlayerGPS.OnExitLocationRect += OnExitLocationRect;
            PlayerEnterExit.OnTransitionExterior += OnTransitionExterior;
        }

        void OnDisable()
        {
            PlayerGPS.OnEnterLocationRect -= OnEnterLocationRect;
            PlayerGPS.OnExitLocationRect -= OnExitLocationRect;
            PlayerEnterExit.OnTransitionExterior -= OnTransitionExterior;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        void Update()
        {
            if (Time.unscaledTime < nextPoll)
                return;
            nextPoll = Time.unscaledTime + PollInterval;
            PollStatus();
        }

        void PollStatus()
        {
            if (GameManager.Instance == null || !GameManager.Instance.IsPlayingGame())
            {
                diseased = poisoned = lowGear = overencumbered = false;
                return;
            }

            PlayerEntity player = GameManager.Instance.PlayerEntity;
            if (player == null)
                return;

            // Diseases / poisons via effect manager
            var effects = GameManager.Instance.PlayerEffectManager;
            diseased = effects != null && effects.DiseaseCount > 0;
            poisoned = effects != null && effects.PoisonCount > 0;

            // Encumbrance
            overencumbered = player.CarriedWeight > player.MaxEncumbrance + 0.001f;

            // Low gear (weapon or any armor piece under threshold)
            lowGear = false;
            lowGearItemName = string.Empty;
            ItemEquipTable table = player.ItemEquipTable;
            if (table != null)
            {
                for (int i = 0; i < GearSlots.Length; i++)
                {
                    DaggerfallUnityItem item = table.GetItem(GearSlots[i]);
                    if (item == null || item.maxCondition <= 0)
                        continue;
                    if (item.ItemGroup != ItemGroups.Weapons && item.ItemGroup != ItemGroups.Armor)
                        continue;
                    if (item.ConditionPercentage < LowGearThresholdPercent)
                    {
                        lowGear = true;
                        lowGearItemName = item.LongName;
                        break;
                    }
                }
            }

            // Edge-detect toasts (one-shot per contraction / damage episode)
            if (diseased && !wasDiseased)
                ModernQuestToast.Show("Contracted a disease — visit a Temple or cast Cure Disease", 5.5f);
            if (poisoned && !wasPoisoned)
                ModernQuestToast.Show("You've been poisoned — seek a Temple or Cure Poison", 5.5f);
            if (lowGear && !wasLowGear && !string.IsNullOrEmpty(lowGearItemName))
                ModernQuestToast.Show(string.Format("Your {0} is nearly broken — repair it soon", lowGearItemName), 5.5f);

            wasDiseased = diseased;
            wasPoisoned = poisoned;
            wasLowGear = lowGear;

            MaybeTownArrivalReminder();
        }

        void OnEnterLocationRect(DFLocation location)
        {
            townReminderArmed = true;
        }

        void OnExitLocationRect()
        {
            townReminderArmed = false;
        }

        void OnTransitionExterior(PlayerEnterExit.TransitionEventArgs args)
        {
            // Leaving a building onto town streets — allow reminder if still in town
            townReminderArmed = true;
        }

        void MaybeTownArrivalReminder()
        {
            if (!townReminderArmed)
                return;
            if (!diseased && !lowGear)
                return;

            var gps = GameManager.Instance != null ? GameManager.Instance.PlayerGPS : null;
            if (gps == null || !gps.IsPlayerInTown(mustBeInLocationRect: true, mustBeOutside: true))
                return;

            int mapId = gps.CurrentMapID;
            if (mapId == lastTownReminderMapId)
            {
                townReminderArmed = false;
                return;
            }

            lastTownReminderMapId = mapId;
            townReminderArmed = false;

            if (diseased)
                ModernQuestToast.Show("Reminder: You're diseased — visit a Temple before fast-traveling", 5.2f);
            else if (lowGear && !string.IsNullOrEmpty(lowGearItemName))
                ModernQuestToast.Show(string.Format("Reminder: Your {0} needs repair — find a smith", lowGearItemName), 5.2f);
            else if (lowGear)
                ModernQuestToast.Show("Reminder: Your gear needs repair — find a smith", 5.2f);
        }

        void OnGUI()
        {
            if (!diseased && !poisoned && !lowGear && !overencumbered)
                return;
            if (GameManager.Instance == null || !GameManager.Instance.IsPlayingGame())
                return;
            if (GameManager.IsGamePaused)
                return;

            if (DaggerfallUI.UIManager != null)
            {
                var top = DaggerfallUI.UIManager.TopWindow;
                if (top != null && !(top is DaggerfallHUD))
                    return;
            }

            if (pillStyle == null)
            {
                pillStyle = new GUIStyle(GUI.skin.label);
                pillStyle.alignment = TextAnchor.MiddleCenter;
                pillStyle.fontStyle = FontStyle.Bold;
                pillStyle.normal.textColor = new Color(1f, 0.97f, 0.92f, 0.98f);
                pillStyle.wordWrap = false;
            }

            float dpiScale = Mathf.Clamp(Screen.dpi > 1f ? Screen.dpi / 160f : 1f, 0.85f, 2.2f);
            float hudScale = FoldableLayoutAdapter.HudScale;
            bool unfolded = FoldableLayoutAdapter.IsUnfolded;
            float safeX = FoldableLayoutAdapter.SafeInsets.x;
            float safeY = FoldableLayoutAdapter.SafeInsets.y;

            // Top-left, below vitals / compass — never overlap quest tracker (right) or target HP (center)
            float left = Mathf.Max(8f * dpiScale, safeX * (Screen.width / 320f) * 0.35f);
            // Classic compass / vitals occupy the top band when HUDGoesOnTop
            float topY = Screen.height * (unfolded ? 0.105f : 0.118f) + safeY * (Screen.height / 200f) * 0.25f;
            float pillH = Mathf.Max(18f, Screen.height * 0.022f * hudScale);
            float gap = Mathf.Max(4f, 5f * dpiScale * hudScale);
            pillStyle.fontSize = Mathf.RoundToInt(Screen.height * (unfolded ? 0.014f : 0.016f) * Mathf.Min(dpiScale, 1.5f) * hudScale);

            float y = topY;
            if (diseased)
                y = DrawPill(left, y, "DISEASED", ColorDiseased, pillH, gap, dpiScale, hudScale);
            if (poisoned)
                y = DrawPill(left, y, "POISONED", ColorPoisoned, pillH, gap, dpiScale, hudScale);
            if (lowGear)
                y = DrawPill(left, y, "LOW GEAR", ColorLowGear, pillH, gap, dpiScale, hudScale);
            if (overencumbered)
                y = DrawPill(left, y, "OVERENCUMBERED", ColorOverencumbered, pillH, gap, dpiScale, hudScale);
        }

        float DrawPill(float x, float y, string label, Color color, float height, float gap, float dpiScale, float hudScale)
        {
            Vector2 size = pillStyle.CalcSize(new GUIContent(label));
            float padX = 10f * dpiScale * hudScale;
            float w = size.x + padX * 2f;
            Rect r = new Rect(x, y, w, height);

            Color prev = GUI.color;
            // Soft shadow
            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            GUI.DrawTexture(new Rect(r.x + 1f, r.y + 1f, r.width, r.height), pixel);
            // Pill body
            GUI.color = color;
            GUI.DrawTexture(r, pixel);
            // Hairline top highlight
            GUI.color = new Color(1f, 1f, 1f, 0.18f);
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, 1f), pixel);
            GUI.color = prev;

            GUI.Label(r, label, pillStyle);
            return y + height + gap;
        }
    }
}
