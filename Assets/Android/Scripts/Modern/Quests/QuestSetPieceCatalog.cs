// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;

namespace DaggerfallWorkshop.Game
{
    public enum QuestSetPieceKind
    {
        SocialInvestigation = 0,
        StrongholdBoss = 1,
    }

    public enum QuestSetPieceActivityKind
    {
        Clue = 0,
        Brazier = 1,
        Ward = 2,
        Captive = 3,
        Sabotage = 4,
    }

    public struct QuestSetPiecePlacement
    {
        public int ModelId;
        public float X;
        public float Z;
        public float RotY;
        public float GroundOffsetY;

        public QuestSetPiecePlacement(int modelId, float x, float z, float rotY, float groundOffsetY)
        {
            ModelId = modelId;
            X = x;
            Z = z;
            RotY = rotY;
            GroundOffsetY = groundOffsetY;
        }
    }

    public struct QuestSetPieceNpcPost
    {
        public string Role;
        public string DefaultLabel;
        public float X;
        public float Z;

        public QuestSetPieceNpcPost(string role, string defaultLabel, float x, float z)
        {
            Role = role;
            DefaultLabel = defaultLabel;
            X = x;
            Z = z;
        }
    }

    public struct QuestSetPieceActivityPost
    {
        public QuestSetPieceActivityKind Kind;
        public string DefaultLabel;
        public float X;
        public float Z;

        public QuestSetPieceActivityPost(QuestSetPieceActivityKind kind, string defaultLabel, float x, float z)
        {
            Kind = kind;
            DefaultLabel = defaultLabel;
            X = x;
            Z = z;
        }
    }

    public struct QuestSetPieceEnemyPost
    {
        public string Role;
        public float X;
        public float Z;
        public Vector2[] Waypoints;

        public QuestSetPieceEnemyPost(string role, float x, float z, Vector2[] waypoints = null)
        {
            Role = role;
            X = x;
            Z = z;
            Waypoints = waypoints ?? System.Array.Empty<Vector2>();
        }
    }

    public class QuestSetPieceLayout
    {
        public string Id;
        public QuestSetPieceKind Kind;
        public string DisplayName;
        public string Theme;
        public float HalfX;
        public float HalfZ;
        public Vector2[] Fires;
        public QuestSetPiecePlacement[] Structures;
        public QuestSetPieceNpcPost[] Npcs;
        public QuestSetPieceActivityPost[] Activities;
        public QuestSetPiecePlacement[] Loot;
        public QuestSetPieceEnemyPost[] Enemies;
        public bool HasBoss;
        public string DefaultBossLabel;
        public Vector2 BossPos;
    }

    /// <summary>
    /// 12 visually-verified multi-zone ARCH3D.BSA Quest Set-Piece blueprints
    /// (6 Social/Investigation Camps + 6 Large 3-Zone Stronghold Boss Arenas).
    /// Local XZ meters; RotY = Y degrees. Geometry-validated: zero overlaps,
    /// corridors &gt;= 2.2 m walkable.
    /// </summary>
    public static class QuestSetPieceCatalog
    {
        static readonly QuestSetPieceLayout[] Layouts;

        static QuestSetPieceCatalog()
        {
            Layouts = BuildLayouts();
        }

        public static bool TryGet(string id, out QuestSetPieceLayout layout)
        {
            if (!string.IsNullOrEmpty(id) && Layouts != null)
            {
                for (int i = 0; i < Layouts.Length; i++)
                {
                    if (Layouts[i].Id == id)
                    {
                        layout = Layouts[i];
                        return true;
                    }
                }
            }

            // Phase 2 open-world zones can be adapted as set-pieces for quest stages.
            QuestSetPieceLayout adapted = OpenCampLayoutCatalog.TryAdaptAsSetPiece(id);
            if (adapted != null)
            {
                OpenCampLayoutCatalog.RecordZoneVisited(id);
                layout = adapted;
                return true;
            }

            layout = null;
            return false;
        }

        static QuestSetPieceLayout[] BuildLayouts()
        {
            return new QuestSetPieceLayout[]
            {
                BuildScholarDigsite(),
                BuildRefugeeCaravan(),
                BuildParleyBivouac(),
                BuildAmbushForensics(),
                BuildPilgrimWayshrine(),
                BuildSmugglerRendezvous(),
                BuildFortWarlordKeep(),
                BuildFortCovenSanctum(),
                BuildFortBarrowCitadel(),
                BuildFortSyndicateDepot(),
                BuildFortBeastCaldera(),
                BuildFortCoastalWatch(),
            };
        }

