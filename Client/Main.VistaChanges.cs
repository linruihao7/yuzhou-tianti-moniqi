using Cosmos.Core;
using System;
using System.Linq;

public partial class Main
{
    private Preview? _chosenTool;
    private float _effectLife, _bulletinLife;
    private string _bulletin = "";
    private void Tell(string text)
    {
        _bulletin = text;
        _bulletinLife = 6;
        _newHere = false;
    }

    private string News(YearReport report)
    {
        if(_world.Frontier && _world.FrontierLog.LastOrDefault(n=>n.PlanetId==Planet && n.Seconds==report.EndSeconds &&
            n.Kind is "Depart" or "Found" or "Return" or "Abandon" or "Trade") is {} frontier)
            return frontier.Text;
        var rows = report.Rows.Where(r => r.PlanetId == Planet).ToArray();
        if (_world.OrbitHistory.LastOrDefault(e=>e.PlanetId==Planet && e.Seconds==report.EndSeconds && e.Kind=="Launch") is {} station)
            return (station.PartnerId>=0 ? "两城合建的" : Place(station.RegionId)+"的")+"中继站升入太空";
        if (rows.FirstOrDefault(r => r.Outgoing > 0 && r.TargetId>=0) is {} m)
            return $"{m.Outgoing} 人离开{Place(m.RegionId)}，迁往{Place(m.TargetId)}";
        if (rows.FirstOrDefault(r => r.FoodReceived > 0) is {} r && rows.FirstOrDefault(x => x.FoodSent > 0) is {} s)
            return $"{Place(s.RegionId)}向{Place(r.RegionId)}送了 {r.FoodReceived} 份粮食";
        if (rows.FirstOrDefault(r => r.Shortage > 0) is {} hungry)
            return $"{Place(hungry.RegionId)}入冬还缺 {hungry.Shortage} 份粮食";
        if (_world.DevelopmentHistory.LastOrDefault(e=>e.PlanetId==Planet && e.Seconds==report.EndSeconds && e.Kind=="Complete") is {} upgrade)
            return Place(upgrade.RegionId)+"人"+(upgrade.ProjectId switch {
                0 => "建好了粮仓", 1 => "挖通了灌溉渠", 2 => "开设了工坊", 3 => "建起观测台",
                4 => "学会了远距离通信", 6=>"建立了市集", 7=>"成立了行会", _ => "掌握了建造中继站的技术"
            });
        if (rows.FirstOrDefault(r => r.Births > 0) is {} birth)
            return $"{Place(birth.RegionId)}有 {birth.Births} 个孩子出生";
        return rows.Length == 0 ? "这颗星球上还没有城镇" : $"各地共收获 {rows.Sum(r=>r.Harvest)} 份粮食";
    }

    private void YearMessage(YearReport report)
    {
        if (Town(Area) is {} place
            && report.Rows.Any(r=>r.PlanetId==Planet && r.CivId==place.CivId))
        {
            int era=CityAges.At(_world,place.CivId);
            if(_world.HasPaths && PathMessage(report,place,era))return;
            if (era>0 && CityAges.ChangedAt(_world,place.CivId,era)==report.EndSeconds)
            {
                Tell($"{Place(Area)}进入{CityAges.Title(_world,era)}，居民开始翻建街区");
                return;
            }
        }
        if (report.Rows.Any(r => r.PlanetId == Planet))
            Tell($"第 {report.Year} 年    {News(report)}");
    }

    private bool CanPlant => _world.Life(Planet).Stage == LifeStage.Barren && _world.Climate(Planet,Area).Habitable;

    private void ChooseChange(string key)
    {
        _chosenTool = key switch
        {
            "Light" => _world.PreviewLight(_world.Luminosity > 1.34 ? _world.Luminosity-.05 : _world.Luminosity+.05),
            "Orbit" => _world.PreviewOrbit(Planet,_world.Bodies[Planet].Radius+.04),
            "Aid" when Town(Area) is {} t => _world.PreviewAid(t.CivId,Area,30),
            "Signal" => _world.PreviewSignal(Planet,Area,0),
            "Seed" when CanPlant => _world.PreviewSeed(Planet,Area),
            "Inspire" when Town(Area) is {} t && _world.Development(t.CivId).CanInspire => _world.PreviewInspire(t.CivId),
            _ => null
        };
        if (_chosenTool != null) _lens = Lens.Change;
        else Tell(key == "Seed" ? "需要一颗尚无生命、适合居住的星球" :
            Town(Area) == null ? "请先点一座有人的城镇" : "这里暂时没有能推进的研究");
    }

    private void AdjustChange(int step)
    {
        if (_chosenTool is not {} p) return;
        _chosenTool = p.Kind switch
        {
            "Light" => _world.PreviewLight(Math.Round(p.Value + step*.05,2)),
            "Orbit" => _world.PreviewOrbit(Planet,Math.Round(p.Value + step*.02,2)),
            "Aid" => _world.PreviewAid(p.CivId,p.RegionId,Math.Clamp(p.Amount + 10*step,1,200)),
            "Signal" => _world.PreviewSignal(Planet,Area,(p.Pattern+step+3)%3),
            _ => p
        };
    }

    private void ResetChange()
    {
        if (_chosenTool is not {} p) return;
        if (p.IsOrbit) _chosenTool = _world.PreviewOrbit(Planet,p.OldValue);
        else if (p.IsLight) _chosenTool = _world.PreviewLight(p.OldValue);
        else ChooseChange(p.Kind);
    }

    private void CommitChange()
    {
        if (_chosenTool is not {} p || !_world.CanConfirm(p)) { Tell("数值没有改变，请先调整"); return; }
        FreezeForEdit();
        _preview = p;
        _chosenTool = null;
        _lens = Lens.None;
        ApplyEdit(true);
        if (!InVista) return;
        _effectLife = 2;
        if(p.Kind=="Influence")Tell(Place(p.RegionId)+" · "+World.InfluenceText(p));
        if (p.IsAid) Tell($"{Place(Area)}的粮仓多了 {p.Amount} 份粮食");
        if (p.IsSignal) Tell(p.WitnessCount>0 ? $"{Place(p.RegionId)}人看见了天空的闪光" : "这里没有居民看见闪光");
        if (p.IsLight || p.IsOrbit)
        {
            var now = _world.Climate(Planet,Area);
            Tell($"{Place(Area)}温度 {now.Temperature:0.#}，预计收获 {LocalHarvest()} 份粮食");
        }
    }
}
