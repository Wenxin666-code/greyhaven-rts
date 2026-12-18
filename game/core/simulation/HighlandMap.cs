using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Greyhaven;

// U,V are orthonormal ground axes before the camera's vertical foreshortening.
public sealed partial class RiverbendMap
{
    // Checkpoints store both world coordinates and distance along a specific road.
    internal enum HighlandLayout { None, Spiral, DoublePass, OuterBend, NorthBend, Offensive }
    internal readonly HighlandLayout Layout;
    internal bool IsHighland => Layout != HighlandLayout.None;
    internal bool LegacyHighland => Layout == HighlandLayout.Spiral;
    internal bool Offensive => Layout == HighlandLayout.Offensive;
    // Keep the original coordinate system and off-map freight scenery for
    // the cut from Shimen. Orders, camera and both maps share this crop.
    internal int PlayInset => Offensive ? 60 : 0;
    internal bool WidePass => Offensive || Layout is HighlandLayout.OuterBend or HighlandLayout.NorthBend;
    internal bool MountainPass => IsHighland && !LegacyHighland;
    internal static RiverbendMap OriginalHill() => new(false,false,null,hill:HighlandLayout.Spiral);
    internal static RiverbendMap DoublePass() => new(false,false,null,hill:HighlandLayout.DoublePass);
    internal static RiverbendMap OuterBend() => new(false,false,null,hill:HighlandLayout.OuterBend);
    internal static RiverbendMap NorthBend() => new(false,false,null,hill:HighlandLayout.NorthBend);
    internal static RiverbendMap Highland() => new(false,false,null,hill:HighlandLayout.Offensive);
    internal const int HighlandSize=236;
    internal float SummitLevel => LegacyHighland ? 7.8f : 28f;
    private const float RootHalf=.7071067812f, Mid=HighlandSize*.5f;
    internal static PointF Ridge(float u,float v) => new((Mid+(v+u)*RootHalf)*Campaign.Tile,(Mid+(v-u)*RootHalf)*Campaign.Tile);
    internal static PointF RidgeUV(PointF p) => new((p.X-p.Y)*RootHalf/Campaign.Tile,((p.X+p.Y)/Campaign.Tile-2*Mid)*RootHalf);
    internal static PointF Camp(int side) => side switch {
        1=>new(34,96),2=>new(62,88),3=>new(4,103),4=>new(-59,88),5=>new(-29,97),_=>new(-8,-7)};
    // Keep the eastern yard off the raised approach shared with Shimen.
    internal PointF FieldCamp(int side) => Offensive && side==2 ? new(55,96) : Camp(side);
    private Point[] HighlandStarts()=>Enumerable.Range(0,6).Select(i=>{
        var q=FieldCamp(i);var p=Ridge(q.X,q.Y);return new Point((int)(p.X/Campaign.Tile),(int)(p.Y/Campaign.Tile));
    }).ToArray();
    internal static PointF Emplacement(int i){
        float a=(250+i*120)*MathF.PI/180;
        return Ridge(20*MathF.Cos(a),20*MathF.Sin(a));
    }

    internal sealed class Grade
    {
        internal readonly PointF[] Points;
        private readonly float[] distance;
        internal float Length=>distance[^1];
        internal Grade(IEnumerable<PointF> points){
            Points=points.ToArray();distance=new float[Points.Length];
            for(int i=1;i<Points.Length;i++)distance[i]=distance[i-1]+Campaign.Dist(Points[i-1],Points[i])/Campaign.Tile;
        }
        internal PointF Sample(float at,float lane=0){
            int i=Array.BinarySearch(distance,at);
            i=Math.Clamp(i<0?~i:i,1,Points.Length-1);
            float span=Math.Max(.001f,distance[i]-distance[i-1]);
            PointF a=Points[i-1],b=Points[i];
            float dx=(b.X-a.X)/span,dy=(b.Y-a.Y)/span;
            return new(a.X+dx*(at-distance[i-1])-lane*dy,a.Y+dy*(at-distance[i-1])+lane*dx);
        }
    }
    internal Grade HillRoad, HillApproach, WestGate, EastGate;
    // The renderer and the weapon trace use the same triangles. The pass is
    // immutable after generation, so share its vertex heights across all shots.
    private float[] passCorners;
    private void CachePassCorners()
    {
        var corners=new float[(WidthCells+1)*(HeightCells+1)];
        for(int y=0;y<=HeightCells;y++)
        for(int x=0;x<=WidthCells;x++)
        {
            int u=Math.Min(x,WidthCells-1),v=Math.Min(y,HeightCells-1);
            corners[y*(WidthCells+1)+x]=CornerHeight(u,v,At(u,v),x-u,y-v);
        }
        passCorners=corners;
    }

