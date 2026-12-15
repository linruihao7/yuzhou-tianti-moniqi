using System;
using Cosmos.Core;
using Godot;

public partial class VistaVillage
{
    private Color PanelTint(int civ,int region,int age)
    {
        int style=CityArchitecture.LocalTheme(_earth!.Seed,age,_planet,region,civ);
        return Dye(age>=6?style switch {0=>0x3688aeu,1=>0xb04355u,_=>0x29846fu}:
            style switch {0=>0x4b6f96u,1=>0x677080u,_=>0x32866fu});
    }

    private void HabitatPod(float x,float y,Color panel,bool finished,bool cargo)
    {
        var rim=Dye(0x253751);var white=Dye(0xe6f4e6);var beam=Dye(0x8098ad);
        var light=_light<.62f?Tone(0xffdc82):Dye(0x7ae0dc);
        Oval(x+4,y+1,23,5,Dye(0x243340,.44f));
        R(x-18,y-3,36,5,rim);R(x-16,y-4,32,4,beam);
        if(finished)
        {
            Q(rim,new(x-18,y-3),new(x-18,y-17),new(x-11,y-25),new(x+11,y-25),new(x+18,y-17),new(x+18,y-3));
            R(x-16,y-16,32,13,panel);
            R(x-15,y-14,30,7,rim);
            for(int j=0;j<4;j++)R(x-14+j*7,y-13,6,5,light);
            R(x-15,y-6,30,2,white);
            R(x-16,y-20,32,4,white);
            Q(white,new(x-15,y-20),new(x-10,y-24),new(x+10,y-24),new(x+15,y-20));
            for(int i=0;i<4;i++)R(x-10+i*5,y-23,4,2,panel);
            R(x-7,y-15,14,13,rim);
            R(x-5,y-14,10,11,cargo?beam:panel);
            if(cargo)for(int i=0;i<4;i++)R(x-5,y-13+i*3,10,1,white);
            else{ R(x-3,y-13,6,4,light);R(x+1,y-7,2,1,white); }
            R(x-8,y-2,16,2,white);
            if(_light<.62f)Oval(x,y-9,19,11,Tone(0xffcb66,.14f));
        }
        for(int i=0;i<2;i++)
        {
            float left=x+(i==0?-17:14);
            R(left,y-18,3,16,rim);
            R(left,y-17,2,13,white);
            L(left+1,y-18,x+(i==0?-9:9),y-24,beam,2);
        }
        if(!finished)
        {
            L(x-16,y-4,x+15,y-17,beam,2);L(x+15,y-4,x-16,y-17,beam,2);
            R(x-10,y-25,21,3,panel);R(x-17,y-17,34,2,white);
            for(int j=0;j<5;j++)R(x-16+6*j,y-2,3,2,Dye(0xffbc43));
        }
    }

    private void FilterTower(float x,float y,bool water,Color panel)
    {
        var steel=Dye(0x536982);var pale=Dye(0xe5eee0);
        var fill=water?Dye(0x41bdcf):Dye(0x8d7973);
        Oval(x+3,y,13,5,Dye(0x273444,.45f));
        R(x-8,y-14,16,14,steel);R(x-6,y-11,12,10,panel);
        R(x-10,y-25,20,15,steel);R(x-9,y-24,18,12,fill);
        R(x-8,y-24,3,11,pale);R(x+6,y-23,1,10,pale);
        R(x-11,y-25,22,2,pale);R(x-11,y-13,22,2,pale);
        Oval(x,y-25,10,3,pale);Oval(x,y-25,7,2,panel);
        R(x+11,y-19,2,17,steel);R(x+8,y-20,5,2,steel);
        R(x+1,y-6,13,2,fill);R(x-3,y-7,5,5,pale);R(x-2,y-6,3,3,fill);
    }

