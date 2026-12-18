using Godot;
using Greyhaven;
using System;
using System.Linq;
using Point = System.Drawing.PointF;

public partial class BattlefieldView
{
    private Point HighlandGroundAt(Vector2 pixel, Point flat)
    {
        if (World.River.MountainPass)
        {
            // Trace from the front of the mountain towards its far slope.
            // Prefer a road to a vertical rock face at the same screen pixel.
            float top=World.River.SummitLevel+1;
            Point At(float h) => FlatGround(pixel + Vector2.Down * (15*Zoom*h));
            Point? face=null;
            for (float hi=top; hi>0; hi-=1)
            {
                float lo=hi-1;
                if (terrain.HeightAt(At(lo)) < lo) continue;
                float upper=hi;
                for (int i=0;i<10;i++)
                {
                    float h=(lo+upper)*.5f;
                    if (terrain.HeightAt(At(h)) >= h) lo=h; else upper=h;
                }
                var hit=At(lo);
                if (World.River.At((int)MathF.Floor(hit.X/Campaign.Tile),(int)MathF.Floor(hit.Y/Campaign.Tile))?.Cliff != true)
                    return hit;
                face ??= hit;
                while (hi>1 && terrain.HeightAt(At(hi-1)) >= hi-1) hi--;
            }
            return face ?? flat;
        }
        // Several heights project to the same flat pixel. Iterate the inverse
        // projection and keep the nearest road surface at the edge of a bank.
        var best = flat;
        float error = float.MaxValue;
        var p = flat;
        for (int i = 0; i < 9; ++i)
        {
            float y = terrain.HeightAt(p) * 15 * Zoom;
            var next = FlatGround(pixel + Vector2.Down * y);
            float d = Math.Abs(Screen(next).Y-pixel.Y);
            if (d < error) { error = d; best = next; }
            if (d < .35f) break;
            p = next;
        }
        return best;
    }

    private float GrandScale => 8 * Campaign.Tile * Axis * Zoom / 224;
    private Rect2 GrandBox(Vector2 at) => new(at - new Vector2(288,396) * GrandScale, Vector2.One * (576 * GrandScale));
    private static Rect2 GrandFrame(Piece p)
    {
        int i = (int)MathF.Round(p.TurretTurn * 2) % 32;
        return new(i % 8 * 384, i / 8 * 384, 384, 384);
    }
    private bool PickGrand(Piece p, Vector2 cursor, Vector2 at)
    {
        var box = GrandBox(at);
        if (!box.HasPoint(cursor)) return false;
        var cell = GrandFrame(p);
        var ratio = box.Size / cell.Size;
        var texture = art.Static("highland-0.png");
        return art.Opaque(texture, new Rect2(box.Position-cell.Position*ratio, texture.GetSize()*ratio), cursor);
    }
    private void DrawGrand(Piece p, Vector2 at)
    {
        if (HighlandScene is { Opening: true } intro)
        {
            int site = Array.IndexOf(World.Highland.Guns, p);
            if (site < 0) return;
            var sheet=art.Static($"highland-build-{site}.png");
            bool rig=intro.Elapsed>=HighlandSequence.NightAt;
            float lift=intro.LiftHeight(site);
            DrawTextureRectRegion(sheet,GrandBox(at),new Rect2(rig && lift<=0 ? 768 : 0,0,384,384));
            if(rig && lift>0)
                DrawTextureRectRegion(sheet,GrandBox(at+UpHoist(lift)),new Rect2(384,0,384,384));
            return;
        }
        if (!p.Alive)
        {
            DrawTextureRectRegion(art.Static("highland-wreck.png"), GrandBox(at), GrandFrame(p), new Color(.72f,.69f,.66f));
            return;
        }
        float age = (World.VisualTime-p.FiredAt) / MatchTempo.DefaultRate;
        float retract = age < .145f ? Mathf.Ease(age/.145f,.32f) : 1-Mathf.SmoothStep(.245f,1.245f,age);
        int phase = Math.Clamp((int)MathF.Round(retract*5),0,5);
        float light = .77f + .23f * p.Hp/p.T.Hp;
        DrawTextureRectRegion(art.Static($"highland-{phase}.png"), GrandBox(at), GrandFrame(p), new Color(light,light,light));
        if (age >= 2.17f) return;
        float yaw = MathF.Round(p.TurretTurn*2) * MathF.PI / 16;
        float dx = MathF.Sin(yaw), dy = MathF.Cos(yaw);
        float s = Campaign.Tile * Axis * Zoom;
        var direction = new Vector2(dx-dy, (dx+dy)*.5f-.34f);
        var tip = at + new Vector2(5.39f*(dx-dy),2.695f*(dx+dy)-4.3f) * s;
        int i = age < .24f ? (int)(age*30) : 7+(int)((age-.24f)/.115f);
        if (i < 24) GrandFx(tip, direction.Angle(), i, s/22);
        if (age < 2.04f) GrandFx(at, 0, 24+(int)(age/.085f), s/22);
    }
    private void GrandFx(Vector2 at, float angle, int frame, float scale)
    {
        DrawSetTransform(at, angle, Vector2.One*scale);
        DrawTextureRectRegion(art.Static("highland-fx.png"), new Rect2(-128,-128,256,256),
            new Rect2(frame%8*256,frame/8*256,256,256));
        DrawSetTransform(Vector2.Zero);
    }
    private void DrawGrandImpact(Shot shot, float age)
    {
        if (!FullSceneVisibility && !World.Explored(0,shot.B)) return;
        var b = Screen(shot.B);
        if (age < .12f)
        {
            var a = Screen(shot.A) + Vector2.Up*82*Zoom;
            float t = age/.12f;
            Vector2 Arc(float f) => a.Lerp(b,f) + Vector2.Up * (4*f*(1-f)*96*Zoom);
            DrawLine(Arc(Math.Max(0,t-.14f)),Arc(t),new Color("#ffdc89"),2.5f*Zoom,true);
        }
        else
        {
            float t = (age-.12f)/1.03f;
            if (t < .32f) DrawCircle(b, (11+38*t)*Zoom, new Color(1,.81f,.43f,.91f*(1-t/.32f)));
            GrandFx(b, 0, 24+Math.Clamp((int)(t*24),0,23), .78f*Zoom);
        }
    }

