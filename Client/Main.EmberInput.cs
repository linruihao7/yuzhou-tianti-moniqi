using Cosmos.Core;
using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using EP=EmberKit.Part;
using EV=EmberKit.View;

public partial class Main
{
    private void EmberLook(EV eye,EP part,int i=0,bool push=true)
    {
        if(push&&(_emberLens.Eye!=eye||_emberLens.Part!=part||_emberLens.Index!=i))
        {
            if(_emberStack.Count==24)_emberStack.RemoveAt(0);
            _emberStack.Add(_emberLens);
        }
        _emberLens=new(eye,part,i,Vector2.Zero,1,Vector2.Zero);
        _emberFollow=_emberDetail=false;
        _emberPage=part switch{
            EP.Builder or EP.Collector=>EmberPage.Solar,
            EP.Scout or EP.Ark or EP.Return=>EmberPage.Voyage,
            EP.Relay=>EmberPage.Messages,
            EP.Freighter or EP.Colony=>EmberPage.Colony,
            EP.Dock or EP.Ruin or EP.Mine or EP.Home=>EmberPage.Legacy,
            _=>EmberPage.Overview};
    }
    private void EmberPrevious()
    {
        if(_emberStack.Count==0){EmberLook(EV.System,EP.Star,0,false);return;}
        var prev=_emberStack[^1];_emberStack.RemoveAt(_emberStack.Count-1);
        EmberLook(prev.Eye,prev.Part,prev.Index,false);_emberLens=prev;
    }
    private void EmberBack()
    {
        if(_emberUntil>0)_emberUntil=0;
        else if(_hideHud)_hideHud=false;
        else if(_emberDetail)_emberDetail=false;
        else if(_emberStack.Count>0)EmberPrevious();
        else if(_emberPage!=EmberPage.Overview)_emberPage=EmberPage.Overview;
        else LeaveEmber(true);
    }
    private void DragEmber(InputEventMouseMotion move)
    {
        _emberFollow=false;
        var l=_emberLens;
        if((move.ButtonMask&MouseButtonMask.Middle)!=0)
            _emberLens=l with{Shift=(l.Shift+move.Relative/Size).Clamp(-Vector2.One*.38f,Vector2.One*.38f)};
        else
        {
            var spin=l.Spin-move.Relative*.0057f;
            _emberLens=l with{Spin=new(Mathf.Wrap(spin.X,-Mathf.Pi,Mathf.Pi),Math.Clamp(spin.Y,-1.55f,1.55f))};
        }
    }
    private void ZoomEmber(bool up)=>_emberLens=_emberLens with{Range=Math.Clamp(_emberLens.Range*(up?.8695652f:1.15f),.25f,4)};
    private void PickEmber(Vector2 point)
    {
        var p=_emberKit!.Pick(point*(Vector2)_emberPort!.Size/Size);
        if(p==EP.None)return;
        var eye=p switch{EP.Star=>EV.System,EP.Colony or EP.Home or EP.Mine=>EV.Ground,_=>EV.Close};
        EmberLook(eye,p,_emberKit.LastIndex);
        RefreshScene();
    }
    private void FollowEmber()
    {
        var p=Beacon;
        var flight=p.Return is {Active:true}?EP.Return:p.Ark is {Active:true}?EP.Ark:p.Scout is {Active:true}?EP.Scout:EP.None;
        var builder=p.Builders.FirstOrDefault(x=>x.Active);
        EP part=flight!=EP.None?flight:p.Dock.Found>0&&p.Dock.Scrapped==0?EmberPortPart:
            builder!=null?EP.Builder:p.Founded>0?EP.Colony:p.Dock.Built>0?EmberPortPart:EP.Star;
        var eye=part switch{EP.Star=>EV.System,EP.Colony=>EV.Ground,_=>EV.Close};
        int i=part==EP.Builder?builder!.Index:0;
        if(_emberLens.Part!=part||_emberLens.Index!=i||_emberLens.Eye!=eye)
            EmberLook(eye,part,i,false);
        _emberFollow=true;
    }
    private EP EmberPortPart=>Beacon.Dock.Dark>0&&!Beacon.Dock.Online?EP.Ruin:EP.Dock;
    private void EmberAction(string command)
    {
        if(command=="start"&&_choosingStart&&_world.HasEmber&&_emberPreparing==null)
        {
            _emberPark=Park();_emberPreparing=Task.Run(PrepareEmber);return;
        }
        if(_world.Ember==null)return;
        if(command=="open"){OpenEmber();return;}
        if(command=="exit"){LeaveEmber(true);return;}
        if(!EmberOpen)return;
        var words=command.Split('/');
        int Arg(int i)=>words.Length>i&&int.TryParse(words[i],out var v)?v:0;
        var p=Beacon;
        switch(words[0])
        {
            case "chart":LeaveEmber(false);return;
            case "line":SwitchEmber(Arg(1));return;
            case "back":EmberPrevious();break;
            case "tab":_emberPage=(EmberPage)Arg(1);_emberDetail=false;_emberLog=0;break;
            case "more":_emberDetail=!_emberDetail;_emberLog=0;break;
            case "prev":_emberLog+=4;break;
            case "mail":_emberLog=Math.Clamp(_emberLog+(Arg(1)==1?1:-1),0,Math.Max(0,p.Messages.Count-1));break;
            case "new":_emberLog=Math.Max(0,_emberLog-4);break;
            case "go":EmberLook(Enum.Parse<EV>(words[1]),Enum.Parse<EP>(words[2]),Arg(3));break;
            case "guides":_emberGuides=!_emberGuides;break;
            case "follow":if(_emberFollow)_emberFollow=false;else FollowEmber();break;
            case "reset":_emberLens=_emberLens with{Spin=Vector2.Zero,Shift=Vector2.Zero,Range=1};break;
            case "set":
                _world.Paused=true;_fraction=0;_emberUntil=0;
                var action=Enum.Parse<EmberControl>(words[1]);
                if(_world.CanSetEmber(action,Arg(2)))
                {
                    _world.SetEmber(action,Arg(2));_emberLog=0;
                    if(EmberExample)_emberTracks![EmberSide].Changed=true;
                }
                break;
            case "stop":_emberUntil=0;break;
            case "step":case "next":case "plus":case "mark":
                _world.Paused=true;_fraction=0;_emberLog=0;
                _emberStop=words[0];
                var duration=words[0] switch{
                    "mark"=>Math.Max(0,p.Start+Arg(1)*World.YearSeconds-_world.Seconds),
                    "plus"=>Arg(1)*World.YearSeconds,
                    "step"=>Math.Max(1,Math.Min(World.YearSeconds,_world.NextEmberEvent-_world.Seconds)),
                    _=>World.YearSeconds*100};
                _emberUntil=_world.Seconds+SafeDuration(duration);
                RunEmberJump();break;
        }
        RefreshScene();
    }

