using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Cosmos.Core;

public partial class Main
{
    // Private capture only. The scene and all transport poses are drawn by
    // the live game. The timeline below sets the camera and cuts over years.
    private const int BayFilmHz=30, BayFilmLength=56;
    private int _bayFrame=-1;
    private string _bayTitle="",_bayLine="",_bayChapter="",_bayTarget="";
    private Color _bayInk;
    private void BayFilmText()
    {
        if(_bayFrame<0)return;
        float w=Size.X,h=Size.Y,t=_bayFrame/(float)BayFilmHz;
        if(_lens==Lens.Paths)
        {
            if(_bayTarget!="" && _zones.LastOrDefault(z=>z.Id==_bayTarget).Rect is {Size.X:>0} spot)
            {
                _hud.DrawRect(spot.Grow(3),VGold,false,2,true);
                var mark=spot.End+new Vector2(-9,-6);
                _hud.DrawCircle(mark,6,new Color("1b2731"));
                _hud.DrawCircle(mark,4,VGold);
            }
            if(!_pathBrush)Caption(_bayLine,w/2,h-26,20,VPaper,w-90,true,true);
        }
        else
        {
            if(t>=6.5f && t<9)DrawLocalWeather(w,h);
            if(t>=26.4f && t<33.5f && _towns.FieldAt(0,0,4) is {} freight)
            {
                // Track the actual vehicle pose, including any yield at junctions.
                var at=MapPoint(freight.Vehicle)+Vector2.Up*(_scaleLand*10+12);
                var box=new Vector2(10,8);
                var edge=new Color("102133");
                var tone=freight.Work.Delivered>0?VSea:VGold;
                foreach(float side in new[]{-1f,1f})
                {
                    var end=at+new Vector2(side*box.X,-box.Y);
                    _hud.DrawLine(at,end,edge,8,true);
                }
                _hud.DrawLine(at-new Vector2(box.X,box.Y),at,tone,4,true);
                _hud.DrawLine(at,at+new Vector2(box.X,-box.Y),tone,4,true);
            }
            const float left=29;
            Plate(new(left,24,244,37),new Color("091c2aec"),VBorder,8);
            _hud.DrawRect(new(left+12,35,4,15),_bayInk);
            Caption("白湾   /   "+_bayChapter,left+27,42,16,VPale,210);
            string date=$"第 {_world.Year} 年   ·   第 {_world.Day} 天";
            Plate(new(w-225,24,196,37),new Color("091c2aec"),VBorder,8);
            Caption(date,w-127,42,15,VPale,188,true);
            float y=h-123;
            Plate(new(left,y,594,94),new Color("081924ec"),VBorder,12);
            _hud.DrawRect(new(left,y+14,4,66),_bayInk);
            Caption(_bayTitle,left+21,y+29,26,_bayInk,557);
            Caption(_bayLine,left+21,y+65,18,VPale,555);
        }
        _hud.DrawRect(new(0,h-4,w,4),new Color("091923"));
        _hud.DrawRect(new(0,h-4,w*(_bayFrame+1)/(BayFilmHz*BayFilmLength),4),_bayInk);
        if(t>55.45f)_hud.DrawRect(new(0,0,w,h),new Color(.018f,.045f,.068f,Mathf.SmoothStep(55.45f,56,t)));
    }

