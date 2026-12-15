using System;
using Cosmos.Core;
using Godot;

public partial class Main
{
    private void TradeCover(Observation card,Rect2 box)
    {
        Vector2 P(float x,float y)=>box.Position+box.Size*new Vector2(x,y);
        float s=box.Size.Y/210;
        Plate(box,new("213c50"),new(VSea,.32f),14);
        var steel=new Color("102638");
        var sun=P(.73f,.34f);
        _hud.DrawCircle(sun,64*s,new(VGold,.12f));
        _hud.DrawCircle(sun,45*s,new("ffcc8a"));
        for(int tier=0;tier<3;tier++)
        {
            Vector2[] ridge=new Vector2[83];
            for(int k=0;k<=80;k++)
            {
                float u=.02f+k*.012f;
                float v=.44f+tier*.135f+.15f*Mathf.Sin(10*u+tier)+.048f*Mathf.Sin(53*u+tier*4)+.025f*Mathf.Sin(114*u+7);
                ridge[k]=P(u,v);
            }
            ridge[81]=P(.98f,.938f);ridge[82]=P(.02f,.938f);
            _hud.DrawColoredPolygon(ridge,new Color(tier==0?"577687":tier==1?"38596b":"163440"));
        }
        var track=new Color("659198");
        for(int i=1;i<=8;i++)
        {
            float x=.068f+i*.099f;
            Stroke(P(x,.672f),P(x,.93f),steel,8*s);
            Stroke(P(x,.665f),P(x-.092f,.925f),steel,4*s);
            Stroke(P(x-.092f,.665f),P(x,.925f),steel,4*s);
        }
        Stroke(P(.042f,.67f),P(.958f,.67f),steel,13*s);
        Stroke(P(.042f,.64f),P(.958f,.64f),track,3*s);
        for(int car=0;car<6;car++)
        {
            float x=.72f-car*.105f;
            for(int n=0;n<2;n++)_hud.DrawCircle(P(x+.016f+.061f*n,.616f),6*s,steel);
            if(car==0)
            {
                _hud.DrawColoredPolygon([P(x,.453f),P(x+.069f,.453f),P(x+.093f,.563f),P(x+.093f,.6f),P(x,.6f)],new Color("e9894f"));
                _hud.DrawColoredPolygon([P(x+.011f,.475f),P(x+.064f,.475f),P(x+.077f,.53f),P(x+.011f,.53f)],steel);
                _hud.DrawCircle(P(x+.085f,.57f),4*s,VGold);
                _hud.DrawColoredPolygon([P(x+.088f,.57f),P(.966f,.525f),P(.966f,.624f)],new Color(VGold,.21f));
                continue;
            }
            _hud.DrawColoredPolygon([P(x+.004f,.516f),P(x+.03f,.455f),P(x+.065f,.48f),P(x+.09f,.516f)],new Color("ac6e52"));
            _hud.DrawColoredPolygon([P(x,.5f),P(x+.096f,.5f),P(x+.084f,.6f),P(x+.012f,.6f)],new Color(car%2==0?"328a91":"418086"));
            for(int k=1;k<5;k++)Stroke(P(x+k*.019f,.51f),P(x+k*.019f,.59f),new Color("255264"),2*s);
        }
        Caption("贸易     /     "+card.Subject,box.Position.X+23,box.Position.Y+26,16,VPale,box.Size.X*.57f,false,true);
    }
}
