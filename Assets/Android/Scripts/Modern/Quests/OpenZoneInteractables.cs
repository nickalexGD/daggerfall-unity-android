// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System.Collections;
using UnityEngine;
using DaggerfallConnect;
using DaggerfallWorkshop;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Items;
using DaggerfallWorkshop.Utility;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Phase 2 open-world zone door — hinged left edge, lockpicking check, IPlayerActivable.
    /// </summary>
    public class OpenZoneDoor : MonoBehaviour, IPlayerActivable
    {
        public bool Locked;
        public int LockpickingDC;
        public float OpenAngleDegrees = 92f;
        public float OpenDurationSeconds = 0.45f;
        /// <summary>"left" (default) or "right" — matches layout.Doors[].hingeSide.</summary>
        public string HingeSide = "left";

        bool isOpen;
        bool animating;
        float closedYaw;
        Collider blockingCollider;
        Transform hingePivot;

        public void Configure(bool locked, int lockpickingDC)
        {
            Configure(locked, lockpickingDC, "left");
        }

        public void Configure(bool locked, int lockpickingDC, string hingeSide)
        {
            Locked = locked;
            LockpickingDC = lockpickingDC;
            HingeSide = string.IsNullOrEmpty(hingeSide) ? "left" : hingeSide.Trim().ToLowerInvariant();
            closedYaw = transform.localEulerAngles.y;
            blockingCollider = GetComponent<Collider>();
            EnsureHingePivot();
        }

        void EnsureHingePivot()
        {
            if (hingePivot != null)
                return;

            float width = 1.0f;
            MeshFilter mf = GetComponentInChildren<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
                width = Mathf.Max(0.4f, mf.sharedMesh.bounds.size.x);

            var pivotGo = new GameObject("DoorHinge");
            pivotGo.transform.SetParent(transform.parent, false);
            pivotGo.transform.position = transform.position;
            pivotGo.transform.rotation = transform.rotation;
            // Hinge on left (-X) or right (+X) edge per authored hingeSide.
            float hingeLocalX = HingeSide == "right" ? (width * 0.5f) : (-width * 0.5f);
            Vector3 hingeWorld = transform.TransformPoint(new Vector3(hingeLocalX, 0f, 0f));
            pivotGo.transform.position = hingeWorld;

            transform.SetParent(pivotGo.transform, true);
            hingePivot = pivotGo.transform;
            closedYaw = hingePivot.localEulerAngles.y;
        }

        public void Activate(RaycastHit hit)
        {
            if (animating)
                return;

            if (Locked && LockpickingDC > 0)
            {
                PlayerEntity player = GameManager.Instance != null ? GameManager.Instance.PlayerEntity : null;
                int skill = player != null ? player.Skills.GetLiveSkillValue(DFCareer.Skills.Lockpicking) : 0;
                int roll = skill + Random.Range(0, 35);
                if (roll < LockpickingDC)
                {
                    ModernQuestToast.Show(
                        "Locked (Lockpicking " + LockpickingDC + " recommended) — try again or find another entry.",
                        2.8f);
                    return;
                }

                Locked = false;
                if (player != null)
                    player.TallySkill(DFCareer.Skills.Lockpicking, 1);
                ModernQuestToast.Show("Lock picked!", 1.8f);
            }

            StartCoroutine(SwingDoor());
        }

        IEnumerator SwingDoor()
        {
            animating = true;
            EnsureHingePivot();
            float start = hingePivot.localEulerAngles.y;
            float target = isOpen ? closedYaw : closedYaw + OpenAngleDegrees;
            float t = 0f;
            while (t < OpenDurationSeconds)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / OpenDurationSeconds);
                float y = Mathf.LerpAngle(start, target, u);
                hingePivot.localRotation = Quaternion.Euler(0f, y, 0f);
                yield return null;
            }
            hingePivot.localRotation = Quaternion.Euler(0f, target, 0f);
            isOpen = !isOpen;
            if (blockingCollider != null)
                blockingCollider.enabled = !isOpen;
            animating = false;
        }
    }

    /// <summary>
    /// Phase 2 climbable ladder — activates to teleport between bottomPos and topPos.
    /// Upper landings step inward onto the walkway and seat the CharacterController on the
    /// deck surface (height*0.52) so the player never clips the wall or drops back down.
    /// </summary>
    public class OpenZoneLadder : MonoBehaviour, IPlayerActivable
    {
        public const float DefaultInwardStepMeters = 1.35f;
        public const float DeckClearancePad = 0.08f;
        public const float DeckRaycastUp = 3.5f;
        public const float DeckRaycastDown = 8.0f;

        public Vector3 BottomPos;
        public Vector3 TopPos;
        bool busy;

        public void Configure(Vector3 bottomPos, Vector3 topPos)
        {
            BottomPos = bottomPos;
            TopPos = topPos;
        }

        public void Activate(RaycastHit hit)
        {
            if (busy)
                return;
            GameObject player = GameManager.Instance != null ? GameManager.Instance.PlayerObject : null;
            if (player == null)
                return;

            float py = player.transform.position.y;
            bool goUp = Mathf.Abs(py - BottomPos.y) <= Mathf.Abs(py - TopPos.y);
            CharacterController cc = player.GetComponent<CharacterController>();
            Vector3 dest = goUp
                ? ResolveUpperLanding(BottomPos, TopPos, cc, raycastDeck: true)
                : ResolveBottomLanding(BottomPos, cc);
            StartCoroutine(MovePlayer(player.transform, dest, goUp));
        }

        IEnumerator MovePlayer(Transform player, Vector3 dest, bool facingIntoDeck)
        {
            busy = true;
            try
            {
                PlayWoodStep();
                CharacterController cc = player.GetComponent<CharacterController>();
                if (cc != null)
                    cc.enabled = false;

                Vector3 start = player.position;
                float t = 0f;
                const float dur = 0.35f;
                while (t < dur)
                {
                    t += Time.deltaTime;
                    player.position = Vector3.Lerp(start, dest, Mathf.Clamp01(t / dur));
                    yield return null;
                }
                player.position = dest;

                if (facingIntoDeck)
                {
                    Vector3 face = (TopPos - BottomPos);
                    face.y = 0f;
                    if (face.sqrMagnitude > 0.01f)
                        player.rotation = Quaternion.LookRotation(face.normalized, Vector3.up);
                }

                if (cc != null)
                {
                    cc.enabled = true;
                    // Final seat on corporeal deck geometry (same convention as AlignControllerToGround).
                    ReseatControllerOnDeck(cc, dest);
                }
            }
            finally
            {
                busy = false;
            }
        }

        /// <summary>
        /// Pure landing math used by PlayMode CI. When <paramref name="raycastDeck"/> is true and
        /// a corporeal hit is found near the authored deck height, Y snaps to that surface.
        /// </summary>
        public static Vector3 ResolveUpperLanding(
            Vector3 bottomPos,
            Vector3 topPos,
            CharacterController cc,
            bool raycastDeck,
            float inwardStepMeters = DefaultInwardStepMeters)
        {
            Vector3 inward = ComputeInwardFlat(bottomPos, topPos);
            Vector3 candidate = new Vector3(
                topPos.x + inward.x * inwardStepMeters,
                topPos.y,
                topPos.z + inward.z * inwardStepMeters);

            float deckY = topPos.y;
            if (raycastDeck)
            {
                RaycastHit hit;
                Vector3 origin = new Vector3(candidate.x, topPos.y + DeckRaycastUp, candidate.z);
                if (Physics.Raycast(origin, Vector3.down, out hit, DeckRaycastDown,
                    DFULayerMasks.CorporealMask, QueryTriggerInteraction.Ignore))
                {
                    // Accept deck hits near the authored top; reject ground far below.
                    if (hit.point.y >= topPos.y - 1.25f)
                        deckY = hit.point.y;
                }
            }

            float standY = SeatYOnSurface(deckY, cc);
            return new Vector3(candidate.x, standY, candidate.z);
        }

        public static Vector3 ResolveBottomLanding(Vector3 bottomPos, CharacterController cc)
        {
            float standY = SeatYOnSurface(bottomPos.y, cc);
            return new Vector3(bottomPos.x, standY, bottomPos.z);
        }

        public static Vector3 ComputeInwardFlat(Vector3 bottomPos, Vector3 topPos)
        {
            Vector3 inward = topPos - bottomPos;
            inward.y = 0f;
            if (inward.sqrMagnitude < 0.01f)
                inward = Vector3.forward;
            return inward.normalized;
        }

        public static float SeatYOnSurface(float surfaceY, CharacterController cc)
        {
            float half = cc != null && cc.height > 0.1f ? cc.height * 0.52f : 0.9f;
            return surfaceY + half + DeckClearancePad;
        }

        static void ReseatControllerOnDeck(CharacterController cc, Vector3 preferred)
        {
            if (cc == null)
                return;
            RaycastHit hit;
            Vector3 origin = preferred + Vector3.up * 1.2f;
            if (!Physics.Raycast(origin, Vector3.down, out hit, 4f,
                DFULayerMasks.CorporealMask, QueryTriggerInteraction.Ignore))
                return;
            if (hit.point.y < preferred.y - 2.5f)
                return;
            cc.transform.position = new Vector3(
                preferred.x,
                hit.point.y + cc.height * 0.52f + DeckClearancePad,
                preferred.z);
        }

        /// <summary>
        /// PlayMode / CI assertion: climbing up must land above the deck with a clear inward step.
        /// </summary>
        public static bool RunLandingSelfCheck(out string detail)
        {
            Vector3 bottom = new Vector3(0f, 0.1f, 0f);
            Vector3 top = new Vector3(0f, 3.4f, 1.75f);
            Vector3 landed = ResolveUpperLanding(bottom, top, null, raycastDeck: false, inwardStepMeters: DefaultInwardStepMeters);
            Vector3 inward = ComputeInwardFlat(bottom, top);
            float inwardDot = Vector3.Dot(
                new Vector3(landed.x - top.x, 0f, landed.z - top.z),
                inward);
            float expectedY = SeatYOnSurface(top.y, null);
            if (inwardDot < DefaultInwardStepMeters - 0.05f)
            {
                detail = "Ladder landing inward step too small: " + inwardDot.ToString("F2") + " m";
                return false;
            }
            if (landed.y < expectedY - 0.02f)
            {
                detail = "Ladder landing Y too low: " + landed.y.ToString("F2")
                    + " (need >= " + expectedY.ToString("F2") + ")";
                return false;
            }
            if (landed.y <= top.y + 0.2f)
            {
                detail = "Ladder landing must clear deck surface with CC seat height";
                return false;
            }
            detail = "OK: ladder landing inward=" + inwardDot.ToString("F2")
                + "m Y=" + landed.y.ToString("F2") + " (deck " + top.y.ToString("F2") + ")";
            return true;
        }

        static void PlayWoodStep()
        {
            try
            {
                if (DaggerfallUI.Instance != null)
                    DaggerfallUI.Instance.PlayOneShot(SoundClips.PlayerFootstepWood1);
            }
            catch { /* audio optional */ }
        }
    }

    /// <summary>
    /// Phase 2 readable note — parchment visual, re-readable, large-font scrollable box.
    /// </summary>
    public class OpenZoneNote : MonoBehaviour, IPlayerActivable
    {
        public string Title;
        public string Body;

        public void Configure(string title, string body)
        {
            Title = title ?? string.Empty;
            Body = body ?? string.Empty;
        }

        public void Activate(RaycastHit hit)
        {
            ContractObjectivePropSpawner.ShowLines(
                ContractObjectivePropSpawner.WrapBody(Title, Body));
        }
    }

    /// <summary>
    /// Phase 2 quest-lead prop — shows rumor text; never auto-adds a journal quest.
    /// </summary>
    public class OpenZoneQuestLead : MonoBehaviour, IPlayerActivable
    {
        public string ObjectLabel;
        public string RumorText;

        public void Configure(string objectLabel, string rumorText)
        {
            ObjectLabel = objectLabel ?? string.Empty;
            RumorText = rumorText ?? string.Empty;
        }

        public void Activate(RaycastHit hit)
        {
            ContractObjectivePropSpawner.ShowLines(
                ContractObjectivePropSpawner.WrapBody(ObjectLabel, RumorText));
        }
    }

    /// <summary>
    /// Phase 2 cellar hatch — lazily builds a subterranean vault under the active camp root.
    /// </summary>
    public class OpenZoneCellarHatch : MonoBehaviour, IPlayerActivable
    {
        public OpenCampLayoutCatalog.CampCellarHatch HatchData;
        public Transform CampRoot;
        public ModernContractState Contract;
        public Vector3 SurfaceReturnPos;

        GameObject vaultRoot;
        bool busy;

        public void Configure(
            OpenCampLayoutCatalog.CampCellarHatch hatchData,
            Transform campRoot,
            ModernContractState contract,
            Vector3 surfaceReturnPos)
        {
            HatchData = hatchData;
            CampRoot = campRoot;
            Contract = contract;
            SurfaceReturnPos = surfaceReturnPos;
        }

        public void Activate(RaycastHit hit)
        {
            if (busy || HatchData == null || HatchData.Cellar == null)
                return;
            StartCoroutine(EnterVault());
        }

        IEnumerator EnterVault()
        {
            busy = true;
            try
            {
                EnsureVaultBuilt();
                OpenCampLayoutCatalog.CampCellar cellar = HatchData.Cellar;
                Vector3 hatchWorld = transform.position;
                Vector3 vaultOrigin = new Vector3(
                    hatchWorld.x,
                    hatchWorld.y + cellar.DepthOffsetY,
                    hatchWorld.z);
                Vector3 entry = vaultOrigin + new Vector3(0f, 1.0f, -1.6f);

                yield return TeleportPlayer(entry);
                ModernQuestToast.Show("Entered " + (cellar.Title ?? "Cellar"), 2.2f);
            }
            finally
            {
                busy = false;
            }
        }

        void EnsureVaultBuilt()
        {
            if (vaultRoot != null || CampRoot == null || HatchData == null || HatchData.Cellar == null)
                return;

            OpenCampLayoutCatalog.CampCellar cellar = HatchData.Cellar;
            Vector3 hatchWorld = transform.position;
            Vector3 vaultOrigin = new Vector3(
                hatchWorld.x,
                hatchWorld.y + cellar.DepthOffsetY,
                hatchWorld.z);

            vaultRoot = new GameObject("OpenZoneCellarVault");
            vaultRoot.transform.SetParent(CampRoot, true);
            vaultRoot.transform.position = vaultOrigin;

            // Room mesh with MeshCollider.
            try
            {
                GameObject room = GameObjectHelper.CreateDaggerfallMeshGameObject(
                    cellar.RoomModelId,
                    vaultRoot.transform,
                    makeStatic: false,
                    useExistingObject: null,
                    ignoreCollider: false,
                    convexCollider: false);
                if (room != null)
                {
                    room.transform.position = vaultOrigin;
                    room.name = "CellarRoom_" + cellar.RoomModelId;
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("OpenZoneCellarHatch: room mesh failed - " + ex.Message);
            }

            // Warm interior light + grounded brazier.
            var lightGo = new GameObject("CellarLight");
            lightGo.transform.SetParent(vaultRoot.transform, false);
            lightGo.transform.position = vaultOrigin + Vector3.up * 2.2f;
            Light pl = lightGo.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.range = 16f;
            pl.intensity = 1.25f;
            pl.color = new Color(1f, 0.62f, 0.28f, 1f);

            try
            {
                GameObject brazier = GameObjectHelper.CreateDaggerfallBillboardGameObject(
                    TextureReader.LightsTextureArchive, 0, vaultRoot.transform);
                if (brazier != null)
                {
                    brazier.transform.position = vaultOrigin + new Vector3(0f, 0.05f, 0.8f);
                    Billboard bb = brazier.GetComponent<Billboard>();
                    if (bb != null)
                        bb.AlignToBase();
                }
            }
            catch { /* billboard optional */ }

            // Vault props.
            if (cellar.VaultProps != null)
            {
                for (int i = 0; i < cellar.VaultProps.Length; i++)
                {
                    OpenCampLayoutCatalog.CampVaultProp vp = cellar.VaultProps[i];
                    Vector3 pos = vaultOrigin + new Vector3(vp.LocalX, 0f, vp.LocalZ);
                    try
                    {
                        GameObject go = GameObjectHelper.CreateDaggerfallMeshGameObject(
                            vp.ModelId,
                            vaultRoot.transform,
                            makeStatic: false,
                            useExistingObject: null,
                            ignoreCollider: false,
                            convexCollider: false);
                        if (go == null)
                            continue;
                        go.transform.position = pos;
                        go.transform.rotation = Quaternion.Euler(0f, vp.RotYDegrees, 0f);
                        go.name = "VaultProp_" + (vp.Tag ?? vp.ModelId.ToString());

                        if (vp.ModelId == 41812)
                        {
                            DaggerfallLoot loot = go.GetComponent<DaggerfallLoot>();
                            if (loot == null)
                                loot = go.AddComponent<DaggerfallLoot>();
                            loot.ContainerType = LootContainerTypes.RandomTreasure;
                            loot.ContainerImage = InventoryContainerImages.Chest;
                            loot.customDrop = true;
                        }
                        else if (vp.ModelId == 41108)
                        {
                            // Worktable topped with cellar note.
                            var noteGo = new GameObject("CellarNote");
                            noteGo.transform.SetParent(go.transform, false);
                            noteGo.transform.position = pos + Vector3.up * 0.85f;
                            BuildParchmentVisual(noteGo);
                            var col = noteGo.AddComponent<SphereCollider>();
                            col.radius = 0.45f;
                            col.isTrigger = true;
                            OpenZoneNote note = noteGo.AddComponent<OpenZoneNote>();
                            note.Configure(cellar.NoteTitle, cellar.NoteText);
                        }
                    }
                    catch (System.Exception ex)
                    {
                        Debug.LogWarning("OpenZoneCellarHatch: vault prop failed - " + ex.Message);
                    }
                }
            }

            // Guardian — combat contracts only.
            bool combatContract = Contract != null
                && DynamicQuestDirector.GetContractKillTarget(Contract) > 0;
            if (cellar.HasGuardian && combatContract)
            {
                // Encounter controller may attach a guardian later via public hook;
                // spawn a single tagged foe at vault center if possible.
                try
                {
                    if (ModernContractEncounterController.Instance != null)
                    {
                        ModernContractEncounterController.Instance.SpawnCellarGuardian(
                            Contract,
                            vaultOrigin + new Vector3(0f, 1.0f, 0.5f),
                            cellar.GuardianRole);
                    }
                }
                catch (System.Exception ex)
                {
                    Debug.LogWarning("OpenZoneCellarHatch: guardian spawn failed - " + ex.Message);
                }
            }

            // Return ladder.
            uint ladderId = cellar.ReturnLadderModelId != 0 ? cellar.ReturnLadderModelId : 41409u;
            try
            {
                Vector3 ladderLocal = new Vector3(-2.2f, 0f, -2.0f);
                GameObject ladder = GameObjectHelper.CreateDaggerfallMeshGameObject(
                    ladderId,
                    vaultRoot.transform,
                    makeStatic: false,
                    useExistingObject: null,
                    ignoreCollider: false,
                    convexCollider: false);
                if (ladder != null)
                {
                    ladder.transform.position = vaultOrigin + ladderLocal;
                    ladder.name = "CellarExitLadder";
                    BoxCollider box = ladder.GetComponent<BoxCollider>();
                    if (box == null)
                        box = ladder.AddComponent<BoxCollider>();
                    box.isTrigger = true;
                    OpenZoneCellarExit exit = ladder.AddComponent<OpenZoneCellarExit>();
                    exit.Configure(SurfaceReturnPos);
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("OpenZoneCellarHatch: exit ladder failed - " + ex.Message);
            }
        }

        static IEnumerator TeleportPlayer(Vector3 dest)
        {
            GameObject player = GameManager.Instance != null ? GameManager.Instance.PlayerObject : null;
            if (player == null)
                yield break;
            CharacterController cc = player.GetComponent<CharacterController>();
            if (cc != null)
                cc.enabled = false;
            Vector3 start = player.transform.position;
            float t = 0f;
            const float dur = 0.3f;
            while (t < dur)
            {
                t += Time.deltaTime;
                player.transform.position = Vector3.Lerp(start, dest, Mathf.Clamp01(t / dur));
                yield return null;
            }
            player.transform.position = dest;
            if (cc != null)
                cc.enabled = true;
        }

        public static void BuildParchmentVisual(GameObject go)
        {
            if (go == null)
                return;
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "OpenZoneParchment";
            Object.Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(go.transform, false);
            quad.transform.localPosition = new Vector3(0f, 0.012f, 0f);
            quad.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            quad.transform.localScale = new Vector3(0.22f, 0.28f, 0.22f);
        }
    }

    /// <summary>Return ladder inside a cellar vault — teleports player back to surface.</summary>
    public class OpenZoneCellarExit : MonoBehaviour, IPlayerActivable
    {
        public Vector3 SurfaceReturnPos;
        bool busy;

        public void Configure(Vector3 surfaceReturnPos)
        {
            SurfaceReturnPos = surfaceReturnPos;
        }

        public void Activate(RaycastHit hit)
        {
            if (busy)
                return;
            StartCoroutine(Exit());
        }

        IEnumerator Exit()
        {
            busy = true;
            try
            {
                GameObject player = GameManager.Instance != null ? GameManager.Instance.PlayerObject : null;
                if (player == null)
                    yield break;
                CharacterController cc = player.GetComponent<CharacterController>();
                if (cc != null)
                    cc.enabled = false;
                Vector3 start = player.transform.position;
                float t = 0f;
                const float dur = 0.3f;
                while (t < dur)
                {
                    t += Time.deltaTime;
                    player.transform.position = Vector3.Lerp(start, SurfaceReturnPos, Mathf.Clamp01(t / dur));
                    yield return null;
                }
                player.transform.position = SurfaceReturnPos;
                if (cc != null)
                    cc.enabled = true;
                ModernQuestToast.Show("Returned to the surface.", 1.8f);
            }
            finally
            {
                busy = false;
            }
        }
    }
}