        static QuestSetPieceLayout BuildScholarDigsite()
        {
            return new QuestSetPieceLayout
            {
                Id = "qsp_scholar_digsite",
                Kind = QuestSetPieceKind.SocialInvestigation,
                DisplayName = "Ruined Abbey Dig-Site",
                Theme = "scholar_investigation",
                HalfX = 18f,
                HalfZ = 18f,
                Fires = new[] { new Vector2(0f, 2f) },
                Structures = new[]
                {
                    new QuestSetPiecePlacement(43202, -5.75f, -16.5f, 0f, 0.05f),
                    new QuestSetPiecePlacement(43109, -10.2f, 0.5f, 15f, 2.22f),
                    new QuestSetPiecePlacement(43512, 10f, -3.5f, 10f, 1.161f),
                    new QuestSetPiecePlacement(43413, -6.5f, 11.8f, 165f, 1.6f),
                    new QuestSetPiecePlacement(43413, 7.8f, 10.5f, 195f, 1.6f),
                    new QuestSetPiecePlacement(41834, 9.5f, 4.8f, 25f, 0.65f),
                    new QuestSetPiecePlacement(41214, -14.5f, 8.5f, 20f, 0.86f),
                },
                Npcs = new[]
                {
                    new QuestSetPieceNpcPost("ScholarNPC", "Field Scholar", 0f, -3.2f),
                },
                Activities = new[]
                {
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Clue, "Fragment A (Portico Steps)", 0f, -4.6f),
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Clue, "Fragment B (Cloister Bench)", -5.8f, 0.5f),
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Clue, "Fragment C (Archway Rubric)", 7.6f, -3.2f),
                },
                Loot = new[]
                {
                    new QuestSetPiecePlacement(41812, 11.8f, -0.5f, 190f, 0.32f),
                },
                Enemies = new QuestSetPieceEnemyPost[0],
                HasBoss = false,
                DefaultBossLabel = string.Empty,
                BossPos = Vector2.zero,
            };
        }

        static QuestSetPieceLayout BuildRefugeeCaravan()
        {
            return new QuestSetPieceLayout
            {
                Id = "qsp_refugee_caravan",
                Kind = QuestSetPieceKind.SocialInvestigation,
                DisplayName = "Wayfarer's Refugee Caravan",
                Theme = "refugee_caravan",
                HalfX = 17f,
                HalfZ = 17f,
                Fires = new[] { new Vector2(0f, 0.5f) },
                Structures = new[]
                {
                    new QuestSetPiecePlacement(41313, 0f, -8.5f, 0f, 0f),
                    new QuestSetPiecePlacement(41239, -9.2f, -3.5f, 25f, 0.905f),
                    new QuestSetPiecePlacement(41239, 9.2f, -3.5f, 335f, 0.905f),
                    new QuestSetPiecePlacement(41214, -8.5f, 5.5f, 150f, 0.86f),
                    new QuestSetPiecePlacement(41214, 8.5f, 5.5f, 210f, 0.86f),
                    new QuestSetPiecePlacement(41834, -6.2f, -10.8f, 10f, 0.65f),
                    new QuestSetPiecePlacement(41206, -5.2f, 11.2f, 85f, 0.947f),
                    new QuestSetPiecePlacement(41206, 5.2f, 11.2f, 95f, 0.947f),
                },
                Npcs = new[]
                {
                    new QuestSetPieceNpcPost("CaravanMaster", "Caravan Elder", 0f, -5.2f),
                    new QuestSetPieceNpcPost("WitnessNPC", "Frightened Witness", -4.6f, 2.2f),
                },
                Activities = new[]
                {
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Clue, "Torn Travel Writ", 5.2f, -1.5f),
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Clue, "Muddy Bootprint Ledger", -5.2f, 5.5f),
                },
                Loot = new[]
                {
                    new QuestSetPiecePlacement(41827, 4.8f, -9f, 30f, 0.3f),
                },
                Enemies = new QuestSetPieceEnemyPost[0],
                HasBoss = false,
                DefaultBossLabel = string.Empty,
                BossPos = Vector2.zero,
            };
        }

        static QuestSetPieceLayout BuildParleyBivouac()
        {
            return new QuestSetPieceLayout
            {
                Id = "qsp_parley_bivouac",
                Kind = QuestSetPieceKind.SocialInvestigation,
                DisplayName = "Exiled Knight's Parley Bivouac",
                Theme = "parley_bivouac",
                HalfX = 18f,
                HalfZ = 18f,
                Fires = new[] { new Vector2(0f, 1.8f) },
                Structures = new[]
                {
                    new QuestSetPiecePlacement(21027, -5.8f, -3.5f, 0f, -0.05f),
                    new QuestSetPiecePlacement(41314, -2.1f, -6.65f, 0f, 0f),
                    new QuestSetPiecePlacement(41313, 6.2f, -6.8f, 0f, 0f),
                    new QuestSetPiecePlacement(41702, 0f, 11.2f, 0f, 1.65f),
                    new QuestSetPiecePlacement(41204, -6.5f, 10.2f, 75f, 0.891f),
                    new QuestSetPiecePlacement(41204, 6.5f, 10.2f, 105f, 0.891f),
                    new QuestSetPiecePlacement(41239, -11.5f, 3.2f, 15f, 0.905f),
                    new QuestSetPiecePlacement(41834, 10.8f, 2.5f, 350f, 0.65f),
                },
                Npcs = new[]
                {
                    new QuestSetPieceNpcPost("CommanderNPC", "Parley Commander", 6.2f, -3.6f),
                    new QuestSetPieceNpcPost("EnvoyGuard", "Truce Guard", -3.2f, 5.5f),
                    new QuestSetPieceNpcPost("EnvoyLookout", "Deck Lookout", -2.1f, -6.65f),
                },
                Activities = new[]
                {
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Clue, "Sealed Requisition Manifest", 8f, 2.5f),
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Clue, "Banner Truce Writ", 2.2f, -5.2f),
                },
                Loot = new[]
                {
                    new QuestSetPiecePlacement(41812, 10.5f, -6.8f, 200f, 0.32f),
                },
                Enemies = new QuestSetPieceEnemyPost[0],
                HasBoss = false,
                DefaultBossLabel = string.Empty,
                BossPos = Vector2.zero,
            };
        }

        static QuestSetPieceLayout BuildAmbushForensics()
        {
            return new QuestSetPieceLayout
            {
                Id = "qsp_ambush_forensics",
                Kind = QuestSetPieceKind.SocialInvestigation,
                DisplayName = "Burned Caravan Ambush Scene",
                Theme = "ambush_forensics",
                HalfX = 18f,
                HalfZ = 18f,
                Fires = new[] { new Vector2(-1.5f, -1f) },
                Structures = new[]
                {
                    new QuestSetPiecePlacement(41239, 2.8f, -5.2f, 125f, 0.905f),
                    new QuestSetPiecePlacement(41214, -6.8f, 2.8f, 52f, 0.86f),
                    new QuestSetPiecePlacement(43413, -10.5f, -6.8f, 35f, 1.6f),
                    new QuestSetPiecePlacement(43402, 10.2f, -7.2f, 215f, 0.735f),
                    new QuestSetPiecePlacement(41707, 10.8f, 4.5f, 20f, 0f),
                    new QuestSetPiecePlacement(41834, -2.2f, -9.8f, 15f, 0.65f),
                    new QuestSetPiecePlacement(41827, 3.2f, 6f, 40f, 0.3f),
                    new QuestSetPiecePlacement(41200, -7.5f, 10.5f, 165f, 0.75f),
                },
                Npcs = new QuestSetPieceNpcPost[0],
                Activities = new[]
                {
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Clue, "Clue 1: Arrow Fletching", -7.2f, -5.2f),
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Clue, "Clue 2: Pry-Bar Marks", 2.8f, -1.5f),
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Clue, "Clue 3: Dropped Wax Signet", 6.8f, -5.2f),
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Clue, "Clue 4: Dragged Boot Trail", -3.2f, 5.2f),
                },
                Loot = new[]
                {
                    new QuestSetPiecePlacement(41812, -2.2f, -6.5f, 180f, 0.32f),
                },
                Enemies = new QuestSetPieceEnemyPost[0],
                HasBoss = false,
                DefaultBossLabel = string.Empty,
                BossPos = Vector2.zero,
            };
        }

        static QuestSetPieceLayout BuildPilgrimWayshrine()
        {
            return new QuestSetPieceLayout
            {
                Id = "qsp_pilgrim_wayshrine",
                Kind = QuestSetPieceKind.SocialInvestigation,
                DisplayName = "Hidden Pilgrim Wayshrine",
                Theme = "pilgrim_wayshrine",
                HalfX = 18f,
                HalfZ = 18f,
                Fires = new[] { new Vector2(0f, 4.2f) },
                Structures = new[]
                {
                    new QuestSetPiecePlacement(41220, 0f, -8.5f, 0f, 0.576f),
                    new QuestSetPiecePlacement(43109, -10.5f, -1.5f, 20f, 2.22f),
                    new QuestSetPiecePlacement(43512, 10.5f, -1.5f, 170f, 1.161f),
                    new QuestSetPiecePlacement(41723, -6.2f, 8.8f, 10f, 0f),
                    new QuestSetPiecePlacement(41723, 6.2f, 8.8f, 350f, 0f),
                    new QuestSetPiecePlacement(41723, -7.8f, -9.8f, 25f, 0f),
                    new QuestSetPiecePlacement(41723, 7.8f, -9.8f, 335f, 0f),
                },
                Npcs = new[]
                {
                    new QuestSetPieceNpcPost("HermitNPC", "Wayshrine Keeper", 0f, -3.2f),
                },
                Activities = new[]
                {
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Brazier, "West Offering Brazier", -5.5f, -2f),
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Brazier, "East Offering Brazier", 5.5f, -2f),
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Brazier, "North Sanctum Brazier", 0f, -13.5f),
                },
                Loot = new[]
                {
                    new QuestSetPiecePlacement(41812, -10.5f, 6.2f, 45f, 0.32f),
                },
                Enemies = new QuestSetPieceEnemyPost[0],
                HasBoss = false,
                DefaultBossLabel = string.Empty,
                BossPos = Vector2.zero,
            };
        }

        static QuestSetPieceLayout BuildSmugglerRendezvous()
        {
            return new QuestSetPieceLayout
            {
                Id = "qsp_smuggler_rendezvous",
                Kind = QuestSetPieceKind.SocialInvestigation,
                DisplayName = "Smuggler's Ruined River-Cove",
                Theme = "smuggler_cove",
                HalfX = 18f,
                HalfZ = 18f,
                Fires = new[] { new Vector2(-1.2f, 2.2f) },
                Structures = new[]
                {
                    new QuestSetPiecePlacement(43514, -9.2f, -3.5f, 15f, 1.385f),
                    new QuestSetPiecePlacement(43514, 9.2f, -3.5f, 165f, 1.385f),
                    new QuestSetPiecePlacement(21027, -2.5f, -8.5f, 0f, -0.05f),
                    new QuestSetPiecePlacement(43402, 6.5f, -10.5f, 210f, 0.735f),
                    new QuestSetPiecePlacement(41834, 4.8f, 2.5f, 20f, 0.65f),
                    new QuestSetPiecePlacement(41834, -5.8f, 6.5f, 345f, 0.65f),
                    new QuestSetPiecePlacement(41214, 8.8f, 8.5f, 315f, 0.86f),
                },
                Npcs = new[]
                {
                    new QuestSetPieceNpcPost("BrokerNPC", "Cove Broker", 2.8f, -6.2f),
                },
                Activities = new[]
                {
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Clue, "Waterproof Shipping Manifest", 2.2f, 2.5f),
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Clue, "Marked Silver Strongbox", 6.5f, -6.8f),
                },
                Loot = new[]
                {
                    new QuestSetPiecePlacement(41812, -5.8f, -11.2f, 135f, 0.32f),
                },
                Enemies = new QuestSetPieceEnemyPost[0],
                HasBoss = false,
                DefaultBossLabel = string.Empty,
                BossPos = Vector2.zero,
            };
        }

        static QuestSetPieceLayout BuildFortWarlordKeep()
        {
            return new QuestSetPieceLayout
            {
                Id = "qsp_fort_warlord_keep",
                Kind = QuestSetPieceKind.StrongholdBoss,
                DisplayName = "Ironclad Warlord's Ruined Keep",
                Theme = "warlord_keep",
                HalfX = 18f,
                HalfZ = 22f,
                Fires = new[] { new Vector2(0f, 4.5f), new Vector2(0f, -10.5f) },
                Structures = new[]
                {
                    new QuestSetPiecePlacement(41702, 0f, 16.2f, 0f, 1.65f),
                    new QuestSetPiecePlacement(43413, -8.5f, 15.5f, 170f, 1.6f),
                    new QuestSetPiecePlacement(43413, 8.5f, 15.5f, 190f, 1.6f),
                    new QuestSetPiecePlacement(21027, -11.2f, 4.8f, 0f, -0.05f),
                    new QuestSetPiecePlacement(41314, -7.5f, 1.65f, 0f, 0f),
                    new QuestSetPiecePlacement(43511, 11f, 4.2f, 5f, 1.359f),
                    new QuestSetPiecePlacement(41834, 7.2f, 8.2f, 15f, 0.65f),
                    new QuestSetPiecePlacement(43508, -8.8f, -13.8f, 220f, 0.856f),
                    new QuestSetPiecePlacement(43509, 8.8f, -14.8f, 25f, 4.762f),
                    new QuestSetPiecePlacement(43413, 0f, -19.8f, 0f, 1.6f),
                },
                Npcs = new QuestSetPieceNpcPost[0],
                Activities = new[]
                {
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Captive, "Bound Banner-Bearer (Mid-Courtyard)", 6.8f, 2.5f),
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Sabotage, "War-Horn Signal Brazier", -3.2f, 1.8f),
                },
                Loot = new[]
                {
                    new QuestSetPiecePlacement(41812, -1.8f, -16.5f, 180f, 0.32f),
                    new QuestSetPiecePlacement(41827, 8.2f, 11.5f, 40f, 0.3f),
                },
                Enemies = new[]
                {
                    new QuestSetPieceEnemyPost("GatePatrol", -3.5f, 12.2f, new[] { new Vector2(-3.5f, 12.2f), new Vector2(3.5f, 12.2f), new Vector2(3.5f, 9.2f) }),
                    new QuestSetPieceEnemyPost("OuterGuard", 4.2f, 11.8f),
                    new QuestSetPieceEnemyPost("Lookout", -7.5f, 1.65f),
                    new QuestSetPieceEnemyPost("MidPatrol", 2.8f, 4.2f, new[] { new Vector2(2.8f, 4.2f), new Vector2(-2.8f, 6.2f), new Vector2(3.2f, 0.5f) }),
                    new QuestSetPieceEnemyPost("Retainer", -2.4f, -10.2f),
                    new QuestSetPieceEnemyPost("Retainer", 2.4f, -10.2f),
                },
                HasBoss = true,
                DefaultBossLabel = "Warlord Boss",
                BossPos = new Vector2(0f, -14.8f),
            };
        }

        static QuestSetPieceLayout BuildFortCovenSanctum()
        {
            return new QuestSetPieceLayout
            {
                Id = "qsp_fort_coven_sanctum",
                Kind = QuestSetPieceKind.StrongholdBoss,
                DisplayName = "High Coven's Shattered Sanctum",
                Theme = "coven_sanctum",
                HalfX = 18f,
                HalfZ = 23f,
                Fires = new[] { new Vector2(0f, 4.2f) },
                Structures = new[]
                {
                    new QuestSetPiecePlacement(41723, -4.5f, 16.5f, 10f, 0f),
                    new QuestSetPiecePlacement(41723, 4.5f, 16.5f, 350f, 0f),
                    new QuestSetPiecePlacement(43512, -10.2f, 13.5f, 25f, 1.161f),
                    new QuestSetPiecePlacement(43512, 10.2f, 13.5f, 335f, 1.161f),
                    new QuestSetPiecePlacement(43511, -11.5f, 3f, 10f, 1.359f),
                    new QuestSetPiecePlacement(43511, 11.5f, 3f, 170f, 1.359f),
                    new QuestSetPiecePlacement(41723, -7.8f, -3.5f, 20f, 0f),
                    new QuestSetPiecePlacement(41723, 7.8f, -3.5f, 340f, 0f),
                    new QuestSetPiecePlacement(43202, -5.75f, -22.2f, 0f, 0.05f),
                    new QuestSetPiecePlacement(74082, 0f, -6.4f, 0f, 0.65f),
                    new QuestSetPiecePlacement(43402, -11f, -13.5f, 40f, 0.735f),
                    new QuestSetPiecePlacement(43402, 11f, -13.5f, 220f, 0.735f),
                },
                Npcs = new QuestSetPieceNpcPost[0],
                Activities = new[]
                {
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Ward, "Tidal Ward Stone (West)", -7.2f, 4.2f),
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Ward, "Tidal Ward Stone (East)", 7.2f, 4.2f),
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Ward, "Tidal Ward Stone (Center)", 0f, 0.2f),
                },
                Loot = new[]
                {
                    new QuestSetPiecePlacement(41812, -7.5f, -17.5f, 145f, 0.32f),
                    new QuestSetPiecePlacement(41827, 7.5f, 8.5f, 210f, 0.3f),
                },
                Enemies = new[]
                {
                    new QuestSetPieceEnemyPost("OuterGuard", -2.8f, 13f, new[] { new Vector2(-2.8f, 13f), new Vector2(2.8f, 13f) }),
                    new QuestSetPieceEnemyPost("OuterGuard", 3.2f, 10.5f),
                    new QuestSetPieceEnemyPost("MidPatrol", -4.2f, 3.5f, new[] { new Vector2(-4.2f, 3.5f), new Vector2(4.2f, 3.5f), new Vector2(4.2f, 0f) }),
                    new QuestSetPieceEnemyPost("MidGuard", 4.5f, 6.5f),
                    new QuestSetPieceEnemyPost("Retainer", -4.2f, -8.8f),
                    new QuestSetPieceEnemyPost("Retainer", 4.2f, -8.8f),
                },
                HasBoss = true,
                DefaultBossLabel = "Coven Cantor Boss",
                BossPos = new Vector2(0f, -6.4f),
            };
        }

        static QuestSetPieceLayout BuildFortBarrowCitadel()
        {
            return new QuestSetPieceLayout
            {
                Id = "qsp_fort_barrow_citadel",
                Kind = QuestSetPieceKind.StrongholdBoss,
                DisplayName = "Sunken Barrow Citadel",
                Theme = "barrow_citadel",
                HalfX = 18f,
                HalfZ = 22f,
                Fires = new[] { new Vector2(0f, 5.5f) },
                Structures = new[]
                {
                    new QuestSetPiecePlacement(43514, -7.8f, 15.2f, 85f, 1.385f),
                    new QuestSetPiecePlacement(43514, 7.8f, 15.2f, 95f, 1.385f),
                    new QuestSetPiecePlacement(21027, -11.5f, 4.5f, 0f, -0.05f),
                    new QuestSetPiecePlacement(43512, 11.2f, 4.5f, 10f, 1.161f),
                    new QuestSetPiecePlacement(41723, -6.5f, -2.5f, 0f, 0f),
                    new QuestSetPiecePlacement(41723, 6.5f, -2.5f, 15f, 0f),
                    new QuestSetPiecePlacement(43109, 0f, -15.8f, 0f, 2.22f),
                    new QuestSetPiecePlacement(41222, 0f, -8.2f, 0f, 0.662f),
                    new QuestSetPiecePlacement(43408, -10.8f, -13.2f, 25f, 2.795f),
                    new QuestSetPiecePlacement(43408, 10.8f, -13.2f, 335f, 2.795f),
                },
                Npcs = new QuestSetPieceNpcPost[0],
                Activities = new[]
                {
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Brazier, "Sanctifying Brazier (West)", -6.5f, 5.5f),
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Brazier, "Sanctifying Brazier (East)", 6.5f, 5.5f),
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Brazier, "Sanctifying Brazier (North)", 0f, 0.5f),
                },
                Loot = new[]
                {
                    new QuestSetPiecePlacement(41812, -5.8f, -18.5f, 160f, 0.32f),
                    new QuestSetPiecePlacement(41827, 6.8f, 10.2f, 30f, 0.3f),
                },
                Enemies = new[]
                {
                    new QuestSetPieceEnemyPost("OuterGuard", -3.2f, 11.8f, new[] { new Vector2(-3.2f, 11.8f), new Vector2(3.2f, 11.8f) }),
                    new QuestSetPieceEnemyPost("OuterGuard", 3.2f, 10.2f),
                    new QuestSetPieceEnemyPost("MidPatrol", -4f, 3f, new[] { new Vector2(-4f, 3f), new Vector2(4f, 3f), new Vector2(4f, 7.2f) }),
                    new QuestSetPieceEnemyPost("Lookout", -11.5f, 1.8f),
                    new QuestSetPieceEnemyPost("Retainer", -4.5f, -10.5f),
                    new QuestSetPieceEnemyPost("Retainer", 4.5f, -10.5f),
                },
                HasBoss = true,
                DefaultBossLabel = "Crown-Warden Boss",
                BossPos = new Vector2(0f, -11.5f),
            };
        }

        static QuestSetPieceLayout BuildFortSyndicateDepot()
        {
            return new QuestSetPieceLayout
            {
                Id = "qsp_fort_syndicate_depot",
                Kind = QuestSetPieceKind.StrongholdBoss,
                DisplayName = "Shadow-Broker's Toll Fortress",
                Theme = "syndicate_depot",
                HalfX = 18f,
                HalfZ = 22f,
                Fires = new[] { new Vector2(0.5f, 5.2f) },
                Structures = new[]
                {
                    new QuestSetPiecePlacement(41702, 0f, 16.5f, 0f, 1.65f),
                    new QuestSetPiecePlacement(41204, -6.8f, 15.8f, 82f, 0.891f),
                    new QuestSetPiecePlacement(41204, 6.8f, 15.8f, 98f, 0.891f),
                    new QuestSetPiecePlacement(41239, -7.2f, 10.5f, 25f, 0.905f),
                    new QuestSetPiecePlacement(21027, 8.2f, 5.5f, 0f, -0.05f),
                    new QuestSetPiecePlacement(41313, 11.55f, 2.35f, 0f, 0f),
                    new QuestSetPiecePlacement(41834, -9.8f, 3.2f, 10f, 0.65f),
                    new QuestSetPiecePlacement(41214, -9.5f, -3.2f, 340f, 0.86f),
                    new QuestSetPiecePlacement(43502, -7.8f, -14.2f, 15f, 2.795f),
                    new QuestSetPiecePlacement(43405, 8.2f, -14.2f, 345f, 2.795f),
                    new QuestSetPiecePlacement(41204, 0f, -20.2f, 90f, 0.891f),
                },
                Npcs = new QuestSetPieceNpcPost[0],
                Activities = new[]
                {
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Sabotage, "Toll Ledger Strongbox", -6.2f, 3.2f),
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Sabotage, "Black-Market Powder Crate", 3.5f, 1.2f),
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Sabotage, "Reinforcement Signal Cart", -6f, -3.2f),
                },
                Loot = new[]
                {
                    new QuestSetPiecePlacement(41812, 0f, -16.8f, 180f, 0.32f),
                    new QuestSetPiecePlacement(41827, 6.5f, 11.5f, 20f, 0.3f),
                },
                Enemies = new[]
                {
                    new QuestSetPieceEnemyPost("GatePatrol", 3.2f, 12.2f, new[] { new Vector2(3.2f, 12.2f), new Vector2(-2.5f, 12.2f) }),
                    new QuestSetPieceEnemyPost("OuterGuard", -2.5f, 9.8f),
                    new QuestSetPieceEnemyPost("Lookout", 11.55f, 2.35f),
                    new QuestSetPieceEnemyPost("MidPatrol", -2.5f, 3.5f, new[] { new Vector2(-2.5f, 3.5f), new Vector2(4f, 5.2f), new Vector2(4f, -0.5f) }),
                    new QuestSetPieceEnemyPost("Retainer", -3.2f, -10.5f),
                    new QuestSetPieceEnemyPost("Retainer", 3.2f, -10.5f),
                },
                HasBoss = true,
                DefaultBossLabel = "Shadow-Broker Boss",
                BossPos = new Vector2(0f, -13.2f),
            };
        }

        static QuestSetPieceLayout BuildFortBeastCaldera()
        {
            return new QuestSetPieceLayout
            {
                Id = "qsp_fort_beast_caldera",
                Kind = QuestSetPieceKind.StrongholdBoss,
                DisplayName = "Crag-Lord's Boulder Caldera",
                Theme = "beast_caldera",
                HalfX = 18f,
                HalfZ = 22f,
                Fires = new[] { new Vector2(0f, 4.8f) },
                Structures = new[]
                {
                    new QuestSetPiecePlacement(42000, -7.8f, 15.2f, 20f, 2.455f),
                    new QuestSetPiecePlacement(42000, 7.8f, 15.2f, 340f, 2.455f),
                    new QuestSetPiecePlacement(41707, -11.2f, 7.2f, 10f, 0f),
                    new QuestSetPiecePlacement(21027, 9.5f, 5.5f, 0f, -0.05f),
                    new QuestSetPiecePlacement(41834, -5.5f, 1.2f, 25f, 0.65f),
                    new QuestSetPiecePlacement(41200, 4.2f, -1.2f, 15f, 0.75f),
                    new QuestSetPiecePlacement(42000, -13.5f, -8.8f, 45f, 2.455f),
                    new QuestSetPiecePlacement(42000, 13.5f, -8.8f, 315f, 2.455f),
                    new QuestSetPiecePlacement(42000, -9.2f, -17.2f, 15f, 2.455f),
                    new QuestSetPiecePlacement(42000, 9.2f, -17.2f, 345f, 2.455f),
                    new QuestSetPiecePlacement(41707, 1.5f, -19.2f, 0f, 0f),
                },
                Npcs = new QuestSetPieceNpcPost[0],
                Activities = new[]
                {
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Sabotage, "Wyrm-Hunter Snare Winch (West)", -3.2f, 3.5f),
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Sabotage, "Baited Iron Trap (Center)", 0.5f, -0.5f),
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Clue, "Hunter's Chalk Quarry Notes", 5.8f, 4.2f),
                },
                Loot = new[]
                {
                    new QuestSetPiecePlacement(41812, -2.5f, -14.2f, 175f, 0.32f),
                    new QuestSetPiecePlacement(41827, 5.2f, 10.5f, 220f, 0.3f),
                },
                Enemies = new[]
                {
                    new QuestSetPieceEnemyPost("OuterGuard", -2.2f, 12.2f, new[] { new Vector2(-2.2f, 12.2f), new Vector2(2.2f, 12.2f) }),
                    new QuestSetPieceEnemyPost("OuterGuard", 2.8f, 9.8f),
                    new QuestSetPieceEnemyPost("Lookout", 9.5f, 2.8f),
                    new QuestSetPieceEnemyPost("MidPatrol", -3.2f, 5.8f, new[] { new Vector2(-3.2f, 5.8f), new Vector2(3.8f, 5.8f), new Vector2(3.8f, 1.5f) }),
                    new QuestSetPieceEnemyPost("Retainer", -4.8f, -10.2f),
                    new QuestSetPieceEnemyPost("Retainer", 4.8f, -10.2f),
                },
                HasBoss = true,
                DefaultBossLabel = "Crag-Lord Boss",
                BossPos = new Vector2(0f, -11.5f),
            };
        }

        static QuestSetPieceLayout BuildFortCoastalWatch()
        {
            return new QuestSetPieceLayout
            {
                Id = "qsp_fort_coastal_watch",
                Kind = QuestSetPieceKind.StrongholdBoss,
                DisplayName = "Shattered Cliffside Watch-Fort",
                Theme = "coastal_watch",
                HalfX = 18f,
                HalfZ = 22f,
                Fires = new[] { new Vector2(0f, 5f) },
                Structures = new[]
                {
                    new QuestSetPiecePlacement(43413, -7.8f, 15.8f, 165f, 1.6f),
                    new QuestSetPiecePlacement(43413, 7.8f, 15.8f, 195f, 1.6f),
                    new QuestSetPiecePlacement(43512, 0f, 14.5f, 90f, 1.161f),
                    new QuestSetPiecePlacement(21027, -11f, 4.8f, 0f, -0.05f),
                    new QuestSetPiecePlacement(21027, 11f, 4.8f, 0f, -0.05f),
                    new QuestSetPiecePlacement(41834, -5.8f, -1.8f, 20f, 0.65f),
                    new QuestSetPiecePlacement(41834, 5.8f, -1.8f, 340f, 0.65f),
                    new QuestSetPiecePlacement(43509, -9f, -14.2f, 20f, 4.762f),
                    new QuestSetPiecePlacement(43508, 9f, -14.2f, 210f, 0.856f),
                    new QuestSetPiecePlacement(43413, 0f, -20.6f, 0f, 1.6f),
                },
                Npcs = new QuestSetPieceNpcPost[0],
                Activities = new[]
                {
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Brazier, "False Lighthouse Beacon (Mid-Terrace)", 0f, 0.8f),
                    new QuestSetPieceActivityPost(QuestSetPieceActivityKind.Captive, "Stranded Sailor / Scout", -5.5f, 4.2f),
                },
                Loot = new[]
                {
                    new QuestSetPiecePlacement(41812, 0f, -16.5f, 180f, 0.32f),
                    new QuestSetPiecePlacement(41827, 6.2f, 10.5f, 35f, 0.3f),
                },
                Enemies = new[]
                {
                    new QuestSetPieceEnemyPost("OuterGuard", -3.5f, 11.2f, new[] { new Vector2(-3.5f, 11.2f), new Vector2(3.5f, 11.2f) }),
                    new QuestSetPieceEnemyPost("OuterGuard", 3.8f, 10.2f),
                    new QuestSetPieceEnemyPost("Lookout", -11f, 2f),
                    new QuestSetPieceEnemyPost("Lookout", 11f, 2f),
                    new QuestSetPieceEnemyPost("MidPatrol", 3.2f, 4.8f, new[] { new Vector2(3.2f, 4.8f), new Vector2(-3.2f, 4.8f), new Vector2(-3.2f, 7.8f) }),
                    new QuestSetPieceEnemyPost("Retainer", -3.2f, -10.8f),
                    new QuestSetPieceEnemyPost("Retainer", 3.2f, -10.8f),
                },
                HasBoss = true,
                DefaultBossLabel = "Watch-Fort Boss",
                BossPos = new Vector2(0f, -12.8f),
            };
        }
    }
}
