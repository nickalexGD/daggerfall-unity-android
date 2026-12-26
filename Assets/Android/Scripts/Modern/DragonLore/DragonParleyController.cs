// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Live Dragonling parley: contextual "Speak in Dragonish" prompt, temporary calm,
    /// multi-turn branching talk, Dragonish skill practice, and lineage quest hooks.
    /// </summary>
    public class DragonParleyController : MonoBehaviour
    {
        public static DragonParleyController Instance { get; private set; }

        public const float InteractRange = 4.2f;
        public const float ConeDot = 0.55f;
        public const int MinDragonishForParley = 8;
        public const string JacariName = "Jacari Vincent";

        DaggerfallEntityBehaviour focusTarget;
        EnemyMotor calmedMotor;
        bool savedHostile;
        bool sessionActive;
        DragonPersonality sessionPersonality;
        float promptClaimUntil;
        float openCooldownUntil;
        float lastBlessUntil;
        float nextConeScan;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            RestoreHostilityIfNeeded(breakPeace: false);
        }

        void LateUpdate()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerEntity == null)
                return;
            if (GameManager.IsGamePaused)
            {
                ClearPromptOverride();
                return;
            }

            // While a UI window is up (including our parley), do not fight ContextPrompt.
            if (DaggerfallUI.UIManager != null)
            {
                var top = DaggerfallUI.UIManager.TopWindow;
                if (top != null && !(top is DaggerfallHUD))
                {
                    ClearPromptOverride();
                    return;
                }
            }

            if (sessionActive)
            {
                ClearPromptOverride();
                return;
            }

            focusTarget = FindFocusDragonling();
            if (focusTarget == null || !PlayerHasDragonishAffinity())
            {
                ClearPromptOverride();
                return;
            }

            // Override PlayerActivate's "Inspect" prompt for eligible dragonlings.
            var hud = DaggerfallUI.Instance != null ? DaggerfallUI.Instance.DaggerfallHUD : null;
            if (hud != null && hud.ContextPrompt != null)
            {
                hud.ContextPrompt.SetPrompt(XboxButtonNames.FormatPrompt(XboxButtonNames.A, "Speak in Dragonish"));
                promptClaimUntil = Time.unscaledTime + 0.05f;
            }

            if (Time.unscaledTime < openCooldownUntil)
                return;

            bool activate =
                AndroidXboxGamepadAdapter.GetButtonDown(AndroidXboxGamepadAdapter.IdxA)
                || Input.GetKeyDown(KeyCode.E)
                || Input.GetKeyDown(KeyCode.Return);

            // Touch: tap near center while looking at target (no gamepad).
            if (!activate && Input.touchCount == 1)
            {
                Touch t = Input.GetTouch(0);
                if (t.phase == TouchPhase.Began)
                {
                    Vector2 n = new Vector2(t.position.x / Screen.width, t.position.y / Screen.height);
                    if (n.x > 0.35f && n.x < 0.65f && n.y > 0.35f && n.y < 0.7f)
                        activate = true;
                }
            }

            if (activate)
                BeginParley(focusTarget);
        }

        void ClearPromptOverride()
        {
            // Only clear if we recently claimed the prompt — avoid stomping unrelated prompts mid-frame.
            if (Time.unscaledTime > promptClaimUntil + 0.1f)
                return;
            // Leave clearing to PlayerActivate next frame when we stop claiming.
        }

        public static bool IsDragonlingEnemy(EnemyEntity enemy)
        {
            if (enemy == null)
                return false;
            int id = enemy.MobileEnemy.ID;
            return id == (int)MobileTypes.Dragonling
                || id == (int)MobileTypes.Dragonling_Alternate;
        }

        public bool PlayerHasDragonishAffinity()
        {
            PlayerEntity pe = GameManager.Instance.PlayerEntity;
            if (pe == null)
                return false;

            if (!string.IsNullOrEmpty(pe.Name)
                && string.Equals(pe.Name, JacariName, System.StringComparison.OrdinalIgnoreCase))
                return true;

            if (pe.Skills.GetLiveSkillValue(DFCareer.Skills.Dragonish) >= MinDragonishForParley)
                return true;

            // Lineage progress grants speaking rights even with low skill.
            if (ModernQuestStateStore.Instance != null)
            {
                var arc = ModernQuestStateStore.Instance.GetOrCreateArc(DragonLineageQuestCatalog.ArcId);
                if (arc != null && !string.IsNullOrEmpty(arc.StageId)
                    && arc.StageId != "locked" && arc.StageId != "done")
                    return true;
                if (arc != null && arc.Completed)
                    return true;
            }

            return false;
        }

        DaggerfallEntityBehaviour FindFocusDragonling()
        {
            Camera cam = GameManager.Instance.MainCamera;
            if (cam == null)
                return null;

            // Prefer raycast hit (matches ContextPrompt aim).
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            RaycastHit hit;
            float maxDist = Mathf.Max(InteractRange, PlayerActivate.DefaultActivationDistance);
            if (Physics.Raycast(ray, out hit, maxDist,
                DFULayerMasks.CorporealMaskWithPlayerExcluded | (1 << LayerMask.NameToLayer("Ignore Raycast"))))
            {
                var beh = hit.transform.GetComponent<DaggerfallEntityBehaviour>();
                if (beh == null)
                    beh = hit.transform.GetComponentInParent<DaggerfallEntityBehaviour>();
                if (IsValidDragonling(beh))
                    return beh;
            }

            // Soft cone fallback (throttled) for slightly off-center mobile aiming.
            if (Time.unscaledTime < nextConeScan && focusTarget != null && IsValidDragonling(focusTarget))
                return focusTarget;
            nextConeScan = Time.unscaledTime + 0.2f;

            DaggerfallEntityBehaviour best = null;
            float bestScore = float.MaxValue;
            EnemyMotor[] motors = FindObjectsOfType<EnemyMotor>();
            for (int i = 0; i < motors.Length; i++)
            {
                EnemyMotor motor = motors[i];
                if (motor == null)
                    continue;
                var beh = motor.GetComponent<DaggerfallEntityBehaviour>();
                if (!IsValidDragonling(beh))
                    continue;

                Vector3 to = beh.transform.position + Vector3.up * 0.8f - cam.transform.position;
                float dist = to.magnitude;
                if (dist > InteractRange)
                    continue;
                float dot = Vector3.Dot(cam.transform.forward, to.normalized);
                if (dot < ConeDot)
                    continue;

                float score = dist * (1.35f - dot);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = beh;
                }
            }
            return best;
        }

        static bool IsValidDragonling(DaggerfallEntityBehaviour beh)
        {
            if (beh == null || beh.Entity == null || beh.Entity.CurrentHealth <= 0)
                return false;
            EnemyEntity enemy = beh.Entity as EnemyEntity;
            return IsDragonlingEnemy(enemy);
        }

        void BeginParley(DaggerfallEntityBehaviour target)
        {
            if (target == null || DaggerfallUI.UIManager == null)
                return;

            openCooldownUntil = Time.unscaledTime + 0.5f;
            focusTarget = target;

            // Temporarily calm this dragonling for the conversation.
            calmedMotor = target.GetComponent<EnemyMotor>();
            if (calmedMotor != null)
            {
                savedHostile = calmedMotor.IsHostile;
                calmedMotor.IsHostile = false;
            }

            int seed = BuildEncounterSeed(target);
            bool lineageActive = false;
            bool ash = false;
            bool keep = false;
            if (ModernQuestStateStore.Instance != null)
            {
                var arc = ModernQuestStateStore.Instance.GetOrCreateArc(DragonLineageQuestCatalog.ArcId);
                lineageActive = arc != null && !string.IsNullOrEmpty(arc.StageId)
                    && arc.StageId != "locked" && arc.StageId != "done";
                ash = DragonLineageDirector.HasChoice(arc, "side_ashborn")
                    || DragonLineageDirector.HasChoice(arc, "end_ash");
                keep = DragonLineageDirector.HasChoice(arc, "side_keepers")
                    || DragonLineageDirector.HasChoice(arc, "end_renew");
            }

            sessionPersonality = DragonDialogueCatalog.PickPersonality(seed, lineageActive, ash, keep);
            ModernQuestStage intro;
            if (!DragonDialogueCatalog.TryGetStage(sessionPersonality, DragonDialogueCatalog.IntroStageId, out intro))
            {
                RestoreHostilityIfNeeded(breakPeace: false);
                return;
            }

            sessionActive = true;
            GameManager.Instance.PlayerEntity.TallySkill(DFCareer.Skills.Dragonish, 1);

            if (DragonLineageDirector.Instance != null)
                DragonLineageDirector.Instance.NotifyFirstParley();

            DaggerfallUI.UIManager.PushWindow(new DragonParleyChoiceWindow(DaggerfallUI.UIManager, intro));
        }

        int BuildEncounterSeed(DaggerfallEntityBehaviour target)
        {
            int seed = target.GetInstanceID();
            try
            {
                if (GameManager.Instance.PlayerGPS != null && GameManager.Instance.PlayerGPS.HasCurrentLocation)
                    seed ^= GameManager.Instance.PlayerGPS.CurrentLocation.MapTableData.MapId;
                if (GameManager.Instance.PlayerEnterExit != null && GameManager.Instance.IsPlayerInsideDungeon)
                    seed ^= (int)GameManager.Instance.PlayerEnterExit.Dungeon.Summary.ID;
            }
            catch { /* GPS / dungeon may be mid-transition */ }
            return seed;
        }

        /// <summary>
        /// Apply a parley choice. Returns true if the window should stay open with <paramref name="next"/>.
        /// </summary>
        public bool ApplyParleyChoice(ModernQuestChoice choice, out ModernQuestStage next)
        {
            next = default(ModernQuestStage);
            if (string.IsNullOrEmpty(choice.Id))
                return false;

            PlayerEntity pe = GameManager.Instance != null ? GameManager.Instance.PlayerEntity : null;

            // Mid-tree navigation
            if (string.IsNullOrEmpty(choice.EndingId)
                && !string.IsNullOrEmpty(choice.NextStage)
                && choice.NextStage != "done")
            {
                if (DragonDialogueCatalog.TryGetStage(sessionPersonality, choice.NextStage, out next))
                {
                    if (pe != null)
                        pe.TallySkill(DFCareer.Skills.Dragonish, 1);
                    return true;
                }
            }

            string ending = choice.EndingId ?? string.Empty;
            ResolveEnding(ending, pe);
            EndSession(breakPeace: ending == "break_truce" || ending == "bargain_lie");
            return false;
        }

        public void OnParleyCancelled()
        {
            if (!sessionActive)
                return;
            // Backing out keeps the temporary calm — you chose words over blades.
            if (GameManager.Instance != null && GameManager.Instance.PlayerEntity != null)
                GameManager.Instance.PlayerEntity.TallySkill(DFCareer.Skills.Dragonish, 1);
            EndSession(breakPeace: false);
            ModernQuestToast.Show("The dragonling watches you leave — truce unbroken.");
        }

        void ResolveEnding(string ending, PlayerEntity pe)
        {
            int seed = focusTarget != null ? BuildEncounterSeed(focusTarget) : Random.Range(0, 9999);

            switch (ending)
            {
                case "break_truce":
                    ModernQuestToast.Show("The truce shatters — the dragonling screams fire.");
                    if (pe != null)
                        pe.TallySkill(DFCareer.Skills.Dragonish, 1);
                    break;

                case "peace_lore":
                    ModernQuestToast.Show("Dragonish lore: " + DragonDialogueCatalog.DungeonLoreLine(seed));
                    if (pe != null)
                        pe.TallySkill(DFCareer.Skills.Dragonish, 2);
                    break;

                case "peace_cool":
                    ModernQuestToast.Show("You part without blood. The air stays warm.");
                    if (pe != null)
                        pe.TallySkill(DFCareer.Skills.Dragonish, 1);
                    break;

                case "oath_bless":
                    GrantBlessing(pe);
                    ModernQuestToast.Show("Dragon-blood warmth floods your veins — a brief Speaker's blessing.");
                    if (pe != null)
                        pe.TallySkill(DFCareer.Skills.Dragonish, 3);
                    if (DragonLineageDirector.Instance != null)
                        DragonLineageDirector.Instance.NotifyOathInvoked();
                    break;

                case "oath_lead":
                    GrantBlessing(pe);
                    ModernQuestToast.Show("The old tongue opens a trail — your Quest Journal stirs.");
                    if (pe != null)
                        pe.TallySkill(DFCareer.Skills.Dragonish, 3);
                    if (DragonLineageDirector.Instance != null)
                        DragonLineageDirector.Instance.NotifyOathInvoked(forceStart: true);
                    break;

                case "bargain_gold":
                    if (pe != null)
                    {
                        int gold = 15 + Random.Range(0, 26) + pe.Level * 2;
                        pe.GoldPieces += gold;
                        pe.TallySkill(DFCareer.Skills.Dragonish, 2);
                        ModernQuestToast.Show(string.Format("The dragonling yields {0} gold for the brood's safety.", gold));
                    }
                    MarkBroodSparePromise();
                    break;

                case "bargain_lead":
                    if (pe != null)
                        pe.TallySkill(DFCareer.Skills.Dragonish, 2);
                    ModernQuestToast.Show("A scale-token of memory — the lineage trail sharpens.");
                    MarkBroodSparePromise();
                    if (DragonLineageDirector.Instance != null)
                        DragonLineageDirector.Instance.NotifyBargainLead();
                    break;

                case "bargain_lie":
                    if (pe != null)
                    {
                        int gold = 10 + Random.Range(0, 15);
                        pe.GoldPieces += gold;
                        pe.TallySkill(DFCareer.Skills.Dragonish, 1);
                    }
                    ModernQuestToast.Show("It believes you — for a breath. Then it knows. The truce dies.");
                    DynamicQuestDirector.ApplyRep(-2);
                    break;

                default:
                    if (pe != null)
                        pe.TallySkill(DFCareer.Skills.Dragonish, 1);
                    break;
            }
        }

        void GrantBlessing(PlayerEntity pe)
        {
            if (pe == null)
                return;
            // Short, meaningful buff — health/fatigue/magicka surge (no custom effect stack needed).
            if (Time.unscaledTime < lastBlessUntil)
            {
                pe.IncreaseFatigue(8, true);
                return;
            }
            lastBlessUntil = Time.unscaledTime + 90f;
            pe.IncreaseHealth(8 + pe.Level / 2);
            pe.IncreaseMagicka(6 + pe.Level / 3);
            pe.IncreaseFatigue(12, true);
        }

        void MarkBroodSparePromise()
        {
            if (ModernQuestStateStore.Instance == null)
                return;
            ModernQuestStateStore.Instance.MarkHook("dragon_brood_spare_promise");
            ModernQuestStateStore.Instance.Save();
        }

        void EndSession(bool breakPeace)
        {
            sessionActive = false;
            RestoreHostilityIfNeeded(breakPeace);
            openCooldownUntil = Time.unscaledTime + 0.45f;
        }

        void RestoreHostilityIfNeeded(bool breakPeace)
        {
            if (calmedMotor == null)
                return;

            if (breakPeace)
            {
                calmedMotor.IsHostile = true;
                try
                {
                    calmedMotor.MakeEnemyHostileToAttacker(GameManager.Instance.PlayerEntityBehaviour);
                }
                catch { /* motor may be despawning */ }
            }
            else
            {
                // Keep calm after peaceful parley; if it was already non-hostile, stay so.
                calmedMotor.IsHostile = false;
            }

            calmedMotor = null;
        }
    }
}
