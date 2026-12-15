using Cosmos.Core;
using Godot;
using System;
using System.Linq;
using LP=LakeKit.Part;
using LV=LakeKit.View;

public partial class Main
{
    private static readonly string[] LakeTabNames=["湖岸","轨道","运冰","居民","议会","履历"];
    private static readonly string[] LakePolicies=["保留原貌","行星工程","生态保护","自主决议"];
    private static readonly string[] LakeNames=["冰原","反射镜","遮阳阵列","磁场线圈","工业带","运输船","冰源","旧港","新港","农田","聚落","湖盆"];
    private static readonly string[] LakeSteps=["预订","装船","航行","进港","锁定","卸载","交付","返程","归港","等候","撤单"];
    private string LakeDate(long when)
    {
        if(when<=0||when==long.MaxValue)return "待定";
        long days=Math.Max(0,(when-Basin.Start)/World.DaySeconds);
        return $"{days/365} 年 {days%365+1} 日";
    }
    private void LakeRow(float y,string key,string value,Color? ink=null)
    {
        Caption(key,34,y,15,VMist,121);
        Caption(value,159,y,16,ink??VPale,172);
    }
    private void LakeText(string text,float y,int max=2,int px=15,Color? ink=null)
    {
        var font=GetThemeDefaultFont();
        int size=AccessSize(px);
        for(int i=0;i<max&&text.Length>0;i++)
        {
            int n=text.Length;
            if(i+1<max)while(n>1&&font.GetStringSize(text[..n],fontSize:size).X>294)n--;
            Caption(text[..n],34,y+i*24,px,ink??VPale,296);
            text=text[n..];
        }
    }
    private void LakeButton(string code,string text,int col,float y,bool selected=false)
        =>Chip("lk:"+code,text,new(32+col*154,y,146,36),selected?VActive:0,"",14);
    private void ToggleLake(LakeControl c,bool on,string label,int col,float y)
        =>LakeButton($"set/{c}/{(on?0:1)}",label+"  "+(on?"开":"关"),col,y,on);
    private void DrawLake(float w,float h)
    {
        if(_hideHud&&_lens==Lens.None)return;
        Shade(new(0,0,w,135),false);Shade(new(0,0,405,h),true);
        Chip("lk:system","星系全景",new(20,22,137,42),0,"system");
        Chip("lk:follow",_lakeFollow?"停止跟随":"跟随作业  F",new(165,22,143,42),_lakeFollow?VActive:0);
        ClockBar(w);
        Chip("save","存档",new(w-270,22,102,42),0,"save");
        Chip("lk:exit",LakeExample?"回原世界":"退出观察",new(w-156,22,132,42));
        var a=Basin;var r=a.Region;
        Plate(new(17,83,331,514),new Color("061522ef"),new Color("77c9d255"),16);
        Caption("远汐  /  "+r.Name,34,111,20,VPaper,291);
        Caption("工程历  "+LakeDate(_world.Seconds)+"   ·   "+LakeLineName,34,143,14,VSea,296);
        for(int i=0;i<6;i++)
            Chip("lk:tab/"+i,LakeTabNames[i],new(32+i%3*103,168+i/3*40,95,35),(int)_lakePage==i?VActive:0);
        switch(_lakePage)
        {
            case LakePage.Basin:LakeClimateCard();break;
            case LakePage.Orbit:LakeOrbitCard();break;
            case LakePage.Cargo:LakeFreightCard();break;
            case LakePage.People:LakePeopleCard();break;
            case LakePage.Council:LakeDecisionCard();break;
            case LakePage.History:LakeLogCard();break;
        }
        if(LakeExample)
        {
            Plate(new(w-373,81,351,53),VGlass,VBorder,12);
            for(int i=0;i<3;i++)
                Chip("lk:line/"+i,LakeLines[i]+(_lakeChanged[i]?" *":""),new(w-366+i*114,88,109,39),i==LakeSide?VLight:VPlain,"",15);
        }
        float top=LakeExample?148:88;
        void ViewChip(int i,string id,string title,bool active)=>
            Chip("lk:"+id,title,new(w-170,top+i*46,148,39),active?VActive:0);
        ViewChip(0,"orbit","行星轨道",_lakeView==LV.Orbit);
        ViewChip(1,"land","飞临湖盆",_lakeView==LV.Descent);
        ViewChip(2,"shore","湖岸全景",_lakeView==LV.Shore);
        ViewChip(3,"guides",_lakeGuides?"关闭指引   G":"打开指引   G",_lakeGuides);
        if(!_hideHud&&(!a.Power||a.Sunset||a.Drought))
        {
            Plate(new(w-170,top+186,148,42),new Color("061524e5"),VBorder,14);
            Caption(!a.Power?"工程已断电":a.Sunset?"满十年自动断电":"旱季延长",w-96,top+207,14,VGold,140,true,true);
        }
        Chip("lk:next","下一件事  J",new(19,h-73,134,47),VLight,"",16);
        Chip("lk:year","过一年",new(161,h-73,86,47));
        int next=NextLakeMark();
        Chip(next>0?"lk:mark":"lk:decade",next>0?$"到 {next} 年":"过十年",new(254,h-73,95,47),VActive,"",14);
        float left=369,width=w-left-22;
        Plate(new(left,h-99,width,80),new Color("061524ed"),VBorder,14);
        var (title,why)=LakeHeadline();
        Caption(title,left+20,h-76,17,VGold,width-37);
        Caption(why,left+20,h-43,15,VPale,width-37);
        Plate(new(left+width/2-221,h-138,442,34),new Color("061524c9"),VBorder,14);
        Caption("拖动环绕    滚轮缩放    Tab 切换视角    H 隐藏",left+width/2,h-121,14,VPale,434,true,true);
        if(_lens!=Lens.None){_zones.Clear();DrawSheet(w,h);}
    }
    private (string,string) LakeHeadline()
    {
        var a=Basin;var r=a.Region;
        if(a.Choices.Count==0)return ("冰原上出现的第一片湖","点「下一件事」看议会如何选择。也可以直接过一年，看同一片冰原会怎样变化。");
        if(_lakePage==LakePage.Cargo && a.Flight is {} t)
            return ($"航次 {t.Id}  ·  {LakeSteps[(int)t.Leg]}",$"第 {t.Batch} 批{(t.Kind==LakeCargo.Ice?"冰":"构件")}。只有完成卸载才入库。点「下一件事」跟到下一步。");
        if(_lakePage==LakePage.Orbit && _lakeFocus is LP.Mirror or LP.Shade or LP.Coil or LP.Belt)
        {
            var part=a.Assets.FirstOrDefault(t=>EquipmentPart(t.Kind)==_lakeFocus&&t.Index==_lakeIndex);
            if(part!=null)return ($"{LakeNames[(int)_lakeFocus]} {part.Index+1}  ·  设备 #{part.Id}  ·  来自航次 {part.Flight}",
                $"开工 {LakeDate(part.Started)}    投用 {LakeDate(part.Online)}    累计检修 {part.Repairs} 次    "+(part.Powered?"有电":"未供电"));
        }
        if(!a.Power)return (r.Lake?"工程停机，湖水还在":"工程停机，观察冰线回返","余热和现有水量会影响退化速度。切到「湖岸」对比水量，或去「议会」恢复供电。");
        if(a.Decision==0)return ("保留原貌  ·  这一带没有新增工程",a.Choices[^1].Reason);
        if(a.Decision==2)return ("生态保护  ·  保留原生冰原",a.Choices[^1].Reason);
        if(r.NewPort)return ("新岸线已有人定居  ·  旧港仍可回访","点「居民」追踪搬迁记录。换到同一天的另一条历史，查看原来道路和港口的位置。");
        if(r.Lake)return ("冰原出现了湖泊","留意低地道路和旧港的变化。点「居民」查看农田、住户与改道的运输船。");
        if(a.Building!=null)return ($"{LakeNames[(int)EquipmentPart(a.Building.Kind)]}  ·  "+(a.Building.Stage==LakeStage.Frame?"搭建骨架":"校准中"),"点「跟随作业」看实际安装。完工、通电且朝向合适时，镜面才会向地面反光。");
        return ("等待冰融  ·  有热也要有水",a.Reason.Length>0?a.Reason:"观察积温和运冰，连续满足水热条件后才可能成湖。");
    }
}
