using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Greyhaven;

public sealed partial class RiverbendMap
{
    // Ground survey in ridge coordinates. The two traverses share only their
    // junction at the south saddle. The second pass turns inside the west spur.
    private static readonly PointF[] PassBends = [
        new(0,64), new(-13,63), new(-22,56), new(-41,58), new(-53,50),
        new(-54,43), new(-45,34), new(-51,25), new(-65,17), new(-69,6),
        new(-60,-12), new(-66,-35), new(-59,-54), new(-57,-77), new(-38,-87),
        new(-22,-84), new(-5,-97), new(9,-99), new(21,-88), new(38,-80),
        new(58,-66), new(53,-47), new(67,-21), new(64,-8), new(53,5),
        new(57,14), new(67,20), new(64,32), new(52,44), new(38,46),
        new(27,41), new(17,51), new(3,49),

        new(-13,39), new(-32,43), new(-37,35), new(-29,24), new(-34,16),
        new(-47,11), new(-49,0), new(-40,-13), new(-44,-23), new(-30,-33),
        new(-23,-48), new(-9,-48), new(2,-54), new(17,-46), new(35,-39),
        new(39,-29), new(32,-15), new(43,-3), new(40,9), new(29,14),
        new(34,26), new(25,35), new(11,32), new(4,37), new(0,35), new(0,31)
    ];
    private static readonly PointF[] Toe = [
        new(-8,65), new(-35,67), new(-57,61), new(-65,48), new(-60,35),
        new(-73,19), new(-73,-11), new(-75,-44), new(-69,-60), new(-65,-89),
        new(-41,-103), new(-27,-105), new(-7,-117), new(17,-118), new(28,-104),
        new(51,-96), new(69,-70), new(65,-44), new(76,-23), new(73,-6),
        new(67,4), new(74,24), new(65,48), new(58,54), new(32,54), new(15,62)
    ];
    // A single traverse. Keep the approach and fork in the same ground
    // coordinates as the convoy, with a long, level shelf at each end.
    private static PointF[] SinglePass(bool outerBend) => [
        new(0,64), new(-17,63), new(-32,56), new(-48,56), new(-56,46),
        new(-52,33), new(-63,20), new(-67,3), new(-56,-17), new(-59,-35),
        new(-48,-54),
        // The inner shoulder crosses the north emplacement's range. Leave the
        // outside files room to pass. The outer bend belongs to older saves.
        new(-27,outerBend ? -60 : -56), new(-8,outerBend ? -75 : -54.5f), new(12,outerBend ? -72 : -67),
        new(29,-55),
        new(46,-50), new(51,-33), new(43,-18), new(53,-2), new(50,13),
        new(39,19), new(35,31), new(21,38), new(8,37), new(0,31)
    ];
    private Grade TracePass()
    {
        // Round the survey bends in ground space, leaving straight cuts in the rock.
        var bends = WidePass ? SinglePass(Layout == HighlandLayout.OuterBend) : PassBends;
        var points = new List<PointF> { Ridge(0,64) };
        for (int i = 1; i < bends.Length-1; ++i)
        {
            PointF bend = bends[i];
            PointF Offset(PointF p)
            {
                float f = Math.Min(.46f, (WidePass ? 10.5f : 8.2f)/Campaign.Dist(p,bend));
                return new(bend.X+(p.X-bend.X)*f,bend.Y+(p.Y-bend.Y)*f);
            }
            var a = Offset(bends[i-1]);
            var b = Offset(bends[i+1]);
            for (int j=0; j<=24; ++j)
            {
                float t = j/24f, s = 1-t;
                points.Add(Ridge(s*s*a.X+2*s*t*bend.X+t*t*b.X, s*s*a.Y+2*s*t*bend.Y+t*t*b.Y));
            }
        }
        points.Add(Ridge(0,31));
        return new Grade(points);
    }

    private static bool InsideToe(float u,float v)
    {
        bool inside = false;
        var a = Toe[^1];
        foreach (var b in Toe)
        {
            if ((a.Y>v)!=(b.Y>v) && u < (b.X-a.X)*(v-a.Y)/(b.Y-a.Y)+a.X) inside = !inside;
            a=b;
        }
        return inside;
    }
    internal float PassWidth(float d)
    {
        float bay = Math.Max(0, 1-Math.Abs(d-103)/9);
        bay = Math.Max(bay,Math.Max(0,1-Math.Abs(d-HillRoad.Length*.56f)/13));
        if (WidePass) return 4.3f + .34f*MathF.Sin(.073f*d)+.24f*MathF.Cos(.16f*d)+bay;
        return 3.06f + .21f*MathF.Sin(.12f*d) + .16f*MathF.Sin(.31f*d+1) + bay*.9f;
    }
    internal float PassLevel(float d)
    {
        if (WidePass)
        {
            // Leave the entire upper junction level. A discontinuity between
            // the final ramp tile and a flat fork can block a swept tank body.
            float t = Math.Clamp((d-9)/(HillRoad.Length-32),0,1);
            return SummitLevel*(t-.035f*MathF.Sin(MathF.Tau*t));
        }
        float f = Math.Clamp(d/HillRoad.Length,0,1);
        return SummitLevel * (f + .016f*MathF.Sin(4*MathF.PI*f));
    }

