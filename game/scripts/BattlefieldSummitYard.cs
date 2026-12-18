using Godot;
using Greyhaven;
using System;
using System.Linq;
using static Greyhaven.RiverbendMap;
using static HighlandSequence;

public partial class BattlefieldView
{
    private float YardCell => Campaign.Tile*Axis*MathF.Sqrt(2)*Zoom;
    private Vector2 UpHoist(float h) => Vector2.Up*(h*.8660254f*YardCell);
    private void YardProp(int cell,Vector2 anchor)
    {
        DrawTextureRectRegion(art.Static("highland-yard.png"),GrandBox(anchor),
            new Rect2(cell%3*384,cell/3*384,384,384));
    }
    private void DrawStore(int i,Vector2 anchor) =>
        YardProp(LoadType(i)-2+3*(i%2),anchor);

    // All shots, including Shimen, read the same truck rig. 384px crop,
    // V09 224px ground span, 45° azimuth. Body, load, hoist and cast shadow
    // are one depth-tested pass. Do not draw a second generic unit shadow.
    private bool DrawDispatchTruck(Piece p, Vector2 at)
    {
        var arrival=HighlandScene is { Opening:true } && World.HighlandMission ? HighlandScene : null;
        int id=arrival?.FreightIndex(p) ?? dispatchShot?.FreightIndex(p) ?? -1;
        if(id<0) return false;
        int kind=LoadType(id);
        float phase=arrival==null ? -1 : (arrival.Elapsed-LiftTime(id))/LiftDuration;
        float scale=GrandScale*320/384;
        if(phase>=0 && phase<1)
        {
            int frame=Math.Clamp((int)MathF.Round(79*phase),0,79);
            var cell=new Vector2(256,208);
            var origin=new Vector2(128+44*Lane(id),148);
            DrawTextureRectRegion(art.Static($"highland-lift-{kind}-{id%2}.png"),
                new Rect2(at-origin*scale,cell*scale),
                new Rect2(new Vector2(frame%10,frame/10)*cell,cell));
        }
        else
        {
            int heading=((int)MathF.Round(p.Turn*2)+12)&31;
            var cell=new Vector2(192,176);
            DrawTextureRectRegion(art.Static($"highland-road-{(phase>=1?0:kind)}.png"),
                new Rect2(at-new Vector2(96,117)*scale,cell*scale),
                new Rect2(new Vector2(heading%8,heading/8)*cell,cell));
        }
        return true;
    }

