// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Screen-space floating combat numbers rising from world impact points.
    /// </summary>
    public class FloatingCombatTextOverlay : MonoBehaviour
    {
        public static FloatingCombatTextOverlay Instance { get; private set; }

        class Entry
        {
            public Vector3 worldPos;
            public string text;
            public Color color;
            public float age;
            public float lifetime;
            public float driftX;
            public float startSize;
            public bool critical;
        }

        readonly List<Entry> entries = new List<Entry>(32);
        GUIStyle style;
        Texture2D pixel;

        public static void EnsureExists()
        {
            if (Instance != null)
                return;
            GameObject go = new GameObject("FloatingCombatTextOverlay");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<FloatingCombatTextOverlay>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            EnsureExists();
        }

        public void Spawn(Vector3 worldPosition, int amount, CombatTextKind kind)
        {
            string text;
            switch (kind)
            {
                case CombatTextKind.Miss:
                    text = "MISS";
                    break;
                case CombatTextKind.Blocked:
                    text = "BLOCKED";
                    break;
                case CombatTextKind.Ineffective:
                    text = "Immune";
                    break;
                case CombatTextKind.CriticalOrBackstab:
                    text = amount.ToString() + "!";
                    break;
                default:
                    text = amount.ToString();
                    break;
            }
            SpawnLabel(worldPosition, text, kind);
        }

        public void SpawnLabel(Vector3 worldPosition, string text, CombatTextKind kind)
        {
            Entry e = new Entry
            {
                worldPos = worldPosition + Vector3.up * Random.Range(0.05f, 0.25f),
                text = text,
                color = ColorFor(kind),
                age = 0f,
                lifetime = kind == CombatTextKind.CriticalOrBackstab ? 1.35f : 1.1f,
                driftX = Random.Range(-28f, 28f),
                startSize = kind == CombatTextKind.CriticalOrBackstab ? 1.35f : 1f,
                critical = kind == CombatTextKind.CriticalOrBackstab,
            };
            entries.Add(e);
        }

        static Color ColorFor(CombatTextKind kind)
        {
            switch (kind)
            {
                case CombatTextKind.PhysicalDamage:
                    return new Color(1f, 0.92f, 0.75f, 1f);       // white/amber
                case CombatTextKind.SpellDamage:
                    return new Color(0.45f, 0.85f, 1f, 1f);       // cyan/blue
                case CombatTextKind.CriticalOrBackstab:
                    return new Color(1f, 0.82f, 0.2f, 1f);        // gold
                case CombatTextKind.Miss:
                    return new Color(0.65f, 0.65f, 0.65f, 1f);    // muted grey
                case CombatTextKind.Blocked:
                    return new Color(0.85f, 0.9f, 1f, 1f);        // silver
                case CombatTextKind.Ineffective:
                    return new Color(1f, 0.45f, 0.25f, 1f);       // orange-red
                default:
                    return Color.white;
            }
        }

        void EnsureStyle()
        {
            if (style != null)
                return;
            style = new GUIStyle(GUI.skin.label);
            style.alignment = TextAnchor.MiddleCenter;
            style.fontStyle = FontStyle.Bold;
            style.richText = false;
            pixel = new Texture2D(1, 1);
            pixel.SetPixel(0, 0, Color.white);
            pixel.Apply();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                entries[i].age += dt;
                if (entries[i].age >= entries[i].lifetime)
                    entries.RemoveAt(i);
            }
        }

        void OnGUI()
        {
            if (entries.Count == 0)
                return;
            if (GameManager.Instance == null || GameManager.Instance.MainCamera == null)
                return;
            if (GameManager.IsGamePaused)
                return;

            EnsureStyle();
            Camera cam = GameManager.Instance.MainCamera;
            GUI.depth = 1;

            for (int i = 0; i < entries.Count; i++)
            {
                Entry e = entries[i];
                Vector3 screen = cam.WorldToScreenPoint(e.worldPos);
                if (screen.z <= 0f)
                    continue;

                float t = Mathf.Clamp01(e.age / e.lifetime);
                float rise = Mathf.Lerp(0f, 70f, t);
                float alpha = 1f - Mathf.SmoothStep(0.35f, 1f, t);
                float size = e.startSize * Mathf.Lerp(1f, 0.85f, t);

                float x = screen.x + e.driftX * t;
                float y = Screen.height - screen.y - rise;

                style.fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * 0.024f * size), 14, 34);
                style.wordWrap = false;
                style.clipping = TextClipping.Overflow;
                style.alignment = TextAnchor.MiddleCenter;

                Vector2 textSize = style.CalcSize(new GUIContent(e.text ?? string.Empty));
                float boxW = textSize.x + 24f;
                float boxH = textSize.y + 12f;
                Rect rect = new Rect(x - boxW * 0.5f, y - boxH * 0.5f, boxW, boxH);

                Color c = e.color;
                c.a = alpha;

                // Soft shadow
                Color shadow = new Color(0f, 0f, 0f, alpha * 0.7f);
                style.normal.textColor = shadow;
                GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), e.text, style);
                style.normal.textColor = c;
                GUI.Label(rect, e.text, style);
            }
        }

        void OnDestroy()
        {
            if (pixel != null)
                Destroy(pixel);
            if (Instance == this)
                Instance = null;
        }
    }
}
