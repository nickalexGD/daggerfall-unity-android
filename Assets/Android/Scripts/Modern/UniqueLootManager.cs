// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.MagicAndEffects;
using DaggerfallWorkshop.Game.Serialization;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Creates, tracks, and applies Phase 3 unique loot effects. Save-safe via customMagic tags
    /// on items plus ModernQuestStateStore discovered-id lists.
    /// </summary>
    public class UniqueLootManager : MonoBehaviour
    {
        public static UniqueLootManager Instance { get; private set; }

        struct DotState
        {
            public EnemyEntity Target;
            public float EndsAt;
            public float TickAt;
            public int DamagePerTick;
            public Color Tint;
        }

        readonly List<DotState> dots = new List<DotState>(16);
        float nextPassiveTick;
        float stormArcCooldown;
        int previewWeaponIndex;

        // Fixed-dungeon unique finds — granted on first enemy kill or container loot inside the dungeon.
        struct DungeonFind
        {
            public string WeaponId;
            public string LocationSubstring; // null = match by dungeon type instead
            public DFRegion.DungeonTypes DungeonType;
            public bool MatchByType;
            public string DiscoverToast;
        }

        static readonly DungeonFind[] FixedDungeonFinds = new DungeonFind[]
        {
            new DungeonFind {
                WeaponId = "direnni_thorn", LocationSubstring = "Direnni Tower",
                DiscoverToast = "Among Direnni ruins you claim the Direnni Thorn."
            },
            new DungeonFind {
                WeaponId = "sentinel_of_the_blades", LocationSubstring = "Llugwych",
                DiscoverToast = "In the Blades' hall you uncover Sentinel of the Blades."
            },
            new DungeonFind {
                WeaponId = "glass_court_fang", LocationSubstring = "Shedungent",
                DiscoverToast = "Shedungent yields the Glass Court Fang."
            },
            new DungeonFind {
                WeaponId = "requiem_of_lysandus", LocationSubstring = "Lysandus",
                DiscoverToast = "From Lysandus' Tomb you raise the Requiem of Lysandus."
            },
            new DungeonFind {
                WeaponId = "khajiit_moonclaw", MatchByType = true,
                DungeonType = DFRegion.DungeonTypes.DragonsDen,
                DiscoverToast = "In a Dragon's Den cache you find the Khajiiti Moonclaw."
            },
        };

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        void OnEnable()
        {
            EnemyDeath.OnEnemyDeath += EnemyDeath_OnEnemyDeath;
            SaveLoadManager.OnLoad += SaveLoadManager_OnLoad;
        }

        void OnDisable()
        {
            EnemyDeath.OnEnemyDeath -= EnemyDeath_OnEnemyDeath;
            SaveLoadManager.OnLoad -= SaveLoadManager_OnLoad;
        }

        void Update()
        {
            TickDots();
            if (Time.unscaledTime >= nextPassiveTick)
            {
                nextPassiveTick = Time.unscaledTime + 1.5f;
                ApplyPassiveArmorBonuses();
                ApplyDirenniSpellAbsorptionTick();
            }

            // Container / pile looting inside a fixed dungeon discovers its blade once.
            TryDiscoverFromOpenLootContainer();
        }

        #region Item factory

        public static DaggerfallUnityItem CreateUniqueWeapon(string id)
        {
            UniqueWeaponDef def;
            if (!UniqueLootCatalog.TryGetWeapon(id, out def))
                return null;

            DaggerfallUnityItem item = ItemBuilder.CreateWeapon(def.Template, def.Material);
            if (item == null)
                return null;

            item.shortName = def.DisplayName;
            item.customMagic = new CustomEnchantment[]
            {
                new CustomEnchantment { EffectKey = UniqueLootCatalog.EnchantKey, CustomParam = "w:" + def.Id }
            };
            return item;
        }

        public static DaggerfallUnityItem CreateUniqueArmor(string id)
        {
            UniqueArmorDef def;
            if (!UniqueLootCatalog.TryGetArmor(id, out def))
                return null;

            PlayerEntity pe = GameManager.Instance != null ? GameManager.Instance.PlayerEntity : null;
            Genders gender = Genders.Male;
            Races race = Races.Breton;
            // Verify / stub players may exist without a race template — never NRE here.
            try
            {
                if (pe != null)
                {
                    gender = pe.Gender;
                    race = pe.Race;
                }
            }
            catch
            {
                gender = Genders.Male;
                race = Races.Breton;
            }

            DaggerfallUnityItem item;
            if (def.Group == ItemGroups.Armor)
            {
                item = ItemBuilder.CreateArmor(gender, race, (Armor)def.TemplateIndex, def.ArmorMaterial);
            }
            else if (def.Group == ItemGroups.MensClothing || def.Group == ItemGroups.WomensClothing)
            {
                if (gender == Genders.Female)
                    item = ItemBuilder.CreateWomensClothing(WomensClothing.Casual_cloak, race);
                else
                    item = ItemBuilder.CreateMensClothing((MensClothing)def.TemplateIndex, race);
            }
            else
            {
                item = ItemBuilder.CreateItem(def.Group, def.TemplateIndex);
            }

            if (item == null)
                return null;

            item.shortName = def.DisplayName;
            item.customMagic = new CustomEnchantment[]
            {
                new CustomEnchantment { EffectKey = UniqueLootCatalog.EnchantKey, CustomParam = "a:" + def.Id }
            };
            return item;
        }

        public bool GrantWeaponToPlayer(string id, bool equip = false)
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return false;
            if (PlayerOwnsLootId(id))
            {
                DaggerfallUI.AddHUDText("You already carry that relic.");
                return false;
            }

            DaggerfallUnityItem item = CreateUniqueWeapon(id);
            if (item == null)
                return false;

            GameManager.Instance.PlayerEntity.Items.AddItem(item);
            MarkDiscovered(id);
            UniqueWeaponDef def;
            UniqueLootCatalog.TryGetWeapon(id, out def);
            DaggerfallUI.AddHUDText("Claimed: " + (string.IsNullOrEmpty(def.DisplayName) ? id : def.DisplayName));

            if (equip)
            {
                GameManager.Instance.PlayerEntity.ItemEquipTable.EquipItem(item);
            }
            return true;
        }

        public bool GrantArmorToPlayer(string id)
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return false;
            if (PlayerOwnsLootId(id))
            {
                DaggerfallUI.AddHUDText("You already carry that relic.");
                return false;
            }

            DaggerfallUnityItem item = CreateUniqueArmor(id);
            if (item == null)
                return false;

            GameManager.Instance.PlayerEntity.Items.AddItem(item);
            MarkDiscovered(id);
            UniqueArmorDef def;
            UniqueLootCatalog.TryGetArmor(id, out def);
            DaggerfallUI.AddHUDText("Found: " + (string.IsNullOrEmpty(def.DisplayName) ? id : def.DisplayName));
            return true;
        }

        public void EquipPreviewNextBlade()
        {
            if (UniqueLootCatalog.Weapons.Length == 0)
                return;
            previewWeaponIndex = (previewWeaponIndex + 1) % UniqueLootCatalog.Weapons.Length;
            string id = UniqueLootCatalog.Weapons[previewWeaponIndex].Id;
            // Prefer existing inventory copy; otherwise grant then equip
            DaggerfallUnityItem existing = FindOwnedWeapon(id);
            if (existing != null)
            {
                GameManager.Instance.PlayerEntity.ItemEquipTable.EquipItem(existing);
                DaggerfallUI.AddHUDText("Preview: " + UniqueLootCatalog.Weapons[previewWeaponIndex].DisplayName);
                return;
            }
            GrantWeaponToPlayer(id, true);
        }

        #endregion

        #region Combat hooks

        /// <summary>Called from WeaponManager after a confirmed melee hit.</summary>
        public static void OnMeleeHit(EnemyEntity enemy, int damage, DaggerfallUnityItem weapon, bool critical)
        {
            if (Instance == null || enemy == null || damage <= 0 || weapon == null)
                return;
            Instance.HandleMeleeHit(enemy, damage, weapon, critical);
        }

        void HandleMeleeHit(EnemyEntity enemy, int damage, DaggerfallUnityItem weapon, bool critical)
        {
            string id = UniqueLootCatalog.GetWeaponId(weapon);
            if (string.IsNullOrEmpty(id))
            {
                // Base-class custom blades still get material-tinted hit sparks.
                string basePath;
                if (CustomWeaponVisualController.Instance != null
                    && UniqueLootCatalog.TryGetBaseWeaponSprite((Weapons)weapon.TemplateIndex, out basePath))
                {
                    WeaponMaterialTypes mat = (WeaponMaterialTypes)weapon.nativeMaterialValue;
                    Color spark = mat == WeaponMaterialTypes.Steel
                        ? Color.white
                        : UniqueLootCatalog.GetMaterialTint(mat);
                    CustomWeaponVisualController.Instance.OnConfirmedHitBase(spark);
                }
                return;
            }

            UniqueWeaponDef def;
            if (!UniqueLootCatalog.TryGetWeapon(id, out def))
                return;

            PlayerEntity player = GameManager.Instance.PlayerEntity;
            bool undead = IsUndead(enemy);

            switch (def.Effect)
            {
                case UniqueWeaponEffect.FrostbiteEdge:
                    ApplyDot(enemy, 3.2f, 2, new Color(0.55f, 0.82f, 1f));
                    SlowEnemyBriefly(enemy, 0.72f, 1.4f);
                    break;
                case UniqueWeaponEffect.CinderBrand:
                    ApplyDot(enemy, 4f, 3, new Color(1f, 0.45f, 0.15f));
                    break;
                case UniqueWeaponEffect.SpellweaverReturn:
                    player.IncreaseMagicka(Mathf.Clamp(2 + damage / 12, 2, 8));
                    break;
                case UniqueWeaponEffect.DesertWind:
                    player.IncreaseFatigue(Mathf.Clamp(3 + damage / 15, 3, 10), true);
                    break;
                case UniqueWeaponEffect.Gravebreaker:
                    if (undead)
                        enemy.DecreaseHealth(Mathf.Max(3, damage / 5));
                    Knockback(enemy, 2.2f);
                    break;
                case UniqueWeaponEffect.DawnsMercy:
                    if (undead)
                        enemy.DecreaseHealth(Mathf.Max(4, damage / 4));
                    break;
                case UniqueWeaponEffect.ArterialCut:
                    ApplyDot(enemy, 3.5f, critical ? 4 : 2, new Color(0.95f, 0.2f, 0.25f));
                    break;
                case UniqueWeaponEffect.BloodDebt:
                    player.IncreaseHealth(Mathf.Clamp(1 + damage / 10, 1, 6));
                    player.DecreaseFatigue(4, true);
                    break;
                case UniqueWeaponEffect.NoblesWhisper:
                    ApplyDot(enemy, 5f, 2, new Color(0.45f, 0.9f, 0.35f));
                    break;
                case UniqueWeaponEffect.StormArc:
                    if (Time.unscaledTime >= stormArcCooldown)
                    {
                        stormArcCooldown = Time.unscaledTime + 1.1f;
                        DischargeStormArc(enemy, Mathf.Max(4, damage / 3));
                    }
                    break;
                case UniqueWeaponEffect.HollowLament:
                    if (undead)
                        enemy.DecreaseHealth(Mathf.Max(2, damage / 4)); // ~+25%
                    break;
                case UniqueWeaponEffect.Wyrmdream:
                    ApplyDot(enemy, 3f, 2, new Color(0.55f, 0.82f, 1f));
                    if (Random.value < 0.20f)
                        SlowEnemyBriefly(enemy, 0.65f, 1.2f);
                    break;
                case UniqueWeaponEffect.Starfall:
                    if (Random.value < 0.15f)
                        enemy.DecreaseHealth(Random.Range(5, 11));
                    break;
                case UniqueWeaponEffect.Shrinebreaker:
                    if (IsDaedraOrCultCaster(enemy))
                        enemy.DecreaseHealth(Mathf.Max(2, damage / 5)); // ~+20%
                    break;
                case UniqueWeaponEffect.HeirsLegacy:
                    {
                        int bonus = Mathf.Min(6, player.Level / 3);
                        if (bonus > 0)
                            enemy.DecreaseHealth(bonus);
                        if (Random.value < 0.05f)
                            enemy.DecreaseHealth(Mathf.Max(3, damage / 5)); // crit proxy
                    }
                    break;
                case UniqueWeaponEffect.DirenniArcana:
                    player.IncreaseMagicka(Random.Range(2, 6));
                    break;
                case UniqueWeaponEffect.BladesDiscipline:
                    if (Random.value < 0.08f)
                        enemy.DecreaseHealth(Mathf.Max(3, damage / 5));
                    break;
                case UniqueWeaponEffect.GlassCut:
                    enemy.DecreaseHealth(Mathf.Clamp(2 + damage / 10, 2, 8)); // armour pierce proxy
                    if (Random.value < 0.10f)
                        ApplyDot(enemy, 3.5f, 2, new Color(0.85f, 0.25f, 0.3f));
                    break;
                case UniqueWeaponEffect.KingsRequiem:
                    if (undead)
                        enemy.DecreaseHealth(Mathf.Max(2, damage / 5));
                    break;
                case UniqueWeaponEffect.Moonclaw:
                    if (IsNight())
                    {
                        enemy.DecreaseHealth(Mathf.Max(2, damage / 7)); // ~+15%
                        player.IncreaseFatigue(3, true);
                    }
                    break;
                case UniqueWeaponEffect.Oathscale:
                    player.IncreaseMagicka(Random.Range(2, 5));
                    ApplyDot(enemy, 2.8f, 2, new Color(0.95f, 0.45f, 0.15f));
                    if (IsDragonlingTarget(enemy))
                        enemy.DecreaseHealth(Mathf.Max(2, damage / 7)); // ~+15%
                    break;
                case UniqueWeaponEffect.Oathblade:
                    player.IncreaseMagicka(Random.Range(2, 5));
                    ApplyDot(enemy, 2.4f, 2, new Color(0.95f, 0.4f, 0.12f));
                    if (Random.value < 0.12f)
                        enemy.DecreaseHealth(Mathf.Max(2, damage / 6)); // dueling bite
                    break;
            }

            if (CustomWeaponVisualController.Instance != null)
                CustomWeaponVisualController.Instance.OnConfirmedHit(def);
        }

        void EnemyDeath_OnEnemyDeath(object sender, System.EventArgs e)
        {
            EnemyDeath death = sender as EnemyDeath;
            if (death == null || GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return;

            // Fixed-dungeon blade: first enemy defeated inside the matching dungeon.
            TryDiscoverFixedDungeonBlade(fromEnemyKill: true);

            DaggerfallUnityItem weapon = GameManager.Instance.PlayerEntity.ItemEquipTable.GetItem(EquipSlots.RightHand);
            string id = UniqueLootCatalog.GetWeaponId(weapon);
            if (string.IsNullOrEmpty(id))
                return;

            UniqueWeaponDef def;
            if (!UniqueLootCatalog.TryGetWeapon(id, out def))
                return;

            PlayerEntity player = GameManager.Instance.PlayerEntity;
            EnemyEntity slain = null;
            if (death.gameObject != null)
            {
                var beh = death.GetComponent<DaggerfallEntityBehaviour>();
                if (beh != null)
                    slain = beh.Entity as EnemyEntity;
            }

            switch (def.Effect)
            {
                case UniqueWeaponEffect.DawnsMercy:
                    player.IncreaseHealth(8);
                    break;
                case UniqueWeaponEffect.HollowLament:
                    if (IsUndead(slain))
                        player.IncreaseMagicka(4);
                    break;
                case UniqueWeaponEffect.Shrinebreaker:
                    player.IncreaseFatigue(6, true);
                    break;
                case UniqueWeaponEffect.KingsRequiem:
                    if (IsUndead(slain) && Random.value < 0.25f)
                    {
                        Vector3 origin = death.transform != null
                            ? death.transform.position
                            : GameManager.Instance.PlayerObject.transform.position;
                        FearNearbyUndead(origin);
                    }
                    break;
            }
        }

        void TryDiscoverFromOpenLootContainer()
        {
            if (!GameManager.Instance.IsPlayerInsideDungeon)
                return;
            if (DaggerfallUI.Instance == null || DaggerfallUI.Instance.InventoryWindow == null)
                return;
            if (DaggerfallUI.Instance.InventoryWindow.LootTarget == null
                && (DaggerfallWorkshop.Game.UserInterface.HUDQuickLoot.ActiveLoot == null))
                return;
            TryDiscoverFixedDungeonBlade(fromEnemyKill: false);
        }

        #endregion

        #region Armor passives

        void ApplyPassiveArmorBonuses()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return;
            if (GameManager.IsGamePaused)
                return;

            PlayerEntity player = GameManager.Instance.PlayerEntity;
            int fatigue = 0, health = 0, magicka = 0;

            foreach (var slot in EnumerateEquipSlots())
            {
                DaggerfallUnityItem item = player.ItemEquipTable.GetItem(slot);
                string aid = UniqueLootCatalog.GetArmorId(item);
                if (string.IsNullOrEmpty(aid))
                    continue;
                UniqueArmorDef def;
                if (!UniqueLootCatalog.TryGetArmor(aid, out def))
                    continue;

                switch (def.Bonus)
                {
                    case UniqueArmorBonus.FatigueRegen:
                    case UniqueArmorBonus.StaminaBurst:
                    case UniqueArmorBonus.DesertStride:
                        fatigue += Mathf.Max(1, def.BonusMagnitude / 4);
                        break;
                    case UniqueArmorBonus.HealthRegen:
                        health += Mathf.Max(1, def.BonusMagnitude / 2);
                        break;
                    case UniqueArmorBonus.MagickaPool:
                    case UniqueArmorBonus.ArcaneFocus:
                    case UniqueArmorBonus.MagicAbsorb:
                    case UniqueArmorBonus.VincentOathMail:
                        magicka += Mathf.Max(1, def.BonusMagnitude / 5);
                        break;
                }
            }

            if (fatigue > 0) player.IncreaseFatigue(fatigue, true);
            if (health > 0) player.IncreaseHealth(health);
            if (magicka > 0) player.IncreaseMagicka(magicka);
        }

        public int GetEquippedBonus(UniqueArmorBonus bonus)
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return 0;
            int total = 0;
            PlayerEntity player = GameManager.Instance.PlayerEntity;
            foreach (var slot in EnumerateEquipSlots())
            {
                DaggerfallUnityItem item = player.ItemEquipTable.GetItem(slot);
                string aid = UniqueLootCatalog.GetArmorId(item);
                if (string.IsNullOrEmpty(aid))
                    continue;
                UniqueArmorDef def;
                if (!UniqueLootCatalog.TryGetArmor(aid, out def))
                    continue;
                if (def.Bonus == bonus)
                    total += def.BonusMagnitude;
            }
            return total;
        }

        public float GetSwingSpeedMultiplier()
        {
            DaggerfallUnityItem weapon = GameManager.Instance != null && GameManager.Instance.PlayerEntity != null
                ? GameManager.Instance.PlayerEntity.ItemEquipTable.GetItem(EquipSlots.RightHand)
                : null;
            string id = UniqueLootCatalog.GetWeaponId(weapon);
            if (id == "siroccos_bite" || id == "court_of_venom")
                return 1.12f;
            if (id == "sentinel_of_the_blades")
                return 1.10f;
            return 1f;
        }

        #endregion

        #region Loot hooks

        public string PickRandomUndiscoveredArmorId()
        {
            List<string> pool = new List<string>(UniqueLootCatalog.Armors.Length);
            for (int i = 0; i < UniqueLootCatalog.Armors.Length; i++)
            {
                string id = UniqueLootCatalog.Armors[i].Id;
                if (!PlayerOwnsLootId(id))
                    pool.Add(id);
            }
            if (pool.Count == 0)
                return null;
            return pool[Random.Range(0, pool.Count)];
        }

        public string PickRandomUndiscoveredWeaponId()
        {
            List<string> pool = new List<string>(UniqueLootCatalog.Weapons.Length);
            for (int i = 0; i < UniqueLootCatalog.Weapons.Length; i++)
            {
                string id = UniqueLootCatalog.Weapons[i].Id;
                // Exclude the 10 new blades so each has exactly one dedicated source.
                if (UniqueLootCatalog.IsExclusiveSourceWeapon(id))
                    continue;
                if (!PlayerOwnsLootId(id) && !HasDiscovered(id))
                    pool.Add(id);
            }
            if (pool.Count == 0)
                return null;
            return pool[Random.Range(0, pool.Count)];
        }

        /// <summary>
        /// Grant a fixed-dungeon unique blade once per character when the player first
        /// defeats an enemy or loots a container inside the matching dungeon.
        /// </summary>
        public bool TryDiscoverFixedDungeonBlade(bool fromEnemyKill)
        {
            if (!GameManager.Instance.IsPlayerInsideDungeon)
                return false;
            if (ModernQuestStateStore.Instance == null)
                return false;

            for (int i = 0; i < FixedDungeonFinds.Length; i++)
            {
                DungeonFind find = FixedDungeonFinds[i];
                if (HasDiscovered(find.WeaponId) || PlayerOwnsLootId(find.WeaponId))
                    continue;
                if (!MatchesFixedDungeon(find))
                    continue;

                if (GrantWeaponToPlayer(find.WeaponId))
                {
                    string toast = string.IsNullOrEmpty(find.DiscoverToast)
                        ? ("A legendary blade reveals itself: " + find.WeaponId)
                        : find.DiscoverToast;
                    if (fromEnemyKill)
                        toast = "The fallen guardian yields a relic — " + toast;
                    else
                        toast = "A hidden cache sings with steel — " + toast;
                    ModernQuestToast.Show(toast, 6f);
                    if (DaggerfallUI.Instance != null)
                        DaggerfallUI.Instance.PlayOneShot(SoundClips.EquipLongBlade);
                    return true;
                }
            }
            return false;
        }

        static bool MatchesFixedDungeon(DungeonFind find)
        {
            try
            {
                var pee = GameManager.Instance.PlayerEnterExit;
                if (pee == null || !pee.IsPlayerInsideDungeon || pee.Dungeon == null)
                    return false;

                if (find.MatchByType)
                    return pee.Dungeon.Summary.DungeonType == find.DungeonType;

                string n = pee.Dungeon.Summary.LocationName;
                if (!string.IsNullOrEmpty(n) && !string.IsNullOrEmpty(find.LocationSubstring)
                    && n.IndexOf(find.LocationSubstring, System.StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;

                if (GameManager.Instance.PlayerGPS != null && GameManager.Instance.PlayerGPS.HasCurrentLocation)
                {
                    string loc = GameManager.Instance.PlayerGPS.CurrentLocation.Name;
                    if (!string.IsNullOrEmpty(loc) && !string.IsNullOrEmpty(find.LocationSubstring)
                        && loc.IndexOf(find.LocationSubstring, System.StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                }
            }
            catch { /* dungeon summary may be mid-transition */ }
            return false;
        }

        static bool HasDiscovered(string id)
        {
            return ModernQuestStateStore.Instance != null
                && ModernQuestStateStore.Instance.HasDiscoveredLoot(id);
        }

        public void TryInjectDungeonLoot(ItemCollection container, float chance = 0.08f)
        {
            if (container == null || Random.value > chance)
                return;
            // Prefer armor; occasionally a leftover legendary blade
            if (Random.value < 0.72f)
            {
                string aid = PickRandomUndiscoveredArmorId();
                if (!string.IsNullOrEmpty(aid))
                {
                    DaggerfallUnityItem item = CreateUniqueArmor(aid);
                    if (item != null)
                    {
                        container.AddItem(item);
                        MarkDiscovered(aid);
                    }
                }
            }
            else
            {
                string wid = PickRandomUndiscoveredWeaponId();
                if (!string.IsNullOrEmpty(wid))
                {
                    DaggerfallUnityItem item = CreateUniqueWeapon(wid);
                    if (item != null)
                    {
                        container.AddItem(item);
                        MarkDiscovered(wid);
                    }
                }
            }
        }

        #endregion

        #region Helpers

        void ApplyDot(EnemyEntity enemy, float duration, int dmg, Color tint)
        {
            dots.Add(new DotState
            {
                Target = enemy,
                EndsAt = Time.time + duration,
                TickAt = Time.time + 0.7f,
                DamagePerTick = dmg,
                Tint = tint,
            });
        }

        void TickDots()
        {
            for (int i = dots.Count - 1; i >= 0; i--)
            {
                DotState d = dots[i];
                if (d.Target == null || d.Target.CurrentHealth <= 0 || Time.time > d.EndsAt)
                {
                    dots.RemoveAt(i);
                    continue;
                }
                if (Time.time >= d.TickAt)
                {
                    d.Target.DecreaseHealth(d.DamagePerTick);
                    d.TickAt = Time.time + 0.7f;
                    dots[i] = d;
                }
            }
        }

        static bool IsDragonlingTarget(EnemyEntity enemy)
        {
            if (enemy == null)
                return false;
            int id = enemy.MobileEnemy.ID;
            return id == (int)MobileTypes.Dragonling
                || id == (int)MobileTypes.Dragonling_Alternate;
        }

        static bool IsUndead(EnemyEntity enemy)
        {
            if (enemy == null)
                return false;
            try
            {
                if (enemy.GetEnemyGroup() == DFCareer.EnemyGroups.Undead)
                    return true;
            }
            catch { /* career may be unset briefly */ }
            return enemy.MobileEnemy.Affinity == MobileAffinity.Undead
                || enemy.MobileEnemy.Team == MobileTeams.Undead;
        }

        static bool IsDaedraOrCultCaster(EnemyEntity enemy)
        {
            if (enemy == null)
                return false;
            try
            {
                if (enemy.GetEnemyGroup() == DFCareer.EnemyGroups.Daedra)
                    return true;
            }
            catch { }
            if (enemy.MobileEnemy.Affinity == MobileAffinity.Daedra
                || enemy.MobileEnemy.Team == MobileTeams.Daedra)
                return true;
            // Cult casters / spellcasters — mage-line enemy classes
            MobileTypes t = (MobileTypes)enemy.MobileEnemy.ID;
            return t == MobileTypes.Mage || t == MobileTypes.Sorcerer
                || t == MobileTypes.Battlemage || t == MobileTypes.Healer
                || t == MobileTypes.Nightblade || t == MobileTypes.Spellsword;
        }

        static bool IsNight()
        {
            try
            {
                return DaggerfallUnity.Instance != null
                    && DaggerfallUnity.Instance.WorldTime != null
                    && DaggerfallUnity.Instance.WorldTime.Now.IsNight;
            }
            catch { return false; }
        }

        void FearNearbyUndead(Vector3 origin)
        {
            Collider[] hits = Physics.OverlapSphere(origin, 5f, DFULayerMasks.CorporealMaskWithPlayerExcluded);
            for (int i = 0; i < hits.Length; i++)
            {
                DaggerfallEntityBehaviour beh = hits[i].GetComponent<DaggerfallEntityBehaviour>();
                if (beh == null || (beh.EntityType != EntityTypes.EnemyMonster && beh.EntityType != EntityTypes.EnemyClass))
                    continue;
                EnemyEntity other = beh.Entity as EnemyEntity;
                if (other == null || other.CurrentHealth <= 0 || !IsUndead(other))
                    continue;
                Knockback(other, 3.5f);
                SlowEnemyBriefly(other, 0.5f, 2f);
            }
        }

        void ApplyDirenniSpellAbsorptionTick()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return;
            DaggerfallUnityItem weapon = GameManager.Instance.PlayerEntity.ItemEquipTable.GetItem(EquipSlots.RightHand);
            if (UniqueLootCatalog.GetWeaponId(weapon) != "direnni_thorn")
                return;
            // Soft +5% spell absorption: occasional Magicka trickle while equipped.
            if (Random.value < 0.05f)
                GameManager.Instance.PlayerEntity.IncreaseMagicka(1);
        }

        static void SlowEnemyBriefly(EnemyEntity enemy, float factor, float seconds)
        {
            // Soft chill: tiny extra damage proxy; full AI slow would require EnemyMotor hooks.
            // Keep balanced — apply a tiny follow-up tick only.
            if (enemy != null && enemy.CurrentHealth > 0)
                enemy.DecreaseHealth(1);
        }

        static void Knockback(EnemyEntity enemy, float force)
        {
            if (enemy == null || enemy.EntityBehaviour == null)
                return;
            Rigidbody rb = enemy.EntityBehaviour.GetComponent<Rigidbody>();
            if (rb != null && GameManager.Instance != null && GameManager.Instance.MainCamera != null)
            {
                Vector3 dir = enemy.EntityBehaviour.transform.position - GameManager.Instance.MainCamera.transform.position;
                dir.y = 0.15f;
                if (dir.sqrMagnitude > 0.01f)
                    rb.AddForce(dir.normalized * force, ForceMode.VelocityChange);
            }
        }

        void DischargeStormArc(EnemyEntity primary, int arcDamage)
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerObject == null)
                return;
            Vector3 origin = primary.EntityBehaviour != null
                ? primary.EntityBehaviour.transform.position
                : GameManager.Instance.PlayerObject.transform.position;

            Collider[] hits = Physics.OverlapSphere(origin, 3.2f, DFULayerMasks.CorporealMaskWithPlayerExcluded);
            for (int i = 0; i < hits.Length; i++)
            {
                DaggerfallEntityBehaviour beh = hits[i].GetComponent<DaggerfallEntityBehaviour>();
                if (beh == null || (beh.EntityType != EntityTypes.EnemyMonster && beh.EntityType != EntityTypes.EnemyClass))
                    continue;
                EnemyEntity other = beh.Entity as EnemyEntity;
                if (other == null || other == primary || other.CurrentHealth <= 0)
                    continue;
                other.DecreaseHealth(arcDamage);
            }
        }

        public bool PlayerOwnsLootId(string id)
        {
            if (string.IsNullOrEmpty(id) || GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return false;

            if (ModernQuestStateStore.Instance != null && ModernQuestStateStore.Instance.HasDiscoveredLoot(id))
            {
                // Still verify inventory / equipment in case of lost item
            }

            ItemCollection items = GameManager.Instance.PlayerEntity.Items;
            for (int i = 0; i < items.Count; i++)
            {
                DaggerfallUnityItem it = items.GetItem(i);
                if (UniqueLootCatalog.GetWeaponId(it) == id || UniqueLootCatalog.GetArmorId(it) == id)
                    return true;
            }
            return false;
        }

        DaggerfallUnityItem FindOwnedWeapon(string id)
        {
            ItemCollection items = GameManager.Instance.PlayerEntity.Items;
            for (int i = 0; i < items.Count; i++)
            {
                DaggerfallUnityItem it = items.GetItem(i);
                if (UniqueLootCatalog.GetWeaponId(it) == id)
                    return it;
            }
            return null;
        }

        void MarkDiscovered(string id)
        {
            if (ModernQuestStateStore.Instance != null)
                ModernQuestStateStore.Instance.MarkLootDiscovered(id);
        }

        void SaveLoadManager_OnLoad(SaveData_v1 saveData)
        {
            if (ModernQuestStateStore.Instance != null)
                ModernQuestStateStore.Instance.ReloadForCharacter();
        }

        static IEnumerable<EquipSlots> EnumerateEquipSlots()
        {
            yield return EquipSlots.Head;
            yield return EquipSlots.RightArm;
            yield return EquipSlots.LeftArm;
            yield return EquipSlots.ChestClothes;
            yield return EquipSlots.ChestArmor;
            yield return EquipSlots.Gloves;
            yield return EquipSlots.LegsArmor;
            yield return EquipSlots.Feet;
            yield return EquipSlots.Cloak1;
            yield return EquipSlots.Cloak2;
            yield return EquipSlots.Amulet0;
            yield return EquipSlots.Amulet1;
            yield return EquipSlots.Ring0;
            yield return EquipSlots.Ring1;
            yield return EquipSlots.Bracelet0;
            yield return EquipSlots.Bracelet1;
            yield return EquipSlots.Mark0;
            yield return EquipSlots.Mark1;
            yield return EquipSlots.Bracer0;
            yield return EquipSlots.Bracer1;
            yield return EquipSlots.LeftHand;
            yield return EquipSlots.RightHand;
        }

        #endregion
    }
}
