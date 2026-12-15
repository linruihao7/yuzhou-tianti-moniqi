using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HP=HavenKit.Part;
using HV=HavenKit.View;

public partial class Main
{
    private void HavenCouncil()
    {
        var a=CityLife;
        HavenText(a.Autonomous?"地方议会已自治":a.Cooperation?"与母港合作中":"等待议会表决",214,19,VPaper);
        HavenText((a.Representation?"地方有议席":"地方暂无议席")+"    ·    "+(a.Signal?"通信畅通":"通信中断"),249,15,VSea);
        HavenLink("route","当前方向    "+HavenRoutes[(int)a.Route]+"    ›",34,278,334,VActive);
        if(a.Letters.Count>0)
        {
            _havenLetter=Math.Clamp(_havenLetter,0,a.Letters.Count-1);
            var mail=a.Letters[a.Letters.Count-1-_havenLetter];
            string type=mail.Pact switch{HavenPact.Appeal=>"求援",HavenPact.Charter=>"自治",_=>"恢复合作"};
            HavenText($"第 {mail.Id} 封信    ·    {type}   /   "+(mail.Failure!=""?"失联":mail.Adopted!=0?"已生效":mail.Received!=0?"待表决":"传递中"),353,17,VGold);
            HavenText($"{HavenPlace(mail.From)} → {HavenPlace(mail.To)}    旧合同 {mail.Contracts} 份",385,15);
            HavenText($"寄出  {HavenTime(mail.Sent)}    {(mail.Received==0?"预计":"收到")}  {HavenTime(mail.Received==0?mail.Due:mail.Received)}",418,14);
            HavenText(mail.Failure!=""?mail.Failure:mail.Text,452,14,VMist);
            if(mail.Adopted>0)HavenText("生效  "+HavenTime(mail.Adopted),485,15,VSea);
            if(a.Letters.Count>1)HavenLink("letter","另一封信",34,548,162);
        }
        else
        {
            HavenText("还没有需要跨星球表决的议案。",370,16,VMist);
            HavenText("当补给中断，议会将评估库存和",415,15);
            HavenText("代表权，选择求援或自治。",443,15);
        }
        HavenLink("intervene","改变条件",205,548,163,VActive);
    }
    private void HavenPreference()
    {
        var a=CityLife;
        HavenText("发展方向    /    "+HavenRoutes[(int)a.Route],213,19,VPaper);
        if(a.Choices.LastOrDefault() is {} choice)
        {
            HavenText("上次表决    "+HavenTime(choice.At)+"    ·    分值越高越优先",248,14,VMist);
            int row=0;
            foreach(var c in choice.Candidates.OrderByDescending(v=>v.Score))
            {
                float y=285+36*row++;
                Caption(HavenRoutes[(int)c.Route],35,y,14,c.Route==a.Route?VGold:VPale,83);
                Caption(c.Score.ToString(),128,y,15,VSea,46);
                Caption(c.Reason,175,y,14,VMist,191);
            }
        }
        HavenLink("council","查看来信",34,548,162);HavenLink("intervene","改变条件",205,548,163,VActive);
    }
    private void HavenIntervene()
    {
        var a=CityLife;
        HavenText("改变条件   /   "+(a.Supply?"母星通航":"母星停航"),213,18,VPaper);
        HavenText("点击切换。运价按 0 到 9 循环调整。",247,14,VMist);
        string[] tags=["母星航线","维生舱","水源","单位运价","地方议席","通信","零件补给","供电","深空观测","生态保护"];
        int i=0;
        foreach(var ctl in Enum.GetValues<HavenControl>())
        {
            int setting=HavenSetting(a,ctl);
            string state=ctl==HavenControl.Freight?setting.ToString():setting==1?"开":"关";
            HavenLink("set/"+ctl,tags[i]+"   ·   "+state,34+i%2*171,273+i/2*50,163,setting!=0?VActive:0);
            i++;
        }
        HavenLink("port","查看供需",34,548,162);HavenLink("council","查看议案",205,548,163);
    }
}
