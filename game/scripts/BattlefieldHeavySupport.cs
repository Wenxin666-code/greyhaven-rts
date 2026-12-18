using System;
using System.IO;
using Godot;
using Greyhaven;
using Point = System.Drawing.PointF;

public partial class BattlefieldView
{
    private BasinHeavySupport summitShot;
    internal BasinHeavySupport OnScreenStrike
    {
        get
        {
            if (World?.Highland == null) return World?.HeavySupport;
            if (HighlandScene is not { Striking:true } scene) return null;
            summitShot ??= new BasinHeavySupport(World);
            summitShot.PoseHighlandShot(scene.StrikeTarget, scene.Elapsed-HighlandSequence.ImpactAt);
            return summitShot;
        }
    }

    internal const float LiftOffAt = 1.42f;
    private readonly record struct ProjectileSockets(Vector2 Nose, Vector2 Tail);
    private ProjectileSockets launcherSockets;
    private ProjectileSockets[] projectileSockets;
    internal Point? HeavyAim;
    internal bool HeavyAimValid;

    private void LoadHeavyLauncherSocket()
    {
        launcherSockets = ReadProjectileSockets("heavy-launcher-muzzle.csv", 32)[^1];
        projectileSockets = ReadProjectileSockets("heavy-launcher-projectile.csv", 16);
    }

    private static ProjectileSockets[] ReadProjectileSockets(string name, int count)
    {
        using var reader = new StreamReader(typeof(BattleArt).Assembly.GetManifestResourceStream(name));
        reader.ReadLine();
        var sockets = new ProjectileSockets[count];
        for (int i = 0; i < count; i++)
        {
            var coordinates = reader.ReadLine().Split(',');
            sockets[i] = new ProjectileSockets(new Vector2(Parse(coordinates[1]), Parse(coordinates[2])),
                new Vector2(Parse(coordinates[3]), Parse(coordinates[4])));
        }
        return sockets;
    }

    private float HeavyImpactProximity(BasinHeavySupport support)
    {
        if (support == null || (!FullSceneVisibility && !World.Explored(0, support.Target))) return 0;
        var unshaken = ProjectionArea.GetCenter() + Zoom * (
            TerrainMesh.Project(support.Target.X, support.Target.Y, terrain?.HeightAt(support.Target) ?? World.GroundHeight(support.Target))
            - TerrainMesh.Project(CameraPosition.X, CameraPosition.Y));
        if (Area.HasPoint(unshaken)) return 1;
        float dx = Math.Max(0, Math.Max(Area.Position.X - unshaken.X, unshaken.X - Area.End.X));
        float dy = Math.Max(0, Math.Max(Area.Position.Y - unshaken.Y, unshaken.Y - Area.End.Y));
        return Math.Clamp(1 - MathF.Sqrt(dx * dx + dy * dy) / 720f, 0, 1);
    }

    private Vector2 HeavyImpactShake()
    {
        if (OnScreenStrike is not { Stage: BasinHeavySupport.Phase.Spent } support || support.Seconds >= 1.65f)
            return Vector2.Zero;
        float proximity = HeavyImpactProximity(support);
        if (proximity <= .001f) return Vector2.Zero;
        float t = support.Seconds;
        float punch = MathF.Exp(-t * 6.5f) * MathF.Min(12.5f * Zoom, 18f);
        float rumble = MathF.Pow(Math.Max(0, 1 - t / 1.65f), 1.9f) * MathF.Min(5.2f * Zoom, 7.5f);
        float x = (MathF.Sin(t * 79) * .68f + MathF.Cos(t * 131 + 1.1f) * .32f) * punch + MathF.Sin(t * 34 + .5f) * rumble;
        float y = (MathF.Cos(t * 67 + .4f) * .64f + MathF.Sin(t * 113 + 2.2f) * .36f) * punch * .82f + MathF.Cos(t * 29 + 1.7f) * rumble * .72f;
        return new Vector2(x, y) * proximity;
    }