    private static object EmberMilestone(EmberProgram p)=>(p.Dock.Built,p.Dock.Dark,p.Offline,p.Reconnected,p.Founded,p.Extinct,p.Dock.Found,
                p.Dock.Approached,p.Dock.Surveyed,p.Dock.Protected,p.Dock.Relit,p.Dock.Scrapped,p.FirstPower,
                p.FirstFailure,p.FirstRepair,p.Surveyed,p.Chartered,p.ThirdContact,p.Evacuation,
                p.Scout?.Leg,p.Ark?.Leg,p.Return?.Leg,p.Decision,p.Known,p.Interrupted);
    private void EmberDecision()
    {
        _world.Paused=true;_emberUntil=0;_fraction=0;
        EmberLook(EV.Close,EmberPortPart);
        _hideHud=false;
    }
    private string _emberStop="";
    // Advance in the same order as live play. Yield to input and drawing during
    // century jumps; cancellation leaves the actual intermediate state intact.
    private void RunEmberJump()
    {
        if(_lens!=Lens.None||!_world.Paused||!EmberOpen){_emberUntil=0;return;}
        var p=Beacon;
        var deadline=Time.GetTicksUsec()+6700;
        while(_world.Seconds<_emberUntil)
        {
            long prior=_world.Seconds;
            long end=Math.Min(_emberUntil,prior+World.YearSeconds);
            bool next=_emberStop=="next";
            bool waiting=EmberExample&&p.Dock.Surveyed==0;
            if(next||waiting&&p.Dock.Approached>0)end=Math.Min(end,Math.Max(prior+1,_world.NextEmberEvent));
            if(waiting&&p.NextRuin>prior)end=Math.Min(end,p.NextRuin);
            if(waiting&&p.Return is {Active:true})end=Math.Min(end,prior+30*World.DaySeconds);
            var count=p.Collectors.Count;
            var state=next?EmberMilestone(p):null;
            int shipments=p.Trades.Count,orders=p.Messages.Count,received=next&&_emberPage==EmberPage.Messages?p.ReceivedMessages:0;
            var builder=p.Builders[0].Leg;
            _world.RunTo(end);
            if(waiting&&p.Dock.Surveyed!=0){EmberDecision();return;}
            bool stop=prior==_world.Seconds;
            if(next)
            {
                stop|=!Equals(state,EmberMilestone(p));
                if(_emberPage==EmberPage.Messages)stop|=orders!=p.Messages.Count||received!=p.ReceivedMessages;
                if(_emberPage==EmberPage.Colony)stop|=shipments!=p.Trades.Count;
                if(_emberPage==EmberPage.Solar)stop|=builder!=p.Builders[0].Leg;
                stop|=count==0&&p.Collectors.Count>0||count<p.Slots&&p.Collectors.Count>=p.Slots;
            }
            if(stop){_emberUntil=0;break;}
            if(Time.GetTicksUsec()>=deadline)break;
        }
        if(_world.Seconds>=_emberUntil)_emberUntil=0;
    }

