using Godot;
using Greyhaven;
using System;
using Point = System.Drawing.PointF;

internal sealed partial class TerrainMesh
{
    // The wide view includes thousands of trees. Batch the same three
    // diamond-shaped tiers used in DrawScenery, ordered by ground depth.
    private void BakePassTrees()
    {
        var area = map.TerrainBounds;
        var batch = new TerrainBatch(Vector2.Zero);
        var period = Vector2.One;
        for (int row = area.Left + area.Top; row < area.Bottom + area.Right; row++)
        {
            for (int x = Math.Max(area.Left, row-area.Bottom+1); x <= Math.Min(area.Right-1,row-area.Top); x++)
            {
                int y = row-x;
                var cell = map.At(x,y);
                if (cell?.Tree != true) continue;
                var p = new Point((x+.5f)*Campaign.Tile, (y+.5f)*Campaign.Tile);
                var foot = Project(p.X,p.Y,HeightAt(p));
                float h = 17+cell.Variation%12, w = 8+cell.Variation%4;
                batch.Quad(foot-Vector2.Right*w,foot-Vector2.Down*h*.12f,foot+Vector2.Right*w,
                    foot+Vector2.Down*h*.12f,new Color("#15221c65"),period);
                var a = foot-Vector2.Right;
                var b = foot+Vector2.Right;
                batch.Quad(a,b,b-Vector2.Down*h*.48f,a-Vector2.Down*h*.48f,new Color("#675940"),period);
                for (int j=0;j<3;j++)
                {
                    var tip = foot-Vector2.Down*h*(1-.23f*j);
                    var side = new Vector2(w*(j+2)*.24f,h*.43f);
                    batch.Quad(tip,tip+side,tip+Vector2.Down*h*.53f,tip+new Vector2(-side.X,side.Y),
                        j==0 ? new Color("#6f8457") : new Color("#405a41"),period);
                }
            }
            if (row%16 != 0 && row != area.Bottom+area.Right-1 || !batch.HasVertices) continue;
            var mesh = batch.Build();
            var bounds = mesh.GetAabb();
            chunks.Add((new Rect2(bounds.Position.X,bounds.Position.Y,bounds.Size.X,bounds.Size.Y),-1,mesh));
            batch = new TerrainBatch(Vector2.Zero);
        }
    }
}
