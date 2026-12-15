using Cosmos.Core;
using Godot;
using System;
using System.Linq;

public partial class Main
{
    private bool EcologyVisible => Landed && _world.Ecological && !_world.Geological;
    private static readonly string[] EcoNames=["林地","矿脉","水草","近海"];
    private static readonly int[] EcoKinds=[0,2,1,-1];
    private int _ecoTab;
    private sealed record EcoPin(string Branch,int Planet,int Region,int Tab,Vector2 Look,float Zoom);
    private EcoPin? _pinned;
    private string _ecoNotice="";
    private float _ecoNoticeTime;
    private bool IsPinned => _pinned is {} p && p.Branch==_world.BranchId && p.Planet==Planet &&
        p.Region==Area && p.Tab==_ecoTab;

    private VistaVillage.Outpost? EcoSite => EcoKinds[_ecoTab]>=0 && Town(Area) is {} t
        ? _towns.FieldAt(t.CivId,Area,EcoKinds[_ecoTab]) : null;

    private void OpenEcology(int tab,bool focus=true)
    {
        _follow=_pickedPerson=-1;
        ClearFieldTracking();
        _property=null;
        _newHere=false;_bulletinLife=0;
        _lens=Lens.Ecology;
        _ecoNotice="";
        _ecoTab=tab;
        if(!focus)return;
        Vector2 at;
        if(EcoSite is {} f)
        {
            at=_towns.ResourceFocus(f);
            _targetLand=Math.Clamp((Size.Y-184)/(146*f.Plot.Scale),2.3f,MaxSurfaceZoom);
        }
        else if(tab==3 && Planet==2 && Area<=1)
        {
            at=_land.FisheryFocus(Area);
            _targetLand=Math.Clamp((Size.Y-184)/218,1.85f,5);
        }
        else
        {
            at=VistaLand.Site(Area);
            _targetLand=Math.Clamp((Size.Y-184)/268,1.1f,2.6f);
        }
        _where=ClampLook(at+new Vector2(176/_targetLand,0));
    }

    private void EcologyAction(string id)
    {
        _ecoNoticeTime=4;
        switch(id)
        {
            case "eco":
                if(_lens==Lens.Ecology)VistaBack();
                else OpenEcology(_lens==Lens.Outpost && _fieldKind<=2 && _fieldKind>=0
                    ?Array.IndexOf(EcoKinds,_fieldKind):0);
                break;
            case "ecoField": OpenEcology(Array.IndexOf(EcoKinds,_fieldKind));break;
            case "ecoSite":
                if(EcoSite is {} f)FieldFocus(f);
                else Visit(Area,true);
                break;
            case "ecoPin":
                _pinned=IsPinned?null:new(_world.BranchId,Planet,Area,_ecoTab,_where,_targetLand);
                _ecoNotice=IsPinned?"已收藏。关闭面板后可从左下角返回。":"已取消收藏。";
                break;
            case "ecoReturn":
                if(_pinned is not {} p || p.Branch!=_world.BranchId)break;
                _body=_seenBody=p.Planet;SelectSite(p.Region);
                OpenEcology(p.Tab,false);
                _where=p.Look;_targetLand=p.Zoom;
                break;
            case "ecoNext":NextEcoEvent();break;
            case "ecoTrial":BeginTrial(false);break;
            case "ecoSample":BeginTrial(true);break;
            case "eco0":case "eco1":case "eco2":case "eco3":OpenEcology(id[^1]-'0');break;
        }
        _hud.QueueRedraw();
    }

