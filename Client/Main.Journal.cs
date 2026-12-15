using Cosmos.Core;
using Godot;
using System;
using System.Linq;

public partial class Main
{
    private static readonly string[] Topics=["外交","家族","贸易","自救","远航"];
    private static readonly Color[] Dyes=[new("ffc783"),new("9cc9ff"),new("88e1d5"),new("f4a4b0"),new("e5c3ff")];
    private static Color Flag(int civ)=>Dyes[Math.Abs(civ)%Dyes.Length];

    private void DrawGallery(float w,float h)
    {
        var card=Observation.Library[_chapterCard];
        _hud.DrawRect(new(0,0,w,h),new Color("04111dc8"));
        _zones.Add((new(0,0,w,h),"jour:back"));
        float width=Math.Min(1040,w-90),height=Math.Min(578,h-76);
        float left=(w-width)/2,top=(h-height)/2;
        var panel=new Rect2(left,top,width,height);
        Plate(panel,new("091a28fc"),VBorder,20);
        _zones.Add((panel,"hold"));
        Caption("文明故事",left+32,top+46,28,VPaper,230);
        Caption("选一个地方，看看两种选择会带来什么。",left+226,top+48,16,VMist,width-327);
        Chip("jour:back","",new(panel.End.X-67,top+23,42,42),VMuted,"close");
        var list=Observation.Library;
        float y=top+92,dy=Math.Min(54,(height-140)/Math.Max(1,list.Count));
        float x=left+258;
        Stroke(new(x-22,y),new(x-22,panel.End.Y-40),VBorder);
        for(int i=0;i<list.Count;i++)
        {
            var story=list[i];
            bool active=i==_chapterCard;
            var rect=new Rect2(left+22,y+i*dy,198,dy-6);
            if(active || rect.HasPoint(_pointer))Plate(rect,active?new("20454c"):VClear,VBorder,9);
            _hud.DrawCircle(rect.Position+new Vector2(17,rect.Size.Y/2),4,Flag(story.Chapter-3));
            Caption(story.Name,left+52,rect.GetCenter().Y,16,active?VSea:VPale,172);
            _zones.Add((rect,"jour:card"+i));
        }
        float right=panel.End.X-36,wide=right-x;
        DrawStoryCover(card,new(x,y,wide,Math.Max(90,height-363)));
        float copy=panel.End.Y-225;
        Caption(card.Question,x,copy,25,VPaper,wide);
        Caption(card.Intro,x,copy+48,17,VPale,wide);
        Caption(card.Hint,x,copy+80,15,VMist,wide);
        Caption($"A  {card.First}    /    B  {card.Second}",x,panel.End.Y-89,15,VSea,wide-190);
        Caption(Episode!=null?"新故事将替换这两条分支，原世界仍会保留。":"原世界暂时停下，随时可以回去继续。",x,panel.End.Y-51,14,VMist,wide-188);
        Chip("jour:enter","走进"+card.Name,new(right-180,panel.End.Y-101,180,64),VLight,"",17);
    }

    private void DrawStoryCover(Observation card,Rect2 box)
    {
        var accent=Flag(card.Chapter-3);
        if(card.Chapter==7){VoyageCover(card,box);return;}
        if(card.Map==StoryMap.Household){FamilyCover(card,box);return;}
        if(card.Map==StoryMap.Junction){TradeCover(card,box);return;}
        if(card.Map is StoryMap.Floodplain or StoryMap.Forest){RescueCover(card,box);return;}
        Plate(box,new("102f40"),new(accent,.28f),14);
        float w=box.Size.X,h=box.Size.Y;
        Vector2 At(float u,float v)=>box.Position+new Vector2(w*u,h*v);
        float s=Math.Min(1,h/157);
        var sun=At(.74f,.39f);
        _hud.DrawCircle(sun,s*45,new(accent,.1f));
        _hud.DrawCircle(sun,s*33,new(accent,.21f));
        _hud.DrawCircle(sun,s*25,accent);
        for(int row=0;row<3;row++)
        {
            var color=new Color(row==0?"315260":row==1?"1d4652":"12313c");
            Vector2[] m=new Vector2[43];
            for(int n=0;n<41;n++)
            {
                float u=.03f+.94f*n/40;
                float t=.43f+row*.17f+.07f*Mathf.Sin(16*u+row*5)+.074f*Mathf.Cos(33*u-row)+.02f*(n%3);
                m[n]=At(u,Math.Min(.906f,t));
            }
            m[41]=At(.97f,.93f);m[42]=At(.03f,.93f);
            _hud.DrawColoredPolygon(m,color);
        }
        for(int n=0;n<122;n++)
        {
            float v=n/122f;
            var a=At(.59f+.07f*Mathf.Sin(6*v)+.045f*v,.58f+.35f*v);
            Stroke(a-Vector2.Right*(1+36*v*v),a+Vector2.Right*(1+36*v*v),new(VSea,.64f),Math.Max(1.1f,h*.005f));
        }
        foreach(var (at,c) in new[]{(At(.43f,.88f),0),(At(.81f,.78f),1),(At(.56f,.62f),2),(At(.695f,.88f),3)})
        {
            for(int n=-2;n<3;n++)
            {
                var baseAt=at+new Vector2(n*11,-(n+2)%2*4)*s;
                var roof=baseAt-new Vector2(0,12-2*Math.Abs(n))*s;
                _hud.DrawRect(new(roof-Vector2.Right*5*s,new(10*s,baseAt.Y-roof.Y)),new("0e2532"));
                _hud.DrawColoredPolygon([roof-Vector2.Right*7*s,roof-Vector2.Down*6*s,roof+Vector2.Right*7*s],Flag(c));
                _hud.DrawRect(new(roof+new Vector2(-1,3)*s,new(2*s,4*s)),VGold);
            }
        }
        Caption(Topics[card.Chapter-3]+"     /     "+card.Subject,box.Position.X+23,box.Position.Y+26,16,VPale,w*.57f,false,true);
    }

