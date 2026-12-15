using Cosmos.Core;
using Godot;
using System;
using System.Linq;

public partial class Main
{
    // A narrow riverside plot can be almost half the scale of an open site.
    private const float MaxSurfaceZoom=11f;
    private int _fieldKind=-1,_fieldCiv;
    private bool _ride;
    private VistaVillage.Outpost? SelectedField=>_towns.FieldAt(_fieldCiv,Area,_fieldKind);

    private void FieldOverview()
    {
        var t=Town(Area)??_world.Settlements.Where(s=>s.PlanetId==Planet&&s.Population>0)
            .OrderBy(s=>_look.DistanceSquaredTo(VistaLand.Site(s.RegionId))).FirstOrDefault();
        if(t==null)return;
        SelectSite(t.RegionId);
        _fieldCiv=t.CivId;
        ClearFieldTracking();_fieldKind=-1;_newHere=false;_bulletinLife=0;
        _follow=_pickedPerson=-1;_property=null;
        _lens=Lens.Fields;
        var center=VistaLand.Site(Area);
        Vector2 lo=center-new Vector2(178,124),hi=center+new Vector2(178,125);
        foreach(var f in _towns.Fields)
        {
            if(f.Civ!=_fieldCiv||f.Region!=Area)continue;
            lo=lo.Min(f.Center-new Vector2(73,79));
            hi=hi.Max(f.Center+new Vector2(73,64));
        }
        _targetLand=Math.Clamp(Math.Min((Size.X-415)/(hi.X-lo.X),(Size.Y-197)/(hi.Y-lo.Y)),.47f,1.62f);
        _where=ClampLook((lo+hi)*.5f+new Vector2(173,0)/_targetLand);
    }

    private static float VisualTop(VistaLand.Parcel plot)=>plot.Adit is {} a?Math.Max(75,33-a.Y):68;

    private void FieldFocus(VistaVillage.Outpost item)
    {
        SelectSite(item.Region);
        _focus=_fieldCiv=item.Civ;_fieldKind=item.State.Kind;
        _newHere=false;_bulletinLife=0;_follow=_pickedPerson=-1;_property=null;
        ClearFieldTracking();_lens=Lens.Outpost;
        // Include the source ridge in the first view. Wheel zoom still reaches the pit.
        var anchor=item.Plot.Anchor??Vector2.Zero;
        float top=Math.Max(VisualTop(item.Plot)+(item.Plot.Adit.HasValue?94:0),12-anchor.Y);
        float bottom=Math.Max(46,anchor.Y+11),left=Math.Min(-76,anchor.X-12);
        float zoom=Math.Min((Size.X-420)/(103-left),(Size.Y-220)/(top+bottom+9));
        _targetLand=Math.Clamp(zoom/item.Plot.Scale,2.6f,MaxSurfaceZoom);
        var offset=new Vector2(left+76,bottom-top)*(.5f*item.Plot.Scale);
        _where=ClampLook(item.Center+new Vector2(175/_targetLand,0)+offset);
    }

    private void FollowService()
    {
        if(_lens==Lens.Fields && Town(Area)?.CivId!=_fieldCiv)
        {
            _lens=Lens.None;
            Tell("居民已经迁出，城外设施停用。");
            return;
        }
        if(_lens!=Lens.Outpost){ClearFieldTracking();return;}
        if(SelectedField is not {} item)
        {
            ClearFieldTracking();_lens=Lens.None;
            Tell("居民已经迁出，城外设施停用。");return;
        }
        if(_watchWorker>=0)
        {
            FollowShift(item);
            return;
        }
        if(!_ride)return;
        // A road closure can stop a loaded vehicle mid-journey. Keep watching
        // the same vehicle until it actually leaves the simulation.
        if(!item.HasCarrier){FieldFocus(item);return;}
        _where=ClampLook(item.Vehicle+new Vector2(166/_targetLand,-10));
    }