    private void DrawHeavyLauncher(BasinHeavySupport support)
    {
        var anchor = Screen(support.Position);
        float size = Campaign.Tile * 3.62f * Zoom;
        var rect = new Rect2(anchor - new Vector2(.5f, 188f / 320) * size, Vector2.One * size);
        bool lifted = support.Stage == BasinHeavySupport.Phase.Ignition && support.Seconds >= LiftOffAt;
        bool discharged = lifted || support.Stage is BasinHeavySupport.Phase.InFlight or BasinHeavySupport.Phase.Spent;
        string action = support.Driving ? "drive" : discharged ? "empty" : "deploy";
        int frame = support.Driving ? (support.Direction + 14) % 16 : (int)MathF.Round(support.Deployment * 31);
        ContactShadow(anchor, 39 * Zoom, 13 * Zoom);
        if (support.Driving)
        {
            float dust = support.Seconds * 1.3f;
            Smoke(anchor - new Vector2(13, 3) * Zoom, dust, 4.5f * Zoom);
        }
        DrawTextureRect(art.LauncherCell(action, "base", frame), rect, false);
        DrawTextureRect(art.LauncherCell(action, "paint", frame), rect, false, BattleArt.Faction(support.HighlandShot ? 1 : 0));
        if (!lifted && support.Stage != BasinHeavySupport.Phase.InFlight) return;

        float age = lifted ? support.Seconds - LiftOffAt : support.Seconds + BasinHeavySupport.IgnitionSeconds - LiftOffAt;
        if (age > 2.45f) return;
        var loadedNose = rect.Position + launcherSockets.Nose * size;
        var loadedTail = rect.Position + launcherSockets.Tail * size;
        var launchAxis = loadedNose - loadedTail;
        var departure = launchAxis.Normalized();
        for (int i = 0; i < 12; i++)
        {
            float puff = age - i * .047f;
            if (puff < 0) continue;
            float climb = 45 * i * .047f + 132 * i * i * .002209f;
            var center = loadedTail + departure * (Zoom * climb) + new Vector2(MathF.Sin(i * 2.4f) * (3 + 12 * puff), -puff * 4) * Zoom;
            float opacity = Math.Max(0, 1 - puff / 1.65f);
            DrawCircle(center, (2.6f + 6 * puff) * Zoom, new Color("#e7dbc0", opacity * .33f));
            DrawCircle(center + new Vector2(2, 1) * Zoom, (1.8f + 4 * puff) * Zoom, new Color("#55483c", opacity * .31f));
        }
        if (age < .85f)
        {
            var nose = loadedNose + departure * (Zoom * (45 * age + 132 * age * age));
            DrawHeavyProjectile(nose, departure, launchAxis.Length(), age);
            Flame(loadedTail + new Vector2(0, 5) * Zoom, age, Math.Max(0, 1 - age) * 34 * Zoom);
        }
        if (age < 1.4f) Smoke(anchor + new Vector2(0, 4) * Zoom, age * .6f + .31f, 8 * Zoom);
    }

    private void DrawHeavyProjectile(Vector2 nose, Vector2 forward, float length, float age)
    {
        int frame = (int)(age * 15) % projectileSockets.Length;
        var sockets = projectileSockets[frame];
        var axis = sockets.Nose - sockets.Tail;
        float canvas = length / axis.Length();
        var tail = nose - forward * length;
        float plume = (16 + Mathf.Sin(age * 64) * 3.2f) * Zoom;
        DrawSoftGlow(tail - forward * (plume * .22f), 11 * Zoom, new Color("#ff8f2e", .38f), 4);
        DrawLine(tail, tail - forward * plume, new Color("#e88b36", .62f), 6.4f * Zoom, true);
        DrawLine(tail, tail - forward * plume * .72f, new Color("#ffd28b"), 3.2f * Zoom, true);
        DrawLine(tail, tail - forward * plume * .40f, new Color("#fff5d8"), 1.6f * Zoom, true);
        DrawSetTransform(nose, forward.Angle() - axis.Angle());
        DrawTextureRect(art.LauncherCell("projectile", "base", frame),
            new Rect2(-sockets.Nose * canvas, Vector2.One * canvas), false);
        DrawSetTransform(Vector2.Zero);
    }

    private void DrawHeavyStrikeGround()
    {
        if (World?.Highland is { StrikeResolved:true, StrikeSite:>=0 } hill && HighlandScene is not { Striking:true })
        {
            var site = hill.Guns[hill.StrikeSite].P;
            if (InShot(site)) DrawHeavyCrater(site, 12, 1);
            return;
        }
        if (OnScreenStrike is not { } support || Cinematic && !support.HighlandShot) return;
        if (HeavyAim is Point point)
        {
            var tint = HeavyAimValid ? new Color("#f4bd68") : new Color("#a3a5a0");
            StrikeRing(point, BasinHeavySupport.InnerRadius, tint, 2);
            StrikeRing(point, BasinHeavySupport.OuterRadius, new Color(tint, .60f), 1.5f, dashed: true);
            return;
        }
        if (support.Stage == BasinHeavySupport.Phase.InFlight)
        {
            float pulse = .60f + .35f * Mathf.Sin(support.Seconds * 17);
            StrikeRing(support.Target, BasinHeavySupport.InnerRadius, new Color("#ff6545", pulse), 2.5f);
            StrikeRing(support.Target, BasinHeavySupport.OuterRadius, new Color("#e9aa6c", .78f), 2, dashed: true);
            float terminal = Math.Clamp((support.Seconds - 1.45f) / (BasinHeavySupport.FlightSeconds - 1.45f), 0, 1);
            if (terminal > 0)
            {
                StrikeRing(support.Target, BasinHeavySupport.InnerRadius * (1.02f - .84f * terminal),
                    new Color("#ffd184", .32f + .58f * terminal), 2.2f);
                DrawSoftGroundGlow(support.Target, BasinHeavySupport.InnerRadius * (.38f + .32f * terminal),
                    new Color("#ff7136", .16f * terminal), 5);
            }
            return;
        }
        if (support.Stage != BasinHeavySupport.Phase.Spent || !InShot(support.Target)) return;

        float t = support.Seconds;
        float craterIn = Math.Clamp(t / .22f, 0, 1);
        DrawHeavyCrater(support.Target, t, craterIn);
        DrawHeavyGroundShockwaves(support.Target, t);
    }

