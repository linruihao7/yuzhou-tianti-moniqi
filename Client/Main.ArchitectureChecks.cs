using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Cosmos.Core;
using Godot;

public partial class Main
{
    // Natural, unedited playthroughs. Only the camera, daylight and simulation speed
    // are controlled so the same address can be compared across the entire album.
    private async Task ArchitectureScreens(string folder)
    {
        Directory.CreateDirectory(folder);
        async Task Shot(string name)
        {
            RefreshScene();
            for (int i=0;i<2;i++) await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            await Capture(Path.Combine(folder,name+".png"));
        }
        Flow(8);
        await Shot("种子");
        string digest=_world.Digest();
        for(int n=0;n<5;n++)
        {
            int before=TribeSeed;
            string prior=TribeStyle;
            Click(Spot("tribeRoll"));
            Check(TribeStyle!=prior && TribeSeed!=before && TribeSeed!=DefaultTribeSeed && _world.Digest()==digest,"reroll");
        }
        await Shot("换个世界");
        Click(Spot("tribeReset"));
        Check(TribeSeed==DefaultTribeSeed && _world.Digest()==digest,"reset seed");
        int group=Enumerable.Range(0,128).Select(i=>20261211+3*i)
            .First(x=>SelectTribeSeed(x)&&SelectTribeSeed(x+1)&&SelectTribeSeed(x+2));
        int[] spans=[1825,635,905,635,2090,920,2030,2555];
        bool[,] seen=new bool[8,3];
        int frames=0,steps=0,links=0,trees=0,hidden=0;
        for(int seed=group;seed<group+3;seed++)
        {
            Check(SelectTribeSeed(seed),"eligible seed");
            if(seed==group) Click(Spot("tribe")); else NewJourney(5);
            Check(Landed && _world.Seed==seed && !_world.Geological,"selected seed reached settlement");
            _world.Paused=true;
            _lens=Lens.None; _hideHud=true; _fading=_bulletinLife=0;
            var town=_world.Settlements.First(t=>t.Population>0);
            int civ=town.CivId,region=town.RegionId;
            var site=VistaLand.Site(region);
            for(int age=0;age<8;age++)
            {
                while(CityAges.At(_world,civ)<age && _world.Year<65)
                    _world.Step(World.YearSeconds-(_world.Seconds-_world.SocialEpoch)%World.YearSeconds);
                Check(CityAges.At(_world,civ)==age,$"era {age} seed {seed}");
                int family=new CityArchitecture(_world,town).Theme;
                if(age==0) Check(TribeStyle==CityArchitecture.Tradition(0,family),"opening style preview");
                Check(!seen[age,family],"different local traditions");
                seen[age,family]=true;
                var start=_world.Seconds;
                _scaleLand=_targetLand=Size.Y/(age==7?253f:209f);
                _look=_where=site+new Vector2(0,age>=5?-40:-16);
                _simTime=42*(age+1)+3.2f;
                void Advance(int day)
                {
                    long target=start+day*World.DaySeconds;
                    if(target>_world.Seconds) _world.Step(target-_world.Seconds);
                    Check(CityAges.At(_world,civ)==age,$"same age {age} day {day} seed {seed}");
                }
                for(int level=1;level<=3;level++)
                {
                    if(age==3 && seed==group && level==2)
                    {
                        _hideHud=false;
                        Advance((int)(spans[age]*.34)+6);
                        RefreshScene();
                        var hall=_towns.InspectBuilding(civ,region,-1)!.Value;
                        Click(MapPoint(hall.Foot+new Vector2(0,-24)));
                        Check(_property is {Lot:-1},"click building");
                        for(int k=0;k<3;k++)
                        {
                            Advance((int)(spans[age]*.34)+6+20*k);
                            string phase=new[]{"打基础","搭主体","封顶修饰"}[k];
                            await Shot("施工-"+phase);
                            Check(_towns.InspectBuilding(civ,region,-1)?.State.Phase==phase,"construction "+phase);
                        }
                        Click(Spot("nextLot"));
                        Check(_property is {Lot:0},"inspect neighbour");
                        await Shot("下一栋");
                        Click(Spot("local"));
                        await Shot("城镇入口");
                        Click(Spot("landmark"));
                        Check(_property is {Lot:-1},"landmark button");
                        _lens=Lens.None; _hideHud=true; _property=null;
                    }
                    Advance(level==1?165:(int)(spans[age]*(level==2?.54:.95)));
                    var state=new CityArchitecture(_world,town).At(-1,_world.Seconds);
                    Check(state.Level==level&&!state.Working&&state.Family==family,
                        $"level mismatch seed={seed} age={age} level={level} {state}");
                    string before=_world.Digest();
                    await Shot($"a{age}-f{family}-l{level}");
                    Check(_towns.InspectBuilding(civ,region,-1)?.State==state && _world.Digest()==before,
                        "visible grade follows unmodified ledger");
                    frames++;
                }
                _look=_where=site+new Vector2(0,age>=4?-31:-19);
                _scaleLand=_targetLand=Size.Y/(age>=4?294f:267f);
                await Shot($"town-{age}-{family}");
                var street=_towns.StreetAudit();
                var edges=_towns.StreetTerrainAudit();
                GD.Print($"ACCESS age={age} family={family} links={street.Links} water={edges.Wet} slope={edges.Slope} inland={edges.Crossings}");
                Check(edges.Wet==0 && edges.Slope==0 && street.Links==_towns.Fields.Count && street.Conflicts==0 && street.PickedHidden==0,
                    $"city access age={age} family={family} street={street}");
                links+=street.Links;trees+=street.Trees;hidden+=street.Hidden;
                if((age,family) is (0,1) or (1,1))
                {
                    for(int i=1;i<=450;i++)
                    {
                        _towns.Present(_world,Planet,_simTime+i*.08f,1,false);
                        var sample=_towns.DeckOccupancy();
                        Check(sample.Total>0 && sample.Outside==0,$"resident off pier age={age} step={i} {sample}");
                        steps+=sample.Total;
                    }
                }
                if(age>=4)
                {
                    _simTime+=17;
                    await Shot($"night-{age}-{family}");
                }
                GD.Print($"STYLE seed={seed} age={age} family={family} name={CityArchitecture.Pattern(age,family)} levels=3");
            }
        }
        Check(frames==72,"complete architecture album");
        Check(links>0 && trees>0 && hidden>0,"street and depth checks exercised");
        GD.Print($"STREET_OK scenes=24 links={links} trees={trees} conflicts=0 hidden={hidden} picked_hidden=0");
        GD.Print($"STYLES_OK  natural_seeds={group},{group+1},{group+2}  grades={frames}  phases=3  inspect+reroll+reset  pier_samples={steps}  towns=24  nights=12");
    }
}
