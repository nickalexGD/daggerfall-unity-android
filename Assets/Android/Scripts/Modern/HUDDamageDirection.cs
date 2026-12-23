// Project:         Daggerfall Unity (Android)
// Copyright:       Copyright (C) 2009-2026 Daggerfall Workshop
// License:         MIT License (http://www.opensource.org/licenses/mit-license.php)

using UnityEngine;

namespace DaggerfallWorkshop.Game.UserInterface
{
    /// <summary>
    /// Red directional damage arcs around screen center/edges.
    /// </summary>
    public class HUDDamageDirection : Panel
    {
        const int MaxArcs = 8;
        readonly Panel[] arcs = new Panel[MaxArcs];

        public HUDDamageDirection()
        {
            HorizontalAlignment = HorizontalAlignment.Center;
            VerticalAlignment = VerticalAlignment.Middle;
            Size = new Vector2(320, 200);
            BackgroundColor = Color.clear;

            for (int i = 0; i < MaxArcs; i++)
            {
                arcs[i] = new Panel();
                arcs[i].Size = new Vector2(36, 8);
                arcs[i].BackgroundColor = new Color(0.85f, 0.12f, 0.1f, 0f);
                arcs[i].Enabled = false;
                Components.Add(arcs[i]);
            }

            Enabled = true;
        }

        public override void Update()
        {
            base.Update();

            if (DaggerfallUnity.Settings == null || !DaggerfallUnity.Settings.EnableDamageDirectionIndicators
                || CombatJuiceController.Instance == null)
            {
                for (int i = 0; i < MaxArcs; i++)
                    arcs[i].Enabled = false;
                return;
            }

            var snaps = CombatJuiceController.Instance.GetArcSnapshots();
            for (int i = 0; i < MaxArcs; i++)
            {
                if (i >= snaps.Count)
                {
                    arcs[i].Enabled = false;
                    continue;
                }

                float angRad = snaps[i].AngleDeg * Mathf.Deg2Rad;
                // Place near edge of a ring around center
                float radius = 78f;
                float cx = 160f + Mathf.Sin(angRad) * radius;
                float cy = 100f - Mathf.Cos(angRad) * radius;
                arcs[i].Position = new Vector2(cx - 18f, cy - 4f);
                arcs[i].BackgroundColor = new Color(0.9f, 0.12f, 0.1f, snaps[i].Alpha * 0.85f);
                arcs[i].Enabled = snaps[i].Alpha > 0.05f;
            }
        }
    }
}