    private void DrawHeavyCrater(Point target, float t, float craterIn)
    {
        // Feathered multi-step outer blast-scorch field (no hard polygon rings).
        DrawFeatheredCraterDisc(target, BasinHeavySupport.OuterRadius * .94f, 36, 11, .11f, new Color("#25211a", .24f * craterIn), 4);
        DrawFeatheredCraterDisc(target, BasinHeavySupport.InnerRadius * 1.06f, 32, 23, .13f, new Color("#1d1914", .42f * craterIn), 4);

        // Soft radial blast-scorch streaks fanning outward across the scorched soil.
        var center = Screen(target);
        for (int i = 0; i < 20; i++)
        {
            float azimuth = i * Mathf.Tau / 20f + Hash(i, 3) * .18f;
            float reach = BasinHeavySupport.OuterRadius * (.48f + Hash(i, 7) * .44f);
            float spread = .05f + Hash(i, 13) * .045f;
            var left = GroundOffset(target, reach * .28f, azimuth - spread * 2.1f);
            var right = GroundOffset(target, reach * .28f, azimuth + spread * 2.1f);
            var tip = GroundOffset(target, reach, azimuth);
            DrawColoredPolygon(new[] { center, left, tip, right }, new Color("#1a1712", (.10f + Hash(i, 19) * .09f) * craterIn));
        }

        // Irregular upturned earth rim and deep charred impact pit, softly layered.
        DrawFeatheredCraterDisc(target, BasinHeavySupport.InnerRadius * .70f, 30, 31, .14f, new Color("#1a1612", .52f * craterIn), 3);
        DrawFeatheredCraterDisc(target, BasinHeavySupport.InnerRadius * .50f, 28, 43, .13f, new Color("#473f33", .26f * craterIn), 3);
        DrawFeatheredCraterDisc(target, BasinHeavySupport.InnerRadius * .39f, 26, 59, .12f, new Color("#151210", .74f * craterIn), 3);
        DrawFeatheredCraterDisc(target, BasinHeavySupport.InnerRadius * .22f, 22, 71, .11f, new Color("#0d0b0a", .76f * craterIn), 3);

        // Organic cooling ember bed and hot ash pockets inside the deep pit.
        if (t < 8.5f)
        {
            float cool = Math.Clamp(1 - t / 8.5f, 0, 1);
            float heat = cool * cool;
            float pulse = .86f + .14f * MathF.Sin(t * 9.5f);
            DrawSoftGroundGlow(target, BasinHeavySupport.InnerRadius * .36f, new Color("#b83512", .44f * heat * pulse), 5);
            DrawSoftGroundGlow(target, BasinHeavySupport.InnerRadius * .21f, new Color("#f28224", .58f * heat * pulse), 5);
            for (int c = 0; c < 6; c++)
            {
                float angle = c * Mathf.Tau / 6f + Hash(c, 41) * .55f;
                float dist = BasinHeavySupport.InnerRadius * (.09f + Hash(c, 47) * .16f);
                var pocket = new Point(target.X + dist * MathF.Cos(angle), target.Y + dist * MathF.Sin(angle));
                DrawSoftGroundGlow(pocket, BasinHeavySupport.InnerRadius * (.08f + Hash(c, 53) * .06f),
                    new Color("#ff9c36", .45f * heat * pulse), 4);
            }
            if (t < 2.2f)
            {
                float whiteHot = MathF.Pow(1 - t / 2.2f, 1.8f);
                DrawSoftGroundGlow(target, BasinHeavySupport.InnerRadius * .13f, new Color("#ffe8a6", .72f * whiteHot), 4);
            }
        }

        // Smooth feathered warm ground illumination cast by the fireball (zero hard rings).
        if (t < 1.25f)
        {
            float light = MathF.Pow(1 - t / 1.25f, 1.75f);
            DrawSoftGroundGlow(target, BasinHeavySupport.OuterRadius * 1.45f, new Color("#ff9a34", .26f * light), 9);
            DrawSoftGroundGlow(target, BasinHeavySupport.InnerRadius * .95f, new Color("#ffd47c", .32f * light), 7);
        }
    }

