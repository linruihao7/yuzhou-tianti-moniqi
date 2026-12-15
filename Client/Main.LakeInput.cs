using Cosmos.Core;
using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using LP=LakeKit.Part;
using LV=LakeKit.View;

public partial class Main
{
    private void LakeAction(string id)
    {
        if(id=="start"&&_choosingStart&&_lakePreparing==null&&_world.HasLake)
        {
            _lakePark=Park();
            _lakePreparing=Task.Run(LakeHistories);
            return;
        }
        if(_world.Lake==null)return;
        if(id=="open"){OpenLake();return;}
        if(id=="exit"){LeaveLake(true);return;}
        if(!LakeOpen)return;
        var keys=id.Split('/');
        var a=Basin;
        int Arg(int i)=>keys.Length>i&&int.TryParse(keys[i],out var n)?n:0;
        switch(keys[0])
        {
            case "line":SwitchLake(Arg(1));return;
            case "system":LeaveLake(false);return;
            case "focus":InspectLake(Enum.Parse<LP>(keys[1]),Arg(2));return;
            case "tab":_lakePage=(LakePage)Arg(1);_lakeHistory=0;_lakeDetails=false;break;
            case "more":_lakeDetails=!_lakeDetails;break;
            case "guides":_lakeGuides=!_lakeGuides;break;
            case "follow":if(_lakeFollow)_lakeFollow=false;else LakeAutoTarget();break;
            case "orbit":LakeCamera(LV.Orbit,LP.Lake);break;
            case "land":LakeCamera(LV.Descent,LP.Lake);break;
            case "shore":LakeCamera(LV.Shore,LP.Lake);break;
            case "prev":_lakeHistory=Math.Min(Math.Max(0,a.History.Count-1),_lakeHistory+4);break;
            case "recent":_lakeHistory=Math.Max(0,_lakeHistory-4);break;
            case "step":case "next":case "year":case "decade":case "mark":
                LakeAdvance(keys[0]);break;
            case "set":
                var knob=Enum.Parse<LakeControl>(keys[1]);
                int value=Arg(2);
                if(!_world.CanSetLake(knob,value))break;
                _world.Paused=true;
                _world.SetLake(knob,value);
                if(LakeExample)_lakeChanged[LakeSide]=true;
                _lakeHistory=0;
                break;
        }
        RefreshScene();
    }

    private static readonly int[] LakeMarks=[1,10,50,100];
    private int NextLakeMark()=>LakeMarks.FirstOrDefault(y=>y>Basin.YearsElapsed);
    private void LakeAdvance(string mode)
    {
        _world.Paused=true;_fraction=0;_lakeHistory=0;
        if(_world.Geological)return;
        var a=Basin;
        long until=mode switch{
            "decade"=>_world.Seconds+10*World.YearSeconds,
            "mark" when NextLakeMark()>0=>a.Start+NextLakeMark()*World.YearSeconds,
            _=>_world.Seconds+World.YearSeconds};
        until=_world.Seconds+SafeDuration(until-_world.Seconds);
        if(mode is "step" or "next")
        {
            // Skip orbital illumination edges when following the story.
            // A single step can still inspect those exact boundaries.
            int trips=a.Flights.Count,choices=a.Choices.Count;
            var current=a.Flight?.Leg;
            var phase=(a.Mirrors,a.Shades,a.Coils,a.Segments,a.Building?.Stage,a.FirstLake,a.Relocated,a.Receded,a.YearsElapsed,a.Power);
            while(_world.Seconds<until&&!_world.Geological)
            {
                long next=Math.Min(until,Math.Min(a.Anniversary,Math.Max(_world.Seconds+1,_world.NextLakeEvent)));
                var last=_world.Seconds;
                _world.RunTo(Math.Max(last+1,next));
                if(_world.Seconds<=last||mode=="step"||a.Choices.Count!=choices)break;
                if(phase!=(a.Mirrors,a.Shades,a.Coils,a.Segments,a.Building?.Stage,a.FirstLake,a.Relocated,a.Receded,a.YearsElapsed,a.Power))break;
                if((_lakePage==LakePage.Cargo||_lakeFocus==LP.Freighter)&&(trips!=a.Flights.Count||a.Flight?.Leg!=current))break;
            }
        }
        else _world.RunTo(until);
        _lastYear=_world.Reports.Count;_lastEvents=_world.Events.Count;
    }
    private void LakeBack()
    {
        if(_hideHud)_hideHud=false;
        else if(_lakeDetails)_lakeDetails=false;
        else if(_lakePage!=LakePage.Basin)_lakePage=LakePage.Basin;
        else LeaveLake(true);
    }
    private bool LakeKey(InputEventKey key)
    {
        if(_lakePreparing!=null)
        {
            if(key.Keycode==Key.Escape){_lakePreparing=null;_lakePark=null;}
            return true;
        }
        if(_lens!=Lens.None)return false;
        if(!LakeOpen)
        {
            if(key.Keycode!=Key.F7)return false;
            if(_choosingStart&&_world.HasLake)LakeAction("start");
            else if(CanSeeLake)OpenLake();
            else return false;
            return true;
        }
        switch(key.Keycode)
        {
            case Key.Escape:LakeBack();return true;
            case Key.F7:LeaveLake(true);return true;
            case Key.H:_hideHud=!_hideHud;return true;
            case Key.G:LakeAction("guides");return true;
            case Key.F:LakeAction("follow");return true;
            case Key.Home:LakeAction("shore");return true;
            case Key.Tab:LakeAction(_lakeView==LV.Orbit?"land":_lakeView==LV.Descent?"shore":"orbit");return true;
            case Key.J:LakeAction("next");return true;
            case Key.Space:case Key.Key1:case Key.Key2:case Key.Key3:case Key.F1:case Key.F2:case Key.F11:return false;
            case Key.S when key.CtrlPressed:return false;
            default:return true;
        }
    }
}
