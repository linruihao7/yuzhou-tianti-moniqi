using System;
using System.Collections.Generic;
using Godot;

public partial class VistaVillage
{
    // Plans are made in the town's own coordinates. Store one set of walkable cells
    // per town, then keep only the turns on each person's route between two stops.
    private sealed class Streets
    {
        private const int Width = 85, Height = 49, Size = Width * Height;
        private readonly bool[] _closed = new bool[Size];
        private readonly int[] _parent = new int[Size], _work = new int[Size];
        private static int X(float x) => Math.Clamp((int)MathF.Round(x / 4) + 42, 0, Width - 1);
        private static int Y(float y) => Math.Clamp((int)MathF.Round(y / 4) + 21, 0, Height - 1);
        private static Vector2 Point(int cell) => new(4 * (cell % Width - 42), 4 * (cell / Width - 21));

        public readonly List<(Vector2 A,Vector2 B,float Radius)> Piers = [];

        // Rasterise the very same pier segments that Ground draws. Constrain
        // wandering, spawning, rest stops and steering to the connected deck.
        private void Marsh(Town town)
        {
            void Link(Vector2 a,Vector2 b,float radius=5.5f) => Piers.Add((a,b,radius));
            void Spur(Vector2 b)
            {
                var at=new Vector2(b.X,4);
                if(b.Y<0) Link(at,b+new Vector2(0,4));
                else Link(at,b);
            }
            Link(new(-150,4),new(150,4),7);
            Link(new(0,4),Hall,7);
            Link(Plaza,Shop);
            Link(Plaza,new(11,48));
            Link(new(11,48),Market+new Vector2(0,5));
            for(int i=0;i<town.Homes;i++)Spur(Dwellings[i]);
            Spur(Mill); Spur(Depot);
            foreach(var farm in Rows)
            {
                Spur(farm);
                Link(farm-new Vector2(20,0),farm+new Vector2(20,0),8);
            }
            for(int i=0;i<Size;i++)
                if(!_closed[i])_closed[i]=!OnDeck(Point(i),-1.3f);
            // A house can cut a spur in two. Keep the component reachable from
            // the plaza, so a shortest-path fallback never crosses open water.
            int start=Nearest(Plaza);
            Array.Fill(_parent,-1);
            _work[0]=start;
            _parent[start]=start;
            int length=1;
            for(int i=0;i<length;i++)
            {
                int cell=_work[i];
                if(cell>=Width)Add(cell-Width);
                if(cell<Size-Width)Add(cell+Width);
                if(cell%Width!=0)Add(cell-1);
                if(cell%Width!=Width-1)Add(cell+1);
            }
            void Add(int cell)
            {
                if(_closed[cell]||_parent[cell]!=-1)return;
                _parent[cell]=start;
                _work[length++]=cell;
            }
            for(int i=0;i<Size;i++) _closed[i]=_parent[i]==-1;
        }

        public bool OnDeck(Vector2 point,float margin=0)
        {
            var court=point-new Vector2(0,3);
            court.Y*=1.8f;
            if(court.LengthSquared()<(29+margin)*(29+margin))return true;
            foreach(var (a,b,radius) in Piers)
            {
                Vector2 ab=b-a;
                float u=Math.Clamp((point-a).Dot(ab)/ab.LengthSquared(),0,1);
                if((a+ab*u-point).LengthSquared()<=(radius+margin)*(radius+margin))return true;
            }
            return false;
        }

        public void LayOut(Town town)
        {
            for (int i = 0; i < town.Homes; ++i)
                Block(Dwellings[i], 14, 17);
            for (int i=0;i<Shops.Length;i++)
            {
                var s=Shops[i];
                if (!ShopVisible(town,i)) continue;
                Block(s.Door,10,12);
            }
            Block(Hall,29,27);
            Block(Depot,17,20);
            Block(Mill,16,22);
            if (town.Age >= 2) Block(Shop,16,town.Tech.Workshop ? 20 : 7);
            Block(Market,14,14);
            Block(new(-14,13),6,5);
            if (town.Tech.Observatory && town.Tech.ObservatoryRegion == town.Region)
                Block(Sky,15,28);
            if (town.Tower.RegionId == town.Region && town.Tower.Status != "None")
                Block(new(132,-50),8,19);
            if(Locale(town) is 1 or 4)Marsh(town);
        }

        private void Block(Vector2 p, int radius, int height)
        {
            int left = X(p.X - radius), right = X(p.X + radius);
            int bottom = Y(p.Y + 1);
            for (int y = Y(p.Y - height); y <= bottom; ++y)
            for (int x = left; x <= right; ++x)
                _closed[y * Width + x] = true;
        }

