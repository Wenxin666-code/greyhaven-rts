using Godot;
using Greyhaven;
using System;
using System.IO;
using Point = System.Drawing.PointF;

public partial class BattlefieldView
{
    private Vector2[] rocketMuzzles, flameMuzzles;

    private void LoadFactionWeaponMuzzles()
    {
        rocketMuzzles = ReadMuzzles(FactionVehicles.RocketCarrier);
        flameMuzzles = ReadMuzzles(FactionVehicles.FlameCarrier);

        static Vector2[] ReadMuzzles(string key)
        {
            using var reader = new StreamReader(typeof(BattleArt).Assembly.GetManifestResourceStream(key + "-muzzle.csv"));
            reader.ReadLine();
            var sockets = new Vector2[16];
            for (int direction = 0; direction < sockets.Length; direction++)
            {
                var parts = reader.ReadLine().Split(',');
                sockets[direction] = new Vector2(Parse(parts[1]), Parse(parts[2]));
            }
            return sockets;
        }
    }

    private void DrawRocketWarnings()
    {
        foreach (var carrier in World.Units)
        {
            if (carrier.T.Key != FactionVehicles.RocketCarrier || !carrier.Alive || carrier.BurstRemaining <= 0 ||
                !World.Explored(0, carrier.BurstPoint)) continue;

            var center = Screen(carrier.BurstPoint);
            if (!Area.Grow(130).HasPoint(center)) continue;
            float radius = carrier.BurstWeapon.Spread;
            float remaining = Math.Clamp(carrier.BurstAt / FactionVehicles.RocketWarningSeconds, 0, 1);
            float pulse = .5f + .5f * Mathf.Sin(World.VisualTime * 14);
            var ring = new Vector2[49];
            for (int i = 0; i < ring.Length; i++)
            {
                float angle = Mathf.Tau * i / (ring.Length - 1);
                ring[i] = Screen(new Point(carrier.BurstPoint.X + radius * Mathf.Cos(angle),
                    carrier.BurstPoint.Y + radius * Mathf.Sin(angle)));
            }
            DrawColoredPolygon(ring.AsSpan(0, ring.Length - 1).ToArray(), new Color("#dc4329", .11f + pulse * .10f));
            DrawPolyline(ring, new Color("#672820", .85f), 4, true);
            DrawPolyline(ring, new Color("#ff7050", .91f), 2, true);
            var warning = new Color("#ffcf8a");
            DrawLine(center - new Vector2(7, 0), center + new Vector2(7, 0), warning, 2);
            DrawLine(center - new Vector2(0, 7), center + new Vector2(0, 7), warning, 2);
            if (remaining <= 0) continue;
            DrawRect(new Rect2(center + new Vector2(-14, 18), new Vector2(28, 3)), new Color("#50211d"));
            DrawRect(new Rect2(center + new Vector2(-14, 18), new Vector2(28 * remaining, 3)), warning);
        }
    }

    private void DrawFactionWeaponShot(Shot shot, float age)
    {
        if ((!FullSceneVisibility && !World.Explored(0, shot.B)) || age > .65f) return;
        bool flame = shot.Weapon == FactionVehicles.FlameCarrier;
        int direction = ((int)MathF.Round(shot.Heading) + 14) % 16;
        var box = VehicleBox(Campaign.Info(shot.Weapon), Screen(shot.A));
        var from = box.Position + (flame ? flameMuzzles : rocketMuzzles)[direction] * box.Size;
        var to = Screen(shot.B) - new Vector2(0, shot.ImpactLift * Zoom);
        bool sourceSeen = FullSceneVisibility || World.Explored(0, shot.A);
        if (flame)
        {
            if (age >= .48f) return;
            float heat = 1 - age / .48f;
            if (sourceSeen)
            {
                var lateral = (to - from).Orthogonal().Normalized();
                for (int i = 0; i < 9; i++)
                {
                    float along = (i + .65f) / 9;
                    float curl = Mathf.Sin(shot.Id * 2.1f + i * 1.8f + age * 24);
                    var knot = from.Lerp(to, along) + lateral * (curl * (1.2f + along * 3.3f) * Zoom);
                    DrawCircle(knot, (2.1f + along * 3.4f) * Zoom, new Color("#db6127", heat * .67f));
                    var spark = from.Lerp(to, Math.Max(0, along - .035f));
                    DrawCircle(spark, (1.4f + along * 1.2f) * Zoom, new Color("#ffc26b", heat * .93f));
                    if (i % 2 == 1)
                        Flame(knot + new Vector2(0, 2 * Zoom), .19f * i + age, (6 + along * 10) * Zoom * (.35f + .65f * heat));
                }
            }
            Flame(to + new Vector2(0, 5 * Zoom), age, 23 * Zoom * heat);
            return;
        }

        float blast = 1 - age / .65f;
        if (sourceSeen && age < .32f)
        {
            for (int i = 1; i <= 12; i++)
            {
                float step = i / 12f;
                var trace = from.Lerp(to, step) - new Vector2(0, 128 * step * (1 - step) * Zoom);
                trace.Y -= age * (5 + step * 10) * Zoom;
                DrawCircle(trace, (1.2f + step * 1.9f + age * 2) * Zoom, new Color("#d2bb9c", (1 - age / .32f) * .61f));
            }
        }
        int frame = Math.Min(95, (int)(age / .65f * 96));
        var size = Vector2.One * 42 * Zoom;
        DrawTextureRect(art.Cell("blast-cloud-v11", frame), new Rect2(to - size * new Vector2(.5f, .82f), size),
            false, new Color(Colors.White, .55f + blast * .45f));
    }
}
