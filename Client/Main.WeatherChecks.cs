using Cosmos.Core;
using Godot;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

public partial class Main
{
    private async Task CheckWeather(string folder,bool film)
    {
        _archivePath=Path.Combine(_archivePath,"weather",Guid.NewGuid().ToString("N"));_store=null;
        var size=GetWindow().Size;
        string original=_world.Digest();
        async Task Frame()
        {
            RefreshScene();
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        }
        async Task Hit(string id)
        {
            await Frame();
            Check(_zones.Any(z=>z.Id==id),"not found "+id+" at "+_lens);
            var center=Spot(id);
            Check(VistaHit(center)==id,"covered "+id+" at "+center);
            Click(center);_pointer=new(-1,-1);
        }
        async Task Snap(string name)
        {
            await Frame();await Frame();
            await Capture(Path.Combine(folder,name+".png"));
        }
        async Task Inspect(string caption,float rise)
        {
            if(size.X!=1280)return;
            var spin=_weatherSpin;
            bool hud=_hideHud;
            _hideHud=true;
            for(int i=0;i<10;i++)
            {
                _weatherSpin=i<8?new(i*Mathf.Pi/4,rise):new(0,i==8?rise-1.56f:rise+1.56f);
                await Snap($"{caption}-环绕{i:00}");
            }
            _weatherSpin=spin;
            _sky.WeatherDiagnostic(1);await Snap("深度-"+caption);
            _sky.WeatherDiagnostic(2);await Snap("线框-"+caption);
            _sky.WeatherDiagnostic(0);
            _hideHud=hud;
            await Frame();
        }
        await Snap("00-入口");
        await Hit("wx:start");
        while(_preparingWeather is {IsCompleted:false})await Frame();
        ReadyWeather();await Frame();
        Check(WeatherOpen && _world.WeatherSatellite!=null && _sky.GlobePixels==size,"first proposal");
        var m=_world.WeatherSatellite!;
        long t=m.Order.Ordered;
        void At(double day)
        {
            _world.RunTo(t+(long)Math.Round(day*World.DaySeconds));
            RefreshScene();
        }
        GD.Print($"WEATHER_START world={_world.Seed} day={_world.Day} year={_world.Year} order={m.Order.Trip} {size}");
        await Hit("wx:next");At(3);await Hit("wx:truck");await Snap("01-运货");
        _whyWeather=false;
        await Inspect("运输",.157f);
        Check(_sky.WeatherPick(_sky.WeatherFocus)==OrbitalPart.Truck,"truck hit "+_sky.WeatherPick(_sky.WeatherFocus));
        await Hit("wx:next");At(8);await Snap("02-待发");
        Check(_sky.WeatherPick(_sky.WeatherFocus)==OrbitalPart.Carrier,"rocket hit "+_sky.WeatherPick(_sky.WeatherFocus));
        await Inspect("发射",.157f);
        _hideHud=true;At(11.9);await Snap("03-升空");
        At(13.74);await Snap("04-分离");
        await Inspect("分离",.33f);
        At(15.1);await Snap("05-高空");
        At(16.63);await Snap("06-展开");
        At(18.5);await Snap("07-入轨");
        Check(_sky.WeatherPick(_sky.WeatherPoint(OrbitalPart.Weather))==OrbitalPart.Weather,"satellite hit");
        var initial=_sky.WeatherPoint(OrbitalPart.Weather);
        var digest=_world.Digest();
        var start=_weatherSpin;
        await Inspect("卫星",.68f);
        _weatherSpin=start;_hideHud=false;
        await Hit("wx:globe");await Snap("08-行星");
        await Hit("wx:body");await Frame();
        float error=initial.DistanceTo(_sky.WeatherPoint(OrbitalPart.Weather));
        Check(error<=2 && digest==_world.Digest(),"time drift");
        await Hit("save");await Hit("quick");await Hit("close");
        Check(_activeSlot!=null && Store.Load(_activeSlot!).Digest()==digest,"screen saved");
        At(28);ChangeShot(WeatherView.Overview);
        _weatherSpin=new(0,-Mathf.Pi/2+.22f);
        await Snap("09-背面");
        var rear=_sky.WeatherPoint(OrbitalPart.Weather);
        Check(_sky.WeatherPick(rear)!=OrbitalPart.Weather,"behind planet "+rear);
        At(40);await Hit("wx:sky");await Snap("10-仰望");
        var skyPoint=_sky.WeatherPoint(OrbitalPart.Weather);
        Check(_sky.WeatherPick(skyPoint)==OrbitalPart.Weather,"from coast "+skyPoint);
        Click(skyPoint);
        Check(_weatherView==WeatherView.Chase,"tap satellite");
        At(41.5);await Hit("wx:why");await Snap("11-预警");
        Check(m.FirstDecision>0 && m.Sheltered && m.FirstReceived>0,"forecast not used");
        ChangeAccessSize(true);await Snap("12-大字");
        foreach(var z in _zones.Where(z=>z.Id.StartsWith("wx:")))
            Check(z.Rect.End.X<=Size.X && z.Rect.End.Y<=Size.Y && VistaHit(z.Rect.GetCenter())==z.Id,"large text "+z.Id);
        await Hit("wx:B");_whyWeather=true;await Snap("13-断链");
        Check(_world.WeatherSatellite is {FirstDecision:>0,FirstReceived:0,Sheltered:false} q && q.SeaState==m.SeaState,"comparison");
        ChangeAccessSize(false);
        await Hit("wx:A");await Hit("wx:port");await Snap("14-回港");
        Check(!WeatherOpen && Landed && _world.WeatherSatellite==m,"harbour return");
        await Hit("wx:catch");await Snap("15-留港");
        Check(m.LastFishing>0 && m.LastSailed==0 && m.DamagedBoats==0,"moored");
        var boat=_land.FishingBoat(m.Order.Source.Region);
        await Hit("wx:compare");await Snap("16-出海");
        var actual=_world.WeatherSatellite!;
        var moved=_land.FishingBoat(m.Order.Source.Region);
        GD.Print($"HARBOUR A={boat} B={moved} risk={actual.LastRisk} sailed={actual.LastSailed} repair={actual.RepairCost}");
        Check(actual.LastSailed==2 && actual.DamagedBoats==1 && actual.RepairCost==1 && boat.DistanceTo(moved)>8,"harbour counterfactual");
        await Hit("wx:compare");await Hit("wx:open");await Hit("wx:return");await Frame();
        Check(_world.Digest()==original && _choosingStart && !WeatherOpen,"restore");
        GD.Print($"WEATHER_OK version={World.BuildVersion} pixels={size} native=true fonts=100,125 pixels_error={error} phase={digest} observed={m.FirstObserved} received={m.FirstReceived} sheltered={m.HeldBoats}");
        await Hit("save");await Hit("read0");await Hit("loadConfirmed");await Frame();
        Check(WeatherOpen && _world.Digest()==digest && _world.WeatherSatellite!.Order==m.Order,"restore target");
        GD.Print("WEATHER_RELOAD_OK "+_world.WeatherSatellite!.Order.Trip);
        var unseen=Timeline.Copy(_world);
        var stop=_world.Seconds+100*World.YearSeconds;
        unseen.RunTo(stop);
        for(int j=0;j<100;j++)
        {
            if(j<12)
            {
                _world.Step(3*World.DaySeconds);
                ChangeShot((WeatherView)(j%6));_hideHud=(j%2)==0;await Frame();
                _world.Step(World.YearSeconds-3*World.DaySeconds);
            }
            else _world.Step(World.YearSeconds);
            ChangeShot(j%2==0?WeatherView.Overview:WeatherView.Chase);await Frame();
        }
        _hideHud=false;
        Check(_world.Seconds==stop && _world.Digest()==unseen.Digest() && _world.AnnualDigests.SequenceEqual(unseen.AnnualDigests),"camera chronology");
        GD.Print("WEATHER_CENTURY_OK switches=112 hash="+unseen.Digest());
        if(film)await WeatherFilm(folder);
    }
    private async Task WeatherFilm(string folder)
    {
        string dir=Path.Combine(folder,"film");
        Directory.CreateDirectory(dir);
        _weatherPair=PrepareWeather(Park());SwitchWeather(0,true);
        long start=_world.Seconds;
        const int fps=24;
        for(int i=0;i<fps*40;i++)
        {
            double s=i/(double)fps;
            double day=s<5?1+.8*s:s<8?5+(s-5)*5/3:s<20?10+(s-8)*.75:
                s<24?39.36+(s-20)*.32:s<32?41.5:111;
            if(i==0)ChangeShot(WeatherView.Delivery);
            if(i==fps*5)ChangeShot(WeatherView.Chase);
            if(i==fps*20)ChangeShot(WeatherView.Horizon);
            if(i==fps*24){ChangeShot(WeatherView.Chase);_whyWeather=true;}
            if(i==fps*28){SwitchWeather(1);_whyWeather=true;}
            if(i==fps*32){SwitchWeather(0);WeatherAction("catch");}
            if(i==fps*36)WeatherAction("compare");
            _hideHud=s>=5 && s<24;
            if(s>=5 && s<20)_weatherSpin=new((float)(-.58+.078*(s-5)),0);
            _world.RunTo(start+(long)Math.Round(day*World.DaySeconds));
            RefreshScene();
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var shot=GetViewport().GetTexture().GetImage();
            Check(shot.SaveJpg(Path.Combine(dir,$"flight-{i:0000}.jpg"),.98f)==Error.Ok,"flight frame");
        }
        GD.Print("WEATHER_FILM_OK frames=960 fps=24");
    }
}
