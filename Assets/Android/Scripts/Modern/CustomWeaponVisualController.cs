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
        Vector2 lastDrawOrigin;
        float lastAngle;
        float lastScale = 1f;
        bool hidVanilla;

        // Smooth recovery toward idle when FPSWeapon exits attacking early / is interrupted.
        float currentSwingAngle;
        Vector2 currentSwingOffset;
        float currentSwingScale = 1f;
        const float SwingRecoverSeconds = 0.14f;
        const float WeaponBaseSizeMul = 0.78f;
        // Clockwise OnGUI rotation tilts diagonal retro sprites (~bottom-right hilt to
        // top-left tip) so the blade stands upright on the right instead of pointing
        // across the center crosshair.
        const float IdleRestAngle = 26f;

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

            float resScale = Mathf.Clamp(Screen.height / 1080f, 0.55f, 2.0f);
            float targetAngle = 0f;
            Vector2 targetOffset = Vector2.zero;
            float targetScale = 1f;

            if (swinging)
            {
                EvaluateSwingPose(swingStyle, swingT, swingHitT, out targetAngle, out targetOffset, out targetScale);
                targetOffset *= resScale;
                currentSwingAngle = targetAngle;
                currentSwingOffset = targetOffset;
                currentSwingScale = targetScale;
            }
            else
            {
                // Exponential recovery so interrupted / early-exit attacks never snap to idle.
                float recoverK = 1f - Mathf.Exp(-dt / Mathf.Max(0.001f, SwingRecoverSeconds));
                currentSwingAngle = Mathf.Lerp(currentSwingAngle, 0f, recoverK);
                currentSwingOffset = Vector2.Lerp(currentSwingOffset, Vector2.zero, recoverK);
                currentSwingScale = Mathf.Lerp(currentSwingScale, 1f, recoverK);
            }

            Vector2 offset = new Vector2(breath * 0.35f, breath + bob) * resScale;
            offset += currentSwingOffset;
            offset.y += punch * resScale;

            // Tiny idle sway on top of the upright rest angle — swings are relative to idle.
            float idleSway = breath * 0.08f;
            lastOffset = offset;
            lastAngle = IdleRestAngle + currentSwingAngle + idleSway;
            lastScale = currentSwingScale * GetFoldScale();
        }

        /// <summary>
        /// Swing pose keyed so t==0 and t==1 are exact idle (angle 0, offset 0, scale 1).
        /// Wind-up eases in, peak lands at hitT (MeleeDamage), then follow-through eases
        /// all the way back to idle — no discontinuous snap when swinging ends.
        /// </summary>
        static void EvaluateSwingPose(
            WeaponStates style, float t, float hitT,
            out float angle, out Vector2 offset, out float scale)
        {
            t = Mathf.Clamp01(t);
            hitT = Mathf.Clamp(hitT, 0.05f, 0.95f);
            float windEnd = hitT * 0.35f;

            float windAng, peakAng, followAng;
            Vector2 windOff, peakOff, followOff;
            float peakScale, followScale;
            GetSwingKeyframes(style,
                out windAng, out windOff,
                out peakAng, out peakOff, out peakScale,
                out followAng, out followOff, out followScale);

            const float idleAng = 0f;
            Vector2 idleOff = Vector2.zero;
            const float idleScale = 1f;

            if (t <= windEnd)
            {
                // Idle → wind-up
                float u = windEnd > 0f ? EaseOutCubic(t / windEnd) : 1f;
                angle = Mathf.Lerp(idleAng, windAng, u);
                offset = Vector2.Lerp(idleOff, windOff, u);
                scale = Mathf.Lerp(idleScale, 1f, u);
            }
            else if (t <= hitT)
            {
                // Wind-up → peak (hit frame)
                float u = EaseOutCubic((t - windEnd) / Mathf.Max(1e-4f, hitT - windEnd));
                angle = Mathf.Lerp(windAng, peakAng, u);
                offset = Vector2.Lerp(windOff, peakOff, u);
                scale = Mathf.Lerp(1f, peakScale, u);
            }
            else
            {
                float u = (t - hitT) / Mathf.Max(1e-4f, 1f - hitT);
                if (u < 0.18f)
                {
                    // Peak → brief follow-through
                    float f = u / 0.18f;
                    angle = Mathf.Lerp(peakAng, followAng, f);
                    offset = Vector2.Lerp(peakOff, followOff, f);
                    scale = Mathf.Lerp(peakScale, followScale, f);
                }
                else
                {
                    // Follow-through → exact idle at t == 1
                    float f = EaseOutCubic((u - 0.18f) / 0.82f);
                    angle = Mathf.Lerp(followAng, idleAng, f);
                    offset = Vector2.Lerp(followOff, idleOff, f);
                    scale = Mathf.Lerp(followScale, idleScale, f);
                }
            }
        }

        static void GetSwingKeyframes(
            WeaponStates style,
            out float windAng, out Vector2 windOff,
            out float peakAng, out Vector2 peakOff, out float peakScale,
            out float followAng, out Vector2 followOff, out float followScale)
        {
            switch (style)
            {
                case WeaponStates.StrikeDown:
                case WeaponStates.StrikeDownLeft:
                case WeaponStates.StrikeDownRight:
                    windAng = 25f; windOff = new Vector2(40f, 30f);
                    peakAng = -55f; peakOff = new Vector2(-10f, -90f); peakScale = 0.88f;
                    followAng = -62f; followOff = new Vector2(-14f, -102f); followScale = 0.86f;
                    break;
                case WeaponStates.StrikeLeft:
                    windAng = -15f; windOff = new Vector2(60f, 10f);
                    peakAng = 50f; peakOff = new Vector2(-70f, -40f); peakScale = 0.92f;
                    followAng = 56f; followOff = new Vector2(-78f, -48f); followScale = 0.90f;
                    break;
                case WeaponStates.StrikeRight:
                    windAng = 20f; windOff = new Vector2(-50f, 5f);
                    peakAng = -60f; peakOff = new Vector2(55f, -35f); peakScale = 0.92f;
                    followAng = -66f; followOff = new Vector2(62f, -42f); followScale = 0.90f;
                    break;
                case WeaponStates.StrikeUp:
                    windAng = -10f; windOff = new Vector2(10f, 20f);
                    peakAng = 8f; peakOff = new Vector2(0f, -110f); peakScale = 0.80f;
                    followAng = 6f; followOff = new Vector2(2f, -118f); followScale = 0.82f;
                    break;
                default:
                    windAng = 10f; windOff = new Vector2(30f, 15f);
                    peakAng = -40f; peakOff = new Vector2(-20f, -70f); peakScale = 0.90f;
                    followAng = -46f; followOff = new Vector2(-24f, -80f); followScale = 0.88f;
                    break;
            }
        }

        Vector2 GetAnchor(float weaponHeight)
        {
            // Shift further right so the upright blade frames the right side cleanly.
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            float x = Screen.width * 0.66f;
            if (aspect > 1.7f)
                x = Screen.width * 0.68f;
            else if (aspect < 1.45f)
                x = Screen.width * 0.62f;
            float y = Screen.height - weaponHeight * 0.86f;
            return new Vector2(x, y);
        }

        float GetFoldScale()
        {
            float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
            // Folded ~16:10 ≈ 1.6; unfolded ~4:3 ≈ 1.33
            if (aspect < 1.45f)
                return 1.04f; // unfolded
            return 1.14f;
        }

        void DrawWeapon()
        {
            float w = activeTex.width * lastScale * (Screen.height / 200f) * WeaponBaseSizeMul;
            float h = activeTex.height * lastScale * (Screen.height / 200f) * WeaponBaseSizeMul;
            Vector2 anchor = GetAnchor(h);
            lastDrawOrigin = new Vector2(anchor.x + lastOffset.x, anchor.y + lastOffset.y);
            Rect rect = new Rect(lastDrawOrigin.x, lastDrawOrigin.y, w, h);

            Matrix4x4 prev = GUI.matrix;
            // Pivot near the actual hilt/pommel so clockwise IdleRestAngle lifts the blade upright.
            Vector2 pivot = new Vector2(rect.x + rect.width * 0.82f, rect.y + rect.height * 0.88f);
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
                    Pos = lastDrawOrigin + new Vector2(Random.Range(-20f, 40f), Random.Range(-60f, 10f)),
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