    private void DrawHeavyGroundShockwaves(Point target, float t)
    {
        if (t < .84f)
        {
            float p = t / .84f;
            float ease = 1 - MathF.Pow(1 - p, 2.35f);
            float radius = BasinHeavySupport.OuterRadius * (.10f + 1.12f * ease);
            float fade = 1 - p;
            // Soft outer dust halo + dark pressure trough + compressed luminous leading edge.
            StrikeRing(target, radius * .90f, new Color("#241e16", fade * .22f), MathF.Max(2, 11f * Zoom * fade));
            StrikeRing(target, radius * .97f, new Color("#cdb893", fade * .34f), MathF.Max(2, 22f * Zoom * (1 - p * .45f)));
            StrikeRing(target, radius, new Color("#e6d4b2", fade * .52f), MathF.Max(2, 11f * Zoom * (1 - p * .50f)));
            var edge = new Color("#fff4d2").Lerp(new Color("#efa656"), Math.Clamp(p * 1.35f, 0, 1));
            StrikeRing(target, radius * 1.015f, new Color(edge, fade * .84f), MathF.Max(1.4f, 3.2f * Zoom));
        }
        if (t > .13f && t < 1.20f)
        {
            float p2 = (t - .13f) / 1.07f;
            float ease2 = 1 - MathF.Pow(1 - p2, 2.0f);
            float r2 = BasinHeavySupport.OuterRadius * (.12f + .94f * ease2);
            float fade2 = 1 - p2;
            StrikeRing(target, r2 * .98f, new Color("#d8b680", fade2 * .30f), MathF.Max(1.5f, 13f * Zoom * (1 - p2 * .5f)));
            StrikeRing(target, r2 * 1.01f, new Color("#fff0cc", fade2 * .60f), MathF.Max(1.2f, 2.2f * Zoom));
        }
    }

    private Vector2 GroundOffset(Point center, float radius, float angle) =>
        Screen(new Point(center.X + radius * MathF.Cos(angle), center.Y + radius * MathF.Sin(angle)));

    private void DrawSoftGroundGlow(Point center, float radius, Color color, int steps)
    {
        if (color.A <= .003f || radius <= 1) return;
        const int segments = 44;
        float stepAlpha = color.A / steps;
        for (int s = 0; s < steps; s++)
        {
            float frac = 1 - (float)s / steps;
            float r = radius * MathF.Pow(frac, .82f);
            var poly = new Vector2[segments];
            for (int i = 0; i < segments; i++)
                poly[i] = GroundOffset(center, r, i * Mathf.Tau / segments);
            DrawColoredPolygon(poly, new Color(color.R, color.G, color.B, stepAlpha));
        }
    }

    private void DrawFeatheredCraterDisc(Point center, float radius, int segments, int seed, float jitter, Color color, int passes)
    {
        if (color.A <= .003f || radius <= 1) return;
        float passAlpha = color.A / passes;
        for (int p = 0; p < passes; p++)
        {
            float scale = 1f - p * (.22f / passes);
            int passSeed = seed + p * 7;
            var poly = new Vector2[segments];
            for (int i = 0; i < segments; i++)
            {
                float angle = i * Mathf.Tau / segments;
                float wave = MathF.Sin(angle * 3 + passSeed) * .50f
                    + MathF.Cos(angle * 5 - passSeed * 1.4f) * .32f
                    + MathF.Sin(angle * 8 + passSeed * .7f) * .18f;
                poly[i] = GroundOffset(center, radius * scale * (1 + wave * jitter), angle);
            }
            DrawColoredPolygon(poly, new Color(color.R, color.G, color.B, passAlpha));
        }
    }

    private void DrawSoftGlow(Vector2 center, float radius, Color color, int steps)
    {
        if (color.A <= .003f || radius <= 1) return;
        float stepAlpha = color.A / steps;
        for (int s = 0; s < steps; s++)
        {
            float frac = 1 - (float)s / steps;
            float r = radius * MathF.Pow(frac, .84f);
            DrawCircle(center, r, new Color(color.R, color.G, color.B, stepAlpha), true, -1, true);
        }
    }

    private void StrikeRing(Point point, float radius, Color color, float width, bool dashed = false)
    {
        if (!Area.Grow(radius * Zoom * 2).HasPoint(Screen(point))) return;
        const int segments = 72;
        var ring = new Vector2[segments + 1];
        for (int i = 0; i < ring.Length; i++)
        {
            float angle = i * Mathf.Tau / segments;
            ring[i] = Screen(new Point(point.X + radius * Mathf.Cos(angle), point.Y + radius * Mathf.Sin(angle)));
        }
        if (!dashed) DrawPolyline(ring, color, width, true);
        else for (int i = 0; i < segments; i += 3) DrawLine(ring[i], ring[i + 2], color, width, true);
    }