    private void FieldGuide(float w,float h)
    {
        if(_lens==Lens.Fields)MapLabels(w,h,true);
        GuideWorkers(w,h);
        if(_lens==Lens.Outpost && SelectedField is {} selected)
        {
            var f=selected;
            // The route is drawn below roofs, workers and vehicles in the world.
            var path=f.Haul.Path;
            if(f.Work.Closed)
            {
                var gate=MapPoint(path[0]);
                _hud.DrawCircle(gate,11,new Color("c05142"));
                Stroke(gate+Vector2.Left*6,gate+Vector2.Right*6,VPaper,3);
            }
            if(f.HasCarrier && _watchWorker<0)
            {
                var p=MapPoint(f.Vehicle)+new Vector2(0,-4*_scaleLand);
                float radius=8*_scaleLand+5;
                _hud.DrawArc(p,radius,0,Mathf.Tau,36,f.Work.Closed?VStop:VGold,2,true);
            }
            return;
        }
    }

    private void FieldList(float x,float y)
    {
        void Text(string s,float u,float v,int size,Color color,float limit)
            =>Caption(s,x+u,y+v,size,color,limit);
        int total=_towns.Fields.Count(f=>f.Civ==_fieldCiv&&f.Region==Area);
        Text($"已动工 {total} / 9    ·    点设施看工人和运输",21,71,15,VSea,300);
        int age=CityAges.At(_world,_fieldCiv);
        for(int k=0;k<FieldNetwork.Count;k++)
        {
            float top=94+k*42;
            var rect=new Rect2(x+17,y+top,310,37);
            var found=_towns.FieldAt(_fieldCiv,Area,k);
            bool on=found.HasValue;
            Plate(rect,on&&rect.HasPoint(_pointer)?new Color("315365"):on?VClear:new Color("0b172360"),VBorder,7);
            Text((k+1).ToString("00"),28,top+18,13,on?VGold:VMist,25);
            Text(FieldNetwork.Names[k],57,top+18,15,on?VPaper:VMist,104);
            if(found is {} f)
            {
                var s=f.State;
                string status=f.Work.Closed?"道路已封闭":s.Working?$"{s.Status}  {(int)(s.Progress*100)}%":
                    $"{s.Level} 级  ·  {s.Status}";
                Text(status,168,top+18,14,f.Work.Closed?VStop:s.Working||!s.Active?VGold:VSea,133);
                Text("›",308,top+18,18,VPaper,14);
                _zones.Add((rect,"field"+k));
            }
            else Text(age<FieldNetwork.Gates[k]?CityAges.Title(_world,FieldNetwork.Gates[k])+"解锁":"等待开工",
                168,top+18,14,VMist,146);
        }
        Chip("fieldHome","回到"+Place(Area),new(x+18,y+480,308,40),VMuted);
    }

