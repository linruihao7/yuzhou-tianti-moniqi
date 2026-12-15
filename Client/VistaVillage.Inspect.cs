using System;
using Godot;
using Cosmos.Core;

public partial class VistaVillage
{
    private static readonly string[] Landmark = ["部落会所","村庄会堂","城邦神庙","城镇要塞","工业中心","城市中心","花园中心","太空电梯"];
    private static readonly string[,] Utility =
    {
        { "晾晒架","晾网架","木栈架" },{ "风车磨坊","水轮磨坊","水磨坊" },
        { "水渠工坊","穹顶水阁","祭台" },{ "风车磨坊","熔炉","钟楼" },
        { "水塔","水塔","水塔" },{ "供能站","供能站","供能站" },
        { "风力电站","风力电站","风力电站" },{ "能源枢纽","能源枢纽","能源枢纽" }
    };
    private static readonly string[] Square = ["营火","水井","石泉","广场喷泉","街心喷泉","城市喷泉","光泉","星光喷泉"];

    public readonly record struct BuildingInfo(int Region,int Civ,int Lot,string Name,Vector2 Foot,BuildingState State,int Count,string? Craft=null)
    {
        public string Caption=>Craft!=null || Lot!=-1?Name:State.Pattern;
    }

    private static Vector2 Address(int id) => id switch
    {
        -1=>Hall, -2=>Depot, -3=>Mill, -4=>Market, -5=>new(-14,13), -6=>Shop,
        >=12=>Shops[id-12].Door, _=>Dwellings[id]
    };

    private Vector2 LotAddress(Town t,int id) => id==-5 && t.OpenDays(_lastTick)<140 ? new(-25,34) : Address(id);

    private bool Exists(Town t,int id)
    {
        if(_time<t.FoundedAt || id== -6 && !t.Tech.Workshop || id< -6 || id>=12+Shops.Length) return false;
        if(id>=12 ? !ShopVisible(t,id-12) : id>=t.Homes) return false;
        var state=t.Building(id,_lastTick);
        return !state.Waiting || state.Level>0;
    }

    public BuildingInfo? InspectBuilding(int civ,int region,int id)
    {
        if(Home(civ,region) is not {} t || !Exists(t,id)) return null;
        var b=t.Building(id,_lastTick);
        string name=id switch
        {
            -1=>Landmark[b.Age], -2=>t.Register?.Trade switch
            {
                TownTrade.Farm=>"谷物筒仓", TownTrade.Mine=>"矿料转运站", TownTrade.Port=>"港湾货栈",
                _=>b.Age==0?"储藏架":b.Age<4?"粮仓":"仓储中心"
            },
            -3=>Utility[b.Age,b.Family], -4=>b.Age==0?"营地木架":b.Age<4?"露天集市":"商业中心",
            -5=>(b.Age,b.Family) switch { (2,2) or (3,1)=>"火坛", (3,2)=>"灯亭", _=>Square[b.Age] },
            -6=>b.Age==7?"发射台":"生产工坊",
            >=12=>"临街店屋", _=>b.Protected?"老街民居":b.Age==0?"部落民居":"居民住宅"
        };
        int count=0;
        for(int i=-6;i<12+Shops.Length;i++) if(Exists(t,i)) count++;
        if(id==-5 && t.OpenDays(_lastTick)<140)name=t.Age>=4 || t.FromLanding?"临时净水塔":"取水井";
        if(t.FromLanding && t.OpenDays(_lastTick)<140 && id is 0 or 1 or -2)name=id==-2?"登陆物资舱":"移民居住舱";
        var design=t.OpenDays(_lastTick)<140?null:Blueprint(t,id,b);
        string? style=design is {} art?Paths.Name(art.Kind)+(art.Transformed?"飞升":"技术")+(art.Live?"":" · 停运"):null;
        return new(region,civ,id,design?.Name(id)??name,t.Point(LotAddress(t,id)),b,count,style);
    }

    public int NextBuilding(int civ,int region,int current)
    {
        if(Home(civ,region) is not {} t) return -1;
        int n=18+Shops.Length;
        for(int i=1;i<=n;i++)
        {
            int candidate=(current+6+i)%n-6;
            if(Exists(t,candidate)) return candidate;
        }
        return -1;
    }

    public (int Region,int Civ,int Lot)? BuildingAt(Vector2 world)
    {
        if(SurfaceAt(world) is {} face)
        {
            if(face.Lot>=-6 && Exists(face.Town,face.Lot))return(face.Town.Region,face.Town.Civ,face.Lot);
            return null;
        }
        foreach(var t in _towns)
        {
            var local=(world-t.Center)/t.Stretch;
            if(Math.Abs(local.X)>168 || local.Y < -200 || local.Y>100) continue;
            float score=float.MaxValue;
            int best=-20;
            for(int i=-6;i<12+Shops.Length;i++)
            {
                if(!Exists(t,i)) continue;
                var at=LotAddress(t,i);
                Vector2 d=local-at;
                var b=t.Building(i,_lastTick);
                float w=i==-1?30:i==-5?10:i<0?18:15;
                float h=i==-1 ? b.Age switch
                {
                    0=>44, 1=>56, 2=>71, 3=>56+13*b.Level,
                    4=>90, 5 or 6=>76+15*b.Level, _=>155
                } : i==-5?16:i<0?43:b.Age>=4 ? at.Y<0?76:52 : 30+5*b.Level;
                if(i>=12) h*=Shops[i-12].Size;
                if(b.Level==0) h=i==-1&&b.Age>=4 ? 80:27;
                if(Math.Abs(d.X)>w || d.Y>4 || d.Y< -h) continue;
                float measure=Math.Abs(d.X/w)*.6f+Math.Abs((d.Y/h)+.31f);
                if(measure<score) {score=measure;best=i;}
            }
            if(best!= -20) return(t.Region,t.Civ,best);
        }
        return null;
    }
}