    private void DrawHeavyImpact()
    {
        if (OnScreenStrike is not { } support) return;
        float time = support.Seconds;
        if (support.Stage == BasinHeavySupport.Phase.InFlight)
        {
            if (!InShot(support.Target)) return;
            float progress = Math.Clamp((time - 1.42f) / (BasinHeavySupport.FlightSeconds - 1.42f), 0, 1);
            if (progress <= 0) return;
            var at = Screen(support.Target);
            var vector = new Vector2(-92, 620) * Zoom;
            var head = at - vector * (1 - progress * progress);
            var direction = vector.Normalized();
            float length = 30 * Zoom;
            for (int p = 1; p <= 18; p++)
            {
                float frac = p / 18f;
                var puff = head - direction * (length + p * 8.5f * Zoom);
                DrawCircle(puff, (2.2f + p * .36f) * Zoom, new Color("#ded0b8", (.58f - frac * .46f)));
                if (p <= 6)
                    DrawCircle(puff, (3.2f - p * .32f) * Zoom, new Color("#ffb75a", .34f * (1 - p / 7f)));
            }
            DrawHeavyProjectile(head, direction, length, time);
            return;
        }
        if (support.Stage != BasinHeavySupport.Phase.Spent || time > 11.5f) return;

        if (InShot(support.Target))
        {
            var at = Screen(support.Target);
            DrawHeavyDustSkirt(support.Target, time);
            DrawHeavyOuterBlasts(support.Target, time);
            DrawHeavyInnerBlasts(support.Target, time);
            DrawHeavyGroundFires(support.Target, time);
            DrawHeavySmokePlumes(support.Target, time);
            DrawHeavyMushroomColumn(at, time);
            DrawHeavyEjecta(support.Target, time);
            DrawHeavyCoreFlash(at, time);
        }
        DrawHeavyScreenFlash(support, time);
    }

    private void DrawHeavyDustSkirt(Point target, float t)
    {
        if (t < .04f || t > 1.85f) return;
        float life = (t - .04f) / 1.81f;
        float ease = 1 - MathF.Pow(1 - Math.Clamp(life * 1.15f, 0, 1), 2.1f);
        float alpha = MathF.Sin(Math.Clamp(life / .16f, 0, 1) * MathF.PI * .5f) * Math.Clamp(1 - (life - .38f) / .62f, 0, 1) * .68f;
        if (alpha <= .01f) return;
        float frameProgress = .56f + life * .42f;
        var dustTint = new Color("#cbbda1", alpha);
        for (int i = 0; i < 14; i++)
        {
            float angle = i * Mathf.Tau / 14f + .18f;
            float reach = BasinHeavySupport.InnerRadius * .24f + (BasinHeavySupport.OuterRadius * .94f - BasinHeavySupport.InnerRadius * .24f) * ease * (.88f + Hash(i, 5) * .22f);
            var pos = GroundOffset(target, reach, angle);
            float size = (86 + 64 * ease + Hash(i, 9) * 26) * Zoom;
            DrawBlastCloud(pos + new Vector2(0, 8 * Zoom), size, frameProgress, 1, (i & 1) == 1, dustTint, anchorY: .74f, scaleY: .68f);
        }
    }

    private void DrawHeavyOuterBlasts(Point target, float t)
    {
        for (int i = 0; i < 6; i++)
        {
            float delay = .15f + i * .068f;
            float age = t - delay;
            if (age < 0 || age > 1.50f) continue;
            float angle = i * Mathf.Tau / 6f + .45f + Hash(i, 17) * .28f;
            float radius = BasinHeavySupport.OuterRadius * (.68f + Hash(i, 21) * .25f);
            var pos = GroundOffset(target, radius, angle);
            float size = (106 + Hash(i, 25) * 34) * Zoom;
            float alpha = Math.Clamp(1.35f - age / 1.20f, 0, 1);
            DrawBlastCloud(pos, size, .06f + (age / 1.50f) * .94f, alpha, (i & 1) == 0);
        }
    }

    private void DrawHeavyInnerBlasts(Point target, float t)
    {
        Span<int> order = stackalloc int[10];
        Span<float> ys = stackalloc float[10];
        Span<Vector2> positions = stackalloc Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float angle = i * 2.399963f + .32f;
            float radius = BasinHeavySupport.InnerRadius * (.24f + .64f * (i / 9f));
            positions[i] = GroundOffset(target, radius, angle);
            ys[i] = positions[i].Y;
            order[i] = i;
        }
        for (int a = 0; a < 10; a++)
        for (int b = a + 1; b < 10; b++)
            if (ys[order[b]] < ys[order[a]]) (order[a], order[b]) = (order[b], order[a]);

