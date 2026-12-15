using Godot;
using Cosmos.Core;
using System;

public partial class VistaSpace
{
    // The landing areas and the orbital material use the very same normals.
    // Pick a dry sample near each map position once, independent of population,
    // camera angle, section of the story and time of the photo.
    private readonly Vector3[,,] _harbours=new Vector3[3,4,12];
    private readonly Vector4[][] _night=new Vector4[4][];
    private static float ReliefSample(byte[] bytes,Vector3 p)
    {
        int x=Mathf.FloorToInt(p.X),y=Mathf.FloorToInt(p.Y),z=Mathf.FloorToInt(p.Z);
        var u=p-new Vector3(x,y,z);
        var t=u*u*(Vector3.One*3-u*2);
        float Read(int i,int j,int k)=>bytes[4*(((j+17*k)&255)*256+((i+37*k)&255))]*(1/255f);
        float Layer(int k)=>Mathf.Lerp(Mathf.Lerp(Read(x,y,k),Read(x+1,y,k),t.X),
            Mathf.Lerp(Read(x,y+1,k),Read(x+1,y+1,k),t.X),t.Y);
        return Mathf.Lerp(Layer(z),Layer(z+1),t.Z);
    }
    private static float LandRating(byte[] bytes,Vector3 n,int id)
    {
        // Match the four largest spatial frequencies in OrbitSurface.
        var a=South(n)+new Vector3(7.36f,13.27f,2.12f)*id;
        float Noise(Vector3 p)=>ReliefSample(bytes,p);
        var warp=new Vector3(Noise(a*3.1f),Noise(a*3.15f+Vector3.One*7.3f),
            Noise(a*3.04f-Vector3.One*8.4f))-Vector3.One*.48f;
        float Field(Vector3 p)
        {
            float sum=.032f,amp=.52f;
            for(int i=0;i<4;i++)
            {
                sum+=amp*Noise(p);
                p=new Vector3(.8f*p.X+.6f*p.Z,.36f*p.X+.8f*p.Y-.48f*p.Z,
                    -.48f*p.X+.6f*p.Y+.64f*p.Z)*2.06f+new Vector3(12.73f,36.81f,3.19f);
                amp*=.501f;
            }
            return sum;
        }
        return Field(a*2.37f+warp*.78f)+.1775f*(Field(a*14.1f+warp*1.64f)-.49f);
    }
    private void FindHarbours(byte[] bytes)
    {
        for(int i=1;i<=3;i++)_night[i]=new Vector4[12];
        for(int sector=0;sector<3;sector++)
        for(int planet=1;planet<=3;planet++)
        {
            var normal=planet==2?BayNormal:new Vector3(-.39f,planet==1?.17f:.47f,.79f).Normalized();
            var centre=new Basis(Vector3.Up,sector*1.89f+Mathf.Atan2(normal.X,normal.Z))*
                new Basis(Vector3.Right,-Mathf.Asin(normal.Y));
            for(int r=0;r<12;r++)
            {
                var offset=VistaLand.Site(r)-VistaLand.Site(0);
                var anchor=centre*new Basis(Vector3.Up,offset.X*.00086f)*new Basis(Vector3.Right,offset.Y*.00079f);
                var facing=anchor.Z;
                if(planet!=1 && !(sector==0 && planet==2 && r==0))
                {
                    float rating=-999;
                    for(int k=0;k<55;k++)
                    {
                        float radius=.029f*Mathf.Sqrt(k);
                        var shift=Vector2.FromAngle(2.399963f*k)*radius;
                        var sample=anchor*new Vector3(shift.X,shift.Y,1).Normalized();
                        float dry=LandRating(bytes,sample,planet);
                        float score=-Math.Abs(dry-(planet==2?.598f:.551f))-radius*.27f;
                        for(int l=0;l<r;l++)if(_harbours[sector,planet,l].Dot(sample)>.987f)score-=.22f;
                        if(score<=rating)continue;
                        facing=sample;rating=score;
                        if(k==0 && score>-.026f)break;
                    }
                }
                _harbours[sector,planet,r]=facing;
            }
        }
    }

    private void SettledLights(World world,int planet)
    {
        if(planet==4)return;
        var surface=_coats[planet][0];
        var data=_night[planet];
        Span<int> occupants=stackalloc int[12];
        occupants.Clear();
        if(world.HasPassage)
            foreach(var s in world.Settlements)
                if(s.PlanetId==planet && s.Population>0)occupants[s.RegionId]+=s.Population;
        bool dirty=false;
        int length=0;
        for(int r=0;r<12;r++)
        {
            if(occupants[r]==0)continue;
            var p=South(_harbours[world.SystemNumber,planet,r]);
            var light=new Vector4(p.X,p.Y,p.Z,MathF.Sqrt(occupants[r]/1000f));
            dirty|=data[length]!=light;
            data[length++]=light;
        }
        surface.SetShaderParameter("city_count",world.HasPassage?length:-1);
        if(dirty)surface.SetShaderParameter("city_sites",data);
    }

    internal bool HarbourPixel(PortAddress a,out Vector2 pixel)
    {
        pixel=default;
        if(_view?.SystemNumber!=a.System || a.Planet is <1 or >3 || a.Region is <0 or >=12 ||
           !_globes[a.Planet].Visible || _radii[a.Planet]<60)return false;
        int id=a.Planet;
        var n=_cameraFrame.Transposed()*(_localFrames[id]*_harbours[a.System,id,a.Region]);
        if(-_centers[id].Dot(n)<=_worldRadii[id]*1.012f)return false;
        pixel=ToScreen(_centers[id]+n*_worldRadii[id]);
        return new Rect2(Vector2.Zero,Size).HasPoint(pixel) && Pick(pixel)==id;
    }
}
