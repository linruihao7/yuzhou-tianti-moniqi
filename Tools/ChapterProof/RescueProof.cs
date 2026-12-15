using Cosmos.Core;

internal static partial class Program
{
    private static readonly List<string> RescueReport=[],DisasterTrail=[],RescueRun=[],Alternatives=[];
    private static void AuditRescue(string label,World w)
    {
        if(!w.HasHazards)return;
        foreach(var c in w.Disasters)
        {
            Require(c.Supplied==c.Received+c.InTransit+c.Returned && c.CampFood>=0 &&
                c.Eaten+c.SentBack+c.CampFood==c.Received && c.Injured>=c.Treated && c.Treated<=c.TreatmentKits*4 &&
                c.Evacuated>=c.Displaced && c.Construction<=c.WorkDays,"灾后物资或处置不平 "+label);
            RescueReport.Add(Row(label,c.Id,c.Place,c.Planet,c.Region,Crisis.Label(c.Kind),c.Incident,c.Start,
                c.Protected,c.Breached,c.Maximum,c.Homes,c.LostStock,c.FireLoss,c.Evacuated,c.Injured,c.Treated,c.Physician,
                c.TreatmentKits,c.Donor,c.Supplied,c.InTransit,c.Received,c.Returned,c.Eaten,c.SentBack,c.CampFood,c.Clear,
                Crisis.Name(c.Action),c.Paid,c.WorkDays,c.Construction,c.Destination,c.Displaced,c.Finish,c.Status));
        }
        foreach(var e in w.Impacts)DisasterTrail.Add(Row(label,e.Id,e.At,e.Place,e.Crisis,e.What,e.People,e.Goods,e.Reason));
    }
    private static void InspectRescue(Observation story,World a,World b)
    {
        var left=a.Disasters.First(c=>c.Place==1);
        var right=b.Disasters.First(c=>c.Place==1);
        Require(!left.Protected && right.Protected && left.Maximum>right.Maximum && left.Evacuated>right.Evacuated &&
            left.Injured>right.Injured && left.Paid>0 && left.WorkDays>0,"早期防护效果");
        foreach(bool defence in new[]{false,true})
        {
            var w=story.Create(defence);
            for(int day=0;day<=500;day++)
            {
                w.RunTo(day*D);
                int population=0;
                foreach(var town in w.Places.Where(p=>p.Active))
                {
                    var loc=w.LocateResidents(town.Id);
                    Require(loc.Total==town.Population && loc.Home>=0,"灾后人口不平");
                    population+=loc.Total;
                    if(town.Id!=1)continue;
                    var c=w.CrisisAt(town.Id);var risk=w.RiskAt(town.PlanetId,town.RegionId);
                    RescueRun.Add(Row(story.Name,defence,day,loc.Home,loc.Walking,loc.Camp,risk.Water,risk.Wood,
                        risk.Flood,risk.Fire,c?.Status??"正常",c?.Cells??0,c?.Injured??0,c?.Treated??0,c?.CampFood??0,
                        c?.Rescuers??0,c?.InTransit??0,c?.ClosedMask??0,c?.Paid??0,w.Capital(town.CivId),town.Stock));
                }
                Require(population+w.PioneerPopulation==w.Civilizations.Sum(x=>x.Population),"营地不能额外加一次");
            }
            var d=w.CrisisAt(1)!;
            Require(d.Finish>0 && d.Treated==d.Injured && d.Supplied>0 && d.Supplied==d.Received &&
                d.Received==d.Eaten+d.SentBack,"重建与救助结案");
            Alternatives.Add(Row(story.Name,defence,defence?6:0,d.Maximum,d.Homes,d.Evacuated,d.Injured,d.LostStock,d.Received,
                d.TreatmentKits,d.Paid,d.WorkDays,d.Construction,d.Finish/D,Crisis.Name(d.Action),w.Capital(0),w.Places[0].Population));
        }
        Console.WriteLine($"RESCUE_OK story={story.Name} people={left.Evacuated}/{right.Evacuated} injured={left.Injured}/{right.Injured} impacts={left.Maximum}/{right.Maximum} completed={left.Finish/D}/{right.Finish/D}");
    }
    private static void WriteRescue()
    {
        if(RescueReport.Count==0 && Alternatives.Count==0)return;
        Write("灾害安置", "世界,灾情编号,城址,星球,地区,类别,第几次,起灾秒,有防护,被突破,峰值格,受损房屋,损粮,烧毁林木,撤离,伤病,已诊,医生工号,诊疗用品,送粮城址,派出,在途,签收,原路退回,供餐,余粮退库,营地余粮,消退秒,选择,支出,总工日,施工人日,迁往地区,迁出人数,恢复秒,状态",RescueReport);
        Write("灾情经过","世界,编号,时刻秒,城址,灾情编号,事件,涉及人数,涉及数量,说明",DisasterTrail);
        if(Alternatives.Count==0)return;
        Write("撤离逐日","场景,预先防护,经过天数,家中,途中,营地,水量,森林,洪水风险,火险,状态,灾区格,伤病,已诊,余粮,救援人手,在途口粮,灾情封路位,已付材料,可用材料,库存粮",RescueRun);
        Write("同地防护对照","场景,预先防护,防护用料,峰值波及格,房屋,撤离,伤病,损粮,救援口粮,诊疗用品,复建用料,总工日,施工人日,完成日,处置,第500天材料,第500天人口",Alternatives);
    }
}
