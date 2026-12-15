using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Cosmos.Core;
using Godot;

public partial class Main
{
    private async Task VerifyRadio(string[] args, Func<string,Task> capture)
    {
        Check(_testing && _archivePath.Contains("test-runs"), "isolated radio saves");
        _archivePath = Path.Combine(_archivePath, "远汐来信");
        _store = null;
        _leftSlot = _rightSlot = _picked = null;
        _group = 0;
        string initial = _world.Digest();
        Press("origins"); Press("selectTide");
        await capture("远汐来信");
        Press("startOrigin");
        Check(_board == Board.Radio && !_skyTab && _world.Settings == CivSettings.FarTide && _world.Paused &&
            _world.Messages.Single() is { SentSeconds:0, ArrivalSeconds:275, FromPlanetId:2, ToPlanetId:3 }, "two industrial worlds");
        await capture("星际发信");
        string first = _world.Digest();
        Press("radioTrace");
        Check(_entry?.Radio?.Kind == "Send", "initial archive");
        Press("exitBoard"); Press("radio"); Press("radioSecond");
        Check(_world.Seconds == 1 && _world.Messages.Single().Status == "InFlight", "second in space");
        Press("radioNext");
        Check(_world.Seconds == 275 && _radioStep == 1 && _world.RadioRelations.Trust == 5, "delivery before vote");
        await capture("信号送达");
        string delivered = _world.Digest();
        Press("radioTrace");
        Check(_entry?.Radio?.Kind == "Deliver", "subday record refresh");
        Press("locate");
        Check(_body == 3 && Area == 4 && LifeView && _focus == 1, "locate distant observers");
        Press("radio"); Press("radioSave"); _saveName.Text = "远汐 · 已送达"; Press("newSave");
        var unread = _activeSlot!;
        Press("exitBoard"); Press("radio"); Press("radioNext");
        Check(_world.Seconds == World.YearSeconds && _world.Messages.Count == 2 &&
            _world.Messages[1] is { ReplyToId:1, DelaySeconds:1274, Status:"InFlight" }, "vote and return");
        Check(_radioStep == 2, "vote before viewing return");
        Press("radioStage3");
        await capture("回信在途");
        Press("radioStage2");
        Check(_radioStep == 2 && ConversationAt(0)!.Stages[2]?.Kind == "Reply", "why reply");
        await capture("议会表决");
        Press("radioStage3"); Press("radioNext");
        long receive = _world.Seconds;
        Check(receive == 31537274 && _world.RadioHistory.Count == 5 && _world.RadioRelations.Trust == 15 &&
            _world.RadioHistory.Last().Kind == "Receive", "returned and received exactly once");
        string replied = _world.Digest();
        await capture("回信送达");
        Press("radioTrace");
        await capture("回信追溯");
        foreach (var kind in new[] { "Return", "Reply", "Deliver", "Send" })
        {
            Press("link0");
            Check(_entry?.Radio?.Kind == kind, "path to origin " + kind);
        }
        await capture("发信源头");
        Press("locate"); Press("radio"); Press("radioSource");
        Check(_stationSelected && _body == 2 && _world.Digest() == replied, "first station without mutations");
        Press("stationLog"); Check(Project.Active && Project.LaunchYear == 0, "already built in this preset");
        Press("exitBoard"); Press("vault"); _saveName.Text = "远汐 · 已回信"; Press("newSave");
        var answer = _activeSlot!;
        TransferRadio(args, unread, answer, delivered, replied);
        Press("setRight"); SelectSaved(unread); Press("setLeft"); Press("compare"); Press("align");
        Check(_comparison?.Left.Digest() == replied && Store.Load(unread).Digest() == delivered, "align copy, no second reply");
        Press("replayRight"); Press("playLast");
        Check(_steps[_cursor].Kind == "Receive" && _playFrame!.Digest() == replied, "returned replay");
        await capture("信号重放");
        Press("shelf0"); SelectSaved(unread); Press("load"); Press("confirmArchive");
        Check(_world.Digest() == delivered && _world.Settings.Interstellar, "load before reply");
        Press("radio"); Press("radioNext"); Press("radioNext");
        Check(_world.Digest() == replied, "reply reproducible after real load");
        Press("exitBoard"); Press("reset"); Press("apply");
        Check(_world.Digest() == first && _board == Board.Radio, "restart tide");
        Press("exitBoard"); Press("speed2"); Tick(.2); Press("play"); Press("radio");
        Check(_world.Seconds == 2 * World.YearSeconds && _world.RadioHistory.Count == 5, "time acceleration");
        for (int i = 0; i < 4; i++) { Press($"radioStage{i}"); Check(_radioStep == i, "after fast forward"); }
        Press("exitBoard"); Press("origins"); Press("guardCouncil"); Press("startOrigin");
        Press("radioNext"); Press("radioNext");
        Check(_world.Messages.Count == 1 && _world.RadioRelations.Alert == 10 &&
            _world.RadioHistory.Last().Kind == "Silence" && !_keys["radioNext"].Visible, "cautious no reply");
        await capture("保持沉默");
        Press("radioSave"); _saveName.Text = "远汐 · 谨慎"; Press("newSave"); Press("setLeft");
        SelectSaved(answer); Press("setRight"); Press("compare"); Press("align");
        Check(_comparison is { Aligned:true } && _comparison.LastDifference.Contains("沉默"), "council comparison");
        await capture("议会对照");
        Press("exitBoard");
        await VerifySky(capture);
        VerifyRadioBoundaries();
        Press("origins"); Press("selectWinter"); Press("startOrigin");
        Check(_world.Digest() == initial && Council, "winter after tide");
        GD.Print($"M7_RADIO_OK   send=0   deliver=275   decision=31536000   receive={receive}   replies=1   silent=1   sky=3   hash={replied}");
    }

