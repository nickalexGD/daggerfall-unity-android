// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// World-projected enemy health bars for damaged / reticle-targeted enemies.
    /// </summary>
    public class EnemyHealthBarOverlay : MonoBehaviour
    {
        public static EnemyHealthBarOverlay Instance { get; private set; }

        const float MaxShowDistance = 28f;
        const float BarWidth = 56f;
        const float BarHeight = 5f;

        Texture2D barBg;
        Texture2D barFill;
        GUIStyle nameStyle;
        readonly System.Collections.Generic.List<DaggerfallEntityBehaviour> drawList =
            new System.Collections.Generic.List<DaggerfallEntityBehaviour>(32);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (Instance != null)
                return;
            GameObject go = new GameObject("EnemyHealthBarOverlay");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<EnemyHealthBarOverlay>();
        }

        void Awake()
        {
            barBg = MakeTex(new Color(0f, 0f, 0f, 0.55f));
            barFill = MakeTex(new Color(0.85f, 0.15f, 0.12f, 0.95f));
        }

        static Texture2D MakeTex(Color c)
        {
            Texture2D t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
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
            if (GameManager.Instance.PlayerMouseLook != null && GameManager.Instance.PlayerMouseLook.cursorActive)
                return;

            Camera cam = GameManager.Instance.MainCamera;
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            RaycastHit hit;
            if (!Physics.Raycast(ray, out hit, MaxShowDistance,
                DFULayerMasks.CorporealMaskWithPlayerExcluded | (1 << LayerMask.NameToLayer("Ignore Raycast"))))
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

        void OnGUI()
        {
            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.ShowEnemyHealthBars)
                return;
            if (GameManager.Instance == null || GameManager.Instance.MainCamera == null || GameManager.IsGamePaused)
                return;

            Camera cam = GameManager.Instance.MainCamera;
            drawList.Clear();

            foreach (DaggerfallEntityBehaviour e in ActiveGameObjectDatabase.GetActiveEnemyBehaviours())
            {
                if (e == null || e.Entity == null || e.Entity.CurrentHealth <= 0)
                    continue;
                if (e == CombatFeedback.ReticleTarget || CombatFeedback.WasRecentlyDamaged(e))
                    drawList.Add(e);
            }

            if (nameStyle == null)
            {
                nameStyle = new GUIStyle(GUI.skin.label);
                nameStyle.alignment = TextAnchor.MiddleCenter;
                nameStyle.fontStyle = FontStyle.Bold;
            }

            for (int i = 0; i < drawList.Count; i++)
                DrawEnemyBar(cam, drawList[i]);
        }

        void DrawEnemyBar(Camera cam, DaggerfallEntityBehaviour behaviour)
        {
            Vector3 world = CombatFeedback.GetEntityAnchor(behaviour) + Vector3.up * 0.35f;
            Vector3 screen = cam.WorldToScreenPoint(world);
            if (screen.z <= 0.15f)
                return;

            float dist = screen.z;
            if (dist > MaxShowDistance)
                return;

            Vector3 toBar = world - cam.transform.position;
            float rayDist = toBar.magnitude;
            RaycastHit hit;
            if (Physics.Raycast(cam.transform.position, toBar.normalized, out hit, rayDist - 0.05f, DFULayerMasks.CorporealMask))
            {
                if (hit.transform != behaviour.transform && !hit.transform.IsChildOf(behaviour.transform))
                    return;
            }

            float scale = Mathf.Clamp(220f / dist, 0.65f, 1.35f);
            float w = BarWidth * scale * (Screen.width / 800f);
            float h = BarHeight * scale * (Screen.height / 480f);
            float x = screen.x - w * 0.5f;
            float y = Screen.height - screen.y - h - 14f * scale;

            float pct = Mathf.Clamp01(behaviour.Entity.CurrentHealth / (float)Mathf.Max(1, behaviour.Entity.MaxHealth));

            // Fade out cleanly when no longer targeted and damage timer is winding down
            float alpha = 1f;
            if (behaviour != CombatFeedback.ReticleTarget)
            {
                float t;
                if (CombatFeedback.DamagedEnemyTimes.TryGetValue(behaviour.GetInstanceID(), out t))
                {
                    float age = Time.unscaledTime - t;
                    float fadeStart = CombatFeedback.DamagedEnemyShowSeconds - 1.1f;
                    if (age > fadeStart)
                        alpha = 1f - Mathf.Clamp01((age - fadeStart) / 1.1f);
                }
            }

            Color prev = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(new Rect(x, y, w, h), barBg);
            GUI.DrawTexture(new Rect(x + 1f, y + 1f, (w - 2f) * pct, h - 2f), barFill);

            EnemyEntity enemy = behaviour.Entity as EnemyEntity;
            string name = enemy != null
                ? TextManager.Instance.GetLocalizedEnemyName(enemy.MobileEnemy.ID)
                : behaviour.Entity.Name;

            nameStyle.fontSize = Mathf.RoundToInt(Mathf.Clamp(11f * scale, 10f, 16f));
            nameStyle.normal.textColor = new Color(0f, 0f, 0f, 0.75f * alpha);
            GUI.Label(new Rect(x - 19f, y - nameStyle.fontSize, w + 40f, nameStyle.fontSize + 4f), name, nameStyle);
            nameStyle.normal.textColor = new Color(1f, 1f, 1f, 0.92f * alpha);
            GUI.Label(new Rect(x - 20f, y - nameStyle.fontSize - 1f, w + 40f, nameStyle.fontSize + 4f), name, nameStyle);
            GUI.color = prev;
        }

        void OnDestroy()
        {
            if (barBg != null) Destroy(barBg);
            if (barFill != null) Destroy(barFill);
            if (Instance == this) Instance = null;
        }
    }
}
