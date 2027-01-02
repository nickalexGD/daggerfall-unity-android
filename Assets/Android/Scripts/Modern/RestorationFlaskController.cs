// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop.Game.Banking;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using DaggerfallWorkshop.Game.Utility;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Drives the Restoration Flask: D-Pad Down tap drinks, hold-release opens Rest, safe town
    /// rest refills, and carried upgrades are absorbed on pickup.
    /// Runs after InputManager and DaggerfallUI so pad edges and Quick Loot state are current.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class RestorationFlaskController : MonoBehaviour
    {
        const float DrinkCooldownSeconds = 0.6f;
        const float PickupPollSeconds = 0.4f;

        public static RestorationFlaskController Instance { get; private set; }

        bool pressTracked;
        float pressStartTime;
        float nextDrinkTime;
        float nextPickupPoll;

        /// <summary>True while D-Pad Down has been held long enough that releasing it opens Rest.</summary>
        public bool IsRestHoldReady
        {
            get { return pressTracked && RestorationFlaskMath.IsRestHold(Time.unscaledTime - pressStartTime); }
        }

        void Awake()
        {
            Instance = this;
            StartGameBehaviour.OnNewGame += OnNewGame;
            SaveLoadManager.OnLoad += OnLoad;
            DaggerfallRestWindow.OnRestCompleted += OnRestCompleted;
            EnemyDeath.OnEnemyDeath += OnEnemyDeath;
        }

        void OnDestroy()
        {
            StartGameBehaviour.OnNewGame -= OnNewGame;
            SaveLoadManager.OnLoad -= OnLoad;
            DaggerfallRestWindow.OnRestCompleted -= OnRestCompleted;
            EnemyDeath.OnEnemyDeath -= OnEnemyDeath;
            if (Instance == this)
                Instance = null;
        }

        void Update()
        {
            bool playing = GameManager.Instance != null && GameManager.Instance.IsPlayingGame();
            UpdateDpadDown(playing);

            if (playing && Time.unscaledTime >= nextPickupPoll)
            {
                nextPickupPoll = Time.unscaledTime + PickupPollSeconds;
                RestorationFlaskUpgrades.ApplyCarriedUpgrades(GameManager.Instance.PlayerEntity);
            }
        }

        void UpdateDpadDown(bool playing)
        {
            // IsPlayingGame covers pause, loading and any non-HUD top window.
            if (!playing || HUDQuickLoot.SuppressMapRestActive || RadialWheelController.IsOpen)
            {
                pressTracked = false;
                return;
            }

            // Only presses that began during gameplay count, so a menu press never leaks through.
            if (AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxDpadDown))
            {
                pressTracked = true;
                pressStartTime = Time.unscaledTime;
            }

            if (!pressTracked || AndroidXboxGamepadAdapter.GetButton(AndroidXboxGamepadAdapter.IdxDpadDown))
                return;

            bool rest = IsRestHoldReady;
            pressTracked = false;
            if (rest)
                DaggerfallUI.PostMessage(DaggerfallUIMessages.dfuiOpenRestWindow);
            else
                TryDrink();
        }

        /// <summary>Drink one charge. Usable at any time, including mid-combat.</summary>
        public bool TryDrink()
        {
            if (GameManager.Instance == null || !GameManager.Instance.IsPlayingGame()
                || Time.unscaledTime < nextDrinkTime)
                return false;

            PlayerEntity player = GameManager.Instance.PlayerEntity;
            if (player == null || player.CurrentHealth <= 0)
                return false;

            if (player.CurrentHealth >= player.MaxHealth)
            {
                DaggerfallUI.AddHUDText("You are already at full health.");
                return false;
            }

            int heal = RestorationFlaskMath.GetHealAmount(
                player.CurrentHealth, player.MaxHealth, RestorationFlaskStore.PotencyUpgrades);
            if (!RestorationFlaskStore.TryConsumeCharge(player.CurrentHealth, player.MaxHealth))
            {
                DaggerfallUI.AddHUDText("Your Restoration Flask is empty. Rest at a town inn to refill it.");
                return false;
            }

            nextDrinkTime = Time.unscaledTime + DrinkCooldownSeconds;
            player.IncreaseHealth(heal);
            DaggerfallUI.Instance.PlayOneShot(SoundClips.MakePotion);
            return true;
        }

        void OnNewGame()
        {
            RestorationFlaskStore.Reset();
            PlayerCombatState.Reset();
            pressTracked = false;
        }

        void OnLoad(SaveData_v1 saveData)
        {
            PlayerCombatState.Reset();
            pressTracked = false;
        }

        void OnRestCompleted(int hoursRested)
        {
            if (!IsSafeTownRest() || RestorationFlaskStore.Charges >= RestorationFlaskStore.MaxCharges)
                return;

            // "Until Healed" at full health ends at once; that is not a night's rest.
            if (hoursRested < 1)
            {
                DaggerfallUI.AddHUDText("Rest at least an hour to refill your Restoration Flask.");
                return;
            }

            RestorationFlaskStore.Refill();
            ModernQuestToast.Show("Restoration Flask Refilled: " + RestorationFlaskStore.Charges + " Charges");
        }

        /// <summary>
        /// Inside a tavern, a town building or the player's own ship. DaggerfallRestWindow has
        /// already required a rented room, owned home or guild privileges by this point; sleeping
        /// rough on town streets is a crime and does not count.
        /// </summary>
        static bool IsSafeTownRest()
        {
            PlayerEnterExit enterExit = GameManager.Instance != null ? GameManager.Instance.PlayerEnterExit : null;
            if (enterExit == null || enterExit.IsPlayerInsideDungeon || !enterExit.IsPlayerInsideBuilding)
                return false;
            if (enterExit.BuildingType == DFLocation.BuildingTypes.Tavern)
                return true;
            if (enterExit.BuildingType == DFLocation.BuildingTypes.Ship)
                return DaggerfallBankManager.OwnsShip;
            return GameManager.Instance.PlayerGPS != null && GameManager.Instance.PlayerGPS.IsPlayerInTown();
        }

        void OnEnemyDeath(object sender, System.EventArgs e)
        {
            EnemyDeath death = sender as EnemyDeath;
            DaggerfallEntityBehaviour slain = death != null ? death.GetComponent<DaggerfallEntityBehaviour>() : null;
            if (slain == null || slain.CorpseLootContainer == null
                || GameManager.Instance == null || !GameManager.Instance.IsPlayerInsideDungeon)
                return;

            EnemyEntity enemy = slain.Entity as EnemyEntity;
            if (enemy != null && DungeonBossChamberController.IsHighTierBoss(enemy.MobileEnemy))
                RestorationFlaskUpgrades.OnBossSlain(slain.CorpseLootContainer.Items);
        }
    }
}
