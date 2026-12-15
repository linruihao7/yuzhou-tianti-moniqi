using System;
using Cosmos.Core;
using Godot;
using System.Linq;

public partial class Main
{
    private int _refugeWatch,_aidMode;
    private bool _followAid;
    private FrontierPlace? ReliefTown()
    {
        if(TrailPlace(_refugeWatch) is {Active:true} selected && selected.PlanetId==Planet)return selected;
        return _world.Places.FirstOrDefault(p=>p.Active && p.PlanetId==Planet && p.RegionId==Area)??
            _world.Places.FirstOrDefault(p=>p.Active && p.PlanetId==Planet);
    }
    private void NextRescue()
    {
        _refugeWatch=1;_journalPage=0;
        if(_world.CrisisAt(1) is not {} c)
        {
            _followAid=false;CentreStory(0,1.51f);
            return;
        }
        int mode=c.Response is Response.Leaving or Response.Returning or Response.Resettled?1:
            c.InTransit>0?2:c.Active && c.Response==Response.Safe && c.Received>0 && _world.Seconds==c.AidEnd?3:0;
        OpenRefuge(c,mode);
    }
    private void OpenRefuge(Crisis c,int mode)
    {
        ShowJournal(6);
        _refugeWatch=c.Place;_aidMode=mode;_followAid=true;
        _journalPage=mode switch{1 or 3=>1,2=>2,_=>!c.Active || c.Clear>0?3:0};
        _targetLand=mode==2?3.45f:mode==1 && c.Response!=Response.Resettled?2.8f:mode==3?3.6f:1.8f;
        TrackRescue();
    }
    private Vector2 ReliefPoint(Crisis c)=>_aidMode switch
    {
        2 when c.InTransit>0=>_towns.AidPoint(c),
        1=>_towns.RefugeColumn(c),
        2 or 3 when c.Active=>_towns.RefugePoint(c),
        _=>VistaLand.Site(c.Region)+new Vector2(c.Kind==Danger.Flood?36:-35,0)
    };
    private void TrackRescue()
    {
        if(_world.CrisisAt(_refugeWatch) is not {} c || c.Planet!=Planet){_followAid=false;return;}
        SelectSite(c.Response==Response.Resettled && _aidMode==1 && c.Destination>=0?c.Destination:c.Region);
        _where=ClampLook(ReliefPoint(c)+new Vector2(168/Math.Max(.4f,_targetLand),-8));
    }
    private Preview? RescueWeather(int region,Influence weather)
    {
        if(_world.HasPaths)
            return _world.PreviewInfluence(Planet,region,weather,weather==Influence.Clear?1:2);
        // Earlier stories record their own 90-day rainfall command.
        return _world.PreviewRain(Planet,region,weather==Influence.Rain?36:weather==Influence.Dry?-36:0);
    }
    private void RescueAction(string key)
    {
        if(ReliefTown() is not {} home)return;
        int id=_refugeWatch=home.Id;
        int civ=home.CivId,r=home.RegionId;
        var c=_world.CrisisAt(id);
        if(key=="place")
        {
            var all=_world.Places.Where(p=>p.Active && p.PlanetId==Planet).ToArray();
            var next=all[(Array.IndexOf(all,home)+1)%all.Length];_refugeWatch=next.Id;
            _followAid=false;CentreStory(next.RegionId,1.56f);
            return;
        }
        if(key=="find")
        {
            if(_world.Responses.LastOrDefault(o=>o.Active && o.Planet==Planet) is {} active)OpenRefuge(active,0);
            else {_followAid=false;CentreStory(r,1.75f);}
            return;
        }
        if(key=="free"){_followAid=false;return;}
        if(key=="home"){if(c==null)CentreStory(r,1.64f);else OpenRefuge(c,0);return;}
        if(c!=null && key is "people" or "truck" or "camp")
        {OpenRefuge(c,key=="people"?1:key=="truck"?2:3);return;}
        if(key=="gate")
        {
            if(StoryGate(civ,r,4,!_world.RoadClosed(civ,r,4)))
            {
                _world.Paused=true;
                Tell(_world.RoadClosed(civ,r,4)?"已手动封闭转运场。":"手动限制已解除。受灾道路仍需等候。");
            }
            return;
        }
        Preview? change=key switch
        {
            "rain"=>RescueWeather(r,Influence.Rain),"sun"=>RescueWeather(r,Influence.Dry),
            "stop"=>RescueWeather(r,Influence.Clear),"levee"=>_world.PreviewGuard(id,Danger.Flood),
            "line"=>_world.PreviewGuard(id,Danger.Fire),_=>null
        };
        if(change==null){Tell("条件暂不满足，先确认是否有空闲人手和材料。");return;}
        if(_world.CanConfirm(change) && SnapshotBefore(change) && _world.Confirm(change))
        {
            _world.Paused=true;
            Tell(_world.Events[^1].Text);RefreshScene();
        }
    }
    private void DrawRescue()
    {
        JPages("灾情","居民","救援","防护");
        if(ReliefTown() is not {} home){JLine("本星球还没有定居点。",163,VMist);return;}
        int id=home.Id;var c=_world.CrisisAt(id);
        var guard=_world.Protection(id);
        int r=home.RegionId;
        JChip("aid:home",Place(r)+" · 定位",0,144,144,VActive);
        JChip("aid:place","切换城镇",151,144,159);
        string defence=guard==null?"尚未设防":(guard.Kind==Danger.Fire?"隔离带":"河堤")+(guard.Ready?"已建好":"施工中");
        if(_journalPage==0)
        {
            var risk=_world.RiskAt(Planet,r);
            JLine(c==null?"留意下一季的天气":Crisis.Label(c.Kind)+"   ·   "+c.Status,207,c is {Exposed:true}?StopRed:VPaper,18);
            JLine($"流域水量 {risk.Water}    林木 {risk.Wood}    {defence}",235,VMist,14);
            JLine($"洪水风险 {risk.Flood}    火险 {risk.Fire}    起灾线 85",262,VGold);
            if(c==null)
            {
                JParagraph("低处易积水，干旱的密林更容易起火。提前修堤或开隔离带能降低损失。",291,VPale);
            }
            else
            {
                JLine($"波及 {c.Cells} 格    房屋受损 {c.Homes}    伤病 {c.Injured}",292,VPale,14);
                bool auto=_world.StormClosed(home.CivId,r,4);
                bool manual=_world.RoadClosed(home.CivId,r,4);
                JLine("转运场  "+(auto&&manual?"受灾，另有手动封路":auto?"受灾临时封闭":manual?"手动封路":"通行"),318,auto||manual?StopRed:VSea,14);
            }
            if(RescueWeather(r,Influence.Clear)==null)
            {
                JChip("aid:rain","降雨 90 天",0,347,148);
                JChip("aid:sun","减雨 90 天",155,347,155);
            }
            else JChip("aid:stop",_world.HasPaths?"结束本区天气干涉   ·   恢复自然":
                (risk.Rain>0?"降雨中":"少雨中")+"   ·   恢复自然降水",0,347,310,VActive);
            JChip("aid:find","找受灾城镇",0,411,148,VLight);
            JChip("aid:gate",_world.RoadClosed(home.CivId,r,4)?"解除手动封路":"封闭转运场",155,411,155);
            return;
        }
        if(_journalPage==3)
        {
            JLine(defence+"   ·   可用材料 "+_world.Capital(home.CivId),208,VSea,16);
            if(c!=null)
            {
                JLine($"受灾 {c.Incident} 次    损粮 {c.LostStock}    烧毁林木 {c.FireLoss}",239,VPale,14);
                JLine($"处置    {Crisis.Name(c.Action)}    已用 {c.Paid} 份材料",271,VGold);
                JLine($"施工 {c.Construction} 人日    修复 {c.Repaired} / {c.Homes} 户",299);
                if(c.Destination>=0)
                    JChip("aid:people",$"跟去{Place(c.Destination)}  ·  {c.Displaced} 人已迁入",0,317,310,VActive);
                else JLine(c.Active?"灾后如何重建由当地居民决定。":"本次安置结束。",336,VMist,14);
            }
            else JParagraph("筑堤挡住河水，在林边清出空地拦住火势。工程占用 4 人和 6 份材料，36 天后完工。",247,VPale);
            if(c is {Active:true})JLine("极端天气仍可能冲破防线。",391,VMist,14);
            else
            {
                JLine("修筑需要 6 份材料、4 人和 36 天。",384,VMist,14);
                if(_world.PreviewGuard(id,Danger.Flood)!=null)JChip("aid:levee","修堤",0,412,149,VActive);
                if(_world.PreviewGuard(id,Danger.Fire)!=null)JChip("aid:line","开隔离带",156,412,154,VActive);
            }
            return;
        }
        if(c==null)
        {
            JLine($"目前有 {home.Population} 人在家。",222,VPaper,18);
            JParagraph("发生灾害后能在这里跟随撤离队，查看支援出发与到达的时间。",269,VMist);
            JChip("aid:find","找受灾城镇",0,399,310,VLight);return;
        }
        if(_journalPage==1)
        {
            var p=_world.LocateResidents(id);
            JLine($"在家 {p.Home}   途中 {p.Walking}   安置 {p.Camp}",211,VSea,16);
            JLine($"本地共 {p.Total} 人    本次撤离 {c.Evacuated} 人",244);
            JLine($"已诊 {c.Treated} / {c.Injured} 人    用品 {c.TreatmentKits} 份",277,VGold);
            JLine(c.Physician==0?"等待医护人员。":$"参与巡诊的医生   #{c.Physician}",308,VMist,14);
            JLine(c.Displaced>0?$"其中 {c.Displaced} 人已另迁新居。":"营地居民仍计入原城人口。",341,VPale);
            JChip("aid:people",c.Active?"跟随居民":c.Displaced>0?"看新居":"回旧街",0,404,148,VLight);
            if(c.Active)JChip("aid:camp","前往营地",155,404,155,VActive);
        }
        else
        {
            JLine(c.Donor==0?"等待邻镇支援":MarketName(c.Donor)+"  →  "+Place(r)+"营地",211,VPaper,19);
            JLine($"出库 {c.Supplied}   在途 {c.InTransit}   签收 {c.Received}   退回 {c.Returned}",244,VGold,14);
            JLine($"供餐 {c.Eaten}    营地余粮 {c.CampFood}    退库 {c.SentBack}",275);
            JLine($"救援与复建 {c.Rescuers} 人    累计 {c.WorkDays} 人日",306,VMist,14);
            JLine(c.StoppedAt>0?"道路受阻，司机正在等待。":c.InTransit>0?"预计 "+TradeDate(c.AidEnd)+" 到达":
                c.Received>0?"营地已签收，救援物资与贸易分账。":"等待邻镇安排口粮和司机。",340,VSea,14);
            if(c.InTransit>0)JChip("aid:truck","跟随救援车",0,405,148,VLight);
            JChip("aid:camp",c.Active?"前往营地":"查看家园",155,405,155,VActive);
        }
    }

    private void DrawRefugeMarker(float w,float h)
    {
        if(!_followAid || _world.CrisisAt(_refugeWatch) is not {} c || c.Planet!=Planet)return;
        var point=MapPoint(ReliefPoint(c));
        if(point.X<116 || point.X>w-493 || point.Y<167 || point.Y>h-87)return;
        string label=_aidMode switch{1 when c.Response==Response.Resettled=>"安置新居",2 when c.InTransit>0=>"救援车 · "+c.InTransit+" 口粮",
            3 when c.Active=>"临时营地",1 when c.Active=>c.Status,_=>Place(c.Region)+" · "+c.Status};
        var rect=new Rect2(point.X-105,point.Y-119,210,34);
        if(rect.Intersects(new(20,78,335,98)))return;
        Plate(rect,new("091c2aed"),VBorder,10);
        Caption(label,rect.GetCenter().X,rect.GetCenter().Y,15,VGold,204,true);
        Stroke(rect.GetCenter()+new Vector2(0,17),point-new Vector2(0,21),new(VGold,.69f),1.5f);
        _hud.DrawArc(point,21,-2.82f,-.33f,20,VGold,2,true);
    }
}
