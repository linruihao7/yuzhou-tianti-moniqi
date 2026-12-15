using Cosmos.Core;
using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using FP=ForgeKit.Part;
using FV=ForgeKit.View;

public partial class Main
{
    private static bool ForgeOn(ForgeProgram m,ForgeControl control)=>control switch
    {
        ForgeControl.Power=>m.Power,ForgeControl.Eclipse=>m.Eclipse,
        ForgeControl.Shipping=>m.Shipping,ForgeControl.Demand=>m.Demand,
        ForgeControl.Warehouse=>m.Warehouse,ForgeControl.Engine=>m.Engine,
        ForgeControl.Fuel=>m.Fuel,ForgeControl.Maintenance=>m.Maintenance,ForgeControl.Elevator=>m.ElevatorRequested,
        _=>false
    };
    private void ForgeAction(string cmd)
    {
        if(cmd=="start"&&_choosingStart&&_forgePreparing==null)
        {
            _forgePark=Park();_forgePreparing=Task.Run(ForgeHistories);return;
        }
        if(_world.Forge==null)return;
        if(cmd=="receipt")
        {
            OpenForge();_forgeBatch=Works.Batches.LastOrDefault(b=>b.Ground+b.Descent>0)?.Id??0;
            _forgePage=ForgePage.Trace;RefreshScene();return;
        }
        if(cmd=="dismiss"){_forgeTown=false;return;}
        if(cmd=="open"){OpenForge();return;}
        if(cmd=="carrier")
        {
            int i=Works.Ships.TakeWhile(s=>!s.Active).Count();
            OpenForge();if(i<Works.Ships.Count)SelectForge(Works.Busy?FP.Ship:FP.Ferry,i);
            return;
        }
        if(cmd=="exit"){LeaveForge(true);return;}
        if(!ForgeOpen)return;
        var m=Works;
        if(cmd.StartsWith("story")){SwitchForge(cmd[^1]-'0');return;}
        if(cmd.StartsWith("berth")){SelectForge(FP.Berth,cmd[^1]-'0');return;}
        if(cmd.StartsWith("branch")&&int.TryParse(cmd[6..],out int side)){SwitchForge(side);return;}
        if(cmd.StartsWith("focus")&&Enum.TryParse<FP>(cmd[5..],out var p)){SelectForge(p);return;}
        if(cmd.StartsWith("ship")&&int.TryParse(cmd[4..],out int index))
        {SelectForge(m.Busy?FP.Ship:FP.Ferry,index);return;}
        if(cmd.StartsWith("toggle")&&Enum.TryParse<ForgeControl>(cmd[6..],out var control))
        {
            var value=ForgeOn(m,control)?0:1;
            if(_world.CanSetForge(control,value))
            {
                _world.Paused=true;_world.SetForge(control,value);_forgeLog=0;
            }
            RefreshScene();return;
        }
        switch(cmd)
        {
            case "home":ForgeTown();return;
            case "system":LeaveForge(false,true);return;
            case "near":ForgeCamera(_forgeFocus,_forgeIndex);break;
            case "orbit":ForgeCamera(_forgeFocus,_forgeIndex,FV.Orbit);break;
            case "wide":ForgeCamera(_forgeFocus,_forgeIndex,FV.Wide);break;
            case "path":_forgeGuides=!_forgeGuides;break;
            case "follow":FollowForge(true);_forgePage=ForgePage.Watch;break;
            case "mine":ForgeCamera(FP.Mine);_forgeTurn=new(-.4f,.43f);_forgeZoom=.85f;break;
            case "yard":ForgeCamera(m.Build>0?FP.Hull:FP.Yard);break;
            case "watch":_forgePage=ForgePage.Watch;break;
            case "trace":_forgePage=ForgePage.Trace;_forgeLog=0;break;
            case "piece":TracePiece(_forgePiece+1);break;
            case "from":TracePiece(0);if(m.Build>0)ForgeCamera(FP.Hull);break;
            case "older":_forgeLog++;break;
            case "later":_forgeLog=Math.Max(0,_forgeLog-1);break;
            case "fleet":_forgePage=ForgePage.Fleet;break;
            case "energy":_forgePage=ForgePage.Power;break;
            case "services":_forgePage=ForgePage.Services;break;
            case "stories":_world.Paused=true;_forgePage=ForgePage.Scenarios;break;
            case "previous":_forgeFleet=Math.Max(0,_forgeFleet-1);break;
            case "more":_forgeFleet=Math.Min(_forgeFleet+1,Math.Max(0,m.Ships.Count-1)/6);break;
            case "prevLot":case "nextLot":
                if(m.Batches.Count>0)
                {
                    int b=m.Batches.TakeWhile(a=>a.Id!=ForgeLot?.Id).Count();
                    _forgeBatch=m.Batches[(b+(cmd=="nextLot"?1:-1)+m.Batches.Count)%m.Batches.Count].Id;
                    _forgePiece=Math.Max(0,m.Pieces.ToList().FindIndex(x=>x.Batch==_forgeBatch));
                    _forgeLog=0;
                }
                break;
            case "restart":if(ForgeExample&&_forgePreparing==null)_forgePreparing=Task.Run(ForgeHistories);break;
            case "next":case "step":
                _world.Paused=true;
                if(!ForgeStep(_world,cmd=="step"))_forgePage=m.Finished?ForgePage.Trace:ForgePage.Services;
                _lastYear=_world.Reports.Count;_lastEvents=_world.Events.Count;_fraction=0;_forgeLog=0;break;
        }
        RefreshScene();
    }
    private bool ForgeKey(InputEventKey k)
    {
        if(_forgePreparing!=null)
        {
            if(k.Keycode==Key.Escape){_forgePreparing=null;if(!ForgeExample)_forgePark=null;}
            return true;
        }
        if(_lens!=Lens.None)return false;
        if(!ForgeOpen)
        {
            if(k.Keycode!=Key.L||!CanSeeForge)return false;
            OpenForge();return true;
        }
        switch(k.Keycode)
        {
            case Key.H:_hideHud=!_hideHud;return true;
            case Key.Escape:case Key.L:ForgeBack();return true;
            case Key.J:ForgeAction("next");return true;
            case Key.F:case Key.Home:ForgeAction("follow");return true;
            case Key.G:ForgeAction("path");return true;
            case Key.Tab:ForgeAction(_forgePage==ForgePage.Trace?"watch":"trace");return true;
            case Key.Space:case Key.Key1:case Key.Key2:case Key.Key3:case Key.F1:case Key.F2:return false;
            case Key.S when k.CtrlPressed:return false;
            default:return true;
        }
    }
}