    internal float CornerHeight(int x, int y, Cell cell, int dx, int dy)
    {
        if (!UsesSmoothPassSurface(x, y) || cell.Cliff && !IsHighland) return cell.Height;
        int x0 = x + dx, y0 = y + dy;
        if(passCorners!=null && (uint)x0<=WidthCells && (uint)y0<=HeightCells)
            return passCorners[y0*(WidthCells+1)+x0];
        float total = 0, rock = 0;
        int count = 0, cliffs = 0;
        for (int cy = y0 - 1; cy <= y0; cy++)
            for (int cx = x0 - 1; cx <= x0; cx++)
            {
                var neighbor = At(cx, cy);
                if (neighbor == null) continue;
                if (neighbor.Cliff)
                {
                    rock += neighbor.Height;
                    cliffs++;
                    continue;
                }
                total += neighbor.Height;
                count++;
            }
        return count > 0 ? total / count : IsHighland && cliffs > 0 ? rock / cliffs : cell.Height;
    }

    internal float SurfaceHeight(PointF world)
    {
        float gx = world.X / Campaign.Tile, gy = world.Y / Campaign.Tile;
        int x = (int)MathF.Floor(gx), y = (int)MathF.Floor(gy);
        var cell = At(x, y);
        if (cell == null) return 0;
        if (!UsesSmoothPassSurface(x, y) || cell.Cliff && !IsHighland) return cell.Height;
        float fx = gx - x, fy = gy - y;
        float a = CornerHeight(x, y, cell, 0, 0), c = CornerHeight(x, y, cell, 1, 1);
        return fx >= fy
            ? a * (1 - fx) + CornerHeight(x, y, cell, 1, 0) * (fx - fy) + c * fy
            : a * (1 - fy) + CornerHeight(x, y, cell, 0, 1) * (fy - fx) + c * fx;
    }

