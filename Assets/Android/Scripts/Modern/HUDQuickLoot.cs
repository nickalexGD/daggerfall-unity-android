// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Fallout-style non-pausing quick loot list beside the crosshair.
    /// </summary>
    public class HUDQuickLoot : Panel
    {
        public static HUDQuickLoot Instance { get; private set; }
        public static bool IsVisible { get { return Instance != null && Instance.contentVisible && Instance.activeLoot != null; } }
        public static DaggerfallLoot ActiveLoot { get { return Instance != null ? Instance.activeLoot : null; } }

        /// <summary>
        /// True while Rest/SmartMap must stay suppressed after Quick Loot used D-Pad Up/Down
        /// (held through release, or briefly after close).
        /// </summary>
        public static bool SuppressRestUntilRelease { get; private set; }
        public static bool SuppressMapRestActive
        {
            get
            {
                return IsVisible
                    || SuppressRestUntilRelease
                    || (SuppressRestTimer > 0f && Time.unscaledTime < SuppressRestTimer);
            }
        }
        static float SuppressRestTimer;

        // Taking the last item hides Quick Loot while A / X is still held. Without a latch the same press
        // reaches the world as Activate / Inventory on release and flashes the full Inventory window.
        const float TakeSuppressSeconds = 0.25f;
        static bool takeALatch;
        static bool takeXLatch;
        static float takeSuppressUntil;

        /// <summary>True while the A press that took loot must not also Activate the world.</summary>
        public static bool SuppressActivateAfterTake
        {
            get { return takeALatch && IsTakePressActive(AndroidXboxGamepadAdapter.IdxA); }
        }

        /// <summary>True while the X press that took all loot must not also open Inventory.</summary>
        public static bool SuppressInventoryAfterTake
        {
            get { return takeXLatch && IsTakePressActive(AndroidXboxGamepadAdapter.IdxX); }
        }

        static bool IsTakePressActive(int button)
        {
            return Time.unscaledTime < takeSuppressUntil || AndroidXboxGamepadAdapter.GetButton(button);
        }

        bool contentVisible;
        bool dpadDownLatch;
        bool dpadUpLatch;

        readonly Panel listBg = new Panel();
        readonly TextLabel titleLabel = new TextLabel();
        readonly List<TextLabel> rowLabels = new List<TextLabel>(12);
        readonly TextLabel hintLabel = new TextLabel();

        const int VisibleRows = 8;
        const float BasePanelWidth = 130f;
        const float MaxPanelWidth = 210f;
        const float PanelRightEdge = 305f; // keep comfortably inside native 320
        const float PanelY = 70f;
        const float PanelHeight = 90f;
        const float BaseRowTextScale = 0.7f;
        const float MinRowTextScale = 0.52f;

        DaggerfallLoot activeLoot;
        int highlight;
        int scrollOffset;
        readonly List<DaggerfallUnityItem> cachedItems = new List<DaggerfallUnityItem>(16);

        public HUDQuickLoot()
        {
            Instance = this;
            HorizontalAlignment = HorizontalAlignment.None;
            VerticalAlignment = VerticalAlignment.None;
            Position = new Vector2(PanelRightEdge - BasePanelWidth, PanelY);
            Size = new Vector2(BasePanelWidth, PanelHeight);
            BackgroundColor = Color.clear;

            listBg.Position = Vector2.zero;
            listBg.Size = Size;
            listBg.BackgroundColor = new Color(0.03f, 0.04f, 0.07f, 0.82f);
            Components.Add(listBg);

            titleLabel.Position = new Vector2(4, 2);
            titleLabel.Size = new Vector2(BasePanelWidth - 8f, 10);
            titleLabel.TextScale = 0.75f;
            titleLabel.TextColor = new Color(0.95f, 0.9f, 0.7f);
            titleLabel.ShadowColor = Color.clear;
            Components.Add(titleLabel);

            for (int i = 0; i < VisibleRows; i++)
            {
                var row = new TextLabel();
                row.Position = new Vector2(6, 14 + i * 8);
                row.Size = new Vector2(BasePanelWidth - 12f, 8);
                row.TextScale = BaseRowTextScale;
                row.TextColor = new Color(0.9f, 0.9f, 0.88f);
                row.ShadowColor = Color.clear;
                row.WrapText = false;
                rowLabels.Add(row);
                Components.Add(row);
            }

            hintLabel.Position = new Vector2(4, 80);
            hintLabel.Size = new Vector2(BasePanelWidth - 8f, 8);
            hintLabel.TextScale = 0.6f;
            hintLabel.TextColor = new Color(0.65f, 0.7f, 0.75f);
            hintLabel.ShadowColor = Color.clear;
            hintLabel.Text = "[A] Take  [X] All  [Y] Full";
            Components.Add(hintLabel);

            // Outer panel stays Enabled so Update() always runs; hide via children.
            Enabled = true;
            SetContentVisible(false);
        }

        void SetContentVisible(bool show)
        {
            contentVisible = show;
            listBg.Enabled = show;
            titleLabel.Enabled = show;
            hintLabel.Enabled = show;
            for (int i = 0; i < rowLabels.Count; i++)
                rowLabels[i].Enabled = show;
        }

        public override void Update()
        {
            base.Update();
            UpdateRestSuppressLatch();
            UpdateTakeSuppressLatch();

            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableQuickLoot)
            {
                Clear();
                return;
            }

            if (GameManager.IsGamePaused || GameManager.Instance == null)
            {
                Clear();
                return;
            }

            if (DaggerfallUI.UIManager != null)
            {
                var top = DaggerfallUI.UIManager.TopWindow;
                if (top != null && !(top is UserInterfaceWindows.DaggerfallHUD))
                {
                    Clear();
                    return;
                }
            }

            DaggerfallLoot loot = FindLookLoot();
            if (loot == null || loot.Items == null || loot.Items.Count == 0)
            {
                Clear();
                return;
            }

            if (activeLoot != loot)
            {
                activeLoot = loot;
                highlight = 0;
                scrollOffset = 0;
            }

            RebuildCache();
            if (cachedItems.Count == 0)
            {
                Clear();
                return;
            }

            SetContentVisible(true);
            titleLabel.Text = string.IsNullOrEmpty(loot.entityName) ? "Loot" : loot.entityName;
            if (highlight >= cachedItems.Count)
                highlight = cachedItems.Count - 1;
            if (highlight < 0) highlight = 0;
            EnsureHighlightVisible();

            // Widen panel to fit the longest visible full LongName (no ellipsis truncation).
            ApplyDynamicWidth();

            float rowMaxW = Mathf.Max(8f, Size.x - 12f);
            for (int i = 0; i < rowLabels.Count; i++)
            {
                int itemIndex = scrollOffset + i;
                if (itemIndex >= cachedItems.Count)
                {
                    rowLabels[i].Text = string.Empty;
                    continue;
                }
                bool sel = itemIndex == highlight;
                string prefix = sel ? "> " : "  ";
                // Subtle scroll indicators when more items exist above/below the window
                if (i == 0 && scrollOffset > 0)
                    prefix = sel ? ">↑" : " ↑";
                else if (i == VisibleRows - 1 && scrollOffset + VisibleRows < cachedItems.Count)
                    prefix = sel ? ">↓" : " ↓";

                string fullName = cachedItems[itemIndex].LongName ?? string.Empty;
                string line = prefix + fullName;
                rowLabels[i].TextColor = sel ? new Color(1f, 0.92f, 0.55f) : new Color(0.88f, 0.88f, 0.86f);
                rowLabels[i].Size = new Vector2(rowMaxW, 8);
                FitRowText(rowLabels[i], line, rowMaxW);
            }

            HandleInput();
        }

        void ApplyDynamicWidth()
        {
            float longest = 0f;
            // Estimate glyph width at base scale; refine with live TextWidth after assign.
            for (int i = 0; i < rowLabels.Count; i++)
            {
                int itemIndex = scrollOffset + i;
                if (itemIndex >= cachedItems.Count)
                    continue;
                string name = cachedItems[itemIndex].LongName ?? string.Empty;
                // "> " prefix (~2 chars) + name; ~5.2 px/char at 0.7 scale is a safe native estimate.
                float est = (name.Length + 2) * 5.2f * BaseRowTextScale;
                if (est > longest)
                    longest = est;
            }

            float contentW = longest + 14f; // padding for margins
            float panelW = Mathf.Clamp(contentW, BasePanelWidth, MaxPanelWidth);
            float panelX = PanelRightEdge - panelW;
            if (panelX < 4f)
                panelX = 4f;

            Position = new Vector2(panelX, PanelY);
            Size = new Vector2(panelW, PanelHeight);
            listBg.Size = Size;
            titleLabel.Size = new Vector2(panelW - 8f, 10);
            hintLabel.Size = new Vector2(panelW - 8f, 8);
        }

        static void FitRowText(TextLabel label, string line, float maxWidth)
        {
            if (label == null)
                return;

            float scale = BaseRowTextScale;
            label.TextScale = scale;
            label.Text = line ?? string.Empty;

            // Prefer full name at base scale; if an unusually long enchanted name still
            // exceeds the max panel width, gently reduce TextScale (never append "...").
            float width = label.TextWidth > 0
                ? label.TextWidth
                : (line != null ? line.Length : 0) * 5.2f * scale;
            if (width > maxWidth && width > 0.01f && maxWidth > 8f)
            {
                scale = Mathf.Max(MinRowTextScale, scale * (maxWidth / width));
                label.TextScale = scale;
                label.Text = line ?? string.Empty;
            }

            // Last resort: wrap cleanly instead of truncating with ellipsis.
            if (label.TextWidth > maxWidth + 1f)
            {
                label.WrapText = true;
                label.WrapWords = true;
                label.MaxWidth = Mathf.Max(8, (int)maxWidth);
                label.Text = line ?? string.Empty;
            }
            else
            {
                label.WrapText = false;
                label.WrapWords = false;
                label.MaxWidth = -1;
            }
        }

        void EnsureHighlightVisible()
        {
            if (cachedItems.Count <= VisibleRows)
            {
                scrollOffset = 0;
                return;
            }

            if (highlight < scrollOffset)
                scrollOffset = highlight;
            else if (highlight >= scrollOffset + VisibleRows)
                scrollOffset = highlight - VisibleRows + 1;

            int maxOffset = Mathf.Max(0, cachedItems.Count - VisibleRows);
            if (scrollOffset < 0) scrollOffset = 0;
            if (scrollOffset > maxOffset) scrollOffset = maxOffset;
        }

        void HandleInput()
        {
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp))
            {
                highlight = (highlight - 1 + cachedItems.Count) % cachedItems.Count;
                EnsureHighlightVisible();
                SuppressMapRest();
            }
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown))
            {
                highlight = (highlight + 1) % cachedItems.Count;
                EnsureHighlightVisible();
                SuppressMapRest();
            }

            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA))
                TakeHighlighted();
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxX))
                TakeAll();
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxY))
                OpenFullLoot();
        }

        void UpdateRestSuppressLatch()
        {
            // Latch Rest/SmartMap from the frame D-Pad went down while Quick Loot was visible
            // until that D-Pad direction is fully released (plus a short cooldown).
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown) && IsVisible)
                dpadDownLatch = true;
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadUp) && IsVisible)
                dpadUpLatch = true;

            if (dpadDownLatch && !AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadDown))
                dpadDownLatch = false;
            if (dpadUpLatch && !AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadUp))
                dpadUpLatch = false;

            SuppressRestUntilRelease = dpadDownLatch || dpadUpLatch
                || (AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadDown) && IsVisible)
                || (AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadUp) && IsVisible);
        }

        static void LatchTakePress(ref bool latch)
        {
            latch = true;
            takeSuppressUntil = Time.unscaledTime + TakeSuppressSeconds;
        }

        static void UpdateTakeSuppressLatch()
        {
            if (takeALatch && !IsTakePressActive(AndroidXboxGamepadAdapter.IdxA))
                takeALatch = false;
            if (takeXLatch && !IsTakePressActive(AndroidXboxGamepadAdapter.IdxX))
                takeXLatch = false;
        }

        void TakeHighlighted()
        {
            if (activeLoot == null || highlight < 0 || highlight >= cachedItems.Count)
                return;
            LatchTakePress(ref takeALatch);
            var player = GameManager.Instance.PlayerEntity;
            DaggerfallUnityItem item = cachedItems[highlight];
            if (GoldLootHelper.TryAbsorbGoldPieces(item, activeLoot.Items))
            {
                DaggerfallUI.AddHUDText(string.Format("{0} GP", item.stackCount));
                DaggerfallUI.Instance.PlayOneShot(SoundClips.GoldPieces);
            }
            else
            {
                player.Items.Transfer(item, activeLoot.Items);
                DaggerfallUI.AddHUDText(item.LongName);
                DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
            }
            RebuildCache();
            if (cachedItems.Count == 0)
            {
                if (activeLoot.ContainerType == LootContainerTypes.CorpseMarker)
                    DisableEmptyCorpse(activeLoot);
                Clear();
            }
        }

        void TakeAll()
        {
            if (activeLoot == null)
                return;
            LatchTakePress(ref takeXLatch);
            var player = GameManager.Instance.PlayerEntity;
            int gold = GoldLootHelper.AbsorbAllGoldPieces(activeLoot.Items);
            player.Items.TransferAll(activeLoot.Items);
            DaggerfallUI.AddHUDText(gold > 0 ? string.Format("Took all (+{0} GP)", gold) : "Took all");
            DaggerfallUI.Instance.PlayOneShot(gold > 0 ? SoundClips.GoldPieces : SoundClips.ButtonClick);
            if (activeLoot.Items.Count == 0 && activeLoot.ContainerType == LootContainerTypes.CorpseMarker)
                DisableEmptyCorpse(activeLoot);
            Clear();
        }

        void OpenFullLoot()
        {
            if (activeLoot == null)
                return;
            if (GameManager.Instance != null
                && ((GameManager.Instance.PlayerEntity != null && GameManager.Instance.PlayerEntity.CurrentHealth <= 0)
                    || (GameManager.Instance.PlayerDeath != null && GameManager.Instance.PlayerDeath.DeathInProgress)))
                return;
            DaggerfallUI.Instance.InventoryWindow.LootTarget = activeLoot;
            DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiOpenInventoryWindow);
            Clear();
        }

        void RebuildCache()
        {
            cachedItems.Clear();
            if (activeLoot == null || activeLoot.Items == null)
                return;
            for (int i = 0; i < activeLoot.Items.Count; i++)
            {
                var item = activeLoot.Items.GetItem(i);
                if (item != null)
                    cachedItems.Add(item);
            }
        }

        void Clear()
        {
            bool wasVisible = contentVisible && activeLoot != null;
            activeLoot = null;
            SetContentVisible(false);
            highlight = 0;
            scrollOffset = 0;
            cachedItems.Clear();
            // Restore default footprint when hidden.
            Position = new Vector2(PanelRightEdge - BasePanelWidth, PanelY);
            Size = new Vector2(BasePanelWidth, PanelHeight);
            if (wasVisible)
                SuppressRestTimer = Time.unscaledTime + 0.35f;
        }

        DaggerfallLoot FindLookLoot()
        {
            Camera cam = GameManager.Instance.MainCamera;
            if (cam == null)
                return null;
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            RaycastHit hit;
            float dist = Mathf.Max(PlayerActivate.TreasureActivationDistance, PlayerActivate.CorpseActivationDistance);
            if (!Physics.Raycast(ray, out hit, dist + 0.35f, DFULayerMasks.CorporealMaskWithPlayerExcluded | (1 << LayerMask.NameToLayer("Ignore Raycast"))))
                return null;

            DaggerfallLoot loot = hit.transform.GetComponent<DaggerfallLoot>();
            if (loot == null)
                loot = hit.transform.GetComponentInParent<DaggerfallLoot>();
            if (loot == null)
                return null;

            // Skip shop shelves / house containers that need special handling
            if (loot.ContainerType == LootContainerTypes.ShopShelves
                || loot.ContainerType == LootContainerTypes.HouseContainers)
                return null;

            float max = loot.ContainerType == LootContainerTypes.CorpseMarker
                ? PlayerActivate.CorpseActivationDistance
                : PlayerActivate.TreasureActivationDistance;
            if (hit.distance > max + 0.1f)
                return null;

            return loot;
        }

        static void DisableEmptyCorpse(DaggerfallLoot loot)
        {
            if (loot != null && loot.gameObject != null)
                loot.gameObject.SetActive(false);
        }

        static void SuppressMapRest()
        {
            SuppressRestUntilRelease = true;
            SuppressRestTimer = Time.unscaledTime + 0.35f;
        }
    }
}
