namespace Cosmos.Core;

public sealed partial class World
{
    private void AdvanceScout()
    {
        var scout=Survey(OrbitalPart.Scout)!;
        if(Seconds==scout.Release)
        {
            // Same address and consignment, new permanent part id. No
            // destination inventory is credited for orbital insertion.
            var probe=new SurveyCraft(scout.Order,OrbitalPart.Probe,scout.Target,scout.Launch,scout.Arrival,0,1)
            {
                Parent=scout.Id,Release=Seconds,Status="独立接近"+Bodies[scout.Target].Name
            };
            scout.Parts-=probe.Parts;
            scout.Status="已释放探测器";
            _surveyFleet.Add(probe);
            _surveyTransit=scout.Arrival;
            SurveyNote(scout.Id,"探路船释放一份子载荷，沿原航路继续飞越。");
            SurveyNote(probe.Id,"绕飞探测器脱离母船，独立修正入轨方向。");
            return;
        }
        _surveyTransit=long.MaxValue;
        var child=Survey(OrbitalPart.Probe)!;
        string target=Bodies[child.Target].Name;
        scout.Status="飞越"+target;
        child.Status="绕行"+target;
        SurveyNote(scout.Id,scout.Status+"，完成母船任务。");
        SurveyNote(child.Id,child.Status+"，等待向母港报平安。");
        QueueSurveyLetter(child,-1);
    }

    private void ScanSurvey()
    {
        var mapper=Survey(OrbitalPart.Mapper)!;
        _surveyScan=long.MaxValue;
        if(mapper.RetiredAt!=0||Survey(OrbitalPart.Radio) is not {RetiredAt:0})return;
        var regions=Regions(mapper.Home);
        if(ChartedRegions>=regions.Count)return;
        if(mapper.Active)
        {
            int region=(mapper.Order.Source.Region+ChartedRegions)%regions.Count;
            QueueSurveyLetter(mapper,region);
            SurveyNote(mapper.Id,$"采集{regions[region].Name}的水域与地形，图件留在星上。");
        }
        _surveyScan=Seconds+28*DaySeconds;
    }
    private void QueueSurveyLetter(SurveyCraft sender,int region)
    {
        _surveyMail.Add(new(_surveyMail.Count+1,sender.Id,region,Seconds));
        _surveyRelay=Math.Min(_surveyRelay,Seconds+DaySeconds);
    }
    private static long MailStep(SurveyLetter letter)=>
        letter.Decoded>0||letter.Failure.Length>0?long.MaxValue:
        letter.Sent==0?letter.Measured+DaySeconds:letter.Received==0?letter.Due:letter.Received+DaySeconds/2;
    private void AdvanceSurveyMail()
    {
        _surveyRelay=long.MaxValue;
        var radio=Survey(OrbitalPart.Radio)!;
        for(int i=0;i<_surveyMail.Count;i++)
        {
            var mail=_surveyMail[i];
            if(MailStep(mail)==Seconds)
            {
                var sender=Survey(mail.Sender.Part)!;
                bool online=radio.Active;
                if(mail.Sent==0)
                {
                    if(!online||!sender.Active)
                        mail=mail with{Failure="星上设备停机，未能发出"};
                    else
                    {
                        // Signals travel at the existing light speed. The
                        // relay also needs one fixed ground handling slot.
                        var a=Position(sender.Target);var b=Position(radio.Home);
                        double path=sender.Target==radio.Home?
                            (sender.Position(Seconds)-radio.Position(Seconds)).Length/24000:
                            Math.Sqrt(Math.Pow(a.X-b.X,2)+Math.Pow(a.Y-b.Y,2));
                        mail=mail with{Sent=Seconds,Distance=path,Due=Seconds+DaySeconds+TravelSeconds(path)};
                        SurveySent++;
                        SurveyNote(radio.Id,$"通信星接力转发第 {mail.Number} 封信，抵达时刻已锁定。");
                    }
                }
                else if(mail.Received==0)
                {
                    if(!online||!Receiving||SurveyPort() is not {} port||!GroundStationReady(port))
                        mail=mail with{Failure=!online?"通信星停机，错过下传窗口":"地面站未能接收"};
                    else
                    {
                        mail=mail with{Received=Seconds};
                        SurveyReceived++;
                        SurveyNote(radio.Id,$"母港已签收第 {mail.Number} 封信，等待解译。");
                    }
                }
                else if(SurveyPort()==null)
                    mail=mail with{Failure="原港停用，未能解译"};
                else
                {
                    mail=mail with{Decoded=Seconds};
                    sender.KnownAt=Seconds;
                    if(mail.Region>=0)
                    {
                        var region=Regions(sender.Home)[mail.Region];
                        _surveyCharts.Add(new(sender.Home,region.Id,region.Name,region.Water,region.Capacity,mail.Measured,Seconds,mail.Number));
                        SurveyNote(sender.Id,$"{region.Name}图件入档，已勘图 {ChartedRegions} 区。");
                    }
                    else SurveyNote(sender.Id,$"母港确认探测器已绕行{Bodies[sender.Target].Name}。");
                }
                if(mail.Failure.Length>0)
                    SurveyNote(radio.Id,$"第 {mail.Number} 封信中断，{mail.Failure}。");
                _surveyMail[i]=mail;
            }
            _surveyRelay=Math.Min(_surveyRelay,MailStep(mail));
        }
    }
}
