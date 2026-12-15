using Cosmos.Core;
using Godot;
using System;
using System.Linq;

public partial class Main
{
    // Keep the simulation identity, never a slot in a changing shift roster.
    private int _watchWorker=-1,_crewCursor=-1;
    private static readonly Color VStop=new("ffa991");

    private void ClearFieldTracking()
    {
        _watchWorker=_crewCursor=-1;
        _ride=false;
    }

    private VistaVillage.OnSite? ShiftAt(Vector2 pos) =>
        _towns.WorkerAt(pos,Math.Clamp(11/_scaleLand,1.6f,4.5f));

    private ShiftWorker? CrewMember(VistaVillage.Outpost field)
    {
        var roster=field.Work.Workers;
        if(_crewCursor>=0)
            foreach(var person in roster)
                if(person.Id==_crewCursor)return person;
        return _towns.FirstWorker(field)?.Worker??roster.FirstOrDefault();
    }

    private void WatchShift(VistaVillage.OnSite shift)
    {
        FieldFocus(shift.Site);
        _crewCursor=_watchWorker=shift.Worker.Id;
        _targetLand=Math.Clamp(6f/shift.Site.Plot.Scale,5.5f,MaxSurfaceZoom);
        _where=ClampLook(shift.Position+new Vector2(168/_targetLand,-2));
    }

    private void FollowShift(VistaVillage.Outpost field)
    {
        if(_towns.Worker(_watchWorker) is {} shift)
        {
            if(shift.Site.Region!=field.Region||shift.Site.Civ!=field.Civ||shift.Site.State.Kind!=field.State.Kind)
                WatchShift(shift);
            else _where=ClampLook(shift.Position+new Vector2(168/_targetLand,-2));
            return;
        }
        int id=_watchWorker;
        FieldFocus(field);
        _crewCursor=id;
        Tell(field.Work.Workers.Any(w=>w.Id==id&&w.Sick)?"这名工人正在休养，已返回设施。":"班组有变，已返回设施。");
    }

    private void ToggleShift(VistaVillage.Outpost field)
    {
        if(_watchWorker>=0)
        {
            int id=_watchWorker;
            FieldFocus(field);
            _crewCursor=id;
        }
        else if(CrewMember(field) is {} member && _towns.Worker(member.Id) is {} shift) WatchShift(shift);
        else Tell("工人不在现场，点「换一位」查看其他岗位。");
    }

    private void NextShift(VistaVillage.Outpost field)
    {
        var roster=field.Work.Workers;
        if(roster.Length<2||CrewMember(field) is not {} member)return;
        int next=(Array.FindIndex(roster,p=>p.Id==member.Id)+1)%roster.Length;
        var person=roster[next];
        if(_watchWorker>=0)
        {
            if(_towns.Worker(person.Id) is {} shift){WatchShift(shift);return;}
            FieldFocus(field);
        }
        _crewCursor=person.Id;
    }

    private void WatchVehicle(VistaVillage.Outpost field)
    {
        if(!field.HasCarrier)return;
        FieldFocus(field);
        _ride=true;
        _targetLand=Math.Clamp(Size.Y/(field.Haul.Length+110),1.85f,3.8f);
        _where=ClampLook(field.Vehicle+new Vector2(166/_targetLand,-10));
    }

    private void ToggleFieldRoad(VistaVillage.Outpost field)
    {
        bool closed=!field.Work.Closed;
        var command=_world.PreviewRoad(field.Civ,field.Region,field.State.Kind,closed);
        if(command==null||!_world.CanConfirm(command))
        {
            RefreshScene();
            Tell("道路状态已变化，请重新查看。");
            return;
        }
        // Use the normal intervention path, including the recovery snapshot
        // and the existing retry/cancel dialog if the save cannot be written.
        FreezeForEdit();
        _preview=command;
        ApplyEdit(true);
        if(!InVista)return;
        RefreshScene();
        if(_world.RoadClosed(field.Civ,field.Region,field.State.Kind)==closed)
            Tell(field.State.Name+(closed?"已封路，运输暂停。":"已恢复通行。"));
        else Tell("道路未变，点设施重新查看。");
    }

    private void GuideWorkers(float width,float height)
    {
        if(WaitingForChoice)return;
        var found=_watchWorker>=0&&_lens==Lens.Outpost?_towns.Worker(_watchWorker):
            _scaleLand>=1.25f&&VistaHit(_pointer)==""?ShiftAt(Unproject(_pointer)):null;
        if(found is not {} shift)return;
        var point=MapPoint(shift.Position);
        float radius=Math.Clamp(6.2f*shift.Site.Plot.Scale*_scaleLand+3,10,72);
        _hud.DrawArc(point,radius,0,Mathf.Tau,40,new Color("0b211ff0"),4,true);
        _hud.DrawArc(point,radius,0,Mathf.Tau,40,VSea,2,true);
        var label=point-Vector2.Down*(radius+21);
        if(label.X<82||label.X>width-(_lens==Lens.None?82:448)||label.Y<98||label.Y>height-96)return;
        Plate(new(label.X-74,label.Y-14,148,28),VGlass,VBorder,8);
        Caption(shift.Worker.Name+"  ·  "+shift.Worker.Role,label.X,label.Y,14,VSea,136,true);
    }
}
