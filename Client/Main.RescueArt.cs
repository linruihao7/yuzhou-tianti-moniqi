using Cosmos.Core;
using Godot;
using System;

public partial class Main
{
    private void RescueCover(Observation card,Rect2 box)
    {
        bool fire=card.Map==StoryMap.Forest;
        float s=box.Size.Y/210;
        Vector2 P(float u,float v)=>box.Position+box.Size*new Vector2(u,v);
        Plate(box,new Color(fire?"573631":"173951"),new(VGold,.31f),14);
        _hud.DrawCircle(P(.78f,.35f),49*s,new Color(fire?"dc653a":"34637a"));
        _hud.DrawCircle(P(.78f,.35f),34*s,new Color(fire?"ffb965":"7dadb5"));
        for(int tier=0;tier<2;tier++)
        {
            var col=tier==0?new Color(fire?"7c4438":"315568"):new Color(fire?"432f31":"173446");
            for(int i=0;i<49;i++)
            {
                float x=.05f+.0188f*i,y=.59f+tier*.18f;
                float high=.19f+.094f*MathF.Sin(11*x+tier)+.044f*MathF.Cos(i*7.3f);
                _hud.DrawColoredPolygon([P(x-.022f,y+.1f),P(x,y-high),P(x+.022f,y+.1f)],col);
                if(fire && tier==0 && i%3==1 && i<29)
                {
                    _hud.DrawColoredPolygon([P(x-.018f,.66f),P(x+.018f,y-high-.13f),P(x+.027f,.66f)],new Color("f47a38"));
                    _hud.DrawColoredPolygon([P(x-.01f,.64f),P(x+.01f,y-high),P(x+.02f,.64f)],VGold);
                }
            }
        }
        for(int i=0;i<4;i++)
        {
            var baseAt=P(.53f+i*.111f,.796f);
            Vector2 T(float x,float y)=>baseAt+new Vector2(x,y)*s;
            _hud.DrawColoredPolygon([T(-37,0),T(-5,-51),T(15,-51),T(40,0)],new Color("bb8460"));
            _hud.DrawColoredPolygon([T(-37,0),T(-5,-51),T(20,0)],new Color("efcc8c"));
            _hud.DrawColoredPolygon([T(-20,0),T(-5,-34),T(4,0)],new Color("39383a"));
        }
        var ground=new Color(fire?"292632":"34768c");
        _hud.DrawColoredPolygon([P(.03f,.77f),P(.34f,.59f),P(.55f,.82f),P(.97f,.78f),P(.97f,.93f),P(.03f,.93f)],ground);
        if(!fire)
        for(int i=0;i<39;i++)
        {
            float x=.05f+.42f*(i*.37f%1),y=.78f+.14f*(.24f*i%1);
            Stroke(P(x,y),P(x+.033f,y),new(VSea,.54f),1.5f*s);
        }
        Caption("自救     /     "+card.Subject,box.Position.X+23,box.Position.Y+26,16,VPale,box.Size.X*.57f,false,true);
    }
}