    internal PointF[] RidgeRail;
    internal PointF RidgeSeam;
    private PointF[] apronRoad;
    // Version-one saves store distances along the old spiral and orders in its world coordinates.
    private static float Radius(float t){
        float a=t*MathF.Tau;
        return 64-16.5f*t+1.34f*MathF.Sin(3*a)+.92f*MathF.Sin(5*a)-.66f*MathF.Sin(2*a);
    }
    private static PointF Winding(float t){
        float a=t*MathF.Tau,r=Radius(t);
        return Ridge(-r*MathF.Sin(a),r*MathF.Cos(a));
    }
    private void GenerateHighland(){
        // Translate the actual departure bends. Railway rendering consumes cells,
        // the same camera and vehicles consume world coordinates.
        // Freight splines are continuous grid coordinates. Only the camera
        // anchor is a tile centre, so do not add half a tile to the tracks.
        static PointF FromYard(float x,float y)=>new((x+16)*Campaign.Tile,(y+140)*Campaign.Tile);
        RidgeSeam=FromYard(249.5f,-20.5f);
        // RoundBends takes grid cells, while the motion splines use world points.
        IEnumerable<PointF> Bends(params PointF[] path) =>
            RoundBends(path.Select(p => new PointF(p.X/Campaign.Tile,p.Y/Campaign.Tile)).ToArray())
                .Select(p => new PointF(p.X*Campaign.Tile,p.Y*Campaign.Tile));
        var entry=DispatchRoad.Prepend(new PointF(317.4f,-6.4f)).Select(p=>FromYard(p.X,p.Y)).ToList();
        // Extend the tangent far enough for the lead truck at the cut from Shimen.
        var last=entry[^1];
        var previous=entry[^2];
        float scale=12*Campaign.Tile/Campaign.Dist(previous,last);
        var turn=new PointF(last.X+(last.X-previous.X)*scale,last.Y+(last.Y-previous.Y)*scale);
        entry.AddRange(Bends([last,turn,Ridge(44,64),Ridge(19,64),Ridge(0,64)]).Skip(1));
        HillApproach=new Grade(entry);
        RidgeRail=MainTrack.TakeWhile(p=>p.X<248).Prepend(new(132,-114)).Append(new(248,4)).Append(new(281,31))
            .Select(p=>FromYard(p.X,p.Y)).Select(p=>new PointF(p.X/Campaign.Tile,p.Y/Campaign.Tile)).ToArray();
        if (MountainPass)
        {
            // The valley line leaves the map at both ends. Preserve Shimen's
            // crossing, then follow the eastern foot of the mountain.
            var alignment=Bends([Ridge(125,-181), Ridge(111,-144), Ridge(91,-119),
                Ridge(84,-84), Ridge(95,-55), Ridge(94,-20), Ridge(82,6),
                Ridge(81,31), Ridge(86,60), FromYard(217,-29)]);
            var exit=Bends([FromYard(248,4), Ridge(93,136), Ridge(113,156), Ridge(118,178)]);
            RidgeRail=alignment.Concat(MainTrack.Where(p=>p.X>217 && p.X<248).Select(p=>FromYard(p.X,p.Y)))
                .Concat(exit).Select(p=>new PointF(p.X/Campaign.Tile,p.Y/Campaign.Tile)).ToArray();
        }
        HillRoad=LegacyHighland ? new Grade(Enumerable.Range(0,1441).Select(i=>Winding(i/720f))) : TracePass();
        WestGate=new Grade(Bends([Ridge(0,31),Ridge(-4,29),Ridge(-7,24),Ridge(-6,16),Ridge(-4,6)]));
        EastGate=new Grade(Bends([Ridge(0,31),Ridge(4,29),Ridge(8,23),Ridge(9,15),Ridge(6,6)]));
        if(WidePass)
        {
            WestGate=new Grade(Bends([Ridge(0,31),Ridge(-6,28),Ridge(-8,23),Ridge(-9,16),Ridge(-6,6)]));
            EastGate=new Grade(Bends([Ridge(0,31),Ridge(5,28),Ridge(9,23),Ridge(9,16),Ridge(6,6)]));
        }
        apronRoad=[Ridge(WidePass ? -8 : -7,17),Ridge(9,17)];
        for(int y=0;y<HighlandSize;y++)for(int x=0;x<HighlandSize;x++)
            Cells[y*HighlandSize+x]=HighlandGround(x,y);
        if (MountainPass) CarveMountain();
        coastReady=true;
        if (LegacyHighland)
        {
            foreach(var uv in new PointF[]{new(-19,-8),new(-18,-8),new(-19,-7),new(-18,-7),new(-19,-6)})
                AddVein(uv.X,uv.Y);
        }
        else
        {
            for(int side=1;side<=5;side++)
            {
                var camp=FieldCamp(side);
                // A separate outcrop behind each refinery, clear of the assembly road.
                for(int i=-3;i<=3;i++)for(int j=-2;j<=2;j++)
                    if(i*i+2*j*j<=10+(Hash(i+side,j)%4)) AddVein(camp.X+i, camp.Y+11+j);
            }
        }
        CachePassCorners();
        void AddVein(float u,float v)
        {
            var q=Ridge(u,v);
            var tile=new Point((int)MathF.Floor(q.X/Campaign.Tile),(int)MathF.Floor(q.Y/Campaign.Tile));
            if(Ore.Contains(tile))return;
            Ore.Add(tile);
            At(tile.X,tile.Y).Tree=false;
        }
    }
    // Blended noise patches avoid stamping a repeating diamond over the forest.
    internal static float RidgeNoise(float x,float y){
        int i=(int)MathF.Floor(x),j=(int)MathF.Floor(y);
        float u=x-i,v=y-j;
        u=u*u*(3-2*u);v=v*v*(3-2*v);
        float n(int a,int b)=>Hash(a,b)/1073741824f-1;
        return (n(i,j)*(1-u)+n(i+1,j)*u)*(1-v)+(n(i,j+1)*(1-u)+n(i+1,j+1)*u)*v;
    }
    private Cell HighlandGround(int x,int y){
        var p=new PointF((x+.5f)*Campaign.Tile,(y+.5f)*Campaign.Tile);
        var uv=RidgeUV(p);float u=uv.X,v=uv.Y,r=MathF.Sqrt(u*u+v*v);
        int n=Hash(x,y);
        var c=new Cell{Variation=n,Ground=Surface.Meadow};
        if(MountainPass && r<59) return c;
        float a=0,outer=0,t=0,delta=0;
        bool valley=true;
        if(LegacyHighland){
            a=MathF.Atan2(-u,v)/MathF.Tau;if(a<0)a++;
            outer=Radius(a);
            float inner=outer-16.5f;
            t=Math.Abs(r-outer)<Math.Abs(r-inner)?a:1+a;
            delta=r-Radius(t);
            valley=r>outer+4.3f+8*a;
        }
        float brush=RidgeNoise(u*.063f+12,v*.065f+27);
        float jagged=brush+.71f*RidgeNoise(u*.18f,v*.18f)+.32f*RidgeNoise(u*.43f,v*.43f);
        if(LegacyHighland && r<25.6f+jagged*.57f){
            c.Height=SummitLevel;
            c.Ground=r<8||r<15+jagged*3?Surface.Square:
                r>17 && jagged<.18f ? Surface.Meadow:Surface.Soil;
            for(int i=0;i<3;i++){
                float d=Campaign.Dist(p,Emplacement(i))/Campaign.Tile;
                if(d<4.2f)c.Ground=Surface.Square;
                else if(d<5.2f)c.Ground=Surface.Rock;
            }
        }else if(LegacyHighland && !valley){
            float pad=.5f+.5f*MathF.Cos(10*MathF.Tau*t);
            float width=3.15f+1.18f*MathF.Pow(pad,10);
            if(Math.Abs(delta)<=width){
                c.Ground=Surface.Ramp;c.Height=SummitLevel*t*.5f;
            }else{
                float pitch=(64+Radius(a)-(64-16.5f*a)-r)/16.5f;
                float slope=pitch*SummitLevel*.5f+jagged*.32f;
                if(r>outer+3.2f)
                    slope*=Math.Clamp((outer+4.3f+8*a-r)/(1.1f+8*a),0,1);
                c.Height=Math.Clamp(slope,0,SummitLevel);
                c.Cliff=true;
                c.Ground=jagged>.19f?Surface.Meadow:Surface.Rock;
                c.Tree=jagged>.29f&&n%5==1;
            }
        }else{
            // No river between the pass and the valley. A distant inlet
            // follows the western map edge, well away from the ascent.
            float stream=LegacyHighland ? u+79+4*MathF.Sin(v*.069f)+2*MathF.Sin(v*.17f) : 1000;
            float shore=LegacyHighland ? -101+jagged*3 :
                -151+19*MathF.Sin(v*.027f+.4f)+12*MathF.Cos(v*.043f)+7*brush+1.6f*jagged;
            if(Math.Abs(stream)<2.85f||u<shore)c.Ground=Surface.Water;
            else if(Math.Abs(stream)<5.5f||!LegacyHighland&&u<shore+2.1f)c.Ground=Surface.Sand;
            else if(v>62+jagged*4&&v<123+jagged*4&&Math.Abs(u)<73+brush*5){
                c.Ground= jagged>-.38f?Surface.Meadow:Surface.Soil;
                if(Math.Abs(u)+Math.Abs(v-78)*1.18f<15)c.Ground=Surface.Square;
                for(int side=1;side<=5;side++){
                    var camp=FieldCamp(side);
                    float du=u-camp.X,dv=v-camp.Y;
                    // Foundations and yards run along the two isometric cell axes.
                    if(Math.Abs(du+dv)<12 && Math.Abs(du-dv)<12)c.Ground=Surface.Square;
                    if(Math.Abs(du)<6 && dv>7 && dv<15)c.Ground=Surface.Soil;
                    if(RoadDistance(uv,[camp,new(camp.X+1,camp.Y-6),new(camp.X*.66f,76),new(camp.X*.18f,77)])<1.65f)c.Ground=Surface.Road;
                }
            }else{
                c.Tree=n%9<3&&jagged>-.13f;
                c.Ground=jagged<-.67f?Surface.Soil:Surface.Meadow;
                if(r>78&&v<45&&jagged>.64f){c.Ground=Surface.Rock;c.Height=1.74f*(jagged-.63f);c.Cliff=true;}
            }
        }
        void Road(float h,Surface ground){
            c.Height=h;c.Ground=ground;c.Cliff=false;c.Tree=false;
        }
        if(v>55 && u>=-3)
        {
            // (x-16, y-140) are the original yard cells, including the crossing.
            // Extend the incoming road to the map edge instead of ending it in grass.
            float fromRoad=RoadDistance(p,HillApproach.Points)/Campaign.Tile;
            var yard=new PointF(x-16+.5f,y-140+.5f);
            bool continuation=yard.X>=317.4f && Math.Abs(yard.Y+6.4f)<1.9f;
            if(MountainPass && yard.X>205 && yard.X<288 && fromRoad<7)
            {
                var shared=FreightGround(x-16,y-140);
                if(shared.Ground is not Surface.Water and not Surface.Sand)c=shared;
            }
            float blend=Math.Clamp((yard.X-196)/13,0,1);
            if(continuation || fromRoad<2.68f-.90f*blend)
            {
                float grade=MountainPass ? 1.1f*(Smooth((282-yard.X)/10)+Smooth((269-yard.X)/11))*blend : 0;
                Road(grade,grade is >.04f and <2.16f ? Surface.Ramp : Surface.Road);
            }
            if(v>=63 && v<=79 && Math.Abs(u)<4.4f)Road(0,Surface.Road);
        }
        if(v>3&&v<35&&Math.Abs(u)<13&&(RoadDistance(p,WestGate.Points)<2.28f*Campaign.Tile||
           RoadDistance(p,EastGate.Points)<2.28f*Campaign.Tile||RoadDistance(p,apronRoad)<1.95f*Campaign.Tile))
            Road(SummitLevel,Surface.Road);
        if(u>74&&RoadDistance(new PointF(x+.5f,y+.5f),RidgeRail)<1.52f){
            if(c.Ground is not (Surface.Road or Surface.Ramp))Road(Math.Max(0,c.Height),Surface.Square);
            c.Railroad=true;
        }
        return c;
    }
    internal bool SummitBuildable(RectangleF lot){
        for(float x=lot.Left;x<lot.Right;x+=Campaign.Tile)for(float y=lot.Top;y<lot.Bottom;y+=Campaign.Tile){
            var c=At((int)(x/Campaign.Tile),(int)(y/Campaign.Tile));
            if(c==null||c.Height<SummitLevel-.01f||c.Ground is Surface.Ramp or Surface.Road)return false;
        }
        return true;
    }
}
