// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using System;
using System.Collections.Generic;
using DaggerfallWorkshop.Game.Entity;
using DaggerfallWorkshop.Game.Questing;
using DaggerfallWorkshop.Game.UserInterface;
using DaggerfallWorkshop.Game.UserInterfaceWindows;
using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    /// <summary>
    /// Climactic boss/quest chamber presentation: warm brazier rim glow + boss health banner.
    /// Also seeds short spoiler-free adventurer notes inspectable via Contextual Interact.
    /// </summary>
    public class DungeonBossChamberController : MonoBehaviour
    {
        public static DungeonBossChamberController Instance { get; private set; }

        const float BossDetectRange = 22f;
        const float BossDetectInterval = 0.35f;
        const float GlowRange = 10f;
        const float GlowIntensity = 1.35f;
        const int MaxNotesPerDungeon = 3;

        static readonly MonsterCareers[] HighTierBosses =
        {
            MonsterCareers.Lich,
            MonsterCareers.AncientLich,
            MonsterCareers.DaedraLord,
            MonsterCareers.VampireAncient,
            MonsterCareers.Vampire,
            MonsterCareers.DaedraSeducer,
            MonsterCareers.Daedroth,
            MonsterCareers.FireDaedra,
            MonsterCareers.FrostDaedra,
            MonsterCareers.Dragonling_Alternate,
            MonsterCareers.OrcWarlord,
            MonsterCareers.Gargoyle,
            MonsterCareers.Wraith,
            MonsterCareers.Mummy,
        };

        // Spoiler-free first-person handwritten notes — travelers, scouts, mercenaries
        static readonly string[] NotePool =
        {
            "Three arrows chalked on the stone, then I thought better of the third. If you find this, do not follow my marks deeper without a full quiver. - Maren of Daggerfall",
            "Cold draft through the masonry tonight. Smells of wet iron and old incense. I am turning back at the next landing. - T.V., 3rd of Hearthfire",
            "Circled this landing twice before I trusted the floor. Boots wet, nerves worse. Pressing on at dawn. - Brenna",
            "Rested here until the stubs burned to stone. Wax still soft under my thumb. Save your candles; the dark ahead is longer than it looks. - Oren Blackwood",
            "Fourteen marks on the wall. I cut the last deeper so I would remember how many nights I have already spent below. - Kess of Anticlere",
            "Knotted my rope to a jut of rock and cut it a handspan later when the drop proved false. The rest is gone. Climb with care. - Sera Limm",
            "Water beads from the ceiling in a slow rhythm. The puddle never grows. I filled my skin anyway and moved on. - Jorin",
            "Cold camp ring, ash shaped like a last ember. Whoever sat here left in a hurry. I will not linger either. - Dame Calla",
            "Floor tiles worn smoother than the rest - a path of many feet, all going the same way. I am following them. Pray I am not the last. - H. Rael",
            "Carved a prayer into the lintel. The words are shallow; hope is not. If you read this, say one for me. - Brother Enric",
            "Dragged something heavy through this corridor. The gouges fade after a dozen paces. I did not look back to see what left them. - Voss",
            "Waterskin flat and empty. Leather still soft. I leave mine full beside this note for the next fool. - Nila of Wayrest",
        };

        // Dedicated first-person note for Privateer's Hold (shipwrecked prisoner / scout)
        const string PrivateersHoldNote =
            "Ship went down off the coast. Washed into these tunnels with the tide and half a blade. Imps first, then the rattling bones - I am pushing for the exit before the dark takes the rest of me. If you find this scrap, you are closer than I was. Keep left at the flooded stair and do not trust the quiet rooms. - Rell, late of the Bountiful Sail";

        const int PrivateersHoldDungeonId = 187853213;

        Light rimGlow;
        DaggerfallEntityBehaviour currentBoss;
        float detectTimer;
        GameObject notesRoot;
        readonly List<GameObject> notes = new List<GameObject>(MaxNotesPerDungeon);
        bool notesSpawned;
        int dungeonSeed;

        void Awake()
        {
            Instance = this;
            PlayerEnterExit.OnTransitionDungeonInterior += OnEnterDungeon;
            PlayerEnterExit.OnTransitionDungeonExterior += OnLeaveDungeon;
            PlayerEnterExit.OnTransitionExterior += OnLeaveDungeon;
            PlayerEnterExit.OnTransitionInterior += OnLeaveDungeon;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            PlayerEnterExit.OnTransitionDungeonInterior -= OnEnterDungeon;
            PlayerEnterExit.OnTransitionDungeonExterior -= OnLeaveDungeon;
            PlayerEnterExit.OnTransitionExterior -= OnLeaveDungeon;
            PlayerEnterExit.OnTransitionInterior -= OnLeaveDungeon;
            Cleanup();
        }

        void LateUpdate()
        {
            if (!IsFeatureEnabled())
            {
                ClearBossPresentation();
                return;
            }
            if (GameManager.Instance == null || !GameManager.Instance.IsPlayerInsideDungeon)
            {
                ClearBossPresentation();
                return;
            }
            if (GameManager.IsGamePaused)
                return;

            detectTimer -= Time.unscaledDeltaTime;
            if (detectTimer <= 0f)
            {
                detectTimer = BossDetectInterval;
                currentBoss = FindNearbyBoss();
            }

            UpdateBossPresentation();
        }

        public static bool IsFeatureEnabled()
        {
            return DaggerfallUnity.Settings != null && DaggerfallUnity.Settings.EnableDungeonImmersion;
        }

        public DaggerfallEntityBehaviour CurrentBoss { get { return currentBoss; } }

        void OnEnterDungeon(PlayerEnterExit.TransitionEventArgs args)
        {
            Cleanup();
            if (!IsFeatureEnabled())
                return;

            dungeonSeed = ResolveDungeonSeed();
            SpawnAdventurerNotes();
        }

        void OnLeaveDungeon(PlayerEnterExit.TransitionEventArgs args)
        {
            Cleanup();
        }

        void Cleanup()
        {
            ClearBossPresentation();
            ClearNotes();
            notesSpawned = false;
        }

        #region Boss Detection / Presentation

        DaggerfallEntityBehaviour FindNearbyBoss()
        {
            if (GameManager.Instance == null || GameManager.Instance.PlayerObject == null)
                return null;

            Vector3 playerPos = GameManager.Instance.PlayerObject.transform.position;
            DaggerfallEntityBehaviour best = null;
            float bestDist = BossDetectRange;

            foreach (DaggerfallEntityBehaviour behaviour in ActiveGameObjectDatabase.GetActiveEnemyBehaviours())
            {
                if (behaviour == null || behaviour.Entity == null || behaviour.Entity.CurrentHealth <= 0)
                    continue;
                if (!IsBossCandidate(behaviour))
                    continue;

                float d = Vector3.Distance(playerPos, behaviour.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = behaviour;
                }
            }
            return best;
        }

        static bool IsBossCandidate(DaggerfallEntityBehaviour behaviour)
        {
            // Quest foe targets always qualify
            QuestResourceBehaviour qrb = behaviour.GetComponent<QuestResourceBehaviour>();
            if (qrb != null && qrb.TargetResource is Foe)
                return true;

            EnemyEntity enemy = behaviour.Entity as EnemyEntity;
            if (enemy == null)
                return false;

            // High max health threshold
            if (enemy.MaxHealth >= 90)
                return true;

            return IsHighTierBoss(enemy.MobileEnemy);
        }

        /// <summary>True for the named boss careers only, ignoring quest foes and raw health.</summary>
        public static bool IsHighTierBoss(MobileEnemy mobile)
        {
            for (int i = 0; i < HighTierBosses.Length; i++)
            {
                if ((MonsterCareers)mobile.ID == HighTierBosses[i])
                    return true;
            }
            return false;
        }

        void UpdateBossPresentation()
        {
            var hud = DaggerfallUI.Instance != null ? DaggerfallUI.Instance.DaggerfallHUD : null;
            HUDBossHealthBanner banner = hud != null ? hud.BossHealthBanner : null;

            if (currentBoss == null || currentBoss.Entity == null || currentBoss.Entity.CurrentHealth <= 0)
            {
                if (rimGlow != null)
                    rimGlow.enabled = false;
                if (banner != null)
                    banner.Clear();
                return;
            }

            EnsureRimGlow();
            rimGlow.enabled = true;
            rimGlow.transform.position = currentBoss.transform.position + Vector3.up * 1.2f;

            float time = Time.time;
            float pulse = 1f + 0.1f * Mathf.Sin(time * 2.2f) + 0.05f * Mathf.Sin(time * 5.5f);
            rimGlow.intensity = GlowIntensity * pulse;
            rimGlow.range = GlowRange;
            rimGlow.color = Color.Lerp(new Color(1f, 0.45f, 0.18f), new Color(1f, 0.7f, 0.35f), 0.5f + 0.5f * Mathf.Sin(time * 1.4f));

            if (banner != null)
                banner.ShowBoss(currentBoss);
        }

        void EnsureRimGlow()
        {
            if (rimGlow != null)
                return;
            var go = new GameObject("BossChamberRimGlow");
            go.transform.SetParent(transform, false);
            rimGlow = go.AddComponent<Light>();
            rimGlow.type = LightType.Point;
            rimGlow.shadows = LightShadows.None;
            rimGlow.renderMode = LightRenderMode.ForcePixel;
            rimGlow.range = GlowRange;
            rimGlow.intensity = GlowIntensity;
            rimGlow.enabled = false;
        }

        void ClearBossPresentation()
        {
            currentBoss = null;
            if (rimGlow != null)
                rimGlow.enabled = false;
            try
            {
                var hud = DaggerfallUI.Instance != null ? DaggerfallUI.Instance.DaggerfallHUD : null;
                if (hud != null && hud.BossHealthBanner != null)
                    hud.BossHealthBanner.Clear();
            }
            catch { /* HUD may not exist yet */ }
        }

        #endregion

        #region Adventurer Notes

        void SpawnAdventurerNotes()
        {
            if (notesSpawned)
                return;
            notesSpawned = true;

            var pee = GameManager.Instance != null ? GameManager.Instance.PlayerEnterExit : null;
            if (pee == null || pee.Dungeon == null || GameManager.Instance.PlayerObject == null)
                return;

            notesRoot = new GameObject("DungeonAdventurerNotes");
            notesRoot.transform.SetParent(pee.Dungeon.transform, false);

            var rng = new System.Random(dungeonSeed ^ 0x4E07E5);
            int count = 1 + rng.Next(0, MaxNotesPerDungeon); // 1..3
            Vector3 playerPos = GameManager.Instance.PlayerObject.transform.position;

            // Place notes at offsets around the entrance area / nearby corridors
            for (int i = 0; i < count; i++)
            {
                float angle = (float)rng.NextDouble() * Mathf.PI * 2f;
                float dist = 4f + (float)rng.NextDouble() * 10f;
                Vector3 candidate = playerPos + new Vector3(Mathf.Cos(angle) * dist, 0f, Mathf.Sin(angle) * dist);

                RaycastHit hit;
                Vector3 place = candidate;
                if (Physics.Raycast(candidate + Vector3.up * 2f, Vector3.down, out hit, 6f, DFULayerMasks.CorporealMask))
                    place = hit.point + Vector3.up * 0.05f;
                else
                    place.y = playerPos.y - 0.85f;

                // Keep a little distance from entrance
                if (Vector3.Distance(place, playerPos) < 2.5f)
                    continue;

                string text;
                if (i == 0 && IsPrivateersHold())
                {
                    text = PrivateersHoldNote;
                }
                else
                {
                    text = NotePool[rng.Next(0, NotePool.Length)];
                    // Ensure unique-ish picks
                    for (int attempt = 0; attempt < 4; attempt++)
                    {
                        bool dup = false;
                        for (int n = 0; n < notes.Count; n++)
                        {
                            var existing = notes[n] != null ? notes[n].GetComponent<DungeonAdventurerNote>() : null;
                            if (existing != null && existing.NoteText == text)
                            {
                                dup = true;
                                break;
                            }
                        }
                        if (!dup)
                            break;
                        text = NotePool[rng.Next(0, NotePool.Length)];
                    }
                }

                GameObject noteGo = DungeonAdventurerNote.Create(notesRoot.transform, place, text);
                notes.Add(noteGo);
            }
        }

        static bool IsPrivateersHold()
        {
            try
            {
                var pee = GameManager.Instance != null ? GameManager.Instance.PlayerEnterExit : null;
                if (pee == null || pee.Dungeon == null)
                    return false;
                if (pee.Dungeon.Summary.ID == PrivateersHoldDungeonId)
                    return true;
                string name = pee.Dungeon.Summary.LocationName;
                return !string.IsNullOrEmpty(name)
                    && name.IndexOf("Privateer", System.StringComparison.OrdinalIgnoreCase) >= 0;
            }
            catch
            {
                return false;
            }
        }

        void ClearNotes()
        {
            for (int i = 0; i < notes.Count; i++)
            {
                if (notes[i] != null)
                    Destroy(notes[i]);
            }
            notes.Clear();
            if (notesRoot != null)
            {
                Destroy(notesRoot);
                notesRoot = null;
            }
        }

        static int ResolveDungeonSeed()
        {
            try
            {
                var pee = GameManager.Instance.PlayerEnterExit;
                if (pee != null && pee.Dungeon != null)
                    return pee.Dungeon.Summary.ID;
            }
            catch { /* ignore */ }
            return 12345;
        }

        #endregion
    }

    /// <summary>
    /// Inspectable environmental note — implements IPlayerActivable for Contextual Interact (A).
    /// Clean billboarded parchment marker, never a blocky cube.
    /// </summary>
    public class DungeonAdventurerNote : MonoBehaviour, IPlayerActivable
    {
        public string NoteText { get; private set; }

        static Material sharedMat;
        static Texture2D sharedTex;

        public static GameObject Create(Transform parent, Vector3 position, string text)
        {
            var go = new GameObject("AdventurerNote");
            go.transform.SetParent(parent, false);
            go.transform.position = position;

            EnsureSharedVisuals();

            // Flat parchment quad standing slightly up — billboarded
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "NoteBillboard";
            UnityEngine.Object.Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(go.transform, false);
            quad.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            quad.transform.localScale = new Vector3(0.28f, 0.36f, 0.28f);
            var mr = quad.GetComponent<MeshRenderer>();
            mr.sharedMaterial = sharedMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            quad.AddComponent<WaymarkBillboard>();

            // Soft cool glow
            var lightGo = new GameObject("NoteGlow");
            lightGo.transform.SetParent(go.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.85f, 0.8f, 0.65f);
            light.range = 1.8f;
            light.intensity = 0.4f;
            light.shadows = LightShadows.None;

            // Interaction collider — trigger so the player CharacterController walks through
            // (same as corpses / NPC billboards) while Activate raycasts still hit for [A] Read.
            var col = go.AddComponent<SphereCollider>();
            col.radius = 0.45f;
            col.center = new Vector3(0f, 0.5f, 0f);
            col.isTrigger = true;

            var note = go.AddComponent<DungeonAdventurerNote>();
            note.NoteText = text;
            return go;
        }

        public void Activate(RaycastHit hit)
        {
            if (string.IsNullOrEmpty(NoteText))
                return;

            // Parchment letter: wrapText + scroll for long bodies; click / [A] dismisses.
            DaggerfallMessageBox box = new DaggerfallMessageBox(DaggerfallUI.UIManager, DaggerfallUI.UIManager.TopWindow, true);
            box.EnableVerticalScrolling(80);
            box.SetText(BuildLetterLines(NoteText));
            box.ClickAnywhereToClose = true;
            box.AllowCancel = true;
            box.Show();
            DaggerfallUI.Instance.PlayOneShot(SoundClips.ButtonClick);
        }

        /// <summary>Handwritten letter framing for DFU bitmap fonts (ASCII only).</summary>
        static string[] BuildLetterLines(string body)
        {
            var lines = new List<string>(12);
            // Parchment heading + divider only — MessageBox already draws its own [A] Continue.
            string heading = PickLetterHeading(body);
            lines.Add(heading);
            lines.Add(new string('-', heading.Length));
            lines.Add(string.Empty);

            // Split trailing " - Signature" onto its own line (WrapAscii collapses newlines).
            string mainBody = body;
            string signature = null;
            if (!string.IsNullOrEmpty(body))
            {
                int sep = body.LastIndexOf(" - ", StringComparison.Ordinal);
                if (sep >= 0 && sep + 3 < body.Length)
                {
                    mainBody = body.Substring(0, sep).TrimEnd();
                    signature = body.Substring(sep + 3).Trim();
                }
            }

            WrapAscii(mainBody, 42, lines);
            if (!string.IsNullOrEmpty(signature))
            {
                lines.Add(string.Empty);
                string sigLine = "- " + signature;
                if (sigLine.Length <= 42)
                    lines.Add(sigLine);
                else
                    WrapAscii(sigLine, 42, lines);
            }

            return lines.ToArray();
        }

        static string PickLetterHeading(string body)
        {
            if (string.IsNullOrEmpty(body))
                return "Weathered Note";
            // Alternate parchment titles from body hash so notes feel distinct.
            int hash = 0;
            for (int i = 0; i < body.Length; i++)
                hash = (hash * 31) + body[i];
            return (hash & 1) == 0 ? "Weathered Note" : "Crumpled Letter";
        }

        static void WrapAscii(string text, int width, List<string> dest)
        {
            if (string.IsNullOrEmpty(text))
                return;
            if (width < 8)
                width = 8;

            string[] words = text.Replace('\n', ' ').Split(' ');
            var line = new System.Text.StringBuilder(width + 8);
            for (int i = 0; i < words.Length; i++)
            {
                string word = words[i];
                if (string.IsNullOrEmpty(word))
                    continue;
                while (word.Length > width && line.Length == 0)
                {
                    dest.Add(word.Substring(0, width));
                    word = word.Substring(width);
                }
                if (string.IsNullOrEmpty(word))
                    continue;
                if (line.Length == 0)
                {
                    line.Append(word);
                    continue;
                }
                if (line.Length + 1 + word.Length <= width)
                {
                    line.Append(' ');
                    line.Append(word);
                    continue;
                }
                dest.Add(line.ToString());
                line.Length = 0;
                line.Append(word);
            }
            if (line.Length > 0)
                dest.Add(line.ToString());
        }

        static void EnsureSharedVisuals()
        {
            if (sharedMat != null)
                return;

            sharedTex = new Texture2D(32, 40, TextureFormat.RGBA32, false);
            sharedTex.filterMode = FilterMode.Point;
            sharedTex.wrapMode = TextureWrapMode.Clamp;
            Color parchment = new Color(0.92f, 0.85f, 0.65f, 0.95f);
            Color ink = new Color(0.25f, 0.2f, 0.15f, 0.9f);
            Color edge = new Color(0.55f, 0.45f, 0.3f, 0.95f);
            for (int y = 0; y < 40; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    Color c = parchment;
                    if (x < 2 || x > 29 || y < 2 || y > 37)
                        c = edge;
                    // Fake scribble lines
                    if (y > 8 && y < 34 && x > 6 && x < 26 && (y % 5 == 0) && x % 2 == 0)
                        c = ink;
                    sharedTex.SetPixel(x, y, c);
                }
            }
            sharedTex.Apply(false, true);

            Shader shader = Shader.Find("Unlit/Transparent") ?? Shader.Find("Sprites/Default");
            sharedMat = new Material(shader);
            sharedMat.mainTexture = sharedTex;
            sharedMat.color = Color.white;
        }
    }
}
