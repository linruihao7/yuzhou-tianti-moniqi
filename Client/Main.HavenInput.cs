using Cosmos.Core;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using HP=HavenKit.Part;
using HV=HavenKit.View;

public partial class Main
{
    private void WatchHavenPerson(int id)
    {
        if(CityLife.Person(id) is not {} p)return;
        _havenPerson=id;_havenPassenger=false;_havenPage=HavenPage.Family;_havenLine=0;
        _havenFlight=CityLife.Flight(p.Ticket)?.Id??CityLife.Flights.LastOrDefault(f=>f.Person==id)?.Id??0;
        FollowHaven(true);
    }
    private void WatchHavenTicket(int id)
    {
        if(CityLife.Flight(id) is not {} t)return;
        _havenFlight=t.Id;_havenPage=HavenPage.Ticket;_havenPassenger=true;
        if(t.Person>0&&CityLife.Person(t.Person)!=null)_havenPerson=t.Person;
        FollowHaven(true);
    }
    private static int HavenSetting(HavenProgram a,HavenControl c)
    {
        if(c==HavenControl.Freight)return a.Freight;
        bool on=c switch
        {
            HavenControl.Supply=>a.Supply,HavenControl.Life=>a.Life,HavenControl.Parts=>a.SpareSupply,
            HavenControl.Signal=>a.Signal,HavenControl.Power=>a.Power,HavenControl.Water=>a.Water,
            HavenControl.Representation=>a.Representation,HavenControl.Prospect=>a.Prospect,
            HavenControl.Protection=>a.Protection,_=>false
        };
        return on?1:0;
    }
    // A birthday on a year boundary may book a flight before the next planned delivery.
    private long NextHavenBoundary()
    {
        long year=_world.SocialEpoch+((_world.Seconds-_world.SocialEpoch)/World.YearSeconds+1)*World.YearSeconds;
        return Math.Min(_world.NextHavenEvent,year);
    }
    private static long HavenLimit(World w,int years)
    {
        long at=w.Seconds+(long)years*World.YearSeconds;
        return w.Geological?w.Seconds:at;
    }
    private void NextHavenMoment(string mode)
    {
        _world.Paused=true;_fraction=0;
        var a=CityLife;
        long until=HavenLimit(_world,mode=="generation"?35:1);
        var baseline=(a.Births,a.Deaths,a.Grandchild,a.Child);
        var state=(a.Level,a.Autonomous,a.ExpansionPaused,a.MaintenanceDue,a.Life,a.Cooperation,a.Modules.Count);
        var resident=Relative;
        var here=(resident?.Location,resident?.Home,resident?.Job,resident?.Ticket);
        var selected=Booking;
        var leg=selected?.Leg;
        int letters=a.Letters.Count;
        if(mode=="year")_world.RunTo(until);
        else while(_world.Seconds<until&&!_world.Geological)
        {
            long next=NextHavenBoundary();
            if(next<=_world.Seconds||next>until)next=Math.Min(until,_world.Seconds+World.YearSeconds);
            long before=_world.Seconds;
            _world.RunTo(next);
            if(before>=_world.Seconds)break;
            if(mode=="step")break;
            if(baseline!=(a.Births,a.Deaths,a.Grandchild,a.Child))break;
            if(mode=="generation")continue;
            if(state!=(a.Level,a.Autonomous,a.ExpansionPaused,a.MaintenanceDue,a.Life,a.Cooperation,a.Modules.Count)
              ||here!=(resident?.Location,resident?.Home,resident?.Job,resident?.Ticket)
              ||LegChanged()||letters!=a.Letters.Count)break;
        }
        bool LegChanged()=>_havenPage==HavenPage.Ticket && leg!=selected?.Leg;
        if(_havenPage==HavenPage.Family&&_havenPerson==0&&a.Founder>0)WatchHavenPerson(a.Founder);
        _lastYear=_world.Reports.Count;_lastEvents=_world.Events.Count;_havenLetter=_havenLine=0;
        if(_havenAuto)FollowHaven();
    }
    private void HavenAction(string cmd)
    {
        if(cmd=="start"&&_choosingStart&&_havenPreparing==null)
        {
            _havenPark=Park();_havenPreparing=Task.Run(HavenHistories);return;
        }
        if(_world.Haven==null)return;
        if(cmd=="dismiss"){_havenTown=false;return;}
        if(cmd=="open"){OpenHaven();return;}
        if(cmd=="exit"){LeaveHaven(true);return;}
        if(cmd=="kin"){OpenHaven();WatchHavenPerson(_havenPerson);RefreshScene();return;}
        if(!HavenOpen)return;
        var a=CityLife;
        static int Number(string key)=>int.TryParse(key[(key.IndexOf('/')+1)..],out int n)?n:-1;
        if(cmd.StartsWith("who/"))WatchHavenPerson(Number(cmd));
        else if(cmd.StartsWith("trip/")||cmd.StartsWith("event"))WatchHavenTicket(Number(cmd));
        else if(cmd.StartsWith("site/"))
        {
            int i=Number(cmd);
            if(i==0){HavenTown();return;}
            if(i>=1&&i<=3)
            {
                _havenSite=i;_havenPage=HavenPage.Port;
                if(i==1)HavenCamera(HP.City);
                else HavenCamera(HP.Site,i);
            }
        }
        else if(cmd.StartsWith("module/"))
        {
            int i=Number(cmd);
            if(i>=0&&i<a.Modules.Count)SelectHaven(HP.Module,i);
        }
        else if(cmd.StartsWith("set/") && Enum.TryParse<HavenControl>(cmd[4..],out var ctl))
        {
            int old=HavenSetting(a,ctl);
            int value=ctl==HavenControl.Freight?(old+1)%10:1-old;
            if(_world.CanSetHaven(ctl,value))
            {
                _world.Paused=true;_world.SetHaven(ctl,value);_havenLetter=0;
            }
        }
        else switch(cmd)
        {
            case "reset":if(HavenExample&&_havenPreparing==null)_havenPreparing=Task.Run(HavenHistories);break;
            case "home":HavenTown();return;
            case "chart":LeaveHaven(false,true);return;
            case "branch0":SwitchHaven(0);return;
            case "branch1":SwitchHaven(1);return;
            case "family":case "follow":WatchHavenPerson(_havenPerson>0?_havenPerson:a.Founder);break;
            case "port":_havenPage=HavenPage.Port;break;
            case "dispatch":_havenPage=HavenPage.Dispatch;_havenPageNo=0;break;
            case "prior":_havenPageNo=Math.Max(0,_havenPageNo-1);break;
            case "later":_havenPageNo=Math.Min(_havenPageNo+1,Math.Max(0,a.Flights.Count-1)/6);break;
            case "council":_havenPage=HavenPage.Council;_havenLetter=0;break;
            case "route":_havenPage=HavenPage.Preference;break;
            case "letter":_havenLetter=(_havenLetter+1)%Math.Max(1,a.Letters.Count);break;
            case "intervene":_havenPage=HavenPage.Supplies;break;
            case "log":_havenPage=HavenPage.Chronicle;_havenLine=0;break;
            case "older":_havenLine++;break;
            case "newer":_havenLine=Math.Max(0,_havenLine-1);break;
            case "ticket":
                WatchHavenTicket(a.Flight(Relative?.Ticket??0)?.Id??a.Flights.LastOrDefault(t=>t.Person==_havenPerson)?.Id??0);break;
            case "earlierTrip":case "laterTrip":
                if(Booking is {} t)
                {
                    var trips=a.Flights.Where(x=>x.Person==t.Person).ToArray();
                    int i=Array.IndexOf(trips,t);
                    WatchHavenTicket(trips[(i+trips.Length+(cmd=="earlierTrip"?-1:1))%trips.Length].Id);
                }
                break;
            case "structure":_havenPage=HavenPage.Structure;HavenCamera(HP.City);break;
            case "city":HavenCamera(HP.City);break;
            case "window":SelectHaven(HP.Window,_havenModule);break;
            case "focusPort":SelectHaven(HP.Berth,0);break;
            case "stores":SelectHaven(HP.Store,_havenSite);break;
            case "works":SelectHaven(HP.Landmark,_havenSite);break;
            case "orbit":HavenCamera(HP.City,0,HV.Orbit);break;
            case "wide":HavenCamera(HP.City,0,HV.Wide);break;
            case "guides":_havenGuides=!_havenGuides;break;
            case "next":case "step":case "year":case "generation":NextHavenMoment(cmd);break;
        }
        RefreshScene();
    }
    private void HavenBack()
    {
        if(_hideHud)_hideHud=false;
        else if(_havenPage!=HavenPage.Family)HavenAction("family");
        else LeaveHaven(true);
    }
    private bool HavenKey(InputEventKey k)
    {
        if(_havenPreparing!=null)
        {
            if(k.Keycode==Key.Escape){_havenPreparing=null;if(!HavenExample)_havenPark=null;}
            return true;
        }
        if(_lens!=Lens.None)return false;
        if(!HavenOpen)
        {
            if(k.Keycode!=Key.M||!CanSeeHaven)return false;
            OpenHaven();return true;
        }
        switch(k.Keycode)
        {
            case Key.H:_hideHud=!_hideHud;return true;
            case Key.Escape:HavenBack();return true;
            case Key.M:LeaveHaven(true);return true;
            case Key.J:HavenAction("next");return true;
            case Key.F:HavenAction("follow");return true;
            case Key.Home:HavenAction("city");return true;
            case Key.G:HavenAction("guides");return true;
            case Key.Tab:HavenAction(_havenPage==HavenPage.Family?"log":"family");return true;
            case Key.Space:case Key.Key1:case Key.Key2:case Key.Key3:case Key.F1:case Key.F2:case Key.F11:return false;
            case Key.S when k.CtrlPressed:return false;
            default:return true;
        }
    }
}
