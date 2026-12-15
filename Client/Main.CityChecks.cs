using System;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using Cosmos.Core;
using Godot;

public partial class Main
{
    private async Task CityScreens(string folder)
    {
        Directory.CreateDirectory(folder);
        async Task Shot(string name)
        {
            RefreshScene();
            for (int n=0;n<3;n++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            await Capture(Path.Combine(folder,name+".png"));
        }
        Flow(8);
        await Shot("00-星球");
        Check(VistaHit(Spot("tribe"))=="tribe","entry");
        Click(Spot("tribe"));
        Flow(24);
        Check(Landed && !_world.Geological && _world.Primordial && !_world.Paused,"tribe live");
        var town=_world.Settlements.First(t=>t.Population>0);
        int civ=town.CivId,region=town.RegionId;
        await Shot("00-首次定居");
        _world.Paused=true;
        var store=new SaveStore(Path.Combine(_archivePath,"八时代",Guid.NewGuid().ToString("N")));
        var site=VistaLand.Site(region);
        _lens=Lens.None; _hideHud=true; _fading=_bulletinLife=0;
        _world.Step(42*World.DaySeconds - (_world.Seconds-_world.SocialEpoch));
        int count=0;
        for (int y=1;y<=60 && count<8;y++)
        {
            int age=CityAges.At(_world,civ);
            if (age==count)
            {
                _scaleLand=_targetLand=Size.Y/(age>=5 ? 263f:235f);
                _look=_where=site+new Vector2(0,age>=5?-31:-9);
                _simTime=42*y+3.2f;
                long? when=CityAges.ChangedAt(_world,civ,age);
                Check(age==0 || when==_world.Seconds-42*World.DaySeconds,"recorded age transition "+age);
                if (age>0)
                {
                    string before=_world.Digest();
                    var slot=store.Save(_world,CityAges.Names[age]);
                    var restored=store.Load(slot);
                    Check(before==restored.Digest() && CityAges.At(restored,civ)==age &&
                        CityAges.ChangedAt(restored,civ,age)==when,"restore worksite "+age);
                    GD.Print($"CITY_UNLOCK {CityAges.Names[age]} year={_world.Year} restored_start={when}");
                    if(age is 3 or 5 or 7) await Shot($"施工-{age}");
                }
                // Next summer, once all addresses have had time to complete.
                _world.Step(494*World.DaySeconds);
                Check(CityAges.At(_world,civ)==age,"summer of the same age");
                y++;
                string digest=_world.Digest();
                string name=$"{age+1:D2}-{CityAges.Names[age]}";
                await Shot(name);
                _look=_where=site+new Vector2(106,-5);
                _scaleLand=_targetLand=Size.Y/370f;
                await Shot("远景-"+name);
                if (age==7)
                {
                    _look=_where=site+new Vector2(0,-30);
                    _scaleLand=_targetLand=Size.Y/277f;
                    _simTime+=18;
                    await Shot("夜景");
                    _hideHud=false;
                    Visit(region,false);
                    _scaleLand=_targetLand=Size.Y/359f;
                    _look=_where=site+new Vector2(70,-23);
                    _simTime+=22;
                    await Shot("详情");
                    var plaque=site+new Vector2(-127,-22)*Math.Clamp(.68f+_world.Settlements.First(s=>s.CivId==civ && s.RegionId==region).Population/3125f,.69f,1.02f);
                    Check(_towns.HeritageAt(plaque)?.Age==1,"old farm cottage");
                    Click(MapPoint(plaque));
                    Check(_property is {Lot:0} && _towns.InspectBuilding(civ,region,0)?.State.Protected==true,"select heritage");
                    await Shot("老街民居");
                    Click(Spot("local"));
                    await Shot("城镇");
                    Click(Spot("research"));
                    Check(_board==Board.Industry,"eight milestones");
                    await Capture(Path.Combine(folder,"八时代进度.png"));
                    CloseBoard();
                }
                Check(digest==_world.Digest(),"read-only rendering");
                GD.Print($"CITY_FRAME {name} year={y} population={_towns.ResidentPopulation(region)} digest={digest}");
                count++;
                if(count<8) _world.Step(236*World.DaySeconds);
            }
            else _world.Step(World.YearSeconds);
        }
        Check(count==8,"all city styles developed naturally");
        GD.Print("CITY_AGES_OK  natural=8  save+restore=7  shared-seed=20261212");
    }
}