    private void DrawWorkSiteGround(HighlandSequence scene)
    {
        float t=scene.Elapsed;
        if(t>=DockAt && t<NightAt)
        {
            // Continue at the exact final position of the animated skid.
            // Its shadow now belongs to the ground, even when the cab moves.
            const float cs=.92387953f,sn=.38268343f;
            for(int i=0;i<8;i++)
            {
                if(t<LiftTime(i)+LiftDuration) continue;
                var bed=new Vector2(-Lane(i)*(2.38f*cs+.434f*sn),(.434f*cs-2.38f*sn)*.5f);
                DrawStore(i,Screen(ParkPoint(i))+bed*YardCell);
            }
            return;
        }
        if(t<NightAt || t>=DawnAt)return;
        for(int i=0;i<3;i++)
            YardProp(6,Screen(Emplacement(i))+Vector2.Right*(2.6f*YardCell));
    }
    private void CrewAt(Piece engineer, Vector2 pos,int direction,float? walk=null,int faction=0)
    {
        ContactShadow(pos,11*Zoom,6*Zoom);
        DrawInfantry(engineer,pos,direction,BattleArt.Faction(faction),walk);
    }
    private void CheckManifest(HighlandSequence scene,Piece engineer,int side)
    {
        // Walk alongside the truck column, staying clear of the landing area.
        int sign=Lane(side);
        float walk=Mathf.SmoothStep(15+side*.4f,26.8f,scene.Elapsed);
        float meet=Mathf.SmoothStep(27.6f+side*.3f,32,scene.Elapsed);
        var posCrew=Screen(Ridge(sign*Mathf.Lerp(1.51f,.47f,meet),Mathf.Lerp(15+6.7f*walk,16.5f,meet)));
        float? gait=walk>0 && walk<1 ? walk*6.7f*Campaign.Tile : meet>0 && meet<1 ? meet*6.7f*Campaign.Tile : null;
        CrewAt(engineer,posCrew,meet>0 && meet<1 ? 4 : sign<0 ? 2 : 6,gait,side==0 ? 3 : 0);
        // A single manifest travels between the receiving and railway crews.
        if(side==1 && scene.Elapsed>=32 && scene.Elapsed<ReverseAt)
        {
            float pass=Mathf.SmoothStep(34.9f,36.2f,scene.Elapsed);
            var hand=Screen(Ridge(Mathf.Lerp(-.27f,.27f,pass),16.5f))+UpHoist(.55f);
            var slip=new Rect2(hand-new Vector2(2,2.5f)*Zoom,new Vector2(4,5)*Zoom);
            DrawRect(slip.Grow(.8f*Zoom),new Color("#554739"));
            DrawRect(slip,new Color("#ddd4aa"));
            DrawLine(hand-Vector2.Right*Zoom,hand+Vector2.Right*Zoom,new Color("#6d7063"),Zoom);
        }
    }
    private void DrawAssembly(HighlandSequence scene,Piece engineer,int site)
    {
        float t=scene.Elapsed;
        var pad=Screen(Emplacement(site));
        Vector2 Local(float x,float z) => pad+new Vector2(x,z*.5f)*YardCell;
        float progress=scene.AssemblyProgress(site);
        float lift=scene.LiftHeight(site);
        float release=Mathf.SmoothStep(.85f,1,progress);
        var hook=pad+UpHoist(Mathf.Lerp(3.69f+lift,6.02f,release));
        var head=pad+UpHoist(6.37f);
        for(int j=-1;j<=1;j+=2)
        {
            var leg=Vector2.Right*(.092f*j*YardCell);
            DrawLine(head+leg,hook+leg,new Color("#242729"),2*Zoom);
            if(release<1)
            {
                var lug=Local(j*1.09f,.44f)+UpHoist(2.25f+lift);
                var end=hook.Lerp(lug,1-Mathf.SmoothStep(0,.73f,release));
                DrawLine(hook+leg,end,new Color("#2a302f"),3*Zoom,true);
                DrawLine(hook+leg,end,new Color("#c8af77"),1.4f*Zoom,true);
                DrawCircle(end,1.6f*Zoom,new Color("#515950"));
            }
        }
        YardProp(8,hook);
        // The same cargo types and quantities as the load at the siding.
        for(int j=0;j<2;j++)
        {
            var pallet=Local(3.15f+j*1.5f,3.36f-.54f*j);
            DrawStore(2*(2-site)+j,pallet);
        }
        var lights=Local(-2.84f,2.45f);
        YardProp(7,lights);
        for(int j=-1;j<=1;j+=2)
        {
            var lamp=lights+UpHoist(2)+Vector2.Right*(.256f*j*YardCell);
            DrawCircle(lamp,10*Zoom,new Color("#ffcb6326"));
            DrawCircle(lamp,3.4f*Zoom,new Color("#ffefbf"));
        }
        var crew=Local(1.87f,2.34f);
        CrewAt(engineer,crew,4);
        CrewAt(engineer,Local(-1.69f,2.47f),2);
        float tick=(t-NightAt)*4.7f+site;
        if(progress<.85f || tick%2.35f>1.53f)return;
        var joint=Local(1.48f,1.74f)+UpHoist(.74f);
        float flare=.55f+.42f*MathF.Cos(tick*27);
        for(int j=1;j<5;++j)DrawCircle(joint,(3+j*5)*Zoom,new Color("#95dcff",flare*.17f/j));
        for(int j=0;j<14;j++)
        {
            float f=(tick+j*.27f)%1;
            var spark=new Vector2(33*MathF.Sin(j*13)*f,f*(38*f-19))*Zoom;
            DrawLine(joint+spark*.83f,joint+spark,new Color("#ffd289",1-f),1.32f*Zoom,true);
        }
        DrawCircle(joint,2.9f*Zoom,Colors.White);
    }
    private void DrawSummitDelivery(HighlandSequence scene)
    {
        float t=scene.Elapsed;
        if(t<DockAt || t>=DawnAt)return;
        var engineer=World.Live(0).First(p=>p.T.Key=="engineer");
        if(t<NightAt)
        {
            for(int side=0;side<2;side++)CheckManifest(scene,engineer,side);
            DrawRect(Area,new Color("#18213a",.34f*Mathf.SmoothStep(24,NightAt,t)));
            return;
        }
        DrawRect(Area,new Color("#071735",.44f-.18f*Mathf.SmoothStep(48,DawnAt,t)));
        for(int i=0;i<3;i++)DrawAssembly(scene,engineer,i);
        var tower=Screen(World.Highland.Tower.P);
        for(int i=6;i<8;i++)DrawStore(i,tower+new Vector2((i-6)*1.5f+2.6f,1)*YardCell);
    }
}