    // Rasterize the very same centreline that the convoys follow. The lateral
    // distance stays perpendicular to the road even on the tight reverse bends.
    private void StampGrade(float[] distance, float[] station)
    {
        Array.Fill(distance, float.MaxValue);
        float run = 0;
        var points = HillRoad.Points;
        int reach = WidePass ? 14 : 6;
        for (int k = 1; k < points.Length; ++k)
        {
            float x0 = points[k-1].X/Campaign.Tile, y0 = points[k-1].Y/Campaign.Tile;
            float x1 = points[k].X/Campaign.Tile, y1 = points[k].Y/Campaign.Tile;
            float dx = x1-x0, dy = y1-y0, len = MathF.Sqrt(dx*dx+dy*dy);
            if (len < .0001f) continue;
            int left = (int)Math.Min(x0,x1)-reach, right=(int)Math.Max(x0,x1)+reach;
            int top = (int)Math.Min(y0,y1)-reach, bottom=(int)Math.Max(y0,y1)+reach;
            for (int y=top; y<=bottom; ++y)
            for (int x=left; x<=right; ++x)
            {
                float a=x+.5f-x0, b=y+.5f-y0;
                float t=Math.Clamp((a*dx+b*dy)/(len*len),0,1);
                float r=MathF.Sqrt((a-t*dx)*(a-t*dx)+(b-t*dy)*(b-t*dy));
                int index=y*HighlandSize+x;
                if (distance[index] <= r) continue;
                distance[index]=r;
                station[index]=run+t*len;
            }
            run += len;
        }
    }