    private void DrawSwitchboard(float w,float h)
    {
        var s=Episode!;
        var a=s.Index(_world)==0;
        long stop=s.Story.NextStop(_world);
        int next=(int)(stop/World.YearSeconds);
        string date=stop%World.YearSeconds==0?$"到第 {next} 年末":
            $"到 {next+1} 年 {stop%World.YearSeconds/World.DaySeconds+1} 日";
        if(s.Story.Chapter==7)date=VoyageStep(stop,date);
        float y=78;
        Plate(new(22,y,331,95),VGlass,VBorder,12);
        string first=s.Story.First,second=s.Story.Second;
        if(s.Story.Chapter==7 && _world.IsDeparture)
        {
            if(_world.IsDistant){first=s.A.Receiving?s.Story.First:"关闭接收";second=s.B.Receiving?"接收回信":s.Story.Second;}
            else {first=s.A.Resupply?"定期补给":"停止补给";second=s.B.Resupply?"定期补给":"停止补给";}
        }
        if(s.Story.Map==StoryMap.Junction)
        {
            if(s.A.RoadClosed(0,1,2))first="已封矿道";
            if(!s.B.RoadClosed(0,1,2))second="矿道复通";
        }
        Chip("jour:A","A   "+first,new(29,y+7,156,37),a?VActive:VPlain,"",14);
        Chip("jour:B","B   "+second,new(189,y+7,156,37),a?VPlain:VActive,"",14);
        Chip("jour:step",date,new(29,y+50,156,37),VLight,"",14);
        Chip("jour:leave","回到原世界",new(189,y+50,156,37),VMuted,"",14);
    }

    private float _jx,_jy;
    private void JLine(string text,float y,Color? color=null,int size=15,float x=0,float max=310)
        =>Caption(text,_jx+x,_jy+y,size,color??VPale,max);
    private void JChip(string id,string title,float dx,float dy,float w,int look=VMuted,int px=14,float height=36)
        =>Chip("jour:"+id,title,new(_jx+dx,_jy+dy,w,height),look,"",px);
    private void JParagraph(string text,float y,Color? ink=null,int max=21)
    {
        if(text.Length<=max){JLine(text,y,ink,14);return;}
        int split=Math.Min(max,text.Length-1);
        int comma=text.LastIndexOfAny(['，','。','、',' '],split-1);
        if(comma>=max*.53f && text.Length-comma-1<=max)split=comma+1;
        if(split<text.Length && text[split] is '，' or '。' or '、')split++;
        JLine(text[..split],y,ink,14);
        JLine(text[split..].TrimStart(),y+23,ink,14);
    }
    private void JPages(params string[] titles)
    {
        float width=316f/titles.Length;
        for(int i=0;i<titles.Length;i++)JChip("page"+i,titles[i],i*width,97,width-5,i==_journalPage?VActive:VMuted);
    }
    private void JPager(int count,int pageSize,string label,float y=423,bool pagesOnly=false)
    {
        int pages=(count+pageSize-1)/pageSize;
        if(pages<2){JLine(label,y+18,VMist,14);return;}
        JLine($"{label}   {_journalScroll+1} / {pages}",y+18,VMist,14,0,154);
        if(_journalScroll+1<pages)JChip("earlier",pagesOnly?"下页":"更早",157,y,74);
        if(_journalScroll>0)JChip("later",pagesOnly?"上页":"较新",238,y,72);
    }
    private void DrawJournal(float w,float h)
    {
        var panel=new Rect2(w-375,78,354,Math.Min(548,h-156));
        _jx=panel.Position.X+21;_jy=panel.Position.Y;
        Plate(panel,new("071a26f7"),VBorder,15);
        _zones.Add((panel,"hold"));
        JLine("文明观察",29,VPaper,21);
        JLine($"第 {_world.Year} 年 · 第 {_world.Day} 天",30,VMist,13,121,152);
        Chip("close","",new(_jx+279,_jy+10,37,37),VPlain,"close");
        for(int i=3;i<=Math.Min(7,_world.Phase);i++)
        {
            float slot=Math.Min(87,316f/(Math.Min(7,_world.Phase)-2));
            JChip("topic"+i,Topics[i-3],slot*(i-3),54,slot-4,i==_journalTopic?VActive:VPlain,15);
        }
        Stroke(new(_jx,_jy+470),new(_jx+310,_jy+470),VBorder);
        switch(_journalTopic)
        {
            case 4:DrawFamily();break;
            case 5:DrawTrade();break;
            case 6:DrawRescue();break;
            case 7:DrawPassage();break;
            default:DrawCouncil();break;
        }
        if(_journalTopic==7 && Tracking)JChip("flight:free","自由观察",0,487,110,VMuted,15,40);
        else JChip("overview","看全景",0,487,110,VMuted,15,40);
        JChip("gallery","打开文明故事",118,487,192,VActive,15,40);
    }

    private void DrawStoryMap(float w,float h)
    {
        if(_journalTopic==3)DrawCouncilMap(w,h);
        if(_journalTopic==4)DrawKinMarker(w,h);
        if(_journalTopic==5)DrawWaybill(w,h);
        if(_journalTopic==6)DrawRefugeMarker(w,h);
    }
}