    private void VerifyRadioBoundaries()
    {
        // 两座城的起始预设不必相邻。收信后、年末表决前消亡的文明不能永远显示等待。
        int seed = _world.Seed;
        StartTide(seed, CivSettings.FarTide with { FirstTransmissionSeconds = 91 * World.YearSeconds - World.DaySeconds });
        Press("exitBoard");
        void Set(Preview command) => Check(_world.Confirm(command), "prepare interstellar boundary");
        Set(_world.PreviewLight(.60));
        Set(_world.PreviewOrbit(2, .8));
        Set(_world.PreviewOrbit(3, 2));
        _world.Step(91 * World.YearSeconds);
        Refresh();
        Press("radio");
        Check(ConversationAt(0) is {} thread && LostCouncil(thread) && !_keys["radioNext"].Visible &&
            thread.Stages[1]?.Kind == "Deliver" && thread.Stages[2] == null, "arrival without surviving council");
        Press("exitBoard");
        StartTide(seed, CivSettings.FarTide);
        Press("exitBoard");
        Set(_world.PreviewOrbit(2, 1.13));
        _world.Step(3 * World.YearSeconds);
        Set(_world.PreviewOrbit(2, 1));
        Check(_world.Settlements.Any(s => s.CivId == 0 && s.RegionId == 4), "second white bay site");
        for (int i = 0; i < 2; i++)
        {
            Set(_world.PreviewSignal(2, 4, 0));
            _world.FinishYear();
        }
        Refresh();
        Press("radio");
        Check(TrialRegion == 4 && _world.PendingSky(0)?.RegionId == 4, "question from second site");
        Press("skyOther"); Press("apply"); Press("radio"); Press("skyYear");
        Check(LatestSky?.Kind == "Different" && TrialRegion == 4, "keep current observation region");
        Press("skyAnswer");
        Check(_preview is { RegionId:4, WitnessCount:1 }, "retest at the original site");
        Press("apply"); Press("radio"); Press("skyYear");
        Check(LatestSky is { Kind:"Retest", RegionId:4, ReceivedPattern:0 }, "actual second site observation");
        Press("exitBoard");
        GD.Print("M7_EDGE_OK   lostCouncil=closed   repeatRegion=4   witness=1");
    }

