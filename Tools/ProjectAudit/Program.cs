using System.Globalization;
using System.Security.Cryptography;
using Cosmos.Core;

// Independent observations. No production profile, client or game state file is opened.
CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
const int seed=20261212;
const long D=World.DaySeconds,Y=World.YearSeconds;
World Open(int s){
    var w=new World(s,new CivSettings(Primordial:true).Extend());
    w.Step(30*World.MillionYears);
    return w;
}
void Apply(World w,Influence power,int dose=1) {
    if(w.PreviewInfluence(2,0,power,dose) is not {} p || !w.Confirm(p))
        throw new Exception($"Unconfirmed {power}");
}
if(args is ["pace" or "series"]){
    Console.WriteLine("seed,home,farm,classical,medieval,industry,modern,ready,orbit,colony,firstDeparture,firstArrival,lastYear,commands,focus,ascension,flights,status,digest");
    int[] samples=args[0]=="series"?Enumerable.Range(seed,12).ToArray():[seed,20261213,8888,111,76539,172518,317,39,426,999,20261211,20261214,70101,70299,70263];
    foreach(int id in samples){
        var w=Open(id);var p=w.Settlements.First();int civ=p.CivId;var town=w.Place(civ,p.RegionId)!;
        int[] dates=new int[9];int y=0;int asc=0;
        while(!w.Geological && w.Civilizations[civ].Alive && y<800 && (dates[7]==0 || y<dates[7]+12)){
            var before=w.SchoolAt(10);
            y++;w.Step(Y);if(w.Geological)break;
            if(id==seed && before is {} was && w.SchoolAt(10) is {} now && was.Civic!=now.Civic)
                Console.Error.WriteLine($"TOWN id=10 yearEnd={y} beforeCiv={was.Civic} afterCiv={now.Civic} before={was.Title} after={now.Title} voteBefore={was.Participants}/{was.Holdouts} voteAfter={now.Participants}/{now.Holdouts}");
            int a=CityAges.At(w,civ);if(a<0)break;
            if(dates[a]==0)dates[a]=y;
            if(dates[8]==0 && w.Colony!=null)dates[8]=y;
            if(asc==0 && w.SchoolAt(town.Id)?.Level==4)asc=y;
        }
        string Since(long sec)=>sec>0?((sec-w.SocialEpoch)/(double)Y).ToString("F4"):"";
        var flight=w.Fleet.FirstOrDefault(f=>f.Departed!=0);
        if(id==seed && w.Colony is {} c)
            Console.Error.WriteLine($"DATE epoch={w.SocialEpoch} founded={c.Founded} year={w.SocietyYearAt(c.Founded)} flightDateYear={1+c.Founded/Y}");
        Console.WriteLine($"{id},{w.Regions(p.PlanetId)[p.RegionId].Name},{string.Join(",",dates.Skip(1))},{Since(flight?.Departed??0)},{Since(flight?.Touched??0)},{y},{w.NextCommandId-1},{w.SchoolAt(town.Id)?.Title},{asc},{w.Fleet.Count},{(dates[7]>0?w.SpaceMilestone(civ):"未入轨")},{w.Digest()}");
    }
    return;
}
Console.WriteLine("Core SHA256 "+Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(World).Assembly.Location))));
Console.WriteLine("seed="+seed);
foreach(var (a,b) in new[]{(Influence.Rain,Influence.Dry),(Influence.Echo,Influence.Joint),(Influence.Rain,Influence.Rain)}){
    var l=Open(seed);var r=Timeline.Copy(l);Apply(l,a);Apply(r,b);
    var report=Comparison.Compare(l,r);
    Console.WriteLine($"COMPARE {a} vs {b} aligned={report.Aligned} differences={report.Differences.Count} first={report.FirstDifference} equalDigest={l.Digest()==r.Digest()}");
}
foreach(var frost in new[]{false,true}){
    var w=new World(seed,CivSettings.Partnership.Extend());w.Step(2*Y+1);
    var before=w.Climate(2,0);if(frost)Apply(w,Influence.Frost);
    var now=w.Climate(2,0);var cold=Timeline.Jump(w,"Cold",10,0,0);var thaw=Timeline.Jump(w,"Thaw",10,0,0);
    w.Step(30*D);
    Console.WriteLine($"WEATHER frost={frost} before={before.Temperature} now={now.Temperature} cold={now.Cold} after30d={w.Climate(2,0).Temperature} jumpCold={cold.Found} jumpThaw={thaw.Found}");
}
foreach(var k in new[]{Influence.Vein,Influence.Woods}){
    foreach(var n in new[]{0,1,2}){
        var w=Open(seed);for(int i=0;i<n;i++)Apply(w,k);
        w.Step(Y);var z=w.Resources(2,0);
        Console.WriteLine($"STACK {k} commands={w.NextCommandId-1} ore={z.Ore}/{z.OreMax} forestMax={z.ForestMax} saplings={z.Saplings}");
    }
}
foreach(var edit in new[]{false,true}){
    var w=new World(seed,CivSettings.Passage);w.RunTo(32*D);var mission=w.Mission(1)!;
    long due=mission.Due;
    if(edit && !w.Confirm(w.PreviewOrbit(3,1.8)))throw new Exception("orbit");
    long window=w.NextWindow(2,3,w.Seconds+D);long scheduled=mission.Due;w.RunTo(due);
    Console.WriteLine($"WINDOW edited={edit} radius={w.Bodies[3].Radius} oldDays={due/(double)D} nextDays={window/(double)D:F4} dueDays={scheduled/(double)D:F4} departedDays={mission.Departed/(double)D:F4} stage={mission.Stage}");
}
if(args is [var scratch]){
    var dir=Path.Combine(scratch,Guid.NewGuid().ToString("N"));
    var src=new SaveStore(Path.Combine(dir,"v7"));var dst=new SaveStore(Path.Combine(dir,"v8"));
    {
        var w=Open(seed);Apply(w,Influence.Vein);Apply(w,Influence.Hold);w.Step(Y);
        var activity=w.PathLog.Where(e=>e.Planet==2 && e.Region==0 && e.Command>0).ToList();
        Console.WriteLine($"LOCAL order={string.Join(",",activity.Select(e=>e.Kind+e.Command))} lastLogCommand={activity.Last().Command} latestEdit={activity.Max(e=>e.Command)}");
    }
    foreach(var story in Observation.Library){
        var w=story.Create(false);var slot=src.Save(w,story.Name);
        Console.WriteLine($"STORY name={story.Name} rules={slot.Rules} readable={src.Load(slot).Digest()==w.Digest()} passageFilter={slot.Rules==Chapter.Rules(7)}");
    }
    string Verify(World w) {
        try {var s=dst.Save(w,"复核");return dst.Load(s).Digest()==w.Digest()?"OK":"MISMATCH";}
        catch(Exception ex){return ex.GetType().Name+" "+ex.Message;}
    }
    {
        var w=new World(seed,CivSettings.Crossing); var r=w.Sector(1);
        bool accepted=r.Confirm(r.PreviewLight(1.1));
        Console.WriteLine($"REMOTE accepted={accepted} replayEqual={Timeline.Copy(w).Digest()==w.Digest()} save={Verify(w)}");
    }
    foreach(var flip in new[]{false,true}){
        var w=new World(seed,CivSettings.Crossing);w.RunTo(9*Y);
        if(flip)foreach(bool enabled in new[]{false,true})
            if(!w.Confirm(w.PreviewPort(PortControl.Receiver,enabled)!))throw new Exception("receiver");
        w.RunTo(12*Y);
        Console.WriteLine($"TRUST toggled={flip} trust={w.HeardAbout(0,1)?.Trust} deliveries={w.Mission(1)?.Deliveries} reportsForTrip1={w.Transmissions.Count(b=>b.Kind==BeaconKind.DockReport && b.Task==1 && b.Heard)}");
    }
    {
        var w=Open(seed);Apply(w,Influence.Rain,2);
        Console.WriteLine($"RAIN risk={w.RiskAt(2,0).Rain} local={w.LocalRain(2,0)} journalStop={w.PreviewRain(2,0,0)!=null} pathStop={w.PreviewInfluence(2,0,Influence.Clear)!=null}");
    }
    foreach(bool cold in new[]{false,true}){
        int tests=0,changes=0;
        foreach(int elapsed in new[]{2,12,46,90,110,200,330,418}){
            var a=Open(seed);a.Step(elapsed*Y+341*D+7);
            if(cold)Apply(a,Influence.Frost);
            a.Step(30*D-1);
            var b=Timeline.Copy(a);if(a.Digest()!=b.Digest())throw new Exception("before warm");
            _=b.Forecast();a.Step(1);b.Step(1);tests++;
            if(a.Digest()==b.Digest())continue;
            changes++;
            Console.WriteLine($"TRIBE frost={cold} priorYears={elapsed} queryChangesDigest=True control={Verify(a)} withQuery={Verify(b)}");
        }
        Console.WriteLine($"TRIBE_SUMMARY frost={cold} tested={tests} different={changes}");
    }
    foreach(var cross in new[]{true,false}){
        World Weather(int year,int query){
            var w=new World(seed,CivSettings.Partnership.Extend());
            w.Step(year*Y+(cross?341:100)*D+7);Apply(w,Influence.Frost);
            w.Step(30*D-1);
            if(!cross && !w.Confirm(w.PreviewSignal(2,0,0)))throw new Exception("signal");
            if(query==1)_=w.Industry(0,0,1);
            if(query==2)_=w.Forecast();
            w.Step(1);return w;
        }
        for(int yr=2;yr<=9;yr++){
            var a=Weather(yr,0);var b=Weather(yr,1);var c=Weather(yr,2);
            bool industry=a.Digest()==b.Digest(),forecast=a.Digest()==c.Digest();
            if(!industry || !forecast || yr==3){
                Console.WriteLine($"CACHE crossYear={cross} priorYears={yr} industryEqual={industry} forecastEqual={forecast} base={Verify(a)} industry={Verify(b)} forecast={Verify(c)}");
                if(!industry || !forecast)break;
            }
        }
    }
    foreach(int years in new[]{0,1})foreach(bool inspire in new[]{false,true}){
        var w=new World(seed,CivSettings.Partnership.Extend(7));if(years>0)w.Step(years*Y);
        if(inspire && !w.Confirm(w.PreviewInspire(0))){Console.WriteLine("INSPIRE unavailable");continue;}
        var slot=src.Save(w,"旧档"+years+inspire);string result;
        try {var migrated=dst.ImportChapter(src,slot,"接续"+years+inspire);result=dst.Load(migrated).Rules;}
        catch(Exception ex){result=ex.GetType().Name+" "+ex.Message;}
        Console.WriteLine($"IMPORT years={years} inspire={inspire} sourceIntact={src.Load(slot).Digest()==w.Digest()} result={result}");
    }
}