    private void FieldDetails(float x,float y,VistaVillage.Outpost field)
    {
        var s=field.State;
        var work=field.Work;
        int present=work.Workers.Count(person=>!person.Sick);
        string site=s.Kind switch
        {
            0=>field.Plot.Anchor!=null?"林缘集材":"场内育林",
            1=>field.Plot.Anchor!=null?"引水灌溉":"水井灌溉",
            2=>field.Plot.Adit!=null?"山麓矿道":"露天采坑",
            3=>"驻训营地",4=>"公路装卸",5=>"沿路输电",
            6=>"巡诊车道",7=>"科研庭院",_=>"接驳站坪"
        };
        void Text(string text,float v,Color color,int px=14) => Caption(text,x+22,y+v,px,color,302);
        void Metric(int i,string title,int value,Color color)
        {
            float at=x+58+i*76;
            if(i>0)Stroke(new(at-38,y+180),new(at-38,y+216),VBorder,1);
            Caption(title,at,y+185,13,VMist,71,true);
            Caption(value.ToString(),at,y+209,18,color,71,true);
        }
        void Action(string id,string label,int col,int row,int style,string icon="") =>
            Chip(id,label,new(x+18+col*158,y+384+row*47,150,39),style,icon,15);

        // The first two rows distinguish an interrupted transport link from
        // missing labour or energy. A closed road need not halt production.
        string stage=s.Working?$"{s.Status} {(int)(s.Progress*100)}%":s.Level+" 级";
        Caption(site+"  ·  "+stage,x+22,y+68,15,VSea,193);
        Caption(s.Level==0?s.Phase:s.Active?s.Task:"暂停作业",x+274,y+68,16,VGold,101,true);
        bool retired=EcologyVisible && work.Required==0 && s.Kind is 0 or 2;
        string status=retired?s.Kind==2?"矿区已停采":"林地休养中":$"在岗 {present} / {work.Required} 人";
        Caption(status,x+22,y+96,14,present<work.Required?VStop:VPale,136);
        Caption($"供电 {work.Power}  /  需电 {work.Draw}",x+159,y+96,14,work.Power<work.Draw?VStop:VPale,165);
        bool natural=EcologyVisible && s.Kind<=2;
        if(natural)
        {
            var r=_world.Resources(Planet,Area);
            string summary=s.Kind switch
            {
                0=>$"可采 {r.Forest}/{r.ForestMax}  ·  幼林 {r.Saplings}",
                1=>$"水量 {r.Water}/{r.WaterMax}  ·  牧草 {r.Pasture}%",
                _=>$"矿层 {r.Ore}/{r.OreMax}  ·  年内开采 {r.Mined}"
            };
            Caption(summary,x+22,y+122,14,VPaper,216);
            Chip("ecoField","查看资源",new(x+238,y+108,88,28),VActive,"",13);
        }
        else Text(string.IsNullOrEmpty(work.Effect)?s.Output:work.Effect,122,VPaper,15);
        var roadButton=new Rect2(x+18,y+431,150,39);
        var inventory=new Rect2(x+18,y+168,308,59);
        if(roadButton.HasPoint(_pointer))
            Text(work.Closed?"恢复此路，允许车辆重新通行。":"封闭这条路会阻止送达，可随时恢复。",148,VGold);
        else if(inventory.HasPoint(_pointer))
        {
            int metric=(int)((_pointer.X-inventory.Position.X)/77);
            Text(metric switch
            {
                0=>$"{work.Unit}  ·  上年产出 {work.LastProduced}，本年产出 {work.Produced}",
                1=>$"{work.Unit}  ·  年初场存 {work.OpeningStock}，当前 {work.Stock}",
                2=>$"{work.Unit}  ·  年初在途 {work.OpeningLoad}，当前 {work.Load}",
                _=>$"{work.Unit}  ·  上年送达 {work.LastDelivered}，本年送达 {work.Delivered}"
            },148,VSea);
        }
        else if(natural && work.Stock>=work.Capacity && work.Capacity>0)
            Text(work.Closed?"场内已满，等道路复通后再开工。":"场内已满，先运走库存再开工。",148,VStop);
        else if(!string.IsNullOrEmpty(work.Reason))Text(work.Reason,148,VStop);
        else if(work.Closed)Text("道路已封闭，车辆等待通行。",148,VStop);
        else if(s.Level==0)Text("工人正在"+s.Phase+"，建成后开始运作。",148,VMist);
        else if(natural && s.Kind is 0 or 2)
            Text($"本年已完工 {work.BatchNumber} 批  ·  产量 {work.Produced} / 配额 {work.Quota}",148,VMist);
        else if(s.Kind is 0 or 2)
            Text($"文明材料库存 {_world.Development(field.Civ).Materials}  ·  年末结算",148,VMist);
        else if(s.Kind==4)Text("上年有交付的二级枢纽可增开运输班次",148,VMist,13);
        else if(s.Kind==5)Text("电站断运会影响下一年的供电和班次",148,VMist,13);
        else if(s.Kind==7)Text("年末按收到的样本分配研究人力",148,VMist);
        else if(s.Kind==8)Text("每两名旅客可在次年支援一个岗位",148,VMist,13);
        else if(s.Kind is 1 or 3)
            Text($"本地存粮 {LocalStock()}  ·  粮价指数 {work.Price}  ·  年末结算",148,VMist,13);
        else if(s.Kind==6)Text($"全城病人 {work.Patients} 人  ·  年末结算",148,VMist);
        else Text($"全城病人 {work.Patients} 人  ·  粮价指数 {work.Price}（基准 100）",148,VMist,13);
        Plate(inventory,VClear,VBorder,9);
        Metric(0,"本年产出",work.Produced,VPaper);
        Metric(1,"场内暂存",work.Stock,VGold);
        Metric(2,"车载",work.Load,VPaper);
        Metric(3,"本年送达",work.Delivered,VSea);

        bool vehicle=field.HasCarrier;
        string route=retired?"已清运":work.Closed?"道路封闭":vehicle?field.Direction:s.Level==0?"施工中":"等待发车";
        Color line=work.Closed?VStop:VSea;
        Text($"{work.Unit}  ·  {route}  ·  已送达 {work.Trips} 趟",247,line,15);
        float pos=Math.Clamp(field.DistanceFraction,0,1);
        var entry=new Vector2(x+26,y+268);
        var exit=new Vector2(x+318,y+268);
        var dot=entry.Lerp(exit,pos);
        Stroke(entry,exit,VBorder,3);
        if(vehicle)Stroke(work.Returning?exit:entry,dot,line,3);
        _hud.DrawCircle(entry,3,VMist);
        _hud.DrawCircle(exit,3,VMist);
        if(vehicle)
        {
            _hud.DrawCircle(dot,7,VGlass);
            _hud.DrawCircle(dot,4.5f,line);
        }
        Caption(s.Name,x+22,y+286,13,VMist,93);
        string progress=retired?"暂无货运":vehicle?$"{(work.Returning?"返程":"去程")} {Math.Round(100*(work.Returning?1-pos:pos))}%":
            s.Level==0?"建成后开通运输":"等待调度";
        Caption(progress,x+172,y+286,13,VPale,122,true);
        Caption(Place(field.Region),x+294,y+286,13,VMist,62,true);

        var member=CrewMember(field);
        bool watching=_watchWorker>=0;
        Plate(new(x+18,y+305,308,69),watching?new Color("143a40"):VClear,watching?VSea:VBorder,9);
        if(member!=null)
        {
            string job=member.Sick?"休养中":member.Role;
            string rank=member.Skill>=15?"资深":member.Skill>=5?"熟练":"";
            if(_world.PersonAtWork(member.Id) is {} citizen)
                Chip("jour:family:show"+citizen.Id,member.Name+" · "+job+"  › 家族",new(x+25,y+309,208,31),VActive,"",14);
            else Caption(member.Name+"  ·  "+(member.Sick?"":rank)+job,x+30,y+325,16,watching?VSea:VPaper,198);
            if(work.Workers.Length>1)
                Chip("nextWorker","换一位",new(x+240,y+310,78,29),VActive,"",13);
            bool inspect=new Rect2(x+18,y+305,216,69).HasPoint(_pointer);
            string credit=member.Driver?$"送达 {member.Contribution}":$"工分 {member.Contribution}";
            string detail=inspect?$"累计出勤 {member.CareerDays} 天  ·  本年熟练加成 {member.Skill}%":
                $"工号 {member.Id}  ·  出勤 {member.WorkDays} 天  ·  {credit}";
            Caption(detail,x+30,y+354,13,VPale,287);
        }
        else Caption(retired?"旧货已清运，班组已离场。":"暂无工人到岗，等待聚落分配人手。",x+32,y+339,14,VMist,284);

        if(member is { Sick:false }) Action("watchWorker",watching?"返回设施":"跟随工人",0,0,watching?VActive:VLight,"watch");
        else Caption(member==null?"暂无工人":"工人休养中",x+93,y+404,15,VMist,145,true);
        if(vehicle)Action("ride",_ride?"返回设施":field.Moving?"跟随运输":"定位车辆",1,0,VActive);
        else Caption("暂无车辆",x+251,y+404,15,VMist,145,true);
        Action("blockRoad",work.Closed?"恢复通行":"封路",0,1,work.Closed?VLight:VMuted);
        Action("fieldHome","回到"+Place(Area),1,1,VMuted);
        Action("fields","全部设施",0,2,VMuted);
        Action("nextField","下一处",1,2,VActive);
    }
}
