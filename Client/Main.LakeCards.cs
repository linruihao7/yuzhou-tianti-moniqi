using Cosmos.Core;
using Godot;
using System;
using System.Linq;
using LP=LakeKit.Part;
using LV=LakeKit.View;

public partial class Main
{
    private void LakeClimateCard()
    {
        var a=Basin;
        var r=_lakeDetails?a.Dry:a.Region;
        LakeText(_lakeDetails?"背风旱谷  ·  无原生水":r.Lake?"新湖  ·  已连续满足水热条件":a.Receded>0?"冰湖回退  ·  保留原来湖岸":"冰原  ·  等待多年融水",270,1,17,VGold);
        LakeRow(307,"积温 / 冰线",$"{r.Heat}    /    {r.IceLine}");
        LakeRow(340,"冰 / 液态水",$"{r.Ice}    /    {r.Water} 份",VSea);
        LakeRow(373,"湿度 / 云量",$"{r.Humidity}    /    {r.Cloud}");
        LakeRow(406,"植被 / 耕作",$"{r.Green}    /    {r.Crops}");
        LakeRow(439,"适居 / 原生生态",$"{r.Habitable}    /    {r.Native}");
        LakeRow(472,"大气 / 暴露",$"{r.Atmosphere}    /    {r.Exposure}");
        LakeText(_lakeDetails?"旱谷不接收运冰。只增加日照不会生出湖水。":$"湖岸范围 {r.Shore}    ·    地貌修订 {r.Revision}",504,2,14,VMist);
        LakeButton("more",_lakeDetails?"返回湖盆":"看旱谷数据",0,546,_lakeDetails);
        LakeButton("tab/4","看议会决议",1,546,true);
    }
    private void LakeOrbitCard()
    {
        var a=Basin;
        var r=a.Region;
        string beam=r.Diverted>0?$"− 调出 {r.Diverted}":$"＋ 反射 {r.Reflected}";
        LakeText($"照度 {r.Light}  ·  入射 {r.Input} − 遮挡 {r.Shadow} {beam}",268,1,14,VSea);
        var asset=a.Building;
        void Link(int col,int row,LP part,int n)
        {
            bool building=asset!=null&&EquipmentPart(asset.Kind)==part;
            int i=building?asset!.Index:_lakeFocus==part&&n>0?(_lakeIndex+1)%n:0;
            string title=LakeNames[(int)part]+(building?"  施工":n>0?$"  {i+1}/{n}":"  待建");
            if(building||n>0)LakeButton($"focus/{part}/{i}",title,col,294+row*43,_lakeFocus==part);
            else Caption(title,105+154*col,312+row*43,14,VMist,139,true);
        }
        Link(0,0,LP.Mirror,a.Mirrors);Link(1,0,LP.Shade,a.Shades);
        Link(0,1,LP.Coil,a.Coils);Link(1,1,LP.Belt,a.Segments);
        string aim=a.Aim switch{1=>"旱谷",2=>"背离地面",_=>"湖盆"};
        LakeButton($"set/Aim/{(a.Aim+1)%3}","朝向 · "+aim,0,380,a.Facing);
        ToggleLake(LakeControl.Sunshade,a.Sunshade,"遮阳",1,380);
        ToggleLake(LakeControl.Shield,a.Shield,"防护",0,423);
        LakeButton($"set/Grid/{(a.Grid?0:1)}",a.Grid?"接通第三段":"断开第三段",1,423,a.Grid);
        string effect=a.MirrorOn?(a.Facing?"照射"+aim:"背面无反光"):"镜面离线";
        LakeText($"{effect}    ·    "+(a.Aurora?"磁暴极光":a.Storm?"磁暴":"磁场平稳"),482,1,15,VGold);
        LakeText($"工业带 {a.Belt.Count(x=>x.Powered)}/{a.Segments} 段有电    ·    产出 {a.Production}",514,1,15,VPale);
        LakeButton("step","下一次变化",0,546);
        LakeButton("orbit","看全部区段",1,546,true);
    }
    private void LakeFreightCard()
    {
        var a=Basin;
        var t=a.Flight??a.Flights.LastOrDefault();
        LakeText(t==null?"等待勘察和第一张订单":$"航次 {t.Id}  ·  第 {t.Batch} 批  ·  {LakeSteps[(int)t.Leg]}",268,1,16,VGold);
        LakeRow(306,"运输内容",t==null?"尚未派船":(t.Kind==LakeCargo.Parts?"构件":"密封冰舱")+"  × "+t.Units);
        LakeRow(342,"冰源剩余",$"{a.IceReserve} / {a.InitialReserve}");
        LakeRow(378,"在途 / 已交冰",$"{a.InTransit}    /    {a.Delivered}",VSea);
        LakeRow(414,"运输损耗",$"{a.Loss} 份");
        LakeRow(450,"融化 / 复冻",$"{a.Region.Melted}    /    {a.Region.Frozen}");
        LakeRow(486,"回收 / 逸散",$"{a.Region.Recovered}    /    {a.Region.Escaped}");
        LakeText($"改道 {a.Reroutes} 次    ·    到港后才计入本地库存",518,1,14,VMist);
        if(a.Flight!=null)LakeButton("focus/Freighter","看运输船",0,546,true);
        else LakeButton("focus/Ice","看冰源",0,546);
        ToggleLake(LakeControl.Ice,a.Ice,"运冰",1,546);
    }
    private void LakePeopleCard()
    {
        var a=Basin;var r=a.Region;
        LakeText(r.NewPort?"住户已迁到新岸":r.RoadBlocked?"沿岸道路被淹":r.OldPort?"旧港仍在运作":"旧港已停用",269,1,17,VGold);
        LakeRow(307,"在场居民",$"{r.Population} 人");
        LakeRow(342,"旧址 / 新岸",$"{r.OldResidents}    /    {r.NewResidents}",VSea);
        LakeRow(377,"耕地 / 收获",(r.Farm?"在耕":"休耕")+"    /    "+r.Harvest);
        var move=a.Moves.LastOrDefault();
        LakeText(move==null?"尚无迁居记录":$"{move.Name}  ·  第 {move.Generation} 代  ·  {LakeDate(move.At)}",416,1,15,VSea);
        LakeText(move?.Reason??"水岸变动会影响道路和港口。居民会在此留下去向。",449);
        LakeButton("focus/OldPort",r.OldPort?"看旧港":"回访旧址",0,506);
        if(r.NewPortBuilt)LakeButton("focus/NewPort","看新港",1,506,true);
        else LakeButton("focus/Town","看聚落",1,506);
        if(r.Farm)LakeButton("focus/Farm","看耕地",0,548);
        else LakeButton("shore","看岸线",0,548);
        LakeButton("tab/5","追溯变化",1,548);
    }
    private void LakeDecisionCard()
    {
        var a=Basin;
        var choice=a.Choices.LastOrDefault();
        LakeText(choice==null?"等待首次表决":$"议会选择  ·  {LakePolicies[a.Decision]}",268,1,17,VGold);
        if(_lakeDetails)
        {
            int j=0;
            if(choice!=null)foreach(var score in choice.Candidates.Take(4))
            {
                LakeText($"{LakePolicies[score.Policy]}    "+(score.Eligible?$"得分 {score.Score}":"条件不足"),304+j*59,1,15,VSea);
                LakeText(score.Reason,329+j*59,1,14,VPale);j++;
            }
            else LakeText("议会还没有表决。点「下一件事」查看首次评估。",310);
            LakeButton("more","返回干预",0,546);LakeButton("tab/5","事件履历",1,546);
            return;
        }
        LakeText(choice?.Reason??"给出偏好后，议会依然需要评估库存、人力和生存条件。",302,2,14);
        for(int i=0;i<4;i++)LakeButton($"set/Policy/{i}",LakePolicies[i],i%2,351+i/2*42,a.Policy==i);
        ToggleLake(LakeControl.Power,a.Power,"供电",0,435);
        ToggleLake(LakeControl.Drought,a.Drought,"长旱",1,435);
        LakeText(a.SurfaceIndustry?"地表仍有工业岗位":"地表工业已迁出",493,1,15,VSea);
        LakeText($"维护 {a.Maintenance}    ·    大气原料余 {a.GasReserve}",520,1,14,VMist);
        LakeButton("more","为何这样选",0,546,true);
        if(a.YearsElapsed<10)LakeButton($"set/Sunset/{(a.Sunset?0:1)}",a.Sunset?"取消预约停机":"满十年停机",1,546,a.Sunset);
        else LakeButton("tab/5","追溯决策",1,546);
    }
    private void LakeLogCard()
    {
        var hist=Basin.History;
        if(hist.Count==0)LakeText("这里将保留投票、施工、运冰和住户迁居的记录。",270);
        for(int i=0;i<4;i++)
        {
            int at=hist.Count-1-_lakeHistory-i;
            if(at<0)break;
            var item=hist[at];
            string source=item.Asset>0?"设备 #"+item.Asset:item.Flight>0?"航次 #"+item.Flight:item.Person>0?"居民 #"+item.Person:"当地记录";
            LakeText(LakeDate(item.At)+"    ·    "+source,266+i*71,1,14,VSea);
            LakeText(item.Text,290+i*71,2,14);
        }
        if(_lakeHistory+4<hist.Count)LakeButton("prev","较早记录",0,546);
        if(_lakeHistory>0)LakeButton("recent","较新记录",1,546);
    }
}
