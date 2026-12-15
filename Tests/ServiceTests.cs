using Cosmos.Core;

namespace Cosmos.Tests;

internal static partial class Program
{
    private static string IndustryServices()
    {
        static SiteWork At(World w, int kind) =>
            w.Industry(0, 0, kind) ?? throw new InvalidOperationException($"白湾尚无{FieldNetwork.Names[kind]}");
        static World Close(World source, int kind)
        {
            var branch = Timeline.Copy(source);
            Check(branch.SetRoadClosed(0, 0, kind, true) && At(branch, kind).Closed,
                $"{FieldNetwork.Names[kind]}封路");
            return branch;
        }
        static World Reopen(World source, int kind)
        {
            var branch = Timeline.Copy(source);
            Check(branch.SetRoadClosed(0, 0, kind, false) && !At(branch, kind).Closed,
                $"{FieldNetwork.Names[kind]}复通");
            return branch;
        }
        static int Points(SiteWork site) => site.Workers.Where(p => !p.Driver).Sum(p => p.Contribution);
        static int Absent(SiteWork site) => site.Workers.Count(p => p.Sick);

        // Same harvest, city and population. Change just one service at a time.
        var normal = new World(Seed, CivSettings.Partnership);
        Submit(normal, normal.PreviewLight(1.12));
        var plant = Close(normal, 5);
        var clinic = Close(normal, 6);
        var hub = Close(normal, 4);
        foreach (var world in new[] { normal, plant, clinic, hub }) world.RunTo(Year - 1);
        Check(At(normal, 5).Delivered > 0 && At(plant, 5) is { Delivered: 0, Stock: > 0 }, "电站有产出但未送达");
        Check(At(normal, 6).Delivered > 0 && At(clinic, 6).Patients > At(normal, 6).Patients, "巡诊停运积压待诊患者");
        Check(At(normal, 4).Delivered > 0 && At(hub, 4).Delivered == 0, "货运枢纽未完成调运");
        foreach (var world in new[] { normal, plant, clinic, hub }) world.Step(1);
        var restoredPlant = Reopen(plant, 5);
        var restoredClinic = Reopen(clinic, 6);
        var restoredHub = Reopen(hub, 4);
        foreach (var world in new[] { normal, plant, clinic, hub, restoredPlant, restoredClinic, restoredHub })
            world.RunTo(2 * Year - 1);
        var usual = At(normal, 2);
        var dark = At(plant, 2);
        var ill = At(clinic, 2);
        var reduced = At(hub, 2);
        Check(usual.Produced > 0 && dark.Power < usual.Power && dark.Produced < usual.Produced,
            "缺少上年电力交付，次年矿料实产下降");
        Check(Absent(ill) > Absent(usual) && Points(ill) < Points(usual) && ill.Produced < usual.Produced,
            "缺诊引发病休，工分和实产同步减少");
        Check(ill.Workers.Where(p => p.Sick).All(p => p.WorkDays == 0 && p.Contribution == 0),
            "病休班组不记工时或工分");
        Check(reduced.Runs < usual.Runs && reduced.Trips < usual.Trips, "货运枢纽停运会减少矿车班次与实际到达趟数");
        Check(At(restoredPlant, 5).Delivered > 0 && At(restoredHub, 4).Delivered > 0 &&
              At(restoredClinic, 6).Patients < At(clinic, 6).Patients, "恢复服务后有供电、调运及患者复诊");
        foreach (var world in new[] { restoredPlant, restoredHub, restoredClinic }) world.RunTo(3 * Year - 1);
        Check(At(restoredPlant, 2).Power > dark.Power && At(restoredPlant, 2).Produced > dark.Produced,
            "重新供电恢复矿业生产");
        Check(Absent(At(restoredClinic, 2)) < Absent(ill) && Points(At(restoredClinic, 2)) > Points(ill) &&
              At(restoredClinic, 2).Produced > ill.Produced, "复诊后工人返岗并恢复生产");
        Check(At(restoredHub, 2).Trips > reduced.Trips, "枢纽复通后恢复矿车班次");

        // A full warehouse can stop production. Zero new output in that year
        // must not be mistaken for successful delivery on a still-closed route.
        for (int y = 3; y <= 6; ++y)
        {
            foreach (var world in new[] { normal, plant, hub }) world.RunTo(y * Year - 1);
            Check(At(plant, 5).Delivered == 0 && At(plant, 2).Produced < At(normal, 2).Produced,
                $"第 {y} 年持续封路不能自行复电");
            Check(At(hub, 4).Delivered == 0 && At(hub, 2).Runs < At(normal, 2).Runs,
                $"第 {y} 年货运满仓不能自行恢复班次");
        }

        // A cold start triggers relief. Keep the clinic inaccessible on both branches.
        var relief = Close(new World(Seed, CivSettings.Partnership), 6);
        var isolated = Close(relief, 3);
        foreach (var world in new[] { relief, isolated }) world.RunTo(Year - 1);
        int assisted = At(relief, 3).Delivered;
        Check(assisted > 0 && At(isolated, 3).Delivered == 0 &&
              At(relief, 6).Patients < At(isolated, 6).Patients, "应急救援抵达后待诊人数下降");
        foreach (var world in new[] { relief, isolated })
        {
            world.Step(1);
            Submit(world, world.PreviewLight(1.12));
            world.RunTo(2 * Year - 1);
        }
        Check(Absent(At(relief, 2)) < Absent(At(isolated, 2)) && At(relief, 2).Produced > At(isolated, 2).Produced,
            "救援提高次年出勤和收成恢复后的矿料产出");

        // Block the new campus before the first sample can leave the grounds.
        var campus = Timeline.ReplayAt(normal, 4 * Year + 40 * Day);
        var hold = Close(campus, 7);
        int project = hold.Development(0).ProjectId, progress = hold.Development(0).Progress;
        foreach (var world in new[] { campus, hold }) world.RunTo(5 * Year);
        Check(At(campus, 7).LastDelivered > 0 && At(hold, 7).LastDelivered == 0 &&
              campus.Development(0).Progress > progress && hold.Development(0).Progress == progress &&
              hold.Development(0).ProjectId == project, "研究样本未送达，轨道工程保留原进度");
        var resumed = Reopen(hold, 7);
        resumed.RunTo(6 * Year);
        Check(At(resumed, 7).LastDelivered > 0 && resumed.Development(0).Progress > progress,
            "样本送达后继续在研项目");

        // A small colony has vacancies. Keep population fixed so its extra shift
        // can only come from the previous year's arriving technicians.
        static SiteWork Port(World world) => world.Industry(0, 4, 8)
            ?? throw new InvalidOperationException("南谷没有建成星际港");
        var port = new World(Seed, CivSettings.FarTide with
        {
            ValleyCapacity = 156, NaturalPopulation = false, BayStock = 0, BayPreference = 1
        });
        Submit(port, port.PreviewOrbit(2, 1.1));
        Equal(156, Row(port.FinishYear(), 0, 4).FinalPopulation, "南谷新城实际由白湾迁入");
        Submit(port, port.PreviewOrbit(2, 1));
        port.RunTo(2 * Year);
        var grounded = Timeline.Copy(port);
        Check(grounded.SetRoadClosed(0, 4, 8, true), "封闭南谷星港道路");
        foreach (var world in new[] { port, grounded }) world.RunTo(3 * Year);
        int helpers = Port(port).IncomingSupport;
        Check(Port(port).LastDelivered > 0 && helpers > 0 &&
              Port(grounded) is { LastDelivered: 0, IncomingSupport: 0 }, "星际港按上年抵达旅客提供技术支援");
        Check(grounded.SetRoadClosed(0, 4, 8, false), "南谷星港恢复通行");
        foreach (var world in new[] { port, grounded }) world.RunTo(4 * Year - 1);
        Equal(Port(grounded).Workers.Length + helpers, Port(port).Workers.Length, "技术支援释放等量本地工人");
        Check(Port(port).Produced > Port(grounded).Produced, "临时支援实际提高缺员港口的客运能力");
        Equal(port.Civilizations[0].Population, grounded.Civilizations[0].Population, "访客不重复计入常住人口");
        grounded.Step(1);
        Check(Port(grounded).LastDelivered > 0 && Port(grounded).IncomingSupport > 0, "复航后下一年恢复技术支援");
        SameState(grounded, Timeline.Copy(grounded), "星际港封路与复航逐条重演");
        return $"白湾正常产矿 {usual.Produced} 份，断电后 {dark.Produced} 份，缺诊后 {Absent(ill)} 人病休，枢纽停运使矿车由 {usual.Trips} 趟降至 {reduced.Trips} 趟。另核对 {assisted} 份救援、科研停复工和星港 {helpers} 个支援岗位。";
    }
}
