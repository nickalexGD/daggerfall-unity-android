// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Camp-only Phase 2 tactical AI for Contract Board Open Camp foes.
    /// Three-state machine (Unalerted / Suspicious / Alerted) with capped sight/hearing,
    /// FOV-gated LOS, investigate walks, and one-hop alert shouts.
    /// Never attached to dungeon/overworld enemies — does not alter global
    /// <see cref="EnemySenses"/> defaults.
    /// Execution order is after <see cref="EnemySenses"/> / <see cref="EnemyMotor"/> so we
    /// wrap senses handlers and apply grounded patrol/investigate
    /// <see cref="CharacterController.SimpleMove"/> after stock gravity.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class OpenCampEnemyTactics : MonoBehaviour
    {
        public enum TacticalState
        {
            Unalerted = 0,
            Suspicious = 1,
            Alerted = 2,
        }

        public const float TacticalSightMeters = 12.0f;
        public const float LookoutSightMeters = 15.0f;
        public const float UnalertedHalfFovDegrees = 58f;
        public const float TacticalHearingMeters = 5.5f;
        public const float QuietHearingMeters = 3.5f;
        public const float AlertShoutRadiusMeters = 7.0f;
        public const float SuspicionPauseSeconds = 1.5f;
        public const float InvestigateMaxSeconds = 5.0f;
        public const float InvestigateSpeedMeters = 1.6f;
        public const float CloseInstantAlertMeters = 6.5f;
        public const float InvestigateConfirmMeters = 3.5f;
        public const float PatrolSpeedMeters = 1.85f;
        public const float PatrolPauseMinSeconds = 2.5f;
        public const float PatrolPauseMaxSeconds = 4.0f;
        public const float WaypointArriveMeters = 0.55f;
        public const float EnemyEyeHeight = 1.45f;
        public const float PlayerEyeHeight = 1.55f;
        public const float ElevatedLookoutYOffset = 2.5f;
        public const float ElevatedLookoutHoldRadius = 2.2f;
        public const float ElevatedLookoutReleaseDistance = 6f;

        OpenCampLayoutCatalog.EnemyRole role;
        Vector3[] worldWaypoints;
        Vector3 holdFacing = Vector3.forward;
        Vector3 campCenter;
        Vector3 spawnWorldXZ;
        float spawnYOffset;
        string pocketId = "pocket_a";

        EnemySenses senses;
        EnemyMotor motor;
        CharacterController controller;
        DaggerfallEntityBehaviour entityBehaviour;

        EnemySenses.CanSeeTargetCallback originalCanSee;
        EnemySenses.CanHearTargetCallback originalCanHear;
        float defaultSightRadius;
        float defaultHearingRadius;
        bool handlersHooked;

        TacticalState state = TacticalState.Unalerted;
        bool localAlertReceived;
        bool alertBroadcastSent;
        bool hasPendingLocalAlert;
        float pendingAlertDelay;
        Vector3 pendingAlertPos;
        int waypointIndex;
        float pauseRemaining;
        float healthAtSpawn = -1f;
        Vector3 investigatePos;
        float suspicionTimer;
        float investigateTimer;
        float moveSpeed = PatrolSpeedMeters;
        Vector3 lastProgressPos;
        float progressSampleTimer;
        float unstuckTimer;
        Vector3 unstuckDir;
        int patrolStallCount;
        int unstuckLateralSign = 1;
        bool motorDisabledForUnstuck;

        /// <summary>Horizontal patrol/investigate velocity direction (zero while paused / idle / alerted). Consumed in FixedUpdate.</summary>
        Vector3 patrolMoveDir;

        /// <summary>True when this unit's role is Commander (elite HP handled by encounter controller).</summary>
        public bool IsCommander
        {
            get { return role == OpenCampLayoutCatalog.EnemyRole.Commander; }
        }

        public TacticalState CurrentState { get { return state; } }

        /// <summary>
        /// Configure role, optional patrol path, hold facing, camp center, and optional lookout deck elevation.
        /// Call once immediately after spawn (before SetActive if possible).
        /// </summary>
        public void Configure(
            OpenCampLayoutCatalog.EnemyRole enemyRole,
            Vector3[] patrolWorldWaypoints,
            Vector3 preferredFacing,
            Vector3 campWorldCenter,
            float lookoutYOffset = 0f,
            string enemyPocketId = null)
        {
            role = enemyRole;
            worldWaypoints = patrolWorldWaypoints;
            holdFacing = preferredFacing.sqrMagnitude > 0.001f ? preferredFacing.normalized : Vector3.forward;
            campCenter = campWorldCenter;
            spawnYOffset = lookoutYOffset;
            pocketId = string.IsNullOrEmpty(enemyPocketId) ? "pocket_a" : enemyPocketId;
        }

        void Start()
        {
            senses = GetComponent<EnemySenses>();
            motor = GetComponent<EnemyMotor>();
            controller = GetComponent<CharacterController>();
            entityBehaviour = GetComponent<DaggerfallEntityBehaviour>();

            Vector3 spawnPos = transform.position;
            spawnWorldXZ = new Vector3(spawnPos.x, 0f, spawnPos.z);
            lastProgressPos = spawnPos;
            // If Configure did not pass elevation, infer from spawn Y vs camp center (elevated decks).
            if (spawnYOffset <= 0f && campCenter != Vector3.zero)
            {
                float inferred = spawnPos.y - campCenter.y;
                if (inferred >= ElevatedLookoutYOffset)
                    spawnYOffset = inferred;
            }

            if (entityBehaviour != null && entityBehaviour.Entity != null)
                healthAtSpawn = entityBehaviour.Entity.CurrentHealth;

            HookSenses();
            ApplyTacticalRadii();

            if (role == OpenCampLayoutCatalog.EnemyRole.Patrol
                && worldWaypoints != null
                && worldWaypoints.Length >= 2)
            {
                waypointIndex = 0;
                pauseRemaining = UnityEngine.Random.Range(PatrolPauseMinSeconds, PatrolPauseMaxSeconds);
            }
            else
            {
                FaceDirection(holdFacing);
            }
        }

        void OnDestroy()
        {
            RestoreMotorAfterUnstuck();
            UnhookSenses();
        }

        void OnDisable()
        {
            RestoreMotorAfterUnstuck();
        }

        void LateUpdate()
        {
            patrolMoveDir = Vector3.zero;
            moveSpeed = PatrolSpeedMeters;

            if (state != TacticalState.Alerted && hasPendingLocalAlert)
            {
                pendingAlertDelay -= Time.deltaTime;
                if (pendingAlertDelay <= 0f)
                {
                    hasPendingLocalAlert = false;
                    EnterAlerted(pendingAlertPos, broadcast: false);
                }
            }

            if (senses == null)
                return;

            if (state == TacticalState.Alerted)
            {
                ApplyAlertedCappedRadii();
                ClampElevatedLookoutToDeck();
                return;
            }

            ApplyTacticalRadii();

            switch (state)
            {
                case TacticalState.Unalerted:
                    TickUnalerted();
                    break;
                case TacticalState.Suspicious:
                    TickSuspicious();
                    break;
            }
        }

        void FixedUpdate()
        {
            if (controller == null)
                return;

            TickStallDetector();

            // Unstuck slide can run while Alerted so a stalled chase can clear a gatepost.
            if (unstuckTimer > 0f)
            {
                unstuckTimer -= Time.fixedDeltaTime;
                if (motor != null && motor.enabled)
                {
                    motor.enabled = false;
                    motorDisabledForUnstuck = true;
                }
                if (unstuckTimer > 0f)
                {
                    controller.SimpleMove(unstuckDir * Mathf.Max(moveSpeed, 2.2f));
                    if (spawnYOffset >= ElevatedLookoutYOffset)
                        SnapToElevatedSlab();
                    return;
                }

                RestoreMotorAfterUnstuck();
            }
            else
            {
                RestoreMotorAfterUnstuck();
            }

            // Alerted foes yield CharacterController ownership to EnemyMotor when not stuck.
            if (state == TacticalState.Alerted)
                return;

            // EnemyMotor owns movement once pursuing.
            if (motor != null && senses != null && senses.DetectedTarget)
            {
                patrolMoveDir = Vector3.zero;
                return;
            }

            if (patrolMoveDir.sqrMagnitude < 0.0001f)
            {
                // Keep elevated units glued to slab colliders even while paused.
                if (spawnYOffset >= ElevatedLookoutYOffset)
                    SnapToElevatedSlab();
                return;
            }

            // Native gravity + slope/ramp following — same path as grounded EnemyMotor.
            // Unalerted patrol and Suspicious investigate both use SimpleMove (no flying).
            controller.SimpleMove(patrolMoveDir * moveSpeed);

            // Elevated lookouts/commanders patrol on 3.2/6.4/9.6 m slabs: re-seat via
            // downward raycast that ignores enemy colliders so they never snap to ground
            // or drift upward after SimpleMove gravity.
            if (spawnYOffset >= ElevatedLookoutYOffset)
                SnapToElevatedSlab();
        }

        void TickStallDetector()
        {
            if (IsElevatedLookout() || controller == null)
                return;

            progressSampleTimer += Time.fixedDeltaTime;
            if (progressSampleTimer < 0.45f)
                return;
            progressSampleTimer = 0f;

            bool activelyMoving = (state != TacticalState.Alerted && patrolMoveDir.sqrMagnitude > 0.01f)
                || (state == TacticalState.Alerted && HorizontalDistanceToPlayer() > 2.6f);

            Vector3 pos = transform.position;
            Vector3 delta = pos - lastProgressPos;
            delta.y = 0f;
            float displacement = delta.magnitude;
            lastProgressPos = pos;

            if (!activelyMoving || displacement >= 0.25f)
                return;

            Vector3 wantDir = ResolveWantDir();
            unstuckDir = PickUnstuckDirection(wantDir);
            unstuckTimer = 1.1f;

            if (state == TacticalState.Unalerted
                && role == OpenCampLayoutCatalog.EnemyRole.Patrol
                && worldWaypoints != null
                && worldWaypoints.Length >= 2)
            {
                patrolStallCount++;
                if (patrolStallCount >= 2)
                {
                    waypointIndex = (waypointIndex + 1) % worldWaypoints.Length;
                    patrolStallCount = 0;
                }
            }
        }

        Vector3 ResolveWantDir()
        {
            if (state == TacticalState.Alerted)
            {
                Vector3 toPlayer = Flatten(GetPlayerPosition() - transform.position);
                if (toPlayer.sqrMagnitude > 0.0001f)
                    return toPlayer.normalized;
            }
            else if (patrolMoveDir.sqrMagnitude > 0.0001f)
            {
                return Flatten(patrolMoveDir).normalized;
            }

            Vector3 fwd = Flatten(transform.forward);
            return fwd.sqrMagnitude > 0.0001f ? fwd.normalized : Vector3.forward;
        }

        Vector3 PickUnstuckDirection(Vector3 wantDir)
        {
            Vector3 origin = transform.position + Vector3.up * 1.0f;
            float[] angles = { 45f, -45f, 90f, -90f };
            for (int i = 0; i < angles.Length; i++)
            {
                Vector3 probe = Quaternion.Euler(0f, angles[i], 0f) * wantDir;
                probe.y = 0f;
                if (probe.sqrMagnitude < 0.0001f)
                    continue;
                probe.Normalize();
                if (IsUnstuckProbeClear(origin, probe))
                    return probe;
            }

            Vector3 lateral = Vector3.Cross(Vector3.up, wantDir);
            if (lateral.sqrMagnitude < 0.0001f)
                lateral = Vector3.Cross(Vector3.up, transform.forward);
            lateral.Normalize();
            lateral *= unstuckLateralSign;
            unstuckLateralSign = -unstuckLateralSign;

            if (campCenter != Vector3.zero)
            {
                Vector3 fromCenter = Flatten(transform.position - campCenter);
                if (fromCenter.magnitude > 8f)
                {
                    Vector3 toCenter = Flatten(campCenter - transform.position);
                    if (toCenter.sqrMagnitude > 0.01f)
                        return toCenter.normalized;
                }
            }

            return lateral;
        }

        bool IsUnstuckProbeClear(Vector3 origin, Vector3 dir)
        {
            int mask = DFULayerMasks.CorporealMaskWithPlayerExcluded;
            RaycastHit[] hits = Physics.RaycastAll(
                origin, dir, 2.2f, mask, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0)
                return true;

            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                Transform hitT = hits[i].transform;
                if (hitT == null)
                    continue;
                if (hitT == transform || hitT.IsChildOf(transform))
                    continue;

                DaggerfallEntityBehaviour hitEntity = hitT.GetComponent<DaggerfallEntityBehaviour>();
                if (hitEntity == null)
                    hitEntity = hitT.GetComponentInParent<DaggerfallEntityBehaviour>();
                if (hitEntity != null)
                    continue;
                if (hitT.GetComponent<EnemyMotor>() != null || hitT.GetComponentInParent<EnemyMotor>() != null)
                    continue;
                if (hitT.GetComponent<CharacterController>() != null
                    && hitT.GetComponentInParent<DaggerfallEntityBehaviour>() != null)
                    continue;

                return false;
            }

            return true;
        }

        float HorizontalDistanceToPlayer()
        {
            Vector3 toPlayer = Flatten(GetPlayerPosition() - transform.position);
            return toPlayer.magnitude;
        }

        /// <summary>
        /// Raycast down from currentY + 1.2 m onto slab colliders, ignoring enemy colliders.
        /// </summary>
        void SnapToElevatedSlab()
        {
            Vector3 pos = transform.position;
            Vector3 origin = new Vector3(pos.x, pos.y + 1.2f, pos.z);
            RaycastHit[] hits = Physics.RaycastAll(
                origin, Vector3.down, Mathf.Max(4.0f, spawnYOffset + 2.0f),
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (hits == null || hits.Length == 0)
                return;

            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            float minAcceptY = (campCenter != Vector3.zero ? campCenter.y : pos.y - spawnYOffset) + 2.0f;
            for (int i = 0; i < hits.Length; i++)
            {
                Transform hitT = hits[i].transform;
                if (hitT == null)
                    continue;
                if (hitT == transform || hitT.IsChildOf(transform))
                    continue;
                if (hitT.GetComponent<EnemyMotor>() != null
                    || hitT.GetComponentInParent<EnemyMotor>() != null)
                    continue;
                if (hitT.GetComponent<DaggerfallEntityBehaviour>() != null
                    || hitT.GetComponentInParent<DaggerfallEntityBehaviour>() != null)
                    continue;
                if (hits[i].point.y < minAcceptY)
                    continue;

                float targetY = hits[i].point.y + 0.05f;
                if (controller != null)
                    targetY += controller.height * 0.5f;
                else
                    targetY += 1.0f;

                Vector3 p = transform.position;
                p.y = targetY;
                transform.position = p;
                return;
            }
        }

        void TickUnalerted()
        {
            if (WasDamaged())
            {
                EnterAlerted(GetPlayerPosition(), broadcast: true);
                return;
            }

            DaggerfallEntityBehaviour player = GameManager.Instance != null
                ? GameManager.Instance.PlayerEntityBehaviour
                : null;

            bool clearSight = player != null && HasClearTacticalSight(player);
            float dist = senses != null ? senses.DistanceToTarget : float.MaxValue;

            if (clearSight && dist <= CloseInstantAlertMeters)
            {
                EnterAlerted(player.transform.position, broadcast: true);
                return;
            }

            bool heard = CanHearPlayer();
            if ((clearSight && dist <= RoleSightMeters()) || heard)
            {
                EnterSuspicious(player != null ? player.transform.position : transform.position + transform.forward * 4f);
                return;
            }

            // Suppress far residual detections while still in tactical hold.
            if (senses.DetectedTarget && dist > CurrentHearingMeters() && !clearSight)
                senses.DetectedTarget = false;

            if (role == OpenCampLayoutCatalog.EnemyRole.Patrol
                && worldWaypoints != null
                && worldWaypoints.Length >= 2)
            {
                TickPatrolState();
            }
            else
            {
                // Lookout / FireGuard / Commander hold post facing.
                FaceDirection(holdFacing);
            }
        }

        void TickSuspicious()
        {
            if (WasDamaged())
            {
                EnterAlerted(GetPlayerPosition(), broadcast: true);
                return;
            }

            DaggerfallEntityBehaviour player = GameManager.Instance != null
                ? GameManager.Instance.PlayerEntityBehaviour
                : null;
            bool clearSight = player != null && HasClearTacticalSight(player);
            float dist = senses != null ? senses.DistanceToTarget : float.MaxValue;

            if (clearSight && dist <= CloseInstantAlertMeters)
            {
                EnterAlerted(player.transform.position, broadcast: true);
                return;
            }

            // Keep DetectedTarget suppressed so EnemyMotor does not seize the controller mid-investigate.
            if (senses != null)
                senses.DetectedTarget = false;

            FaceDirection(Flatten(investigatePos - transform.position));

            if (suspicionTimer > 0f)
            {
                suspicionTimer -= Time.deltaTime;
                patrolMoveDir = Vector3.zero;
                moveSpeed = InvestigateSpeedMeters;
                return;
            }

            Vector3 toInvest = Flatten(investigatePos - transform.position);
            float horizDist = toInvest.magnitude;

            // Close enough to the investigate point while player still visible → combat.
            if (horizDist <= InvestigateConfirmMeters && clearSight)
            {
                EnterAlerted(player != null ? player.transform.position : investigatePos, broadcast: true);
                return;
            }

            investigateTimer -= Time.deltaTime;
            if (investigateTimer <= 0f)
            {
                // Lost the trail — resume unalerted idle/patrol.
                state = TacticalState.Unalerted;
                patrolMoveDir = Vector3.zero;
                ApplyTacticalRadii();
                return;
            }

            if (horizDist > WaypointArriveMeters)
            {
                patrolMoveDir = toInvest / horizDist;
                moveSpeed = InvestigateSpeedMeters;
            }
            else
            {
                patrolMoveDir = Vector3.zero;
                moveSpeed = InvestigateSpeedMeters;
            }
        }

        void EnterSuspicious(Vector3 heardOrSeenPos)
        {
            state = TacticalState.Suspicious;
            investigatePos = heardOrSeenPos;
            suspicionTimer = SuspicionPauseSeconds;
            investigateTimer = InvestigateMaxSeconds;
            patrolMoveDir = Vector3.zero;
            moveSpeed = InvestigateSpeedMeters;
            if (senses != null)
                senses.DetectedTarget = false;
            FaceDirection(Flatten(investigatePos - transform.position));
        }

        void EnterAlerted(Vector3 playerPos, bool broadcast)
        {
            if (state == TacticalState.Alerted)
                return;

            state = TacticalState.Alerted;
            ReleaseTacticalHold();

            if (broadcast && !alertBroadcastSent && !localAlertReceived)
            {
                alertBroadcastSent = true;
                BroadcastLocalAlert(playerPos);
            }
        }

        /// <summary>
        /// One-hop camp shout. Recipients transition to Alerted without re-broadcasting.
        /// </summary>
        public void ReceiveLocalAlert(Vector3 playerPos)
        {
            if (state == TacticalState.Alerted || hasPendingLocalAlert)
                return;
            localAlertReceived = true;
            hasPendingLocalAlert = true;
            pendingAlertPos = playerPos;
            pendingAlertDelay = UnityEngine.Random.Range(0.8f, 1.8f);
            if (state == TacticalState.Unalerted)
                EnterSuspicious(playerPos);
        }

        void BroadcastLocalAlert(Vector3 playerPos)
        {
            Transform root = transform.root != null ? transform.root : transform.parent;
            if (root == null)
                root = transform;

            OpenCampEnemyTactics[] siblings = root.GetComponentsInChildren<OpenCampEnemyTactics>(true);
            Vector3 myPos = transform.position;
            float shoutSq = AlertShoutRadiusMeters * AlertShoutRadiusMeters;
            for (int i = 0; i < siblings.Length; i++)
            {
                OpenCampEnemyTactics other = siblings[i];
                if (other == null || other == this)
                    continue;
                if (!string.Equals(pocketId, other.pocketId, StringComparison.OrdinalIgnoreCase))
                    continue;
                Vector3 delta = other.transform.position - myPos;
                if (delta.sqrMagnitude > shoutSq)
                    continue;
                if (!HasUnobstructedSiblingLos(other))
                    continue;
                other.ReceiveLocalAlert(playerPos);
            }
        }

        /// <summary>
        /// Eye-to-eye LOS to a sibling. Solid non-enemy hits block; other enemies are ignored.
        /// A clear path, or a hit on the target sibling, allows the shout.
        /// </summary>
        bool HasUnobstructedSiblingLos(OpenCampEnemyTactics other)
        {
            if (other == null)
                return false;

            Vector3 eye = transform.position + Vector3.up * EnemyEyeHeight;
            Vector3 otherEye = other.transform.position + Vector3.up * EnemyEyeHeight;
            Vector3 delta = otherEye - eye;
            float mag = delta.magnitude;
            if (mag < 0.05f)
                return true;

            Vector3 dir = delta / mag;
            RaycastHit[] hits = Physics.RaycastAll(eye, dir, mag, DFULayerMasks.CorporealMask);
            if (hits == null || hits.Length == 0)
                return true;

            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            Transform otherT = other.transform;
            for (int i = 0; i < hits.Length; i++)
            {
                Transform hitT = hits[i].transform;
                if (hitT == null)
                    continue;
                if (hitT == transform || hitT.IsChildOf(transform))
                    continue;
                if (hitT == otherT || hitT.IsChildOf(otherT))
                    return true;

                DaggerfallEntityBehaviour hitEntity = hitT.GetComponent<DaggerfallEntityBehaviour>();
                if (hitEntity == null)
                    hitEntity = hitT.GetComponentInParent<DaggerfallEntityBehaviour>();
                if (hitEntity != null)
                    continue;
                if (hitT.GetComponent<EnemyMotor>() != null || hitT.GetComponentInParent<EnemyMotor>() != null)
                    continue;
                if (hitT.GetComponent<CharacterController>() != null
                    && hitT.GetComponentInParent<DaggerfallEntityBehaviour>() != null)
                    continue;
                if (hitT.GetComponent<OpenCampEnemyTactics>() != null
                    || hitT.GetComponentInParent<OpenCampEnemyTactics>() != null)
                    continue;

                return false;
            }

            return true;
        }

        bool IsElevatedLookout()
        {
            // Any role seated on 3.2 m+ slabs uses elevated hold/clamp behavior.
            return spawnYOffset >= ElevatedLookoutYOffset;
        }

        void ClampElevatedLookoutToDeck()
        {
            if (!IsElevatedLookout())
                return;

            Vector3 playerPos = GetPlayerPosition();
            Vector3 flatToPlayer = Flatten(playerPos - transform.position);
            if (flatToPlayer.magnitude <= ElevatedLookoutReleaseDistance)
                return;

            Vector3 flatPos = Flatten(transform.position);
            Vector3 fromSpawn = flatPos - spawnWorldXZ;
            float dist = fromSpawn.magnitude;
            if (dist <= ElevatedLookoutHoldRadius)
                return;

            Vector3 clampedXZ = spawnWorldXZ + fromSpawn * (ElevatedLookoutHoldRadius / dist);
            Vector3 p = transform.position;
            p.x = clampedXZ.x;
            p.z = clampedXZ.z;
            transform.position = p;
        }

        float RoleSightMeters()
        {
            return role == OpenCampLayoutCatalog.EnemyRole.Lookout ? LookoutSightMeters : TacticalSightMeters;
        }

        float CurrentHearingMeters()
        {
            return PlayerIsQuiet() ? QuietHearingMeters : TacticalHearingMeters;
        }

        bool PlayerIsQuiet()
        {
            if (GameManager.Instance == null)
                return false;
            PlayerMotor motor = GameManager.Instance.PlayerMotor;
            PlayerSpeedChanger speed = GameManager.Instance.SpeedChanger;
            return (motor != null && motor.IsCrouching) || (speed != null && speed.isSneaking);
        }

        bool CanHearPlayer()
        {
            if (senses == null)
                return false;
            float hearing = CurrentHearingMeters();
            if (senses.DistanceToTarget > hearing)
                return false;
            // Prefer stock hearing (walls dampen) when available.
            if (originalCanHear != null)
                return originalCanHear();
            return senses.TargetInEarshot || senses.DistanceToTarget <= hearing;
        }

        /// <summary>
        /// Custom unalerted sight: role sight range, half-FOV from forward, unobstructed eye-to-eye LOS
        /// that ignores other enemy colliders.
        /// </summary>
        bool HasClearTacticalSight(DaggerfallEntityBehaviour target)
        {
            if (target == null)
                return false;

            Vector3 eye = transform.position + Vector3.up * EnemyEyeHeight;
            Vector3 targetEye = target.transform.position + Vector3.up * PlayerEyeHeight;
            Vector3 delta = targetEye - eye;
            float mag = delta.magnitude;
            if (mag < 0.05f)
                return true;

            if (mag > RoleSightMeters())
                return false;

            // Horizontal FOV gate from enemy forward.
            Vector3 flatDelta = Flatten(delta);
            Vector3 flatFwd = Flatten(transform.forward);
            if (flatDelta.sqrMagnitude > 0.0001f && flatFwd.sqrMagnitude > 0.0001f)
            {
                float angle = Vector3.Angle(flatDelta.normalized, flatFwd.normalized);
                if (angle > UnalertedHalfFovDegrees)
                    return false;
            }

            return HasUnobstructedLos(eye, targetEye, target, mag);
        }

        bool HasUnobstructedLos(Vector3 eye, Vector3 targetEye, DaggerfallEntityBehaviour target, float mag)
        {
            Vector3 dir = (targetEye - eye).normalized;
            // Slight overshoot so the player CharacterController capsule is reachable past eye height.
            float castDist = mag + 0.75f;
            RaycastHit[] hits = Physics.RaycastAll(eye, dir, castDist, DFULayerMasks.CorporealMask);
            if (hits == null || hits.Length == 0)
                return false;

            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            for (int i = 0; i < hits.Length; i++)
            {
                Transform hitT = hits[i].transform;
                if (hitT == null)
                    continue;

                // Ignore self and own hierarchy.
                if (hitT == transform || hitT.IsChildOf(transform))
                    continue;

                DaggerfallEntityBehaviour hitEntity = hitT.GetComponent<DaggerfallEntityBehaviour>();
                if (hitEntity == null)
                    hitEntity = hitT.GetComponentInParent<DaggerfallEntityBehaviour>();

                if (hitEntity == target)
                    return true;

                // Skip other enemies (EnemyMotor / DaggerfallEntityBehaviour that aren't the player).
                if (hitEntity != null && hitEntity != target)
                {
                    if (hitEntity.EntityType == EntityTypes.Player)
                        return true;
                    continue;
                }

                if (hitT.GetComponent<EnemyMotor>() != null || hitT.GetComponentInParent<EnemyMotor>() != null)
                    continue;
                if (hitT.GetComponent<CharacterController>() != null
                    && hitT.GetComponentInParent<DaggerfallEntityBehaviour>() != null
                    && hitT.GetComponentInParent<DaggerfallEntityBehaviour>() != target)
                    continue;

                // Solid non-enemy occluder blocks LOS.
                return false;
            }

            return false;
        }

        Vector3 GetPlayerPosition()
        {
            if (GameManager.Instance != null && GameManager.Instance.PlayerObject != null)
                return GameManager.Instance.PlayerObject.transform.position;
            if (senses != null && senses.Target != null)
                return senses.Target.transform.position;
            return transform.position;
        }

        bool WasDamaged()
        {
            if (entityBehaviour == null || entityBehaviour.Entity == null)
                return false;
            float hp = entityBehaviour.Entity.CurrentHealth;
            if (healthAtSpawn < 0f)
            {
                healthAtSpawn = hp;
                return false;
            }
            return hp + 0.5f < healthAtSpawn;
        }

        void HookSenses()
        {
            if (senses == null || handlersHooked)
                return;
            originalCanSee = senses.CanSeeTargetHandler;
            originalCanHear = senses.CanHearTargetHandler;
            defaultSightRadius = senses.SightRadius;
            defaultHearingRadius = senses.HearingRadius;
            senses.CanSeeTargetHandler = TacticalCanSeeTarget;
            senses.CanHearTargetHandler = TacticalCanHearTarget;
            handlersHooked = true;
        }

        void UnhookSenses()
        {
            if (senses == null)
                return;
            // Restore original callbacks even after Alerted combat released the tactical hooks.
            if (originalCanSee != null)
                senses.CanSeeTargetHandler = originalCanSee;
            if (originalCanHear != null)
                senses.CanHearTargetHandler = originalCanHear;
            // Dying camp enemies may restore stock callbacks; never put giant radii back
            // onto a still-living Alerted unit. OnDestroy radii do not matter.
            if (handlersHooked && state != TacticalState.Alerted)
            {
                senses.SightRadius = defaultSightRadius;
                senses.HearingRadius = defaultHearingRadius;
            }
            handlersHooked = false;
        }

        void ApplyTacticalRadii()
        {
            if (senses == null || state == TacticalState.Alerted)
                return;
            senses.SightRadius = RoleSightMeters();
            senses.HearingRadius = CurrentHearingMeters();
        }

        void ApplyAlertedCappedRadii()
        {
            if (senses == null)
                return;
            bool isLookout = role == OpenCampLayoutCatalog.EnemyRole.Lookout;
            float cappedSight = isLookout ? LookoutSightMeters + 4f : TacticalSightMeters + 4f;
            float cappedHearing = TacticalHearingMeters + 2f;
            senses.SightRadius = Mathf.Min(defaultSightRadius > 0f ? defaultSightRadius : cappedSight, cappedSight);
            senses.HearingRadius = Mathf.Min(defaultHearingRadius > 0f ? defaultHearingRadius : cappedHearing, cappedHearing);
        }

        void ReleaseTacticalHold()
        {
            patrolMoveDir = Vector3.zero;
            if (senses != null)
            {
                // Never restore stock ~102 m sight / 25 m hearing on camp foes.
                ApplyAlertedCappedRadii();
                // Restore stock handlers so combat uses DFU detection against the capped radii.
                if (originalCanSee != null)
                    senses.CanSeeTargetHandler = originalCanSee;
                if (originalCanHear != null)
                    senses.CanHearTargetHandler = originalCanHear;
                handlersHooked = false;
                senses.DetectedTarget = true;
            }
            if (motor != null)
                motor.IsHostile = true;
        }

        void RestoreMotorAfterUnstuck()
        {
            if (!motorDisabledForUnstuck)
                return;
            if (motor != null)
                motor.enabled = true;
            motorDisabledForUnstuck = false;
        }

        bool TacticalCanSeeTarget(DaggerfallEntityBehaviour target)
        {
            if (state == TacticalState.Alerted)
                return originalCanSee != null && originalCanSee(target);
            if (target == null || senses == null)
                return false;

            return HasClearTacticalSight(target);
        }

        bool TacticalCanHearTarget()
        {
            if (state == TacticalState.Alerted)
                return originalCanHear != null && originalCanHear();
            return CanHearPlayer();
        }

        /// <summary>
        /// Updates patrol waypoint / pause / facing state only. Movement runs in FixedUpdate via SimpleMove.
        /// </summary>
        void TickPatrolState()
        {
            if (worldWaypoints == null || worldWaypoints.Length < 2)
                return;

            // While GiveUpTimer is active after a false-positive we still hold.
            if (motor != null && senses != null && senses.DetectedTarget)
                return;

            if (pauseRemaining > 0f)
            {
                pauseRemaining -= Time.deltaTime;
                Vector3 next = worldWaypoints[waypointIndex];
                FaceDirection(Flatten(next - transform.position));
                patrolMoveDir = Vector3.zero;
                return;
            }

            Vector3 targetWp = worldWaypoints[waypointIndex];
            Vector3 to = new Vector3(targetWp.x - transform.position.x, 0f, targetWp.z - transform.position.z);
            float dist = to.magnitude;
            if (dist <= WaypointArriveMeters)
            {
                waypointIndex = (waypointIndex + 1) % worldWaypoints.Length;
                pauseRemaining = UnityEngine.Random.Range(PatrolPauseMinSeconds, PatrolPauseMaxSeconds);
                patrolMoveDir = Vector3.zero;
                return;
            }

            Vector3 dir = to / dist;
            FaceDirection(dir);
            patrolMoveDir = dir;
            moveSpeed = PatrolSpeedMeters;
        }

        void FaceDirection(Vector3 dir)
        {
            dir = Flatten(dir);
            if (dir.sqrMagnitude < 0.0001f)
                return;
            Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, Time.deltaTime * 4.5f);
        }

        static Vector3 Flatten(Vector3 v)
        {
            v.y = 0f;
            return v;
        }
    }
}