    private void DrawBeacon(Vector2 at)
    {
        float s = Zoom;
        var h = World.Highland;
        var basePoint = at + new Vector2(4,-61)*s;
        var steel = new Color("#263844");
        var lit = new Color("#e2d5b4");
        for (int sign = -1; sign <= 1; sign += 2)
        {
            Vector2 Leg(int i) => basePoint + new Vector2(sign*(9-i*1.08f), -i*12)*s;
            DrawLine(Leg(0), Leg(7), steel, 2.8f*s, true);
            DrawLine(Leg(0)+Vector2.Left*s, Leg(7)+Vector2.Left*s, lit, .75f*s, true);
            for (int i = 0; i < 7; ++i)
            {
                var opp = Leg(i+1);
                opp.X = 2*basePoint.X - opp.X;
                DrawLine(Leg(i),opp,steel,1.4f*s,true);
            }
        }
        var tip = basePoint + Vector2.Up*86*s;
        var arm = new Vector2(15,2);
        if (h.Seconds >= 330) arm = new Vector2(16*MathF.Cos(World.VisualTime),6*MathF.Sin(World.VisualTime));
        DrawLine(tip-arm*s, tip+arm*s, steel, 4*s,true);
        DrawLine(tip-arm*s-Vector2.Down*s,tip+arm*s-Vector2.Down*s,lit,1.1f*s,true);
        var lamp = h.Stage == 0 ? new Color("#ff8f49") : new Color("#68f2ce");
        DrawCircle(tip, 5*s, new Color(lamp,.35f));
        DrawCircle(tip, 2.4f*s, lamp);
        if (h.Stage == 0) return;
        for (int j = 0; j < 2; ++j)
        {
            float t = (World.VisualTime*.3f+j*.5f)%1;
            var tint = new Color(lamp, (.8f-.8f*t));
            foreach (float angle in new[] { 0f, MathF.PI })
                DrawArc(tip, (9+26*t)*s, angle-.66f, angle+.66f, 16,tint,1.5f*s,true);
        }
    }
}