        private int Nearest(Vector2 point)
        {
            int x = X(point.X), y = Y(point.Y);
            int cell = y * Width + x;
            if (!_closed[cell]) return cell;
            for (int distance = 1; distance < Width + Height; ++distance)
            {
                for (int offset = 0; offset <= distance; ++offset)
                {
                    int step = distance - offset;
                    int right = Math.Min(x + offset, Width-1), left = Math.Max(x - offset, 0);
                    int down = Math.Min(y + step, Height-1) * Width, up = Math.Max(y - step, 0) * Width;
                    if (!_closed[down + right]) return down + right;
                    if (!_closed[down + left]) return down + left;
                    if (!_closed[up + right]) return up + right;
                    if (!_closed[up + left]) return up + left;
                }
            }
            return cell;
        }

        public Vector2 Entrance(Vector2 point) => Point(Nearest(point));
        public bool Walkable(Vector2 point)=>!_closed[Y(point.Y)*Width+X(point.X)]
            && (Piers.Count==0 || OnDeck(point));

        private bool Clear(int start, int end)
        {
            int x = start % Width, y = start / Width;
            int dx = end % Width - x, dy = end / Width - y;
            int steps = Math.Max(Math.Abs(dx), Math.Abs(dy));
            if(Piers.Count>0)
            {
                var a=Point(start); var b=Point(end);
                for(int i=1;i<steps*6;i++)
                    if(!OnDeck(a.Lerp(b,i/(float)(steps*6)),-1))return false;
            }
            for (int i = 1; i < steps; ++i)
            {
                int col = x + (int)MathF.Round((float)i * dx / steps);
                int row = y + (int)MathF.Round((float)i * dy / steps);
                if (_closed[row * Width + col]) return false;
            }
            return true;
        }

        public void Plan(Resident person, Vector2 destination)
        {
            var town = person.Home;
            int start = Nearest((person.Pos - town.Center) / town.Stretch);
            int end = Nearest(destination);
            List<Vector2> stops = person.Stops;
            stops.Clear();
            // A job change can interrupt a diagonal walk between grid points.
            // Return to its first checked cell before following the next segment.
            if(Piers.Count>0 && person.Pos.DistanceTo(town.Point(Point(start)))>.4f)
                stops.Add(town.Point(Point(start)));
            if (!Clear(start,end))
            {
                Array.Fill(_parent,-1);
                _parent[end] = end;
                _work[0] = end;
                int count = 1;
                for (int i = 0; i < count && _parent[start] == -1; ++i)
                {
                    int cell = _work[i];
                    if (cell >= Width) Visit(cell-Width,cell);
                    if (cell < Size-Width) Visit(cell+Width,cell);
                    if (cell % Width != 0) Visit(cell-1,cell);
                    if (cell % Width != Width-1) Visit(cell+1,cell);
                }
                void Visit(int next, int from)
                {
                    if (_closed[next] || _parent[next] != -1) return;
                    _work[count++] = next;
                    _parent[next] = from;
                }
                if (_parent[start] != -1)
                {
                    for (int corner = start; corner != end;)
                    {
                        int next = _parent[corner];
                        while (next != end && Clear(corner,_parent[next])) next = _parent[next];
                        if (next != end) stops.Add(town.Point(Point(next)));
                        corner = next;
                    }
                }
            }
            stops.Add(town.Point(Point(end)));
            person.NextStop = 0;
            person.Goal = stops[0];
        }
    }

    internal (int Total,int Outside) DeckOccupancy()
    {
        int total=0, outside=0;
        foreach(var p in _roster.Values)
        {
            var t=p.Home;
            if(t.Roads.Piers.Count==0 || p.Journey!=Journey.None)continue;
            total++;
            if(!t.Roads.OnDeck((p.Pos+p.Offset-t.Center)/t.Stretch))
            {
                GD.Print($"PIER_OUTSIDE id={p.Id} at={(p.Pos-t.Center)/t.Stretch} offset={p.Offset} goal={(p.Goal-t.Center)/t.Stretch}");
                outside++;
            }
        }
        return(total,outside);
    }

    // Keep people readable in a crowded marketplace without changing their destination
    // or queue order. Each person steps a little to one side on passing a neighbour.
    private static void GiveWay(Town town, float weight)
    {
        foreach (var p in town.People)
        {
            if (p.Journey != Journey.None) continue;
            var current = p.Pos + p.Offset;
            var lean = p.Offset * .84f;
            foreach (var q in town.People)
            {
                if (p == q || q.Journey != Journey.None) continue;
                var dist = current - q.Pos - q.Offset;
                float gap = dist.LengthSquared();
                if (gap > 225) continue;
                if (gap < .01f) dist = p.Id < q.Id ? Vector2.Right : Vector2.Left;
                lean += dist.Normalized() * ((15 - MathF.Sqrt(gap)) * .42f);
            }
            // A side step may not cut through a door jamb, the corner of a
            // building, or off a raised pier. Shorten it until the feet fit.
            Vector2 side=p.Offset.Lerp(lean.LimitLength(12),weight);
            while(side.LengthSquared()>.04f && !town.Roads.Walkable((p.Pos+side-town.Center)/town.Stretch))
                side*=.5f;
            p.Offset=side.LengthSquared()>.04f?side:Vector2.Zero;
        }
    }
}