    private bool EmberKey(InputEventKey key)
    {
        if(_emberPreparing!=null)
        {
            if(key.Keycode==Key.Escape){_emberPreparing=null;ClearEmberExample();}
            return true;
        }
        if(_lens!=Lens.None)return false;
        if(!EmberOpen)
        {
            if(key.Keycode!=Key.F8)return false;
            if(_choosingStart&&_world.HasEmber)EmberAction("start");
            else if(CanSeeEmber)OpenEmber();
            else return false;
            return true;
        }
        switch(key.Keycode)
        {
            case Key.F8:LeaveEmber(true);return true;
            case Key.Escape:EmberBack();return true;
            case Key.N:EmberAction("tab/4");return true;
            case Key.G:EmberAction("guides");return true;
            case Key.F:EmberAction("follow");return true;
            case Key.Home:EmberAction("reset");return true;
            case Key.J:EmberAction(_emberUntil>0?"stop":"next");return true;
            case Key.Tab:EmberAction(_emberLens.Eye switch{
                EV.Galaxy=>"go/System/Star",EV.System=>"go/Orbit/Home",EV.Orbit=>Beacon.Dock.Built>0&&Beacon.Dock.Scrapped==0?"go/Close/"+EmberPortPart:"go/Ground/Home",
                EV.Close=>"go/Ground/Home",_=>"go/Galaxy/Star"});return true;
            case Key.Space when _emberUntil>0:_emberUntil=0;return true;
            case Key.H:case Key.Space:case Key.Key1:case Key.Key2:case Key.Key3:case Key.F1:case Key.F2:case Key.F11:
                if(key.Keycode!=Key.H)_emberUntil=0;
                return false;
            case Key.S when key.CtrlPressed:_emberUntil=0;return false;
            default:return true;
        }
    }
}
