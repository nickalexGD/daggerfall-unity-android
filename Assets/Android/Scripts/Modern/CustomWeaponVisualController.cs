// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections.Generic;
using UnityEngine;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// 60fps first-person custom retro weapon renderer. When a Phase 3 legendary long blade
    /// is equipped, hides the vanilla FPSWeapon sprite and draws a Point-filtered PNG with
    /// smooth idle sway, locomotion bob, and swing arcs locked to FPSWeapon's attack clock.
    /// </summary>
    public class CustomWeaponVisualController : MonoBehaviour
    {
        public static CustomWeaponVisualController Instance { get; private set; }

        struct Spark
        {
            public Vector2 Pos;
            public Vector2 Vel;
            public float Life;
            public Color Color;
        }

        readonly Dictionary<string, Texture2D> textureCache = new Dictionary<string, Texture2D>();
        readonly List<Spark> sparks = new List<Spark>(32);

        string activeWeaponId;
        UniqueWeaponDef activeDef;
        Texture2D activeTex;

        float swingT = 1f;
        float swingHitT = 0.4f;
        bool swinging;
        WeaponStates swingStyle = WeaponStates.Idle;
        WeaponStates lastWeaponState = WeaponStates.Idle;
        float hitStopPunch;
        float breathPhase;
        Vector2 lastOffset;
        float lastAngle;
        float lastScale = 1f;
        bool hidVanilla;

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            RestoreVanillaWeapon();
        }

        void LateUpdate()
        {
            if (!IsFeatureEnabled())
            {
                RestoreVanillaWeapon();
                activeWeaponId = null;
                activeTex = null;
                return;
            }

            if (!ShouldRender())
            {
                RestoreVanillaWeapon();
                return;
            }

            RefreshEquippedWeapon();
            if (string.IsNullOrEmpty(activeWeaponId) || activeTex == null)
            {
                RestoreVanillaWeapon();
                return;
            }

            HideVanillaWeapon();
            SyncSwingFromWeaponManager();
            AnimatePose(Time.unscaledDeltaTime);
            TickSparks(Time.unscaledDeltaTime);
        }

        void OnGUI()
        {
            if (!IsFeatureEnabled() || string.IsNullOrEmpty(activeWeaponId) || activeTex == null)
                return;
            if (!ShouldRender())
                return;
            if (Event.current.type != EventType.Repaint)
                return;

            DrawWeapon();
            DrawSparks();
        }

        public void OnConfirmedHit(UniqueWeaponDef def)
        {
            hitStopPunch = 1f;
            SpawnSparks(def, 10);
        }

        static bool IsFeatureEnabled()
        {
            return DaggerfallUnity.Settings != null && DaggerfallUnity.Settings.EnableCustomWeaponVisuals;
        }

        bool ShouldRender()
        {
            if (GameManager.Instance == null || GameManager.IsGamePaused)
                return false;
            if (GameManager.Instance.WeaponManager == null || GameManager.Instance.WeaponManager.Sheathed)
                return false;

            if (DaggerfallUI.UIManager != null)
            {
                IUserInterfaceWindow top = DaggerfallUI.UIManager.TopWindow;
                if (top != null && !(top is DaggerfallHUD))
                    return false;
            }
            return true;
        }

        void RefreshEquippedWeapon()
        {
            DaggerfallUnityItem item = GameManager.Instance.PlayerEntity != null
                ? GameManager.Instance.PlayerEntity.ItemEquipTable.GetItem(EquipSlots.RightHand)
                : null;
            string id = UniqueLootCatalog.GetWeaponId(item);
            if (id == activeWeaponId && activeTex != null)
                return;

            activeWeaponId = id;
            activeTex = null;
            if (string.IsNullOrEmpty(id))
                return;

            UniqueWeaponDef def;
            if (!UniqueLootCatalog.TryGetWeapon(id, out def))
                return;
            activeDef = def;
            activeTex = LoadPointTexture(def.SpriteResource);
        }

        Texture2D LoadPointTexture(string resourcePath)
        {
            Texture2D cached;
            if (textureCache.TryGetValue(resourcePath, out cached) && cached != null)
                return cached;

            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null)
            {
                Debug.LogWarning("CustomWeaponVisualController: missing sprite Resources/" + resourcePath);
                return null;
            }

            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            textureCache[resourcePath] = tex;
            return tex;
        }

        void HideVanillaWeapon()
        {
            FPSWeapon fps = GameManager.Instance.WeaponManager != null
                ? GameManager.Instance.WeaponManager.ScreenWeapon
                : null;
            if (fps != null && fps.ShowWeapon)
            {
                fps.ShowWeapon = false;
                hidVanilla = true;
            }
        }

        void RestoreVanillaWeapon()
        {
            if (!hidVanilla)
                return;
            hidVanilla = false;
            if (GameManager.Instance != null && GameManager.Instance.WeaponManager != null
                && GameManager.Instance.WeaponManager.ScreenWeapon != null
                && !GameManager.Instance.WeaponManager.Sheathed)
            {
                // Only restore if we no longer override
                if (string.IsNullOrEmpty(activeWeaponId) || !IsFeatureEnabled())
                    GameManager.Instance.WeaponManager.ScreenWeapon.ShowWeapon = true;
            }
        }

        void SyncSwingFromWeaponManager()
        {
            FPSWeapon fps = GameManager.Instance.WeaponManager.ScreenWeapon;
            if (fps == null)
            {
                swinging = false;
                swingT = 1f;
                lastWeaponState = WeaponStates.Idle;
                return;
            }

            WeaponStates state = fps.WeaponState;

            // Rising-edge: latch swing style when leaving Idle (or changing strike direction).
            bool risingEdge = state != WeaponStates.Idle
                && (lastWeaponState == WeaponStates.Idle || state != lastWeaponState);
            if (risingEdge)
                swingStyle = state;
            lastWeaponState = state;

            float t;
            float hitT;
            if (state != WeaponStates.Idle && fps.IsAttacking()
                && fps.TryGetNormalizedAttackProgress(out t, out hitT))
            {
                swingT = t;
                swingHitT = hitT;
                swinging = true;
            }
            else
            {
                swinging = false;
                swingT = 1f;
            }
        }

        void AnimatePose(float dt)
        {
            breathPhase += dt;

            float bob = 0f;
            if (GameManager.Instance.PlayerMotor != null && InputManager.Instance != null)
            {
                Vector2 move = new Vector2(InputManager.Instance.Horizontal, InputManager.Instance.Vertical);
                float speed = Mathf.Clamp01(move.magnitude);
                if (!GameManager.Instance.PlayerMotor.IsStandingStill && GameManager.Instance.PlayerMotor.IsRunning)
                    speed = Mathf.Max(speed, 0.85f) * 1.35f;
                bob = Mathf.Sin(breathPhase * (6f + speed * 6f)) * (2.5f + speed * 5f);
            }

            float breath = Mathf.Sin(breathPhase * 1.7f) * 3f;
            float punch = hitStopPunch * 6f;
            hitStopPunch = Mathf.MoveTowards(hitStopPunch, 0f, dt * 4.5f);

            Vector2 baseAnchor = GetAnchor();
            float angle = 0f;
            Vector2 offset = new Vector2(breath * 0.35f, breath + bob);
            float scale = 1f;

            if (swinging)
            {
                float e;
                float peak;
                EvaluateSwingEnvelope(swingT, swingHitT, out e, out peak);

                switch (swingStyle)
                {
                    case WeaponStates.StrikeDown:
                    case WeaponStates.StrikeDownLeft:
                    case WeaponStates.StrikeDownRight:
                        angle = Mathf.LerpUnclamped(25f, -55f, e);
                        offset += new Vector2(Mathf.LerpUnclamped(40f, -10f, e), Mathf.LerpUnclamped(30f, -90f, peak));
                        scale = Mathf.Lerp(1f, 0.88f, Mathf.Clamp01(peak));
                        break;
                    case WeaponStates.StrikeLeft:
                        angle = Mathf.LerpUnclamped(-15f, 50f, e);
                        offset += new Vector2(Mathf.LerpUnclamped(60f, -70f, e), Mathf.LerpUnclamped(10f, -40f, peak));
                        scale = Mathf.Lerp(1f, 0.92f, Mathf.Clamp01(peak));
                        break;
                    case WeaponStates.StrikeRight:
                        angle = Mathf.LerpUnclamped(20f, -60f, e);
                        offset += new Vector2(Mathf.LerpUnclamped(-50f, 55f, e), Mathf.LerpUnclamped(5f, -35f, peak));
                        scale = Mathf.Lerp(1f, 0.92f, Mathf.Clamp01(peak));
                        break;
                    case WeaponStates.StrikeUp:
                        angle = Mathf.LerpUnclamped(-10f, 8f, e);
                        offset += new Vector2(Mathf.LerpUnclamped(10f, 0f, e), Mathf.LerpUnclamped(20f, -110f, peak));
                        scale = Mathf.Lerp(1f, 0.8f, Mathf.Clamp01(peak)); // foreshortened thrust
                        break;
                    default:
                        angle = Mathf.LerpUnclamped(10f, -40f, e);
                        offset += new Vector2(Mathf.LerpUnclamped(30f, -20f, e), Mathf.LerpUnclamped(15f, -70f, peak));
                        scale = Mathf.Lerp(1f, 0.9f, Mathf.Clamp01(peak));
                        break;
                }
            }

            offset.y += punch;
            lastOffset = baseAnchor + offset;
            lastAngle = angle;
            lastScale = scale * GetFoldScale();
        }

        /// <summary>
        /// Maps FPSWeapon-normalized time onto swing travel (e) and strike intensity (peak).
        /// Peak extension / center-screen strike is exactly at t == hitT (MeleeDamage frame).
        /// </summary>
        static void EvaluateSwingEnvelope(float t, float hitT, out float e, out float peak)
        {
            t = Mathf.Clamp01(t);
            hitT = Mathf.Clamp(hitT, 0.05f, 0.95f);
            float windEnd = hitT * 0.35f;

            if (t <= windEnd)
            {
                // Phase 1a: slight wind-back before the slash.
                float u = windEnd > 0f ? t / windEnd : 1f;
                e = Mathf.Lerp(0f, -0.12f, u);
                peak = 0f;
            }
            else if (t <= hitT)
            {
                // Phase 1b: snap across so peak lands at exact hit frame.
                float u = (t - windEnd) / Mathf.Max(1e-4f, hitT - windEnd);
                float eased = EaseOutCubic(u);
                e = Mathf.Lerp(-0.12f, 1f, eased);
                peak = eased;
            }
            else
            {
                // Phase 2: follow-through past center, eased return to idle at t == 1.
                float u = (t - hitT) / Mathf.Max(1e-4f, 1f - hitT);
                if (u < 0.18f)
                {
                    float f = u / 0.18f;
                    e = Mathf.Lerp(1f, 1.18f, f);
                    peak = Mathf.Lerp(1f, 0.85f, f);
                }
                else
                {
                    float f = EaseOutCubic((u - 0.18f) / 0.82f);
                    e = Mathf.Lerp(1.18f, 0f, f);
                    peak = Mathf.Lerp(0.85f, 0f, f);
                }
            }
        }

        Vector2 GetAnchor()
        {
            // Handless sprites: park the hilt at the lower-right edge (no floating gap).
            float x = Screen.width * 0.66f;
            float y = Screen.height * 0.60f;
            return new Vector2(x, y);
        }

        float GetFoldScale()
        {
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            // Folded ~16:10 ≈ 1.6; unfolded ~4:3 ≈ 1.33
            if (aspect < 1.45f)
                return 0.92f; // unfolded — slightly smaller so it doesn't dominate
            return 1.05f;
        }

        void DrawWeapon()
        {
            float w = activeTex.width * lastScale * (Screen.height / 200f) * 0.55f;
            float h = activeTex.height * lastScale * (Screen.height / 200f) * 0.55f;
            Rect rect = new Rect(lastOffset.x, lastOffset.y, w, h);

            Matrix4x4 prev = GUI.matrix;
            // Pivot near the hilt (bottom of handless art) for natural swing follow-through.
            Vector2 pivot = new Vector2(rect.x + rect.width * 0.48f, rect.y + rect.height * 0.92f);
            GUIUtility.RotateAroundPivot(lastAngle, pivot);
            GUI.DrawTexture(rect, activeTex, ScaleMode.StretchToFill, true);
            GUI.matrix = prev;
        }

        void SpawnSparks(UniqueWeaponDef def, int count)
        {
            Color c = new Color(def.ParticleR, def.ParticleG, def.ParticleB, 1f);
            for (int i = 0; i < count; i++)
            {
                sparks.Add(new Spark
                {
                    Pos = lastOffset + new Vector2(Random.Range(-20f, 40f), Random.Range(-60f, 10f)),
                    Vel = new Vector2(Random.Range(-40f, 40f), Random.Range(-80f, -20f)),
                    Life = Random.Range(0.18f, 0.35f),
                    Color = c,
                });
            }
        }

        void TickSparks(float dt)
        {
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                Spark s = sparks[i];
                s.Life -= dt;
                if (s.Life <= 0f)
                {
                    sparks.RemoveAt(i);
                    continue;
                }
                s.Pos += s.Vel * dt;
                s.Vel.y += 120f * dt;
                sparks[i] = s;
            }
        }

        void DrawSparks()
        {
            for (int i = 0; i < sparks.Count; i++)
            {
                Spark s = sparks[i];
                Color c = s.Color;
                c.a = Mathf.Clamp01(s.Life * 3f);
                GUI.color = c;
                GUI.DrawTexture(new Rect(s.Pos.x, s.Pos.y, 3f, 3f), Texture2D.whiteTexture);
            }
            GUI.color = Color.white;
        }

        static float EaseOutCubic(float t)
        {
            float u = 1f - t;
            return 1f - u * u * u;
        }
    }
}