    // This is a time control. Only the user's explicit click advances the
    // original timeline. Every intermediate day still goes through World.Step.
    private void NextEcoEvent()
    {
        _world.Paused=true;
        _fraction=0;
        var before=_world.Resources(Planet,Area);
        long start=_world.Seconds;
        int civ=Town(Area)?.CivId??-1;
        SiteWork? See()=>civ<0||_ecoTab==3?null:_world.Industry(civ,Area,EcoKinds[_ecoTab]);
        var old=See();
        string result="";
        for(int d=0;d<730;d++)
        {
            long step=SafeDuration(World.DaySeconds);
            if(step<=0)break;
            _world.Step(step);
            if(_world.Geological){LastCityLost();SyncVista();return;}
            var work=See();
            var now=_world.Resources(Planet,Area);
            if(old!=null && work==null)result="聚落迁出，原址设施停用";
            else if(work!=null && old==null)result="设施开始施工";
            else if(work!=null && old!=null && work.Stock>=work.Capacity && old.Stock<old.Capacity)
                result="仓库装满，等待清运";
            else result=_ecoTab switch
            {
                0 when now.Forest==0 && before.Forest>0=>"成熟林已采尽",
                0 when now.TotalRegrown>before.TotalRegrown=>"幼林长成，重新可采",
                0 when now.TotalFelled>before.TotalFelled=>"新一批木材完工",
                1 when now.Ore==0 && before.Ore>0=>"矿脉采尽",
                1 when now.Ore<before.Ore=>"新一批矿料完工",
                2 when now.Season!=before.Season=>"水草进入下一季",
                3 when now.AtSea<before.AtSea=>"渔船卸货，计入粮食",
                3 when now.AtSea>before.AtSea=>"收网，渔获仍在船上",
                3 when now.Fish!=before.Fish=>"渔场余量变化",
                _=>""
            };
            if(result!="")break;
        }
        int elapsed=(int)((_world.Seconds-start)/World.DaySeconds);
        _simTime+=elapsed*(18f/365);
        _lastYear=_world.Reports.Count;_lastEvents=_world.Events.Count;
        _ecoNotice=result==""?$"已过 {elapsed} 天，未见新变化。":$"{elapsed} 天后 · {result}";
        _bulletinLife=0;
        SyncFeedback();
        RefreshScene();
    }

