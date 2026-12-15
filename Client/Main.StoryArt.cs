using System;
using Cosmos.Core;
using Godot;

public partial class Main
{
    private void FamilyCover(Observation card,Rect2 box)
    {
        float w=box.Size.X,h=box.Size.Y;
        float u=Math.Min(1,h/174);
        Vector2 A(float x,float y)=>box.Position+box.Size*new Vector2(x,y);
        Plate(box,new("163744"),new(VSea,.25f),14);
        var light=A(.72f,.35f);
        _hud.DrawCircle(light,u*57,new(VGold,.07f));
        _hud.DrawCircle(light,u*41,new(VGold,.16f));
        _hud.DrawCircle(light,u*31,new("ffe0ae"));
        for(int j=0;j<3;j++)
        {
            var c=new Color(j==0?"395d67":j==1?"274f5a":"16313b");
            Vector2[] ridge=new Vector2[53];
            for(int n=0;n<=50;n++)
            {
                float x=.036f+n*.928f/50;
                float y=.53f+j*.15f-.086f*MathF.Cos(16*x+2*j)+.047f*MathF.Sin(31*x+j+2)+.04f*MathF.Sin(43*x);
                ridge[n]=A(x,Math.Min(y,.891f));
            }
            ridge[51]=A(.964f,.916f);ridge[52]=A(.036f,.916f);
            _hud.DrawColoredPolygon(ridge,c);
            if(j==0)continue;
            for(int i=1;i<50;i++)
            {
                if(j==2 && i is >17 and <37)continue;
                var bottom=ridge[i]+Vector2.Down*6;
                float size=(j==1?9:22)*(1.25f+.52f*MathF.Cos(i*8.6f+j)+.33f*MathF.Sin(22*i))*u;
                for(int tier=0;tier<3;tier++)
                {
                    var top=bottom-Vector2.Down*size*(.99f-tier*.22f);
                    var lower=top+Vector2.Down*size*.52f;
                    var wing=Vector2.Right*size*(.113f+tier*.04f);
                    _hud.DrawColoredPolygon([top,lower-wing,lower+wing],c);
                }
            }
        }
        var cabin=A(.64f,.868f);
        Vector2 L(float x,float y)=>cabin+new Vector2(x,y)*u;
        var wood=new Color("172c36");
        _hud.DrawRect(new(L(-42,-39),new Vector2(83,40)*u),wood);
        _hud.DrawRect(new(L(18,-65),new Vector2(8,39)*u),wood);
        _hud.DrawColoredPolygon([L(-53,-37),L(-24,-67),L(22,-58),L(50,-36)],new Color("c27d55"));
        _hud.DrawColoredPolygon([L(-44,-36),L(-24,-61),L(-3,-36)],wood);
        for(int j=0;j<3;j++)_hud.DrawRect(new(L(-1+12*j,-26),new Vector2(8,12)*u),VGold);
        _hud.DrawRect(new(L(-31,-23),new Vector2(14,23)*u),new("534039"));
        for(int n=0;n<6;n++)
        {
            var puff=L(22+n*n,-70-5*n);
            _hud.DrawCircle(puff,(3+n*.75f)*u,new(VPaper,.48f-.075f*n));
        }
        _hud.DrawColoredPolygon([A(.036f,.86f),A(.254f,.834f),A(.58f,.868f),A(.77f,.85f),
            A(.964f,.807f),A(.964f,.94f),A(.036f,.94f)],new Color("0d2531"));
        Stroke(L(-28,0),L(-9,9),new(VGold,.49f),2*u);
        for(int i=0;i<3;i++)
        {
            var foot=L(-114+18*i,4);
            var height=(i==1?21:34)*u;
            var head=foot-Vector2.Down*height;
            Stroke(foot+new Vector2(3,0),head,new("082332"),3.5f*u);
            Stroke(foot-new Vector2(3,0),head,new("082332"),3.5f*u);
            Stroke(head+Vector2.Down*6*u,head.Lerp(foot,.68f),i==1?VGold:i==0?VSea:new Color("be6447"),10*u);
            _hud.DrawCircle(head,5.8f*u,new("102b33"));
            if(i>0)Stroke(head+Vector2.Down*10*u,foot-new Vector2(18,12)*u,wood,2.5f*u);
        }
        Caption("家族     /     "+card.Subject,box.Position.X+23,box.Position.Y+26,16,VPale,w*.5f,false,true);
    }
}