    private async Task VerifySky(Func<string,Task> capture)
    {
        Press("origins"); Press("startOrigin"); Press("skyTab");
        await capture("地表试验");
        Press("skyAnswer"); Check(_preview is { IsSignal:true, Pattern:0 }, "first local pulse");
        await capture("首次闪光");
        Press("apply"); Press("radio"); Press("skyYear"); Press("skyAnswer"); Press("apply");
        Press("radio"); Press("skyYear");
        Check(_world.PendingSky(0) is { DueYear:3, ExpectedPattern:1 } && _world.SkyHistory.Count == 1, "station repeats after two observations");
        await capture("公开约定");
        Press("radioSave"); _saveName.Text = "白湾 · 等候"; Press("newSave");
        var slot = _activeSlot!;
        void Restore()
        {
            Press("exitBoard"); Press("vault"); SelectSaved(slot); Press("load"); Press("confirmArchive");
            Press("radio");
            Check(_skyTab && _world.PendingSky(0) != null, "open pending trial after restore");
        }
        Press("exitBoard"); Press("radio"); Press("skyAnswer");
        Check(_preview is { Pattern:1, WitnessCount:1 }, "expected local sequence");
        await capture("应约预览");
        Press("cancel"); Press("radio");
        Check(_world.Digest() == Store.Load(slot).Digest(), "cancel response unchanged");
        Press("skyAnswer"); Press("apply"); Press("radio"); Press("skyYear");
        Check(_world.SkyHistory.Last().Kind == "Matched" && _world.Messages.Count == 2, "match is local");
        await capture("按约回应");
        Press("skyEntry0"); Press("link0");
        Check(_entry?.Sky?.Kind == "Request" && _links.Length == 2, "two witnessed sources");
        await capture("约定依据");
        Press("link0"); Press("link0"); Check(_entry?.Oral != null, "to eyewitness");
        Restore();
        Press("skyOther"); Press("apply"); Press("radio"); Press("skyYear");
        Check(_world.SkyHistory.Last().Kind == "Different", "changed light");
        await capture("改发光序");
        Press("skyYear"); Check(_world.SkyHistory.Last().Kind == "Retest", "experiment repeated");
        Restore();
        Press("skyYear"); Check(_world.SkyHistory.Last().Kind == "Silent", "unanswered");
        await capture("未见回应");
        Press("exitBoard");
    }

    private void TransferRadio(string[] args, SaveSlot before, SaveSlot after, string delivered, string replied)
    {
        foreach (string mode in new[] { "--write-pair", "--read-pair" })
        {
            string? folder = args.SkipWhile(v => v != mode).Skip(1).FirstOrDefault();
            if (folder == null) continue;
            string dir = Path.Combine(folder, "远汐来信");
            var store = new SaveStore(dir);
            if (mode == "--write-pair")
            {
                Directory.CreateDirectory(dir);
                foreach (var slot in new[] { before, after }) File.Copy(Store.PathFor(slot.Id), store.PathFor(slot.Id));
                GD.Print("M7_HANDOFF_WRITE   delivered+replied");
            }
            else
            {
                var copies = store.List().Select(slot => store.Load(slot)).OrderBy(w => w.Seconds).ToArray();
                Check(copies.Length == 2 && copies[0].Digest() == delivered && copies[1].Digest() == replied, "fresh process radio load");
                copies[0].RunTo(copies[1].Seconds);
                Check(copies[0].Digest() == replied && copies[0].Messages.Count == 2, "no repeated transmission in fresh process");
                GD.Print($"M7_HANDOFF_READ   delivered={delivered}   replied={replied}");
            }
        }
    }
}