    private async Task BayFilm(string folder)
    {
        Check(_testing && !_playerWindow && AudioServer.GetDriverName()=="Dummy","silent private viewport");
        _archivePath=Path.Combine(_archivePath,"short",Guid.NewGuid().ToString("N"));_store=null;
        _pointer=new(-1,-1);
        var town=VistaLand.Site(0);
        const long day=World.DaySeconds;
        long freightStart=0,freightEnd=0;
        int startGoods=0,carried=0,driverId=0;
        string driver="";
        void Legend(string chapter,string title,string line,string color)
        {
            _bayTitle=title;_bayChapter=chapter;_bayLine=line;_bayInk=new Color(color);
        }
        void Start(Influence? clue,int seed=20261212)
        {
            TribeSeed=seed;NewJourney(5);
            _world.Paused=true;_fading=0;_hideHud=true;_newHere=false;_pathRange=1;_pathDose=2;
            SelectSite(0);
            _look=_where=town+Vector2.Up*24;
            Check(_world.HasPaths && Planet==2 && Landed,$"ordinary opening paths={_world.HasPaths} planet={Planet} area={Area} landed={Landed}");
            if(clue is {} k)Check(_world.Confirm(_world.PreviewInfluence(2,0,k)!),"route clue "+k);
        }
        void Seek(int years,PathKind? expected=null)
        {
            _world.RunTo(_world.SocialEpoch+years*World.YearSeconds);
            _world.Paused=true;_hideHud=true;_lens=Lens.None;_fading=0;
            _lastYear=_world.Reports.Count;_lastEvents=_world.Events.Count;
            _simTime=years*42+1;
            RefreshScene();
            var s=PathTown==null?null:_world.SchoolAt(PathTown.Id);
            if(expected!=null)Check(s?.Focus==expected,"route "+expected+" got "+s?.Focus);
            GD.Print($"BAY_STAGE frame={_bayFrame} seed={_world.Seed} elapsed={years} local={_world.TownAge(0,0)} school={s?.Title} choice={s?.Participants}/{s?.Holdouts} digest={_world.Digest()}");
        }
        void Shot(Vector2 center,float zoom)
        {
            _look=_where=center;_targetLand=_scaleLand=zoom;
        }
        void Act(string key)
        {
            PathAction(key);_world.Paused=true;_pointer=new(-1,-1);
            if(key=="accept"){_hideHud=true;_fading=0;_newHere=false;}
        }

        // Locate the first full outbound journey in a replay of this exact
        // industrial district. Stop the tracking shot at its real unload.
        void PlanTrip()
        {
            var sim=Timeline.Copy(_world);
            var prior=sim.Industry(0,0,4)!;
            for(int n=0;n<540;n++)
            {
                sim.Step(day/4);
                var work=sim.Industry(0,0,4)!;
                if(freightStart==0 && work.Moving && !work.Returning && work.Load>0)
                {
                    freightStart=sim.Seconds;
                    startGoods=work.Delivered;carried=work.Load;
                    var person=work.Workers.First(r=>r.Driver && !r.Sick);
                    driver=person.Name;driverId=person.Id;
                }
                if(freightStart!=0 && work.Delivered>=startGoods+carried && prior.Load>0)
                {
                    freightEnd=sim.Seconds;break;
                }
                prior=work;
            }
            Check(freightEnd>freightStart && freightStart>=_world.Seconds,"outbound journey");
            GD.Print($"BAY_SHIPMENT worker={driverId} goods={carried} from={freightStart} to={freightEnd} before={startGoods}");
        }

        Start(null);Seek(110);
        Shot(town+Vector2.Up*13,2.2f);
        for(int n=0;n<18;n++){_simTime+=1f/30;AdvanceVista(1d/30);}
        for(int n=0;n<5;n++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        using var log=new StreamWriter(Path.Combine(folder,"frames.csv"));
        log.WriteLine("frame,seconds,year,day,scene,region,driver,load,delivered,cameraX,cameraY,scale");
        for(int frame=0;frame<BayFilmLength*BayFilmHz;frame++)
        {
            _bayFrame=frame;
            float t=frame/(float)BayFilmHz;
            float S(float a,float b)=>Mathf.SmoothStep(a,b,t);
            _bayTarget="";
            if(frame%15==0)switch(frame/15)
            {
                case 7:Act("tab1");break;
                case 10:Act("aim");break;
                case 13:
                    Act("accept");
                    Check(_world.IsAffected(2,0,Influence.Rain),"local rainfall");
                    break;
                case 18:Start(null);Act("tab5");break;
                case 20:Act("tool"+(int)Influence.Joint);break;
                case 25:
                    int research=_world.Development(0).Progress;
                    Act("accept");
                    Check(_world.Development(0).Progress==research && _world.PathLog.Last().Kind=="干涉","knowledge clue");
                    Seek(110,PathKind.Machine);break;
                case 31:Seek(365,PathKind.Machine);break;
                case 38:Seek(446,PathKind.Machine);PlanTrip();break;
                case 45:Act("tab0");break;
                case 50:Act("close");_hideHud=true;break;
                case 67:
                    Check(_world.Industry(0,0,4)!.Delivered>=startGoods+carried,"real unloading");
                    GD.Print($"BAY_DELIVERY worker={driverId} delivered={_world.Industry(0,0,4)!.Delivered}");
                    Start(Influence.Charter,8888);Seek(446,PathKind.Common);break;
                case 75:Start(null);Seek(446,PathKind.Habitat);break;
                case 83:Start(Influence.Archive);Seek(446,PathKind.Digital);break;
                case 91:Start(Influence.Bloom);Seek(401,PathKind.Living);break;
                case 101:Start(Influence.Echo);Seek(446,PathKind.Mind);break;
            }
            if(_lens!=Lens.Paths)
            {
                if(t>=25 && t<33.5f)
                {
                    long origin=_world.SocialEpoch+446*World.YearSeconds;
                    long desired=t<28.5f?origin+(long)((freightStart-origin)*S(25,28.5f)):
                        freightStart+(long)((freightEnd-freightStart)*S(28.5f,32.8f));
                    _world.Step(Math.Max(0,desired-_world.Seconds));
                }
                else _world.Step(t>=19 && t<25 ? day/BayFilmHz:World.YearSeconds/(18*BayFilmHz));
                _simTime+=(t>=50.5f?3.09f:1f)/BayFilmHz;
            }
            _world.Paused=true;_effectLife=_bulletinLife=0;_newHere=false;_fading=0;
            _lastYear=_world.Reports.Count;_lastEvents=_world.Events.Count;
            AdvanceVista(1d/BayFilmHz);
            if(t<3.5f)
            {
                Shot(town+new Vector2(-19+19*S(0,3.5f),-9),2.13f+.86f*S(0,3.5f));
                Legend("万象版实机","白湾的六种未来","从水上的第一座村庄，走到居民自己选择的未来。","ffd593");
            }
            else if(t<9)
            {
                Shot(town+new Vector2(0,-10),t<6.5f?2.22f:2.22f+S(6.5f,9)*.66f);
                Legend("改变自然","让白湾下场雨",t<6.5f?"选中白湾，给这一带带来 90 天的降雨。":"雨水补充共用水系，雨量过大也会增加洪灾风险。","94ebff");
                _bayTarget=t<4.4f?"path:tool0":t<5?"path:aim":"path:accept";
            }
            else if(t<12.5f)
            {
                Legend("留下线索","从另一段历史开始",t<10?"回到建村首日，试试另一种干涉。":"留下一枚精密关节。是否采用，由居民决定。","ffbe71");
                _bayTarget=t<10?"path:tab5":t<11.65f?"path:tool15":"path:accept";
            }
            else if(t<15.5f)
            {
                Shot(town+new Vector2(-46+22*S(12.5f,15.5f),-22),3.63f-.65f*S(12.5f,15.5f));
                Legend("机械路线   /   试点","百年后，老街出现了机械工坊","水轮和木屋还在，街心已经架起小吊臂。","ffca76");
            }
            else if(t<19)
            {
                Shot(town+new Vector2(-19+19*S(15.5f,19),-15),2.74f-.5f*S(15.5f,19));
                Legend("机械路线   /   普及","工坊连成了街区","顺着轨道看，吊装设备已从试点走进城镇。","ffca76");
            }
            else if(t<25)
            {
                Shot(town+Vector2.Up*22,2.24f+.52f*S(19,22.5f));
                var vote=_world.SchoolAt(PathTown!.Id)!;
                Legend("机械飞升","机城里的居民做出了选择",$"登记居民中，{vote.Participants} 人参与飞升，{vote.Holdouts} 人选择保留原身。","ffca76");
            }
            else if(t<33.5f)
            {
                var yard=_towns.FieldAt(0,0,4)!.Value;
                float slide=S(26.55f,28.6f);
                Shot((yard.Center+Vector2.Up*5).Lerp(yard.Vehicle+Vector2.Up*5,slide),
                    6.7f+2*slide-3.6f*S(28.6f,30.3f)+1.45f*S(31,32.9f));
                if(t<28.5f)Legend("跟随运输","在货运枢纽等一趟车","理货工在站内作业。跟着金色箭头，看货物送到哪里。","ffce86");
                else
                {
                    bool done=yard.Work.Delivered>=startGoods+carried;
                    Legend("跟随运输",done?"这批货已卸车":driver+" 正在送货",
                        $"本次装车 {carried} 份      车上 {yard.Work.Load} 份      本年已送达 {yard.Work.Delivered} 份","ffce86");
                }
            }
            else if(t<37.5f)
            {
                Shot(town+Vector2.Up*20,2.62f-.33f*S(33.5f,37.5f));
                Legend("平行开局   /   常规","不开启飞升的白湾","选择公共救济的居民，在钟楼下继续经营市集。","ffda96");
            }
            else if(t<41.5f)
            {
                Shot(town+Vector2.Up*(20+12*S(37.5f,41.5f)),2.29f+.49f*S(37.5f,41.5f));
                Legend("自然发展   /   生态","风轮转过层层屋顶","没有留下线索，白湾自己走出了生态与机械融合的路线。","cdf79b");
            }
            else if(t<45.5f)
            {
                Shot(town+Vector2.Up*24,2.35f+.49f*S(41.5f,45.5f));
                Legend("失传手稿   /   数字","档案塔悬在街道上方","错开的楼层与发光方阵，旁边仍有机械工坊。","80f8ff");
            }
            else if(t<50.5f)
            {
                float close=S(46,50.1f);
                Shot(town+new Vector2(-13*close,-23+27*close),2.38f+2.5f*close);
                Legend("潮汐异植   /   基因","住所长成了花冠","沿着根拱拉近，看看戴着叶冠的居民和街上的足式车。","ffc2c8");
            }
            else
            {
                Shot(town+new Vector2(0,-25),3.02f-.79f*S(50.5f,55.5f));
                Legend("两岸回声   /   灵能","悬环圣庭入夜了","灵能与机械在这里共存。下一座白湾，会走向哪里？","e4c5ff");
            }
            if(_lens!=Lens.Paths)RefreshScene();
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var shot=GetViewport().GetTexture().GetImage();
            Check(shot.GetSize()==new Vector2I(1920,1080) &&
                shot.SaveJpg(Path.Combine(folder,$"bay-{frame:0000}.jpg"),.986f)==Error.Ok,"short frame");
            var f=t>=25 && t<33.5f?_towns.FieldAt(0,0,4):null;
            log.WriteLine(FormattableString.Invariant($"{frame},{_world.Seconds},{_world.Year},{_world.Day},{_bayChapter},{Area},{f?.Driver?.Id},{f?.Work.Load},{f?.Work.Delivered},{_look.X:F2},{_look.Y:F2},{_scaleLand:F3}"));
            if(frame%150==0)GD.Print($"BAY_FRAME frame={frame} view={_lens} episode={_bayChapter}");
        }
        _bayFrame=-1;
        GD.Print($"BAY_FILM_OK frames={BayFilmHz*BayFilmLength} fps={BayFilmHz} audio={AudioServer.GetDriverName()}");
    }
}
