using Cosmos.Core;

// Sweep four openings, varying climate, transfers and road access. Uses the shipped core.
internal static class FrontierSweep
{
    public static void Run()
    {
        int loops=0,trips=0,returns=0,old=0,found=0,departCombo=0,urban=0,settled=0;
        long y=World.YearSeconds;
        for(int seed=20261154;seed<=20261215;seed++){
         var cfg=(seed%4) switch {0=>CivSettings.Partnership,1=>CivSettings.FarTide,2=>new CivSettings(Primordial:true),_=>new CivSettings()};
         cfg=cfg with {Ecological=true,Frontier=true,BayStock=seed%3==0?0:85,BayPreference=seed%3==1?.2:1,RidgePreference=.82};
         var w = new World(seed,cfg);
         var random=new Random(seed);
         if(w.Geological)w.Step(30000000*y);
         if(w.Geological)continue; settled++;
         for(int i=0;i<90 && !w.Geological;i++){
          var before=w.Settlements.Sum(s=>s.Population)+w.PioneerPopulation;
          if(i%17==11)w.Confirm(w.PreviewLight(.7+random.NextDouble()*.1));
          if(i%17==13)w.Confirm(w.PreviewLight(1+random.NextDouble()*.25));
          if(i%7==4 && w.Settlements.Count>0){
            var s=w.Settlements[random.Next(w.Settlements.Count)];
            int k=random.Next(3);
            w.SetRoadClosed(s.CivId,s.RegionId,k,!w.RoadClosed(s.CivId,s.RegionId,k));
          }
          if(i%3==0 && w.Settlements.Count>0){
           var s=w.Settlements[random.Next(w.Settlements.Count)];w.Confirm(w.PreviewAid(s.CivId,s.RegionId,17));
          }
          var first=w.Digest();
          foreach(var city in w.Settlements){
            var town=w.Place(city.CivId,city.RegionId);
            if(town==null || town.Population!=city.Population || town.Stock!=city.Stock || city.PlanetId!=town.PlanetId)throw new Exception("Resident "+i+" "+seed);
            _=w.Survey(city.CivId,city.RegionId);
            _=w.Industry(city.CivId,city.RegionId,1);
          }
          var f=w.Forecast();
          if(w.Digest()!=first)throw new Exception("Forecast changed world");
          var r=w.FinishYear();
          if(w.PioneerPopulation+w.Settlements.Sum(s=>s.Population)!=before+r.Rows.Sum(x=>x.Births-x.Deaths))
            throw new Exception("pop "+i+" "+seed);
          foreach(var row in r.Rows){
            if(row.Outgoing*10>row.Population*3 || row.Remaining<0 || row.FinalPopulation<0)throw new Exception("cap");
            if(!f.Rows.Any(a=>a.CivId==row.CivId && a.RegionId==row.RegionId && a.Outgoing==row.Outgoing && a.Remaining==row.Remaining && a.FinalPopulation==row.FinalPopulation))
             throw new Exception($"mismatch forecast seed={seed} year={r.Year} row={row}");
          }
          if(w.PioneerPopulation>0 && r.Rows.Any(x=>x.Choice.Kind=="Migrate"))departCombo++;
          if(i==10 || i==51 || i==89){
           var copy=Timeline.Copy(w);
           if(copy.Digest()!=w.Digest() || !copy.Places.SequenceEqual(w.Places) || !copy.FrontierLog.SequenceEqual(w.FrontierLog))throw new Exception($"diverged seed={seed} year={r.Year}");
          }
          loops++;
         }
         trips+=w.FrontierBalances.Count;
         returns+=w.FrontierLog.Count(e=>e.Kind=="Return");
         old+=w.FrontierLog.Count(e=>e.Kind=="Abandon");
         found+=w.FrontierLog.Count(e=>e.Kind=="Revive");
         urban=Math.Max(w.Places.Count(a=>a.Active),urban);
        }
        Console.WriteLine($"FRONTIER_SWEEP_OK seeds=62 settled={settled} loops={loops} trips={trips} returns={returns} old={old} found={found} combined={departCombo} urban={urban}");
        if (trips == 0 || returns == 0 || old == 0 || found == 0 || departCombo == 0) throw new Exception("缺少拓荒、复兴或迁移样本");
    }
}