    private void CarveMountain()
    {
        var road = new float[Cells.Length];
        var station = new float[Cells.Length];
        StampGrade(road,station);
        var rock = new List<int>();
        var relief = new float[Cells.Length];
        for (int i=0; i<Cells.Length; ++i)
        {
            var p = new PointF((i%HighlandSize+.5f)*Campaign.Tile,(i/HighlandSize+.5f)*Campaign.Tile);
            var uv = RidgeUV(p);
            float u=uv.X, v=uv.Y;
            if (Math.Abs(u)>78 || v < -123 || v>69) continue;
            float r=MathF.Sqrt(u*u+v*v);
            float rough=RidgeNoise(u*.078f,v*.078f)+.56f*RidgeNoise(u*.19f+4,v*.19f);
            var c=Cells[i];
            if (c.Railroad || c.Ground is Surface.Water or Surface.Sand) continue;
            bool atFork=v>2 && v<=(WidePass?39:36) && Math.Abs(u)<(WidePass?16:13);
            float gateWidth=WidePass?4.35f:2.35f;
            bool gate = atFork && (RoadDistance(p,WestGate.Points)<gateWidth*Campaign.Tile ||
                RoadDistance(p,EastGate.Points)<gateWidth*Campaign.Tile || RoadDistance(p,apronRoad)<1.95f*Campaign.Tile);
            bool summit = (Math.Abs(u)<6 && v>16 && v<30) || r < 22.8f + 2.1f*rough + 1.45f*MathF.Sin(u*.25f+v*.13f);
            float pad = Math.Min(Campaign.Dist(p,Emplacement(0)),Math.Min(Campaign.Dist(p,Emplacement(1)),
                Campaign.Dist(p,Emplacement(2)))) / Campaign.Tile;
            float width=PassWidth(station[i]);
            bool ramp = road[i] <= width;
            // The metalled surface is only the centre of the pass. Broken
            // shoulders roll out into navigable soil and turf on both sides.
            float verge=WidePass ? 8.35f + Math.Max(0,rough*2.4f+.8f*MathF.Sin(station[i]*.1f)) : width;
            bool shoulder=!ramp && road[i]<=verge;
            if(WidePass && Math.Abs(u)<14 && v>=24 && v<=35 && !gate) summit=true;
            if(WidePass && shoulder && c.Ground==Surface.Road && v>60) continue;
            if (!ramp && !shoulder && !gate && !(WidePass && summit) && (c.Ground==Surface.Road || !InsideToe(u+rough*1.6f,v+rough*2.1f))) continue;
            c.Tree=false;
            c.Cliff=false;
            if ((ramp || shoulder) && !gate)
            {
                c.Ground=ramp ? Surface.Ramp : rough>.18f ? Surface.Meadow : Surface.Soil;
                c.Height=PassLevel(station[i]);
                if(shoulder)
                {
                    float blend=Math.Clamp((road[i]-width)/5,0,1);
                    float tilt=(u*.036f+v*.019f)*.7f;
                    c.Height=Math.Clamp(c.Height+.24f*blend*MathF.Sin(tilt),0,SummitLevel);
                }
            }
            else if (gate || summit || pad<4.9f || (u < -14 && u > -21 && Math.Abs(v) < 10))
            {
                c.Height=SummitLevel;
                c.Ground=gate ? Surface.Road : pad<4.15f || r<14+rough*2.4f ? Surface.Square :
                    pad<4.85f ? Surface.Rock : rough<.05f ? Surface.Meadow : Surface.Soil;
            }
            else
            {
                c.Cliff=true;
                c.Ground=Surface.Rock;
                c.Height=SummitLevel*Math.Clamp((74-r)/52,0,1);
                rock.Add(i);
                relief[i]=rough;
            }
        }

        // Hold the roadway, summit and valley fixed. Relax the free vertices
        // across the actual intervening ridges, including the two southern seams.
        const int w=HighlandSize;
        for (int pass=0;pass<92;pass++)
        {
            foreach (int i in rock)
            {
                float avg=(Cells[i-1].Height+Cells[i+1].Height+Cells[i-w].Height+Cells[i+w].Height)*.25f;
                Cells[i].Height+=1.63f*(avg-Cells[i].Height);
            }
        }
        foreach (int i in rock)
        {
            var c=Cells[i];
            var uv=RidgeUV(new PointF((i%w+.5f)*Campaign.Tile,(i/w+.5f)*Campaign.Tile));
            float u=uv.X, v=uv.Y;
            float bank=Math.Clamp((road[i]-3.25f)*.42f,0,1);
            float grain=RidgeNoise(u*.36f+4,v*.3f-7);
            float fold=RidgeNoise(u*.22f+.026f*v,v*.081f);
            float crag=relief[i]*1.55f+fold*.94f+grain*.39f;
            float amount=bank*(v<0 ? .32f : 1f);
            if (v>-8 && c.Height>18)
            {
                // A lip of harder rock just below the crest, eroded in the gullies.
                float lip=Math.Clamp((c.Height-19)*.25f,0,1)*Math.Clamp((v+8)*.09f,0,1);
                crag-=lip*(1.9f+.62f*fold+.45f*grain);
            }
            if (v>0 && c.Height > 1)
            {
                // Exposed shelves on the southern escarpment, softened at the cuts.
                float layer=c.Height*.29f+.14f*fold+.13f*grain+.023f*u;
                float step=layer-MathF.Floor(layer);
                crag+=1.65f*(step*step*(3-2*step)-step)+.62f*RidgeNoise(.49f*u+.04f*v,.12f*v);
            }
            float h=Math.Clamp(c.Height+amount*crag*.56f,0,SummitLevel);
            // Shallow stepped shelves between grades, keeping the road margins smooth.
            float ledge=MathF.Round(h/1.45f)*1.45f;
            c.Height=h+(ledge-h)*bank*(v>0?.86f:.46f);
        }
        if(Offensive)
        {
            // Smooth small terrace lips on walkable banks, retaining the hard
            // faces between turns. Never move the grade, yard or summit tiles.
            var next = new float[Cells.Length];
            for(int pass=0;pass<4;pass++)
            {
                foreach(int i in rock)
                {
                    float h=Cells[i].Height;
                    float mean=(Cells[i-w].Height+Cells[i+w].Height+Cells[i-1].Height+Cells[i+1].Height)*.25f;
                    next[i]=h+Math.Clamp(mean-h,-.24f,.24f)*.8f;
                }
                foreach(int i in rock)Cells[i].Height=next[i];
            }
        }
        // Classify ledges only after all the neighbouring elevations are final.
        foreach (int i in rock)
        {
            var c=Cells[i];
            var uv=RidgeUV(new PointF((i%w+.5f)*Campaign.Tile,(i/w+.5f)*Campaign.Tile));
            if(Offensive)
            {
                float dx=(Cells[i+1].Height-Cells[i-1].Height)*.5f;
                float dy=(Cells[i+w].Height-Cells[i-w].Height)*.5f;
                c.Cliff=dx*dx+dy*dy>.38f*.38f;
                c.Ground=c.Cliff ? Surface.Rock : relief[i]>.08f ? Surface.Meadow : Surface.Soil;
                c.Tree=!c.Cliff && c.Height<2 && road[i]>12 && c.Variation%19==1;
                continue;
            }
            float grain=RidgeNoise(uv.X*.36f+4,uv.Y*.3f-7);
            float rise=Math.Abs(Cells[i-1].Height-Cells[i+1].Height)+Math.Abs(Cells[i-w].Height-Cells[i+w].Height);
            bool ledge=rise<1.53f && (relief[i]+.43f*grain>-.15f || c.Height<3);
            if (ledge) c.Ground=Surface.Meadow;
            if(WidePass && rise<.46f)
            {
                c.Cliff=false;
                c.Ground=relief[i]>.08f ? Surface.Meadow : Surface.Soil;
            }
            c.Tree=ledge && road[i] > (WidePass?10.5f:4.9f) && c.Variation%9<2;
        }
    }
}
