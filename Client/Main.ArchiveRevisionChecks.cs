using Cosmos.Core;
using Godot;
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;

public partial class Main
{
    // The harness prepares fixtures in a new test profile, outside live save directories.
    private void CheckRevisionArchives()
    {
        Check(_testing && DisplayServer.GetName()=="headless" && AudioServer.GetDriverName()=="Dummy","isolated revision check");
        Check(ProjectSettings.GetSetting("application/config/version").AsString()==World.BuildVersion,"app version");
        var input=ProjectSettings.GlobalizePath("user://revision-fixture");
        var sources=new Dictionary<string,(SaveStore Store,SaveSlot Slot)>();
        var originals=new Dictionary<string,string>();
        static string Hash(string path)
        {
            using var stream=File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(stream));
        }
        foreach(string name in new[]{"saves-passage","saves-paths","saves-orbital","saves-survey","saves-station","saves-ice","saves-forge","saves-haven","saves-lake"})
        {
            var target=Path.Combine(_archivePath,name);
            Directory.CreateDirectory(target);
            foreach(var file in Directory.GetFiles(Path.Combine(input,name),"*.json"))
                File.Copy(file,Path.Combine(target,Path.GetFileName(file)));
            var original=EarlierStore(target);
            foreach(var slot in original.List())
            {
                Check(slot.Valid,"old fixture "+slot.Name);
                sources.Add(slot.RevisionId,(original,slot));
                string path=original.PathFor(slot.Id);
                originals.Add(path,Hash(path));
            }
        }
        Check(sources.Count==220 && Store.List().Count==0,"fixture count");
        ImportEarlierChapters();
        ImportEarlierChapters();
        var branches=Store.List();
        Check(branches.Count==sources.Count && branches.Select(b=>b.ParentRevisionId).Distinct().Count()==sources.Count,"repeat scan");
        var maps=new HashSet<StoryMap>();
        int upgraded=0,midyear=0,orbital=0,survey=0,station=0,stationUpgrade=0,ice=0,forge=0,haven=0,havenUpgrade=0;
        int lake=0,lakeUpgrade=0;
        foreach(var branch in branches)
        {
            var (src,slot)=sources[branch.ParentRevisionId];
            var old=src.Load(slot);
            var w=Store.Load(branch);
            Check(branch.ParentId==slot.Id && branch.BranchId!=slot.BranchId && branch.Id!=slot.Id &&
                w.Seconds==old.Seconds && w.NextCommandId==old.NextCommandId &&
                w.AnnualDigests.SequenceEqual(old.AnnualDigests) && w.Scene==old.Scene && branch.Kind=="Branch",
                "inherited history "+slot.Name);
            long end=w.Seconds+World.YearSeconds;
            if(slot.Rules=="S1.0")
            {
                var mission=old.WeatherSatellite??throw new InvalidDataException("初轨样档缺少气象星订单。");
                Check(w.Digest()==old.Digest() && branch.Format==14 && branch.Rules==slot.Rules &&
                    w.HasOrbital && !w.HasSurvey && w.WeatherSatellite?.Order==mission.Order &&
                    w.NextWeatherEvent==old.NextWeatherEvent,"orbital replay "+slot.Name);
                end=mission.Order.Ordered+9*World.YearSeconds;
                orbital++;
            }
            else if(slot.Rules=="S1.1")
            {
                var mission=old.WeatherSatellite??throw new InvalidDataException("巡天样档缺少气象星订单。");
                Check(w.Digest()==old.Digest() && branch.Format==15 && branch.Rules==slot.Rules &&
                    w.HasSurvey && !w.HasStation && w.WeatherSatellite?.Order==mission.Order &&
                    w.NextSurveyEvent==old.NextSurveyEvent && w.SurveyHistory.SequenceEqual(old.SurveyHistory) &&
                    w.SurveyMail.SequenceEqual(old.SurveyMail),"survey replay "+slot.Name);
                end=mission.Order.Ordered+9*World.YearSeconds;
                survey++;
            }
            else if(slot.Rules=="S2.0")
            {
                var port=old.Outpost??throw new InvalidDataException("合港样档缺少空间站。");
                bool eligible=old.Seconds==port.ProposedAt+World.YearSeconds;
                Check(w.HasStation && w.Outpost is {} copy && copy.Id==port.Id && copy.Orders.SequenceEqual(port.Orders) &&
                    copy.Reports.SequenceEqual(port.Reports) && w.NextStationEvent==old.NextStationEvent &&
                    w.StationHistory.SequenceEqual(old.StationHistory),"station replay "+slot.Name);
                if(eligible)
                {
                    Check(w.HasEmber && w.Paused && branch.Format==21 && branch.Rules=="S7.0" &&
                        w.Settings.History?.Previous==old.Settings.History,"station upgrade "+slot.Name);
                    stationUpgrade++;
                }
                else
                {
                    Check(!w.HasIce && w.Digest()==old.Digest() && branch.Format==16 && branch.Rules==slot.Rules,
                        "station retained "+slot.Name);
                    station++;
                }
                end=port.ProposedAt+370*World.DaySeconds;
            }
            else if(slot.Rules=="S3.0")
            {
                var mission=old.Ice??throw new InvalidDataException("探冰样档缺少考察航次。");
                Check(w.HasIce && !w.HasForge && branch.Format==17 && branch.Rules==slot.Rules &&
                    w.Digest()==old.Digest() && w.NextIceEvent==old.NextIceEvent && w.Ice is {} copy &&
                    copy.Order==mission.Order && copy.Phase==mission.Phase && copy.Route.SequenceEqual(mission.Route) &&
                    copy.Reports.SequenceEqual(mission.Reports) && copy.History.SequenceEqual(mission.History),
                    "ice replay "+slot.Name);
                end=mission.Start+220*World.DaySeconds;
                ice++;
            }
            else if(slot.Rules=="S4.0")
            {
                var works=old.Forge??throw new InvalidDataException("锻星样档缺少工业记录。");
                Check(w.HasForge && !w.HasHaven && branch.Format==18 && branch.Rules==slot.Rules &&
                    w.Digest()==old.Digest() && w.NextForgeEvent==old.NextForgeEvent && w.Forge is {} copy &&
                    copy.Hull==works.Hull && copy.Phase==works.Phase && copy.History.SequenceEqual(works.History) &&
                    copy.Pieces.SequenceEqual(works.Pieces),"forge replay "+slot.Name);
                ContinueForgeFixture(w,slot.Name);
                end=w.Seconds;
                forge++;
            }
            else if(slot.Rules=="S5.0")
            {
                var city=old.Haven??throw new InvalidDataException("旋城样档缺少人口档案。");
                Check(w.Haven is {} copy && city.Id==copy.Id && city.Start==copy.Start &&
                    w.NextHavenEvent==old.NextHavenEvent && city.History.SequenceEqual(copy.History) &&
                    city.Letters.SequenceEqual(copy.Letters) && city.Balances.SequenceEqual(copy.Balances) &&
                    city.Flights.Count==copy.Flights.Count && city.Active==copy.Active,"haven history "+slot.Name);
                if(slot.Name is "旋城 三代 13870" or "旋城 断件 1095")
                {
                    Check(w.HasEmber && w.Lake==null && w.Paused && w.NextLakeEvent==old.Seconds+1 &&
                        branch.Format==21 && branch.Rules=="S7.0" &&
                        w.Settings.History?.Previous==old.Settings.History,"haven upgrade "+slot.Name);
                    havenUpgrade++;
                }
                else
                {
                    Check(!w.HasLake && w.Digest()==old.Digest() && branch.Format==19 && branch.Rules==slot.Rules,
                        "haven retained "+slot.Name);
                    haven++;
                }
                ContinueHavenFixture(w,slot.Name);
                end=w.Seconds;
            }
            else if(slot.Rules=="S6.0")
            {
                var before=old.Lake??throw new InvalidDataException("湖岸样档缺少工程记录。");
                Check(w.Lake is {} after && before.Id==after.Id && before.History.SequenceEqual(after.History) &&
                    before.Years.SequenceEqual(after.Years) && before.Moves.SequenceEqual(after.Moves) &&
                    before.Flight?.Leg==after.Flight?.Leg && w.NextLakeEvent==old.NextLakeEvent &&
                    slot.LakeFocus!=null && branch.LakeFocus==slot.LakeFocus && branch.EmberFocus==null,
                    "lake history "+slot.Name);
                // Both 100-year endpoints still have a Passage journey in flight.
                if(slot.Name is "自然 第1年" or "自然 第10年" or "自然 第50年" or "停机 第50年")
                {
                    Check(w.HasEmber && w.Ember==null && w.Paused && w.NextEmberEvent==old.Seconds+1 &&
                        branch.Format==21 && branch.Rules=="S7.0" && w.Settings.History?.Previous==old.Settings.History,
                        "lake upgrade "+slot.Name);
                    lakeUpgrade++;
                }
                else
                {
                    Check(!w.HasEmber && w.Digest()==old.Digest() && branch.Format==20 && branch.Rules==slot.Rules,
                        "lake retained "+slot.Name);
                    ContinueLakeFixture(w,slot.Name);
                    end=w.Seconds;
                    lake++;
                }
            }
            else if(w.Scene!=StoryMap.Ordinary)
            {
                Check(w.Digest()==old.Digest() && w.Rules==old.Rules,"story replay "+slot.Name);
                maps.Add(w.Scene);
            }
            else if((old.Seconds-old.SocialEpoch)%World.YearSeconds!=0)
            {
                Check(w.Digest()==old.Digest() && w.Rules==old.Rules && !w.HasOrbital,"mid-year replay "+slot.Name);
                midyear++;
            }
            else
            {
                Check(w.HasEmber && branch.Format==21 && branch.Rules=="S7.0",
                    "upgraded rules "+slot.Name);
                upgraded++;
            }
            w.RunTo(end);
            if(slot.Rules!="S6.0" || w.HasEmber)
                Check(Timeline.Copy(w).Digest()==w.Digest(),"continue "+slot.Name);
            string path=src.PathFor(slot.Id);
            Check(Hash(path)==originals[path],"source changed "+slot.Name);
            string original=old.Digest();
            // Verify the original schedule even when a safe year boundary
            // allows the new branch to change rules.
            if(slot.Rules=="S2.0")
            {
                old.RunTo(end);
                if(!w.HasLake)Check(old.Digest()==w.Digest(),"station continuation "+slot.Name);
                GD.Print($"STATION_SOURCE {slot.Name} source_sha256={originals[path]} original={original} replay={old.Digest()} branch={branch.Rules}");
            }
            if(slot.Rules=="S5.0")
            {
                ContinueHavenFixture(old,slot.Name);
                if(!w.HasLake)Check(old.Digest()==w.Digest(),"haven continuation "+slot.Name);
                GD.Print($"HAVEN_SOURCE {slot.Name} source_sha256={originals[path]} original={original} replay={old.Digest()} branch={branch.Rules}");
            }
            if(slot.Rules=="S6.0")
            {
                ContinueLakeFixture(old,slot.Name);
                if(!w.HasEmber)Check(old.Digest()==w.Digest() && old.AnnualDigests.SequenceEqual(w.AnnualDigests),
                    "lake continuation "+slot.Name);
                GD.Print($"LAKE_SOURCE {slot.Name} source_sha256={originals[path]} original={original} replay={old.Digest()} branch={branch.Rules}");
            }
            GD.Print($"BRANCH {slot.Name} {slot.Rules} -> {branch.Rules} second={slot.Seconds} source_sha256={originals[path]} replay={w.Digest()} original={original}");
        }
        Check(maps.Count==8 && upgraded==3 && midyear==1 && orbital==14 && survey==23 &&
            station==29 && stationUpgrade==1 && ice==27 && forge==42 && haven==33 && havenUpgrade==2 &&
            lake==33 && lakeUpgrade==4,"old edition filter");
        GD.Print($"REVISION_ARCHIVE_OK version={World.BuildVersion} rules={Chapter.Rules(World.ReleaseChapter)} format={Chapter.Format(World.ReleaseChapter)} stories=8 upgraded={upgraded+stationUpgrade+havenUpgrade+lakeUpgrade} retainedMidYear={midyear} retainedOrbital={orbital} retainedSurvey={survey} retainedStation={station} upgradedStation={stationUpgrade} retainedIce={ice} retainedForge={forge} retainedHaven={haven} upgradedHaven={havenUpgrade} retainedLake={lake} upgradedLake={lakeUpgrade} duplicates=0");
    }

    private static void ContinueLakeFixture(World w,string name)
    {
        var lake=w.Lake!;
        if(lake.Policy==3)
        {
            w.SetLake(LakeControl.Policy,name=="湖岸 自然起点"?0:1);
            if(name=="湖岸 停机起点")w.SetLake(LakeControl.Sunset,1);
        }
        w.RunTo(lake.Start+100*World.YearSeconds);
    }

    // Replay the remainder of the five published S5 routes. All other
    // council changes already precede the corresponding saved instants.
    private static void ContinueHavenFixture(World w,string name)
    {
        long start=w.Haven!.Start;
        string route=name.Split(' ')[1];
        switch(route)
        {
            case "失联":
                w.RunTo(start+1600*World.DaySeconds);
                w.SetHaven(HavenControl.Signal,1);
                break;
            case "改线":
                w.RunTo(start+550*World.DaySeconds);
                w.SetHaven(HavenControl.Freight,9);
                break;
        }
        int days=route switch
        {
            "三代"=>60*365, "断件"=>3400, "复工"=>6100, "失联"=>2400, "改线"=>1700,
            _=>throw new InvalidDataException("未知旋城样档。"+name)
        };
        w.RunTo(start+days*World.DaySeconds);
    }

    // The four interrupted S4 branches each have a single outstanding
    // instruction. Reapply it on the same day as the published ForgeProof.
    private static void ContinueForgeFixture(World w,string name)
    {
        (ForgeControl Key,int Days)? resume=name.Split(' ')[1] switch
        {
            "停炉"=>(ForgeControl.Power,8),
            "满仓"=>(ForgeControl.Warehouse,22),
            "缺动力"=>(ForgeControl.Engine,30),
            "电梯停电"=>(ForgeControl.Power,12),
            _=>null
        };
        if(resume is {} order)
        {
            w.Step(order.Days*World.DaySeconds);
            w.SetForge(order.Key,1);
        }
        var works=w.Forge!;
        while(!works.Finished && w.Seconds<works.Start+300*World.DaySeconds)w.Step(World.DaySeconds);
        if(!works.Finished)throw new InvalidDataException("锻星旧档未能完成原定任务。"+name);
    }
}
