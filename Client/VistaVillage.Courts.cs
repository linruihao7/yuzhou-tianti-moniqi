using System;
using Godot;

public partial class VistaVillage
{
    private void CityBlock(Town t,float x,float y,StreetPalette p)
    {
        if(t.Art is {PublicWorks:true,Public:>=6} a)
        {
            RouteCourt(x,y,a,p);return;
        }
        int theme=t.Buildings.Theme;
        int style=Locale(t);
        var stone=Dye(p.Road);
        var shadow=Dye(p.Base);
        var trim=Inlay(p);
        var join=stone.Lerp(shadow,.32f);
        bool bright=t.Age>5||style==17;
        if(theme==0)
        {
            // Long cut stones and raised terraces border the avenues.
            R(x,y+1,80,58,shadow);
            R(x+1,y,78,56,stone);
            for(int i=1;i<=5;i++)
            {
                R(x+1,y+i*9,78,1,join);
                for(int j=0;j<3;j++) R(x+7+j*24+(i%2)*11,y+i*9-8,1,8,join);
            }
            if(bright)
            {
                R(x+4,y+3,72,1.6f,trim);
                R(x+4,y+52,72,1.6f,trim);
                R(x+4,y+6,1.4f,44,trim);
                R(x+74,y+6,1.4f,44,trim);
            }
        }
        else if(theme==1)
        {
            // Stepped terraces. Chamfered corners keep wide vehicle turns open.
            for(int i=0;i<3;i++)
            {
                float u=x+i*2,v=y+i*2,w=80-i*4,h=57-i*4;
                var color=i==0?shadow:i==1?trim:stone;
                Q(color,new(u+9,v),new(u+w-9,v),new(u+w,v+9),new(u+w,v+h-9),
                    new(u+w-9,v+h),new(u+9,v+h),new(u,v+h-9),new(u,v+9));
            }
            for(int i=0;i<6;i++)L(x+6+i*10,y+42,x+19+i*10,y+14,join,2);
            if(style is 13 or 19)
            {
                for(int s=0;s<2;s++)
                {
                    float u=x+s*40+19;
                    Oval(u,y+24,14,10,shadow);
                    Oval(u,y+24,12,8,trim);
                    Oval(u,y+24,10,6,stone);
                }
            }
        }
        else
        {
            for(int i=0;i<2;i++)
            {
                float u=x+i*40;
                R(u,y,39,58,shadow); R(u+2,y+2,35,54,stone);
                L(u+3,y+16,u+17,y+3,join,1.5f);
                L(u+36,y+41,u+23,y+55,join,1.5f);
                R(u+3,y+3,9,1.8f,trim); R(u+3,y+3,1.8f,10,trim);
                R(u+26,y+53,10,2,trim); R(u+34,y+45,2,10,trim);
                if(bright)
                {
                    L(u+6,y+44,u+6,y+24,trim,1.5f);
                    L(u+6,y+24,u+28,y+9,trim,1.5f);
                    R(u+26,y+7,4,4,trim);
                }
            }
        }
    }

    private void Boardwalks(Town t,StreetPalette p)
    {
        foreach(var (a,b,w) in t.Roads.Piers)
        {
            DrawLine(a,b,Dye(0x215a58,.63f),2*w+4);
            DrawLine(a,b,Dye(0x654532),2*w+1);
            DrawLine(a,b,Dye(p.Road),2*w-1);
            int n=Math.Max(1,(int)(a.DistanceTo(b)/4));
            var side=(b-a).Normalized().Orthogonal()*w;
            for(int j=0;j<n;j++)
            {
                var pos=a.Lerp(b,(float)j/n);
                DrawLine(pos-side,pos+side,Dye(0x824a2e,.77f),1.1f);
                if(j%5!=0)continue;
                DrawCircle(pos+side,1.6f,Dye(p.Trim));
                DrawCircle(pos-side,1.6f,Dye(p.Trim));
            }
        }
        foreach(var site in Rows)
        {
            R(site.X-26,site.Y-13,52,27,Dye(p.Base));
            for(int j=0;j<6;j++)R(site.X-25,site.Y-12+j*4,50,3.5f,Dye(p.Road));
        }
        // Small landing stages for the occupied buildings.
        for(int i=-6;i<t.Homes;i++)
        {
            if(i==-5)continue;
            var at=Address(i);
            float w=i==-1 ? 34 : i<0?21:16;
            R(at.X-w,at.Y-12,w*2,18,Dye(p.Base));
            for(int j=0;j<4;j++)R(at.X-w,at.Y-12+j*4,w*2,3.5f,Dye(p.Road));
            for(int s=-1;s<=1;s+=2)R(at.X+w*s-1.4f,at.Y,3,9,Dye(0x65442d));
        }
    }

    private void Forecourt(Town town,StreetPalette p)
    {
        int style=Locale(town);
        var color=Dye(p.Road);
        var line=Dye(p.Base);
        var trim=Dye(p.Trim);
        if(style is 8 or 10)
        {
            for(int i=0;i<3;i++)
            {
                int k=i*4;
                R(-38+k,-18+k,76-2*k,44-2*k,line);
                R(-37+k,-17+k,74-2*k,40-2*k,color);
                R(-33+k,21-k,66-2*k,1.5f,trim);
            }
            for(int i=-1;i<=1;i+=2)
            {
                R(i*25-4,-3,8,13,line);
                R(i*25-2,-1,4,9,trim);
            }
        }
        else if(style is 5 or 7 or 11)
        {
            for(int i=0;i<3;i++)
            {
                float x=42-i*5,y=25-i*3;
                Q(i==1?trim:color,new(-x,4),new(0,-y+4),new(x,4),new(0,4+y));
            }
            for(int i=-3;i<=3;i++)R(i*9-1,3,2,2,trim);
        }
        else
        {
            Oval(0,4,33,18,line); Oval(0,3,32,17,color);
            Oval(0,3,26,14,style==6?trim:color.Lightened(.16f));
            Oval(0,3,23,12,color);
            if(style==6||style==9)
                for(int i=0;i<22;i++)
                {
                    float a=i*Mathf.Tau/22;
                    R(MathF.Cos(a)*29-1,MathF.Sin(a)*15+2,2,2,line);
                }
        }
    }
}
