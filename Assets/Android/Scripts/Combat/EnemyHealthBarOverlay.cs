// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Entity;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Updates CombatFeedback.ReticleTarget via forgiving spherecast.
    /// Visual health bar is the fixed HUDTargetHealthBar (world-space bars removed — they went off-screen on short enemies).
    /// </summary>
    public class EnemyHealthBarOverlay : MonoBehaviour
    {
        public static EnemyHealthBarOverlay Instance { get; private set; }

        const float MaxShowDistance = 32f;
        // Forgiving reticle for short enemies (rats/bats) on Fold 8 / controller aim
        const float SphereRadius = 0.65f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (Instance != null)
                return;
            GameObject go = new GameObject("EnemyHealthBarOverlay");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<EnemyHealthBarOverlay>();
        }

        void Update()
        {
            UpdateReticleTarget();
        }

        void UpdateReticleTarget()
        {
            CombatFeedback.ReticleTarget = null;
            if (GameManager.Instance == null || GameManager.Instance.MainCamera == null)
                return;
            if (GameManager.IsGamePaused)
                return;
            // Only clear reticle when the virtual cursor is active in genuine touch mode —
            // sticky cursorActive after UI close must not blank the bar during controller play.
            if (GameManager.Instance.PlayerMouseLook != null
                && GameManager.Instance.PlayerMouseLook.cursorActive
                && AndroidXboxGamepadAdapter.IsTouchMode)
                return;
            if (DaggerfallUnity.Settings != null && !DaggerfallUnity.Settings.ShowEnemyHealthBars)
                return;

            Camera cam = GameManager.Instance.MainCamera;
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            RaycastHit hit;
            int mask = DFULayerMasks.CorporealMaskWithPlayerExcluded;

            // Spherecast first for a forgiving reticle on short/small enemies, then fall back to ray
            bool hitSomething = Physics.SphereCast(ray, SphereRadius, out hit, MaxShowDistance, mask);
            if (!hitSomething)
                hitSomething = Physics.Raycast(ray, out hit, MaxShowDistance, mask);
            if (!hitSomething)
                return;

            DaggerfallEntityBehaviour behaviour = hit.transform.GetComponent<DaggerfallEntityBehaviour>();
            if (behaviour == null)
                behaviour = hit.transform.GetComponentInParent<DaggerfallEntityBehaviour>();

            if (behaviour != null
                && (behaviour.EntityType == EntityTypes.EnemyMonster || behaviour.EntityType == EntityTypes.EnemyClass)
                && behaviour.Entity != null
                && behaviour.Entity.CurrentHealth > 0)
            {
                CombatFeedback.ReticleTarget = behaviour;
            }
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }
    }
}
