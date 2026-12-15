using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Cosmos.Core;
using Godot;

public partial class Main
{
    private string _voyageCaption="";
    private int _voyageFrame;
    private const int TourRate=60, TourDuration=80;
    private bool FlightFilm=>_testing && _voyageCaption.Length>0;
    private void VoyageSubtitle(float w,float h)
    {
        float length=Math.Min(845,w-124);
        var rect=new Rect2((w-length)/2,h-74,length,52);
        Plate(rect,new("081724f7"),VBorder,12);
        var at=rect.Position;
        Caption("实机回放",at.X+26,at.Y+26,16,VSea,89);
        Stroke(at+new Vector2(112,13),at+new Vector2(112,39),VBorder,1.5f);
        Caption(_voyageCaption,at.X+133,at.Y+26,18,VPale,length-145);
        Stroke(at+new Vector2(8,51),at+new Vector2(8+(length-16)*_voyageFrame/(TourDuration*TourRate),51),
            VGold,2.2f);
    }

    // A second run determines where to linger before capture. We do not
    // feed its state into the film. Every frame advances the displayed A
    // branch through the normal simulation, with the usual camera and HUD.
    private async Task PassageClip(string folder)
    {
        Check(_testing && AudioServer.GetDriverName()=="Dummy","silent in-game replay");
        var dir=Path.Combine(folder,"film");Directory.CreateDirectory(dir);
        BeginEpisode(5);
        var story=Episode!.Story;
        var reference=story.Create(false);
        long end=10*World.YearSeconds;
        reference.RunTo(end);
        long Log(int id,FlightStage stage)=>reference.Logbook.First(e=>e.Task==id && e.Stage==stage).At;
        var ship=reference.Mission(1)!;
        var supply=reference.Mission(2)!;
        (double Time,long At,string Line)[] cuts=[
            (0,0,"白湾立项。六位工程人员开始建造发射场。"),
            (4,Log(1,FlightStage.Window),"第一艘移民船就位，等待两颗行星进入发射窗口。"),
            (8,ship.Departed,$"{ship.CallSign}离开白湾。{ship.Passengers} 位乘客随船出发。"),
            (14,Log(1,FlightStage.Orbit),"进入近轨。飞船正在追赶岬海上空的中继站。"),
            (20,Log(1,FlightStage.Docked),"对接完成。从货舱转出两份材料，留在空间站维护设备。"),
            (25,ship.CoastAt,"飞船离站。一台探测器抢先飞往远汐。"),
            (33,ship.ProbeAt,$"探测器发回云崖的读数。当地预计只能收获 {ship.LocalYield} 份粮。"),
            (37,Log(1,FlightStage.Approach),"进入远汐轨道，核对云崖的降落信标。"),
            (41,Log(1,FlightStage.Descent),"最后 45 分钟。飞船向冰缘地带下降。"),
            (46,ship.Touched,"抵达云崖。居民卸下材料，架设供电板、水站和温室。"),
            (52,Log(1,FlightStage.Unloading),"第一批设施启用。居民暂住营地，等待年初登记。"),
            (55,ship.End,$"移民建城。{ship.DeliveredPeople} 人在此定居，仓库收到 {ship.DeliveredFood} 粮和 {ship.DeliveredParts} 份材料。"),
            (59,supply.Ordered,"街道向营地外延伸。母城正在筹备后续补给。"),
            (61,supply.Departed,"首班补给船起飞，母城装出的货已从库存扣除。"),
            (63,supply.CoastAt,"从近轨去往云崖，这一次货架上装的是过冬的物资。"),
            (66,supply.Touched,"货物送到当地的转运点。车辆沿接收地的道路进城。"),
            (70,supply.End,$"首班补给抵达。新城收到 {supply.DeliveredFood} 粮和 {supply.DeliveredParts} 份材料。"),
            (74,end,"十年后，从轨道看云崖。夜色中的灯光跟着居民亮起。"),
            (77,end,"点亮处回到原来的落点。居住舱旁已经长出一座新城。"),
            (TourDuration,end,"")
        ];
        const int frames=TourDuration*TourRate;
        int scene=0;
        try
        {
            using var tape=new StreamWriter(Path.Combine(folder,"flight-frames.csv"));
            tape.WriteLine("frame,simulation_seconds,ship,phase,view,planet,delivered,people,food");
            for(int i=0;i<frames;i++)
            {
                double time=i/(double)TourRate;
                while(scene+1<cuts.Length-1 && time>=cuts[scene+1].Time)scene++;
                var a=cuts[scene];var b=cuts[scene+1];
                double u=(time-a.Time)/(b.Time-a.Time);
                long moment=a.At+(long)((b.At-a.At)*u);
                _world.RunTo(moment);_world.Paused=true;
                _lastEvents=_world.Events.Count;_lastYear=_world.Reports.Count;
                _voyageCaption=a.Line;_voyageFrame=i+1;
                _pointer=new(-1,-1);_bulletinLife=0;
                _orbitTime=1.2f+(float)time*.71f;
                _simTime=(float)time*.65f;
                if(i==59*TourRate)FollowVessel(_world.Mission(2)!);
                if(i==74*TourRate)FlightAction("lights");
                if(i==77*TourRate)
                {
                    Check(_sky.HarbourPixel(OtherPort,out var p) && VistaHit(p)=="jour:flight:harbour","film click");
                    Click(p);
                }
                TrackVessel();
                if(i==23*TourRate || i==32*TourRate)_journalPage=1;
                if(i==25*TourRate || i==36*TourRate)_journalPage=0;
                if(i==46*TourRate)_journalPage=2;
                if(i==59*TourRate)_journalPage=0;
                if(i==70*TourRate)_journalPage=2;
                if(Landed && _followFlight && TrackedShip?.Departed==0)
                    _targetLand=2.37f+.46f*Mathf.SmoothStep(0,8,(float)time);
                if(_voyageLens==OrbitLens.Flight)
                {
                    _trackSpin.X=-.19f*Mathf.Cos(.36f*(float)time);
                    _trackSpin.Y=.113f*Mathf.Sin(.27f*(float)time);
                }
                if(_voyageLens==OrbitLens.Night)_shipZoom=.93f+.21f*Mathf.SmoothStep(74,77,(float)time);
                if(i>=77*TourRate)_targetLand=1.89f-.72f*Mathf.SmoothStep(77,80,(float)time);
                AdvanceVista(1d/TourRate);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var picture=GetViewport().GetTexture().GetImage();
                Check(picture.SaveJpg(Path.Combine(dir,$"record-{i:0000}.jpg"),.97f)==Error.Ok,"save voyage viewport");
                var f=TrackedShip!;
                tape.WriteLine($"{i},{moment},{f.Id},{f.Stage},{_voyageLens},{Planet},{f.Deliveries},{f.OnBoard},{f.Food}");
                if(i%600==0)GD.Print($"FLIGHT_CLIP_PROGRESS frame={i} at={moment} id={f.Id} stage={f.Stage}");
            }
            Check(_world.Seconds==end && _world.Digest()==reference.Digest() && _world.Mission(1)?.Deliveries==1 &&
                _world.Mission(2)?.Deliveries==1 && _world.AnnualDigests.SequenceEqual(reference.AnnualDigests) &&
                Landed && Planet==3,"ten-year physical replay, one receipt per trip");
            GD.Print($"CHAPTER_CLIP_OK map={story.Map} frames={frames} hz={TourRate} elapsed={_world.Seconds} digest={_world.Digest()}");
        }
        finally
        {
            _voyageCaption="";
            LeaveEpisode();
        }
    }
}
