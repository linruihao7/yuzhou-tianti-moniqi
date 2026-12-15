using Cosmos.Core;
using Godot;
using System;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using EP=EmberKit.Part;
using EV=EmberKit.View;

public partial class Main
{
    private async Task EmberViews(string folder,bool ruin=false)
    {
        var k=_emberKit!;_hideHud=true;
        var hash=_world.Digest();var captures=new List<string>{"类型,索引,状态"};
        foreach(EP part in Enum.GetValues<EP>())
        {
            if(part==EP.None||ruin!=(part==EP.Ruin))continue;
            if(!k.Has(part)){captures.Add($"{part},0,缺席");continue;}
            EmberLook(EV.Close,part,0,false);k.Turntable=true;
            for(int i=0;i<13;i++)
            {
                _emberLens=_emberLens with{Spin=i<8?new(i*Mathf.Tau/8,0):new(.17f,i==8?1.52f:i==9?-1.52f:.17f)};
                k.Diagnostics(Math.Max(i-9,0));await DockFrame();await DockFrame();
                await Capture(Path.Combine(folder,$"结构-{part}-{i:00}.png"));
            }
            k.Diagnostics(0);captures.Add($"{part},0,八方两极深度线框灰模");
            if(part is EP.Collector or EP.Ark or EP.Dock)
                for(int j=0;j<6;j++)
                {
                    k.StylePreview=j;await DockFrame();await DockFrame();
                    await Capture(Path.Combine(folder,$"风格-{part}-{j}.png"));
                }
            k.Turntable=false;k.StylePreview=-1;
        }
        if(ruin)
        {
            EmberLook(EV.Close,EP.Ruin,0,false);_hideHud=false;await DockFrame();
            Check(hash==_world.Digest(),"ruin review changed state");return;
        }
        Check(File.Exists(Path.Combine(folder,"结构-Ruin-12.png")),"ruin diagnostics");
        captures.Add("Ruin,0,停运期间八方两极深度线框灰模");
        File.WriteAllLines(Path.Combine(folder,"实体巡查.csv"),captures);
        EmberLook(EV.Close,EP.Dock);await DockFrame();
        GD.Print("EMBER_GEOMETRY "+k.Challenge());
        _hideHud=false;Check(hash==_world.Digest(),"inspection changed state");
    }
    private async Task EmberObserver(string folder,World reference)
    {
        var direct=Timeline.Copy(reference);
        SetChapterWorld(reference,new("重光复测",2,reference.Settings),null,null);
        _body=2;_surface=false;SyncVista();OpenEmber();
        var hashes=new List<string>{"立项年,模拟秒,视角,在线,功率,旅客,显示摘要,独立摘要"};
        for(int i=1;i<=100;i++)
        {
            var t=Beacon.Start+i*World.YearSeconds;direct.RunTo(t);_world.RunTo(t);
            _hideHud=i%3==0;
            EmberLook((EV)(i%5),(i%5) switch{2=>EP.Home,3=>EP.Dock,4=>EP.Mine,_=>EP.Star},0,false);
            _emberFollow=i%7==0;
            await DockFrame();
            string x=_world.Digest(),y=direct.Digest();
            Check(x==y,"ember observation "+i);
            hashes.Add($"{i},{t},{_emberLens.Eye},{Beacon.Online},{Beacon.Output},{Beacon.Travellers},{x},{y}");
        }
        File.WriteAllLines(Path.Combine(folder,"百次切镜.csv"),hashes);
        GD.Print("EMBER_CENTURY_OK cameras=100 digest="+direct.Digest());
        _hideHud=false;_emberFollow=false;LeaveEmber(false);
        var w=new World(20261212,CivSettings.Partnership.Extend(17)){Paused=true};
        SetChapterWorld(w,new("同机位",2,w.Settings),null,null);
        _body=2;_surface=false;SyncVista();FocusPlanet(2,false);
        _zoomSky=_targetSky=0;_chartTilt=_chartAim=Vector2.Zero;_hideHud=true;
        foreach(var name in new[]{"发射前","常驻站","轨道工业","戴森群"})
        {
            bool Ready()=>name switch{"发射前"=>true,"常驻站"=>w.Outpost?.OpenedAt>0,"轨道工业"=>w.Forge?.Finished==true,_=>w.Ember!=null};
            for(int i=0;i<260&&!Ready();i++)w.FinishYear();
            Check(Ready(),"era "+name);
            if(w.Ember is {} q&&name=="戴森群")
            {
                w.SetEmber(EmberControl.Policy,1);w.RunTo(q.Start+18*World.YearSeconds);
                Check(q.Online>=q.Slots,"mature history");
            }
            await DockFrame();await DockFrame();await Capture(Path.Combine(folder,"同机位-"+name+".png"));
            GD.Print($"EMBER_ERA {name} t={w.Seconds} tilt={_chartTilt} zoom={_zoomSky} collectors={w.Ember?.Online??0}");
        }
        _hideHud=false;
    }
    private async Task EmberFilm(string folder)
    {
        string frames=Path.Combine(folder,"film");Directory.CreateDirectory(frames);
        _emberPark=Park();_emberTracks=PrepareEmber();_pointer=new(-1,-1);
        SwitchEmber(3,true);
        (int Sec,double From,double To,EV Eye,EP Focus,int Page,float Left,float Right,float Tilt)[] cuts=[
            (0,0,0,EV.System,EP.Star,0,-.18f,.09f,.09f),
            (3,.04,.05,EV.System,EP.Star,4,.1f,.34f,.09f),
            (6,.103,.142,EV.Close,EP.Builder,-1,-.52f,.6f,.19f),
            (10,.32,.35,EV.Close,EP.Collector,1,-.31f,.27f,.12f),
            (14,1,6,EV.System,EP.Star,-1,-.7f,.1f,.67f),
            (18,7.75,12,EV.System,EP.Star,-1,.1f,.55f,.67f),
            (21,14,14.02,EV.Orbit,EP.Collector,-1,-.2f,.54f,.13f),
            (25,15,22,EV.Galaxy,EP.Star,2,-.15f,.25f,.11f),
            (29,22,29,EV.Close,EP.Ark,-1,-.6f,.25f,.2f),
            (35,30,42,EV.Close,EP.Ark,2,.26f,.86f,.21f),
            (39,53,67,EV.Ground,EP.Colony,5,-.38f,.48f,.17f),
            (43,99,102,EV.Close,EP.Dock,6,-.1f,.24f,.21f),
            (47,115,115.003,EV.Close,EP.Ruin,-1,-.6f,.37f,.19f),
            (51,124.43,124.61,EV.Close,EP.Ruin,3,.38f,.73f,.19f),
            (55,124.82,124.824,EV.Close,EP.Dock,-1,.73f,1.56f,.19f)];
        for(int f=0;f<1440;f++)
        {
            int index=Array.FindLastIndex(cuts,c=>f>=c.Sec*24);
            var c=cuts[index];int end=index==cuts.Length-1?60:cuts[index+1].Sec;
            float t=(f-c.Sec*24)/(float)((end-c.Sec)*24-1),u=t*t*(3-2*t);
            EmberYear(c.From+u*(c.To-c.From));
            _hideHud=c.Page<0;EmberLook(c.Eye,c.Focus,0,false);
            _emberPage=(EmberPage)Math.Max(0,c.Page);
            _emberLens=_emberLens with{Spin=new(Mathf.Lerp(c.Left,c.Right,u),c.Tilt)};
            _emberDetail=c.Sec==35;
            if(f==c.Sec*24)await DockFrame();
            await DockFrame();
            Check(_emberKit!.Has(c.Focus),"ember film target "+f);
            using var picture=GetViewport().GetTexture().GetImage();
            Check(picture.SaveJpg(Path.Combine(frames,$"ember-{f:0000}.jpg"),.97f)==Error.Ok,"ember film");
        }
        Check(Beacon.Dock.Relit>0,"film ending");GD.Print("EMBER_FILM_OK frames=1440");
    }
}