    private void FieldRover(float x,float y,Color trim,int food,int tools,float gait)
    {
        var edge=Dye(0x213041);var body=Dye(0xf2efe5);var steel=Dye(0x788b9e);
        Oval(x+1,y,17,3,Dye(0x212a39,.49f));
        R(x-15,y-10,30,8,edge);R(x-14,y-9,28,5,trim);
        R(x-14,y-5,28,2,body);R(x+2,y-15,10,9,edge);
        R(x+3,y-14,9,6,Dye(0x91ddd8));R(x+1,y-16,11,2,body);
        R(x+10,y-8,5,2,Tone(0xffdc73));R(x-15,y-8,2,2,Tone(0xff7e52));
        if(food>0){R(x-13,y-15,9,7,edge);R(x-12,y-14,7,5,Dye(0xeab252));R(x-10,y-14,2,5,body);}
        if(tools>0){R(x-3,y-13,5,5,steel);R(x-2,y-12,3,3,body);}
        for(int i=0;i<3;i++)
        {
            float a=x-9+i*9;
            Oval(a,y-2,3.5f,3.5f,edge);Oval(a,y-2,2,2,steel);
            var axis=Vector2.FromAngle(gait)*1.6f;
            DrawLine(new Vector2(a,y-2)-axis,new Vector2(a,y-2)+axis,body,1);
        }
    }

    // First-year phases are derived from the date of the census, so a
    // restore or a camera cut cannot finish a building ahead of schedule.
    private void NewStreets(Town t)
    {
        int days=t.OpenDays(_lastTick);
        var earth=Dye(0x987552,.72f);var paving=Dye(t.Age>=4?0x89959cu:0xd5b27bu);
        void Street(float x,float y,float u,float v,float ratio)
        {
            var a=new Vector2(x,y);
            var b=a.Lerp(new(u,v),Math.Clamp(ratio,0,1));
            if(b.DistanceSquaredTo(a)<1)return;
            DrawLine(a,b,earth,12);DrawLine(a,b,paving,8);
            if(t.Age>=4)DrawLine(a,b,Dye(0xe1e6ce),1.1f);
        }
        Street(-145,3,145,3,1);
        Street(0,3,0,-40,1);Street(0,3,0,86,(days+22)/75f);
        for(int side=-1;side<=1;side+=2)
        {
            Street(51*side,3,51*side,-61,days/48f);
            Street(51*side,3,51*side,86,(days-18)/67f);
            Street(51*side,-61,127*side,-61,(days-48)/45f);
            Street(51*side,86,127*side,86,(days-85)/25f);
        }
        if(days<35 && t.FromLanding)
        {
            HabitatPod(-93,42,PanelTint(t.Civ,t.Region,5),true,true);
            SurveyStake(-69,45,Dye(0xefbd58));
        }
        else if(days<35)
        {
            Tent(-93,42,.86f,Dye(0xce7946));
            SurveyStake(-69,45,Dye(t.Civ==0?0xe36038u:0x409994u));
        }
        if(days>35){Plot(t,0);Plot(t,2);}
        if(days>60)VillageTrees(t);
    }

    private bool RetainCamp(Town town,Vector2 at,int id)
    {
        if(id is not (0 or 1 or -2 or -5))return false;
        Local(town,at,id==-5?.82f:1.1f);
        if(town.Age>=4 || town.FromLanding)
        {
            var panel=PanelTint(town.Civ,town.Region,town.Age);
            if(id==-5)FilterTower(0,0,_earth!.Resources(_planet,town.Region).Water>0,panel);
            else HabitatPod(0,0,panel,true,id==-2);
        }
        else
        {
            var tint=Dye(town.Civ==0?0xb95638u:0x2d897au);
            if(id==-5)CampWell(0,0,_earth!.Resources(_planet,town.Region).Water>0);
            else if(id==-2)LeanStore(0,0,town.Place.Stock,tint);
            else FrameHut(0,0,true,town.Rebuilt,tint);
        }
        return true;
    }
}
