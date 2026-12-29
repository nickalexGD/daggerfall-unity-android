// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Camp-only tactical AI overlay for Contract Board Open Camp foes.
    /// Caps unalerted sight/hearing and drives perimeter patrols. Never attached to
    /// dungeon/overworld enemies — does not alter global <see cref="EnemySenses"/> defaults.
    /// Execution order is after <see cref="EnemySenses"/> / <see cref="EnemyMotor"/> so we
    /// wrap senses handlers and apply patrol <see cref="CharacterController.SimpleMove"/>
    /// after stock gravity (matching grounded EnemyMotor movement).
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class OpenCampEnemyTactics : MonoBehaviour
    {
        public const float TacticalSightMeters = 26f;
        public const float TacticalHearingMeters = 14f;
        public const float PatrolSpeedMeters = 1.9f;
        public const float WaypointArriveMeters = 0.55f;
        public const float EyeHeight = 1.4f;

        OpenCampLayoutCatalog.EnemyRole role;
        Vector3[] worldWaypoints;
        Vector3 holdFacing = Vector3.forward;
        Vector3 campCenter;

        EnemySenses senses;
        EnemyMotor motor;
        CharacterController controller;
        DaggerfallEntityBehaviour entityBehaviour;

        EnemySenses.CanSeeTargetCallback originalCanSee;
        EnemySenses.CanHearTargetCallback originalCanHear;
        float defaultSightRadius;
        float defaultHearingRadius;
        bool handlersHooked;

        bool alerted;
        int waypointIndex;
        float pauseRemaining;
        float healthAtSpawn = -1f;

        /// <summary>Horizontal patrol velocity direction (zero while paused / idle). Consumed in FixedUpdate.</summary>
        Vector3 patrolMoveDir;

        /// <summary>
        /// Configure role, optional patrol path, hold facing, and camp center.
        /// Call once immediately after spawn (before SetActive if possible).
        /// </summary>
        public void Configure(
            OpenCampLayoutCatalog.EnemyRole enemyRole,
            Vector3[] patrolWorldWaypoints,
            Vector3 preferredFacing,
            Vector3 campWorldCenter)
        {
            role = enemyRole;
            worldWaypoints = patrolWorldWaypoints;
            holdFacing = preferredFacing.sqrMagnitude > 0.001f ? preferredFacing.normalized : Vector3.forward;
            campCenter = campWorldCenter;
        }

        void Start()
        {
            senses = GetComponent<EnemySenses>();
            motor = GetComponent<EnemyMotor>();
            controller = GetComponent<CharacterController>();
            entityBehaviour = GetComponent<DaggerfallEntityBehaviour>();

            if (entityBehaviour != null && entityBehaviour.Entity != null)
                healthAtSpawn = entityBehaviour.Entity.CurrentHealth;

            HookSenses();
            ApplyTacticalRadii();

            if (role == OpenCampLayoutCatalog.EnemyRole.Patrol
                && worldWaypoints != null
                && worldWaypoints.Length >= 2)
            {
                waypointIndex = 0;
                pauseRemaining = Random.Range(2.5f, 4.0f);
            }
            else
            {
                FaceDirection(holdFacing);
            }
        }

        void OnDestroy()
        {
            UnhookSenses();
        }

        void LateUpdate()
        {
            patrolMoveDir = Vector3.zero;

            if (alerted || senses == null)
                return;

            if (WasDamaged() || ShouldReleaseFromDetection())
            {
                ReleaseTacticalHold();
                return;
            }

            // Suppress far stealth / residual detections while still in tactical hold.
            if (senses.DetectedTarget && senses.DistanceToTarget > TacticalHearingMeters && !senses.TargetInSight)
            {
                senses.DetectedTarget = false;
            }

            if (alerted)
                return;

            if (role == OpenCampLayoutCatalog.EnemyRole.Patrol
                && worldWaypoints != null
                && worldWaypoints.Length >= 2)
            {
                TickPatrolState();
            }
            else
            {
                FaceDirection(holdFacing);
            }
        }

        void FixedUpdate()
        {
            // Alerted foes immediately yield CharacterController ownership to EnemyMotor.
            if (alerted || controller == null)
                return;

            if (role != OpenCampLayoutCatalog.EnemyRole.Patrol)
                return;

            // EnemyMotor owns movement once pursuing.
            if (motor != null && senses != null && senses.DetectedTarget)
                return;

            if (patrolMoveDir.sqrMagnitude < 0.0001f)
                return;

            // Native gravity + slope/ramp following — same path as grounded EnemyMotor.
            controller.SimpleMove(patrolMoveDir * PatrolSpeedMeters);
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

        bool ShouldReleaseFromDetection()
        {
            if (senses == null)
                return false;
            if (!senses.DetectedTarget)
                return false;
            // Sight within tactical range (handler already gated) or hearing within 14 m.
            if (senses.TargetInSight)
                return true;
            if (senses.TargetInEarshot || senses.DistanceToTarget <= TacticalHearingMeters)
                return true;
            return false;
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
            if (senses == null || !handlersHooked)
                return;
            if (originalCanSee != null)
                senses.CanSeeTargetHandler = originalCanSee;
            if (originalCanHear != null)
                senses.CanHearTargetHandler = originalCanHear;
            if (!alerted)
            {
                senses.SightRadius = defaultSightRadius;
                senses.HearingRadius = defaultHearingRadius;
            }
            handlersHooked = false;
        }

        void ApplyTacticalRadii()
        {
            if (senses == null || alerted)
                return;
            senses.SightRadius = TacticalSightMeters;
            senses.HearingRadius = TacticalHearingMeters;
        }

        void ReleaseTacticalHold()
        {
            if (alerted)
                return;
            alerted = true;
            patrolMoveDir = Vector3.zero;
            if (senses != null)
            {
                senses.SightRadius = defaultSightRadius > 0f ? defaultSightRadius : 4096 * MeshReader.GlobalScale;
                senses.HearingRadius = defaultHearingRadius > 0f ? defaultHearingRadius : 25f;
                // Restore stock handlers so combat uses full DFU detection.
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

        bool TacticalCanSeeTarget(DaggerfallEntityBehaviour target)
        {
            if (alerted)
                return originalCanSee != null && originalCanSee(target);
            if (target == null || senses == null)
                return false;

            float dist = senses.DistanceToTarget;
            if (dist > TacticalSightMeters)
                return false;

            // Require unobstructed 3D LOS at eye height so walls/wagons/boulders block vision.
            Vector3 eye = transform.position + Vector3.up * EyeHeight;
            Vector3 targetEye = target.transform.position + Vector3.up * EyeHeight;
            Vector3 delta = targetEye - eye;
            float mag = delta.magnitude;
            if (mag < 0.05f)
                return true;

            // FOV gate (same spirit as EnemySenses.CanSeeTarget).
            float angle = Vector3.Angle(delta.normalized, transform.forward);
            if (angle >= senses.FieldOfView * 0.5f)
                return false;

            RaycastHit hit;
            if (!Physics.Raycast(eye, delta.normalized, out hit, mag, DFULayerMasks.CorporealMask))
                return false;

            DaggerfallEntityBehaviour hitEntity = hit.transform.GetComponent<DaggerfallEntityBehaviour>();
            if (hitEntity == target)
                return true;

            // Fallback to stock check only if our ray somehow missed entity collider setup.
            if (originalCanSee != null && originalCanSee(target))
                return true;
            return false;
        }

        bool TacticalCanHearTarget()
        {
            if (alerted)
                return originalCanHear != null && originalCanHear();
            if (senses == null)
                return false;
            if (senses.DistanceToTarget > TacticalHearingMeters)
                return false;
            return originalCanHear == null || originalCanHear();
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
                pauseRemaining = Random.Range(2.5f, 4.0f);
                patrolMoveDir = Vector3.zero;
                return;
            }

            Vector3 dir = to / dist;
            FaceDirection(dir);
            patrolMoveDir = dir;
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