    private void EcologySheet(float x,float y)
    {
        var r=_world.Resources(Planet,Area);
        var site=EcoSite;
        var s=site?.Work;
        bool forest=_ecoTab==0;
        void Text(string text,int top,Color color,int size=14)=>Caption(text,x+22,y+top,size,color,301);
        void Half(string id,string text,int col,int top,int style=VMuted)=>
            Chip(id,text,new(x+18+col*158,y+top,150,37),style,"",14);
        for(int i=0;i<4;i++)
            Chip("eco"+i,EcoNames[i],new(x+18+79*i,y+61,71,34),i==_ecoTab?VActive:VMuted,"",15);

        string title,reason,next,line1,line2;
        int value,limit;
        switch(_ecoTab)
        {
            case 0:
                value=r.Forest;limit=r.ForestMax;title="可采木材";
                line1=$"年初 {r.OpeningForest}  ＋  成熟 {r.Regrown}  −  采伐 {r.Felled}";
                line2=$"幼林 {r.Saplings}  ·  历年采伐 {r.TotalFelled}  ·  长成 {r.TotalRegrown}";
                reason=value<=0?"这里已没有成熟林木。":s==null?"林地暂时无人开采。":
                    s.Stock>=s.Capacity?"场内已满，伐木工暂停作业。":
                    s.Closed && s.Enabled?"道路封闭，林场还可以继续备货。":
                    site?.State.Level==0?"工人正在建设林场。":
                    s.Reason.Length>0?s.Reason:s.Enabled?"工人正沿林缘采木。":"林场正在等下一批配额。";
                next=s?.Closed==true?"复通后，车上与场内的木材才能进城。":
                    value==0?"旧货可照常运出。等幼树长成再开采。":
                    "采完处会留下树桩。有水时幼林逐渐长成。";
                break;
            case 1:
                value=r.Ore;limit=r.OreMax;title="可采矿料";
                line1=$"年初 {r.OpeningOre}  −  开采 {r.Mined}  ＝  余矿 {r.Ore}";
                line2=$"历年已采 {r.OreMax-r.Ore}  ·  矿层不能再生";
                reason=value==0?"矿层已经采尽。":s==null?"当地还没有投用矿场。":
                    s.Stock>=s.Capacity?"矿场满仓，暂停开挖。":s.Reason.Length>0?s.Reason:
                    site?.State.Level==0?"矿场正在建设。":"矿工沿岩层分段开挖。";
                next=value==0?(s!=null && s.Load+s.Stock>0?"仍有库存等候清运，矿车可继续送达。":"重建矿场也无法恢复这处矿脉。"):
                    "每批完工扣除矿量，运抵后才计入材料。";
                break;
            case 2:
                value=r.Water;limit=r.WaterMax;title="流域水量";
                line1=$"年初 {r.OpeningWater}  ·  回补 {r.Rain}  ·  取用 {r.Draw}";
                line2=$"本区取水 {r.LocalDraw}  ·  草场覆盖 {r.Pasture}%";
                reason=value==0?"流域水量耗尽，正在等雨。":
                    r.Pasture<45?"草场稀疏，水分不足时恢复较慢。":"上游和下游使用同一片水源。";
                next="先分配水量，再估算农田收成。";
                break;
            default:
                value=r.Fish;limit=r.FishMax;title="渔场鱼群";
                line1=$"年初 {r.OpeningFish}  ·  补充 {r.Recovery}  ·  捕获 {r.Catch}";
                line2=$"本区年内捕获 {r.LocalCatch}  ·  船上 {r.AtSea}  ·  卸货 {r.LocalLanded}";
                reason=r.AtSea>0?"渔船正在返航，船上的鱼还未入粮仓。":
                    r.QuotaFishing>0?"渔场按季分配捕获量。":value==0?"鱼群还在恢复。":"本区本季没有出海任务。";
                next=r.QuotaFishing>0?"开季满 20 天收网，满 55 天卸货。":"休捕时鱼群会逐渐补充。";
                break;
        }
        Color tint=value*4<limit?VGold:VSea;
        Caption(title,x+22,y+123,15,VPale,124);
        Caption($"{value}  /  {limit}",x+248,y+123,20,tint,155,true);
        Plate(new(x+22,y+145,300,7),VBorder,Colors.Transparent,3);
        float span=300*Math.Clamp((float)value/Math.Max(1,limit),0,1);
        if(span>0)Plate(new(x+22,y+145,span,7),tint,Colors.Transparent,3);
        Text(line1,175,VPaper);Text(line2,201,VMist);
        Stroke(new(x+22,y+221),new(x+322,y+221),VBorder,1);
        Text(reason,245,VPaper,15);
        Text(next,272,VMist);
        string season="春夏秋冬"[r.Season]+"季";
        string detail=s!=null && _ecoTab<=1
            ?$"场存 {s.Stock}/{s.Capacity}  ·  在途 {s.Load}  ·  年内送达 {s.Delivered}"
            :$"{season}第 {r.SeasonDay+1} 天  ·  "+(_ecoTab==3?$"全渔场卸货 {r.Landed} 份":$"本区需水 {r.LocalNeed} 份");
        Text(_ecoNotice.Length>0?_ecoNotice:detail,302,VSea,14);
        Half("ecoPin",IsPinned?"取消收藏":"收藏这里",0,328,IsPinned?VActive:VMuted);
        Half("ecoNext","快进到变化",1,328,VLight);
        if(forest)
        {
            Text("林场的两种结局  ·  副本对照",391,VGold,15);
            Text("一条路保持畅通，另一条等满仓再复通。",415,VMist,13);
            if(s!=null && !s.Closed)Half("ecoTrial","从此刻对照",0,435,VActive);
            else Caption(s==null?"本地暂无林场":"复通后可对照",x+94,y+454,14,VMist,145,true);
            Half("ecoSample","白湾示例 · 第 3 年",1,435,VActive);
        }
        else
        {
            Text(_ecoTab switch {1=>"停采后保留坑口和作业痕迹。",2=>"渠井旁可观察季节与水位变化。",_=>"两地共用一片渔场，鱼群沿海游动。"},401,VGold);
            Half("eco0","去看林地",0,435);if(Town(Area)!=null)Half("fields","城外设施",1,435);
        }
        Chip("ecoSite",site is {} f?"查看"+f.State.Name+"的工人和运输":"查看当地情况",new(x+18,y+479,308,39),VMuted,"",15);
    }
}
