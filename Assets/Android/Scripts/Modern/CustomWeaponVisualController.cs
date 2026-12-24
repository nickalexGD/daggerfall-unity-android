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
    /// 60fps first-person custom retro weapon renderer. Draws unique legendary blades and
    /// animated base-class long blades (Broadsword / Longsword / Saber / Katana) with material
    /// tinting and continuous-phase locomotion bob — zero snap when stopping or changing gait.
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
        bool activeIsUnique;
        Color activeTint = Color.white;
        Color activeSparkColor = Color.white;

        float swingT = 1f;
        float swingHitT = 0.4f;
        bool swinging;
        WeaponStates swingStyle = WeaponStates.Idle;
        WeaponStates lastWeaponState = WeaponStates.Idle;
        float hitStopPunch;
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

        // Continuous-phase gait bob — NEVER reset bobPhase when stopping.
        float bobPhase;
        float breathPhase;
        float bobWeight;          // 0 idle … 1 full walk bob
        float sprintBlend;        // 0 walk … 1 sprint
        float airDamp;            // 1 grounded … 0 airborne
        float swingBobAtten;      // 1 normal … 0 during swing
        float bobOffsetX, bobOffsetY, bobAngle;
        bool wasGrounded = true;

        // Jump / mid-air / landing weapon inertia (smooth damped springs — zero snap).
        float smoothedVy;
        float prevPlayerY;
        bool hasPrevPlayerY;
        float peakFallSpeed;      // most-negative vy while airborne
        float jumpOffsetY;        // spring position (down on takeoff / landing thump)
        float jumpSpringVel;      // spring velocity for jumpOffsetY
        float jumpOffsetX;        // subtle inward shift on heavy landings
        float jumpOffsetXVel;
        float jumpAngle;          // wrist tilt spring
        float jumpAngleVel;
        float airInertiaY;        // mid-air float tied to -vy
        float airInertiaAng;

        const float BobSmoothK = 8f;
        const float SprintSmoothK = 6f;
        const float AirSmoothK = 7f;
        const float SwingAttenK = 10f;
        const float PoseSmoothK = 12f;
        const float VySmoothK = 14f;
        const float JumpSpringK = 42f;
        const float JumpSpringDamp = 9.5f;
        const float AirInertiaSmoothK = 6.5f;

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
            Color c = new Color(def.ParticleR, def.ParticleG, def.ParticleB, 1f);
            SpawnSparks(c, 10);
        }

        public void OnConfirmedHitBase(Color sparkColor)
        {
            hitStopPunch = 1f;
            SpawnSparks(sparkColor, 8);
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

            // Unique blades take priority over base-class sprites.
            string uniqueId = UniqueLootCatalog.GetWeaponId(item);
            string id;
            bool isUnique;
            string resourcePath;
            Color tint;
            Color spark;

            if (!string.IsNullOrEmpty(uniqueId))
            {
                UniqueWeaponDef def;
                if (!UniqueLootCatalog.TryGetWeapon(uniqueId, out def))
                {
                    ClearActive();
                    return;
                }
                id = uniqueId;
                isUnique = true;
                resourcePath = def.SpriteResource;
                tint = Color.white;
                spark = new Color(def.ParticleR, def.ParticleG, def.ParticleB, 1f);
                activeDef = def;
            }
            else if (item != null && item.ItemGroup == ItemGroups.Weapons && TryResolveBaseWeapon(item, out resourcePath, out tint, out spark))
            {
                id = "base:" + ((Weapons)item.TemplateIndex).ToString().ToLowerInvariant()
                    + ":" + item.nativeMaterialValue;
                isUnique = false;
                activeDef = default(UniqueWeaponDef);
            }
            else
            {
                ClearActive();
                return;
            }

            if (id == activeWeaponId && activeTex != null)
            {
                activeTint = tint;
                activeSparkColor = spark;
                return;
            }

            activeWeaponId = id;
            activeIsUnique = isUnique;
            activeTint = tint;
            activeSparkColor = spark;
            activeTex = LoadPointTexture(resourcePath);
        }

        void ClearActive()
        {
            activeWeaponId = null;
            activeTex = null;
            activeIsUnique = false;
        }

        static bool TryResolveBaseWeapon(DaggerfallUnityItem item, out string resourcePath, out Color tint, out Color spark)
        {
            resourcePath = null;
            tint = Color.white;
            spark = Color.white;
            if (item == null)
                return false;

            Weapons template = (Weapons)item.TemplateIndex;
            if (!UniqueLootCatalog.TryGetBaseWeaponSprite(template, out resourcePath))
                return false;

            WeaponMaterialTypes mat = (WeaponMaterialTypes)item.nativeMaterialValue;
            tint = UniqueLootCatalog.GetMaterialTint(mat);
            spark = mat == WeaponMaterialTypes.Steel ? Color.white : tint;
            return true;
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
            dt = Mathf.Max(dt, 0.0001f);
            breathPhase += dt;

            UpdateLocomotionBob(dt);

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
                float recoverK = 1f - Mathf.Exp(-dt / Mathf.Max(0.001f, SwingRecoverSeconds));
                currentSwingAngle = Mathf.Lerp(currentSwingAngle, 0f, recoverK);
                currentSwingOffset = Vector2.Lerp(currentSwingOffset, Vector2.zero, recoverK);
                currentSwingScale = Mathf.Lerp(currentSwingScale, 1f, recoverK);
            }

            // Idle breath (very subtle) + locomotion bob + jump/landing inertia.
            float breathY = Mathf.Sin(breathPhase * 1.55f) * 2.2f;
            float breathX = Mathf.Sin(breathPhase * 1.1f) * 0.9f;
            float breathAng = Mathf.Sin(breathPhase * 1.25f) * 0.4f;

            Vector2 offset = new Vector2(
                (breathX + bobOffsetX + jumpOffsetX) * resScale,
                (breathY + bobOffsetY + jumpOffsetY + airInertiaY) * resScale);
            offset += currentSwingOffset;
            offset.y += punch * resScale;

            lastOffset = offset;
            lastAngle = IdleRestAngle + currentSwingAngle + breathAng + bobAngle + jumpAngle + airInertiaAng;
            lastScale = currentSwingScale * GetFoldScale();
        }

        /// <summary>
        /// Continuous-phase gait oscillator. bobPhase is never reset — stopping mid-stride
        /// glides to idle via exponential smoothing of bobWeight / offsets.
        /// Jump takeoff, mid-air float, and landing thump use damped springs (zero snap).
        /// </summary>
        void UpdateLocomotionBob(float dt)
        {
            PlayerMotor motor = GameManager.Instance != null ? GameManager.Instance.PlayerMotor : null;
            CharacterController cc = motor != null ? motor.controller : null;
            Transform playerTf = GameManager.Instance != null && GameManager.Instance.PlayerObject != null
                ? GameManager.Instance.PlayerObject.transform
                : null;

            bool grounded = motor != null && motor.IsGrounded;
            Vector3 horizVel = Vector3.zero;
            float rawVy = 0f;
            if (cc != null)
            {
                Vector3 v = cc.velocity;
                horizVel = new Vector3(v.x, 0f, v.z);
                rawVy = v.y;
            }
            else if (motor != null)
            {
                Vector3 md = motor.MoveDirection;
                horizVel = new Vector3(md.x, 0f, md.z);
            }

            // Fallback when CharacterController reports 0 vertical (common mid-transition).
            if (Mathf.Abs(rawVy) < 0.001f && playerTf != null && hasPrevPlayerY && dt > 1e-5f)
                rawVy = (playerTf.position.y - prevPlayerY) / dt;
            if (playerTf != null)
            {
                prevPlayerY = playerTf.position.y;
                hasPrevPlayerY = true;
            }

            float vyK = 1f - Mathf.Exp(-VySmoothK * dt);
            smoothedVy = Mathf.Lerp(smoothedVy, rawVy, vyK);

            float speed = horizVel.magnitude;
            float walkRef = 3.2f;
            float speedNorm = Mathf.Clamp01(speed / walkRef);

            bool running = motor != null && motor.IsRunning && speedNorm > 0.15f;
            bool moving = grounded && speedNorm > 0.04f && motor != null && !motor.IsStandingStill;

            // --- Jump takeoff: crisp downward lag + slight backward wrist tilt ---
            if (wasGrounded && !grounded && smoothedVy > 0.5f)
            {
                jumpSpringVel += -95f;
                jumpAngleVel += 28f;
                peakFallSpeed = 0f;
            }

            // --- Mid-air: track peak fall speed; float blade with -vy ---
            float targetAirInertiaY = 0f;
            float targetAirInertiaAng = 0f;
            if (!grounded)
            {
                if (smoothedVy < peakFallSpeed)
                    peakFallSpeed = smoothedVy;

                // Rising (vy>0): blade pulls gently down. Near apex: light. Falling: floats up.
                targetAirInertiaY = Mathf.Clamp(-smoothedVy * 3.2f, -14f, 18f);
                targetAirInertiaAng = Mathf.Clamp(-smoothedVy * 1.1f, -6f, 8f);
            }
            else
            {
                targetAirInertiaY = 0f;
                targetAirInertiaAng = 0f;
            }

            float airK = 1f - Mathf.Exp(-AirInertiaSmoothK * dt);
            airInertiaY = Mathf.Lerp(airInertiaY, targetAirInertiaY, airK);
            airInertiaAng = Mathf.Lerp(airInertiaAng, targetAirInertiaAng, airK);

            // --- Landing impact: fall-speed-scaled springy thump ---
            if (!wasGrounded && grounded)
            {
                float impact = Mathf.Clamp01((-peakFallSpeed - 0.8f) / 8f); // 0 gentle hop … 1 hard drop
                float thump = Mathf.Lerp(-8f, -22f, impact);
                jumpSpringVel += thump * 6.5f;
                jumpOffsetXVel += Mathf.Lerp(-4f, -18f, impact); // subtle inward on bigger drops
                jumpAngleVel += Mathf.Lerp(6f, 18f, impact);     // wrist dip
                peakFallSpeed = 0f;
            }
            wasGrounded = grounded;

            // Damped springs settle organically back to idle (no snap).
            IntegrateSpring(ref jumpOffsetY, ref jumpSpringVel, 0f, JumpSpringK, JumpSpringDamp, dt);
            IntegrateSpring(ref jumpOffsetX, ref jumpOffsetXVel, 0f, JumpSpringK * 0.85f, JumpSpringDamp, dt);
            IntegrateSpring(ref jumpAngle, ref jumpAngleVel, 0f, JumpSpringK * 0.9f, JumpSpringDamp, dt);

            float targetBobWeight = moving ? Mathf.Lerp(0.35f, 1f, speedNorm) : 0f;
            float targetSprint = running ? 1f : 0f;
            float targetAir = grounded ? 1f : 0f;
            float targetSwingAtten = swinging ? 0.12f : 1f;

            bobWeight = Mathf.Lerp(bobWeight, targetBobWeight, 1f - Mathf.Exp(-BobSmoothK * dt));
            sprintBlend = Mathf.Lerp(sprintBlend, targetSprint, 1f - Mathf.Exp(-SprintSmoothK * dt));
            airDamp = Mathf.Lerp(airDamp, targetAir, 1f - Mathf.Exp(-AirSmoothK * dt));
            swingBobAtten = Mathf.Lerp(swingBobAtten, targetSwingAtten, 1f - Mathf.Exp(-SwingAttenK * dt));

            // Continuous phase — never snap to 0.
            float walkFreq = 5.5f;
            float sprintFreq = 7.8f;
            float currentFreq = Mathf.Lerp(walkFreq, sprintFreq, sprintBlend);
            // Idle breath uses a separate slow phase already; keep bobPhase advancing slowly at rest
            // so resume mid-cycle stays continuous (tiny advance when idle).
            float phaseAdvance = moving ? currentFreq : 0.35f;
            bobPhase += dt * phaseAdvance;

            float ampScale = bobWeight * airDamp * swingBobAtten;
            float sprintAmp = Mathf.Lerp(1f, 1.35f, sprintBlend);

            // Figure-8: horizontal sin, vertical double-frequency footstep dip, wrist roll.
            float rawX = Mathf.Sin(bobPhase) * 5.5f * sprintAmp;
            float rawY = -Mathf.Abs(Mathf.Cos(bobPhase)) * 6.5f * sprintAmp;
            // Alternate: also mix a sin(2p) component for smoother rise
            rawY += Mathf.Sin(bobPhase * 2f) * 1.5f * sprintAmp;
            float rawAng = Mathf.Cos(bobPhase) * 1.8f * sprintAmp;

            // Sprint carry tuck — slight inward/downward + gentle angle tilt.
            float tuckX = -3.5f * sprintBlend;
            float tuckY = 2.5f * sprintBlend;
            float tuckAng = -2.2f * sprintBlend;

            float targetX = (rawX + tuckX) * ampScale;
            float targetY = (rawY + tuckY) * ampScale;
            float targetA = (rawAng + tuckAng) * ampScale;

            // When fully idle, still allow tiny residual from breath path (ampScale→0).
            float poseK = 1f - Mathf.Exp(-PoseSmoothK * dt);
            bobOffsetX = Mathf.Lerp(bobOffsetX, targetX, poseK);
            bobOffsetY = Mathf.Lerp(bobOffsetY, targetY, poseK);
            bobAngle = Mathf.Lerp(bobAngle, targetA, poseK);
        }

        static void IntegrateSpring(ref float pos, ref float vel, float target, float stiffness, float damping, float dt)
        {
            float accel = (target - pos) * stiffness - vel * damping;
            vel += accel * dt;
            pos += vel * dt;
        }

        /// <summary>
        /// Swing pose keyed so t==0 and t==1 are exact idle (angle 0, offset 0, scale 1).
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
                float u = windEnd > 0f ? EaseOutCubic(t / windEnd) : 1f;
                angle = Mathf.Lerp(idleAng, windAng, u);
                offset = Vector2.Lerp(idleOff, windOff, u);
                scale = Mathf.Lerp(idleScale, 1f, u);
            }
            else if (t <= hitT)
            {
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
                    float f = u / 0.18f;
                    angle = Mathf.Lerp(peakAng, followAng, f);
                    offset = Vector2.Lerp(peakOff, followOff, f);
                    scale = Mathf.Lerp(peakScale, followScale, f);
                }
                else
                {
                    float f = EaseOutCubic((u - 0.18f) / 0.82f);
                    angle = Mathf.Lerp(followAng, idleAng, f);
                    offset = Vector2.Lerp(followOff, idleOff, f);
                    scale = Mathf.Lerp(followScale, idleScale, f);
                }
            }
        }

        /// <summary>
        /// Every strike aims through the center crosshair. Negative offset.x / angle pull the
        /// diagonal retro sprite (hilt BR → tip TL) left toward screen center; positive values
        /// push it off the right edge and must be avoided on peak/follow-through.
        /// </summary>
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
                    // Overhead / diagonal cleave straight down through center.
                    windAng = 6f; windOff = new Vector2(-45f, -75f);
                    peakAng = -54f; peakOff = new Vector2(-140f, 25f); peakScale = 1.08f;
                    followAng = -60f; followOff = new Vector2(-150f, 38f); followScale = 1.04f;
                    break;
                case WeaponStates.StrikeLeft:
                    // Primary right-to-left slash: compact wind-up, whip across center.
                    windAng = 8f; windOff = new Vector2(8f, -15f);
                    peakAng = -58f; peakOff = new Vector2(-195f, -45f); peakScale = 1.06f;
                    followAng = -64f; followOff = new Vector2(-215f, -35f); followScale = 1.02f;
                    break;
                case WeaponStates.StrikeRight:
                    // Left-to-right backhand: wind up left of center, slash back across — never +55 off-screen.
                    windAng = -62f; windOff = new Vector2(-235f, -25f);
                    peakAng = -10f; peakOff = new Vector2(-35f, -40f); peakScale = 1.06f;
                    followAng = -4f; followOff = new Vector2(-15f, -32f); followScale = 1.02f;
                    break;
                case WeaponStates.StrikeUp:
                    // Forward center thrust / lunge into the reticle.
                    windAng = -12f; windOff = new Vector2(-30f, 25f);
                    peakAng = -32f; peakOff = new Vector2(-145f, -95f); peakScale = 1.15f;
                    followAng = -28f; followOff = new Vector2(-155f, -105f); followScale = 1.08f;
                    break;
                default:
                    windAng = 6f; windOff = new Vector2(-20f, -20f);
                    peakAng = -48f; peakOff = new Vector2(-160f, -30f); peakScale = 1.05f;
                    followAng = -54f; followOff = new Vector2(-175f, -25f); followScale = 1.02f;
                    break;
            }
        }

        Vector2 GetAnchor(float weaponHeight)
        {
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
            if (aspect < 1.45f)
                return 1.04f;
            return 1.14f;
        }

        void DrawWeapon()
        {
            float w = activeTex.width * lastScale * (Screen.height / 200f) * WeaponBaseSizeMul;
            float h = activeTex.height * lastScale * (Screen.height / 200f) * WeaponBaseSizeMul;
            Vector2 anchor = GetAnchor(h);
            Vector2 origin = new Vector2(anchor.x + lastOffset.x, anchor.y + lastOffset.y);

            // Keep the draw rect on-screen on both 4:3 (Z Fold unfolded) and 16:10 (folded).
            // Clamp so wind-up / follow-through never shove the weapon past the right edge.
            const float rightPad = 4f;
            float maxOriginX = Screen.width - rightPad - w * 0.35f;
            if (origin.x > maxOriginX)
                origin.x = maxOriginX;
            // Soft left floor so StrikeRight wind-up stays visible without clipping the hilt off-frame.
            float minOriginX = -w * 0.55f;
            if (origin.x < minOriginX)
                origin.x = minOriginX;

            lastDrawOrigin = origin;
            Rect rect = new Rect(origin.x, origin.y, w, h);

            Matrix4x4 prev = GUI.matrix;
            Color prevColor = GUI.color;
            Vector2 pivot = new Vector2(rect.x + rect.width * 0.82f, rect.y + rect.height * 0.88f);
            GUIUtility.RotateAroundPivot(lastAngle, pivot);
            GUI.color = activeIsUnique ? Color.white : activeTint;
            GUI.DrawTexture(rect, activeTex, ScaleMode.StretchToFill, true);
            GUI.color = prevColor;
            GUI.matrix = prev;
        }

        void SpawnSparks(Color c, int count)
        {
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