        for (int k = 0; k < 10; k++)
        {
            int i = order[k];
            float delay = .02f + i * .036f;
            float age = t - delay;
            if (age < 0 || age > 1.65f) continue;
            float size = (198 - i * 5.2f + Hash(i, 31) * 24) * Zoom;
            float alpha = Math.Clamp(1.45f - age / 1.32f, 0, 1);
            DrawBlastCloud(positions[i], size, .07f + (age / 1.65f) * .93f, alpha, (i & 1) == 1);
        }
    }

    private void DrawHeavyGroundFires(Point target, float t)
    {
        // Emerge organically as the main ground fireball lifts so flames blend into the charred crater.
        if (t < .78f || t > 8.6f) return;
        float ramp = Math.Clamp((t - .78f) / .70f, 0, 1);
        float fade = Math.Clamp((8.6f - t) / 3.4f, 0, 1);
        float intensity = ramp * fade;
        if (intensity <= .01f) return;

        // Asymmetric burning clusters tucked into the crater pit and scattered broken edges (not a uniform ring).
        ReadOnlySpan<(float R, float Angle, float Scale)> pockets = stackalloc (float, float, float)[]
        {
            (.06f, .4f, 1.15f), (.14f, 2.2f, 1.00f), (.17f, 4.5f, .92f),
            (.28f, .95f, .86f), (.34f, 1.28f, .72f), (.36f, 3.45f, .82f),
            (.42f, 3.85f, .64f), (.44f, 5.45f, .76f), (.52f, 2.55f, .62f),
        };
        for (int i = 0; i < pockets.Length; i++)
        {
            var pocket = pockets[i];
            var pos = GroundOffset(target, BasinHeavySupport.InnerRadius * pocket.R, pocket.Angle);
            float baseSize = 36f * pocket.Scale * Zoom * (.55f + .45f * intensity);
            // Soft ember base + dark soot shadow mask the flat bottom of the flame sprite cleanly.
            DrawSoftGlow(pos + new Vector2(0, 2 * Zoom), baseSize * .42f, new Color("#ff7d24", .32f * intensity), 4);
            Flame(pos + new Vector2(0, 4 * Zoom), t * 1.12f + i * .43f, baseSize);
            DrawSoftGlow(pos + new Vector2(0, 4 * Zoom), baseSize * .32f, new Color("#1d1915", .36f * intensity), 3);
        }
    }

    private void DrawHeavySmokePlumes(Point target, float t)
    {
        if (t < .35f || t > 11.4f) return;
        float ramp = Math.Clamp((t - .35f) / .85f, 0, 1);
        float fade = Math.Clamp((11.4f - t) / 3.2f, 0, 1);
        float strength = ramp * fade;
        if (strength <= .01f) return;
        float glow = Math.Clamp(1 - t / 4.2f, 0, 1);

        HeavySmokeColumn(Screen(target) - new Vector2(0, 8 * Zoom), t * .26f, 54 * Zoom, strength, glow);
        for (int i = 0; i < 6; i++)
        {
            float angle = i * Mathf.Tau / 6f + .28f + Hash(i, 71) * .32f;
            var pos = GroundOffset(target, BasinHeavySupport.InnerRadius * (.22f + Hash(i, 73) * .36f), angle);
            HeavySmokeColumn(pos, t * .28f + i * .17f, (24 + Hash(i, 79) * 14) * Zoom, strength * .85f, glow * .7f);
        }
    }

    private void HeavySmokeColumn(Vector2 anchor, float time, float size, float strength, float underglow)
    {
        for (int i = 0; i < 5; i++)
        {
            float phase = (time + i * .20f) % 1f;
            float driftX = (phase * phase * .55f + .11f * MathF.Sin(i * 9.3f + phase * 6f)) * size;
            var p = anchor + new Vector2(driftX, -phase * size * 2.55f);
            float radius = size * (.22f + phase * .48f);
            float opacity = MathF.Sin(phase * MathF.PI) * .34f * strength;
            DrawSoftGlow(p, radius * 1.12f, new Color("#262420", opacity), 3);
            DrawSoftGlow(p - new Vector2(radius * .18f, radius * .24f), radius * .82f,
                new Color("#686154", opacity * .46f), 2);
            if (underglow > .02f && phase < .45f)
            {
                float hot = (1 - phase / .45f) * underglow;
                DrawSoftGlow(p + new Vector2(0, radius * .24f), radius * .68f,
                    new Color("#e87528", opacity * hot * .92f), 2);
            }
        }
    }

    private void DrawHeavyMushroomColumn(Vector2 at, float t)
    {
        // Massive central ground-zero core fireballs (biased past tiny frame 0 for instant punch).
        if (t < 1.90f)
        {
            float p = t / 1.90f;
            float alpha = Math.Clamp(1.50f - p * 1.45f, 0, 1);
            DrawBlastCloud(at + new Vector2(-24, -4) * Zoom, 260 * Zoom, .10f + Math.Clamp((t - .02f) / 1.85f, 0, 1) * .90f, alpha * .92f, true);
            DrawBlastCloud(at + new Vector2(26, 2) * Zoom, 245 * Zoom, .10f + Math.Clamp((t - .04f) / 1.85f, 0, 1) * .90f, alpha * .90f, false);
            DrawBlastCloud(at + new Vector2(0, 6) * Zoom, 335 * Zoom, .11f + p * .89f, alpha, false);
        }

        // Rising fiery stem column.
        if (t > .05f && t < 4.10f)
        {
            float life = (t - .05f) / 4.05f;
            float alpha = Math.Clamp(life / .08f, 0, 1) * Math.Clamp((1 - life) / .38f, 0, 1);
            for (int s = 0; s < 3; s++)
            {
                float lift = (38 + s * 34 + life * (84 + s * 22)) * Zoom;
                float size = (140 + s * 18 + life * 54) * Zoom;
                float prog = Math.Clamp(.14f + life * .84f - s * .03f, 0, .99f);
                var pos = at + new Vector2(MathF.Sin(s * 2.1f + life * 2f) * 9 * Zoom, -lift);
                DrawBlastCloud(pos, size, prog, alpha * .86f, (s & 1) == 1, anchorY: .60f);
            }
        }

        // Towering billowing mushroom canopy.
        if (t > .10f && t < 5.00f)
        {
            float life = (t - .10f) / 4.90f;
            float rise = 1 - MathF.Pow(1 - Math.Clamp(life * 1.15f, 0, 1), 1.85f);
            float alpha = Math.Clamp(life / .10f, 0, 1) * Math.Clamp((1 - life) / .34f, 0, 1);
            float capY = -(76 + rise * 132) * Zoom;

            // Soft feathered warm fiery underside illumination beneath the rising cap.
            if (t < 1.95f)
            {
                float under = (1 - t / 1.95f) * Math.Clamp((t - .10f) / .22f, 0, 1);
                DrawSetTransform(at + new Vector2(0, capY + 26 * Zoom), 0, new Vector2(1.45f, .62f));
                DrawSoftGlow(Vector2.Zero, (92 + rise * 54) * Zoom, new Color("#ff9634", .34f * under), 6);
                DrawSoftGlow(Vector2.Zero, (52 + rise * 28) * Zoom, new Color("#ffe39a", .38f * under), 5);
                DrawSetTransform(Vector2.Zero);
            }

            float spread = (42 + rise * 68) * Zoom;
            float prog = Math.Clamp(.15f + life * .84f, 0, .99f);
            DrawBlastCloud(at + new Vector2(-spread * 1.05f, capY + 14 * Zoom), (188 + rise * 72) * Zoom, Math.Min(.99f, prog + .03f), alpha * .84f, true, anchorY: .56f);
            DrawBlastCloud(at + new Vector2(spread * 1.05f, capY + 12 * Zoom), (188 + rise * 72) * Zoom, Math.Min(.99f, prog + .02f), alpha * .84f, false, anchorY: .56f);
            DrawBlastCloud(at + new Vector2(-spread * .46f, capY - 12 * Zoom), (218 + rise * 78) * Zoom, prog, alpha * .90f, false, anchorY: .56f);
            DrawBlastCloud(at + new Vector2(spread * .46f, capY - 14 * Zoom), (218 + rise * 78) * Zoom, prog, alpha * .90f, true, anchorY: .56f);
            DrawBlastCloud(at + new Vector2(0, capY - 26 * Zoom), (248 + rise * 88) * Zoom, Math.Max(0, prog - .03f), alpha * .95f, false, anchorY: .56f);
        }
    }

    private void DrawHeavyCoreFlash(Vector2 at, float t)
    {
        if (t > .54f) return;
        float p = t / .54f;
        float glow = MathF.Pow(1 - p, 1.55f);
        float expand = 1 - MathF.Pow(1 - p, 2.3f);
        var center = at - new Vector2(0, (14 + 26 * expand) * Zoom);

        // Smooth multi-step volumetric glow (completely seamless, no hard circle edges).
        DrawSoftGlow(center, (78 + 160 * expand) * Zoom, new Color("#ff7c24", glow * .46f), 9);
        DrawSoftGlow(center, (48 + 94 * expand) * Zoom, new Color("#ffd479", glow * .62f), 8);

        if (t < .26f)
        {
            float hot = MathF.Pow(1 - t / .26f, 1.35f);
            float coreR = (38 + 58 * (t / .26f)) * Zoom;
            DrawSoftGlow(center, coreR, new Color("#fffdf2", hot * .92f), 7);

            // Soft feathered thermal detonation flare.
            float hLen = (110 + 135 * (t / .26f)) * Zoom;
            float vLen = (52 + 62 * (t / .26f)) * Zoom;
            for (int f = 0; f < 3; f++)
            {
                float scale = 1f - f * .26f;
                float thick = (11 * hot + 2.2f) * Zoom * scale;
                var flareColor = new Color("#fff4cf", hot * (.26f + f * .14f));
                DrawColoredPolygon(new[]
                {
                    center + new Vector2(-hLen * scale, 0), center + new Vector2(0, -thick),
                    center + new Vector2(hLen * scale, 0), center + new Vector2(0, thick)
                }, flareColor);
                DrawColoredPolygon(new[]
                {
                    center + new Vector2(0, -vLen * scale), center + new Vector2(thick * .70f, 0),
                    center + new Vector2(0, vLen * .62f * scale), center + new Vector2(-thick * .70f, 0)
                }, new Color("#ffdfa0", hot * (.18f + f * .10f)));
            }
        }
    }

    private void DrawHeavyEjecta(Point target, float t)
    {
        if (t < .07f || t > 2.55f) return;

        // 32 sharp ballistic ember streaks bursting outward from the fireball perimeter.
        for (int i = 0; i < 32; i++)
        {
            float duration = .82f + Hash(i, 103) * 1.15f;
            float delay = .07f + Hash(i, 107) * .16f;
            float age = t - delay;
            if (age <= 0 || age >= duration) continue;
            float u = age / duration;
            float angle = i * 2.399963f + Hash(i, 109) * .35f;
            float startDist = BasinHeavySupport.InnerRadius * (.18f + Hash(i, 111) * .20f);
            float maxDist = BasinHeavySupport.OuterRadius * (.46f + Hash(i, 113) * .76f);
            float apex = (68 + Hash(i, 127) * 135) * Zoom;
            float curDist = startDist + (maxDist - startDist) * MathF.Pow(u, .84f);
            float prevU = Math.Max(0, u - .052f);
            float prevDist = startDist + (maxDist - startDist) * MathF.Pow(prevU, .84f);

            var cur = GroundOffset(target, curDist, angle) - new Vector2(0, 4 * u * (1 - u) * apex);
            var prev = GroundOffset(target, prevDist, angle) - new Vector2(0, 4 * prevU * (1 - prevU) * apex);
            float alpha = Math.Clamp(u / .10f, 0, 1) * Math.Clamp((1 - u) * 1.35f, 0, 1);

            DrawLine(prev, cur, new Color("#a83e18", alpha * .46f), MathF.Max(1.0f, 1.9f * Zoom), true);
            DrawLine(prev.Lerp(cur, .46f), cur, new Color("#ff9c38", alpha * .86f), MathF.Max(.9f, 1.25f * Zoom), true);
            DrawCircle(cur, MathF.Max(.9f, 1.15f * Zoom), new Color("#fff5d1", alpha * .92f));
        }

        // 22 dark charred steel & masonry debris chunks spinning outward after the core flash.
        for (int i = 0; i < 22; i++)
        {
            float duration = 1.05f + Hash(i, 131) * 1.20f;
            float delay = .10f + Hash(i, 137) * .18f;
            float age = t - delay;
            if (age <= 0 || age >= duration) continue;
            float u = age / duration;
            float angle = i * 2.399963f + 1.15f;
            float startDist = BasinHeavySupport.InnerRadius * (.22f + Hash(i, 143) * .18f);
            float maxDist = BasinHeavySupport.OuterRadius * (.38f + Hash(i, 139) * .72f);
            float apex = (60 + Hash(i, 149) * 128) * Zoom;
            var pos = GroundOffset(target, startDist + (maxDist - startDist) * u, angle) - new Vector2(0, 4 * u * (1 - u) * apex);
            float alpha = Math.Clamp(u / .12f, 0, 1) * Math.Clamp((1 - u) * 1.45f, 0, 1);

            int sheet = i % 8;
            int spin = ((int)(age * (18 + (i % 5) * 4)) + i * 3) % 16;
            var src = new Rect2((spin % 4) * 64, (spin / 4) * 64, 64, 64);
            float edge = (7.5f + (i % 4) * 2.6f) * Zoom;
            DrawTextureRectRegion(art.Cell("debris-base-v11", sheet),
                new Rect2(pos - Vector2.One * (edge * .5f), Vector2.One * edge),
                src, new Color("#5c544b", alpha));
        }
    }

    private void DrawHeavyScreenFlash(BasinHeavySupport support, float t)
    {
        if (t > .68f) return;
        float proximity = HeavyImpactProximity(support);
        if (proximity <= .01f) return;
        if (t < .34f)
        {
            float flash = MathF.Exp(-t * 10.5f) * .42f * proximity;
            DrawRect(Area, new Color("#fff5dc", flash));
        }
        float warm = MathF.Pow(Math.Max(0, 1 - t / .68f), 2.1f) * .11f * proximity;
        if (warm > .003f) DrawRect(Area, new Color("#ffaa44", warm));
    }

    private void DrawBlastCloud(Vector2 anchor, float size, float progress, float alpha, bool flipX,
        Color? tint = null, float anchorY = .80f, float scaleY = 1f)
    {
        if (alpha <= .005f || progress < 0 || progress >= 1) return;
        int frame = Math.Clamp((int)(progress * 96), 0, 95);
        var color = tint is Color c ? new Color(c.R, c.G, c.B, c.A * alpha) : new Color(Colors.White, alpha);
        var box = new Rect2(new Vector2(-size * .5f, -size * anchorY), Vector2.One * size);
        DrawSetTransform(anchor, 0, new Vector2(flipX ? -1 : 1, scaleY));
        DrawTextureRect(art.Cell("blast-cloud-v11", frame), box, false, color);
        DrawSetTransform(Vector2.Zero);
    }

    private static float Hash(int index, int salt)
    {
        float value = MathF.Sin(index * 12.9898f + salt * 78.233f) * 43758.5453f;
        return value - MathF.Floor(value);
    }
}
