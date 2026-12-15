using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class Main
{
    private readonly List<(Rect2 Rect,string Id)> _zones = [];
    private readonly Dictionary<(Color,Color,int), StyleBoxFlat> _plates = [];
    private static readonly Color VPaper = new("ffedd0"), VGold = new("f6ca80"), VPale = new("edede6"),
        VMist = new("b4c6ca"), VGlass = new("081723ee"), VBorder = new("b9d9dd37"),
        VClear = new("102634ec"), VSea = new("87e1d6"), VText = new("132126");
    private GradientTexture2D? _vignette;
    private const int VLight = 1, VMuted = 2, VActive = 3, VPlain = 4;
    private string VistaHit(Vector2 p)
    {
        for (int n = _zones.Count-1; n >= 0; n--)
            if (_zones[n].Rect.HasPoint(p)) return _zones[n].Id;
        return "";
    }

    private Vector2 Spot(string key) => _zones.Last(z => z.Id == key).Rect.GetCenter();

    private void Plate(Rect2 r, Color c, Color line, int curve=12)
    {
        if (!_plates.TryGetValue((c,line,curve),out var box))
        {
            box = new StyleBoxFlat { BgColor = c, BorderColor = line, AntiAliasing = true };
            box.SetCornerRadiusAll(curve);
            if (line.A > 0) box.SetBorderWidthAll(1);
            _plates[(c,line,curve)] = box;
        }
        _hud.DrawStyleBox(box,r);
    }

    private void Shade(Rect2 box, bool horizontal)
    {
        if (_vignette == null)
        {
            var gradient = new Gradient();
            gradient.SetColor(0, new Color("020b15f5"));
            gradient.SetColor(1, new Color("020b1500"));
            _vignette = new GradientTexture2D { Gradient = gradient, Width = 256, Height = 2,
                FillFrom = Vector2.Zero, FillTo = Vector2.Right };
        }
        if (horizontal) _hud.DrawTextureRect(_vignette,box,false);
        else
        {
            _hud.DrawSetTransform(box.Position,Mathf.Pi/2);
            _hud.DrawTextureRect(_vignette,new Rect2(0,-box.Size.X,box.Size.Y,box.Size.X),false);
            _hud.DrawSetTransform(Vector2.Zero);
        }
    }

    private void Caption(string text, float x, float y, int px, Color color, float limit = -1, bool center = false, bool shadow = false)
    {
        var font = GetThemeDefaultFont();
        int size = px >= 40 ? px : AccessSize(px);
        if (limit > 0)
        {
            while (size > px && font.GetStringSize(text,fontSize:size).X > limit) size--;
            if (font.GetStringSize(text,fontSize:size).X > limit)
            {
                var count = text.Length;
                while (count > 0 && font.GetStringSize(text[..count]+"…",fontSize:size).X > limit) count--;
                text = text[..count]+"…";
            }
        }
        if (center) x -= font.GetStringSize(text,fontSize:size).X*.5f;
        Vector2 at = new Vector2(x,y+(font.GetAscent(size)-font.GetDescent(size))*.5f).Round();
        if (shadow) _hud.DrawStringOutline(font,at,text,HorizontalAlignment.Left,-1,size,4,new Color("03101da6"));
        _hud.DrawString(font,at,text,HorizontalAlignment.Left,-1,size,color);
    }

    private void Stroke(Vector2 from, Vector2 to, Color line, float width=1.5f)
        => _hud.DrawLine(from,to,line,width,true);

    private void Emblem(string id, Vector2 c, Color col)
    {
        void Mark(float x,float y,float a,float b) => Stroke(c+new Vector2(x,y),c+new Vector2(a,b),col,1.7f);
        void O(float x,float y,float radius) => _hud.DrawArc(c+new Vector2(x,y),radius,0,Mathf.Tau,32,col,1.65f,true);
        switch (id)
        {
            case "trail":
                Mark(-8,7,-8,-9);Mark(-8,-9,7,-5);Mark(7,-5,-8,-1);Mark(-11,7,-4,7);
                _hud.DrawCircle(c+new Vector2(4,7),1.5f,col);_hud.DrawCircle(c+new Vector2(9,4),1.5f,col);break;
            case "fields":
                Mark(-10,7,10,7);Mark(-9,7,-9,-1);Mark(-9,-1,-2,-6);Mark(-2,-6,4,-1);Mark(4,-1,4,7);
                Mark(6,-8,9,-8);Mark(8,-8,8,6);Mark(-4,6,-4,1);Mark(0,6,0,1);break;
            case "up": case "system":
                O(0,0,6); _hud.DrawSetTransform(c,-.5f,new(1,.34f));
                _hud.DrawArc(Vector2.Zero,12,0,Mathf.Tau,36,col,2.3f,true); _hud.DrawSetTransform(Vector2.Zero); break;
            case "pause":
                if (_world.Paused) _hud.DrawColoredPolygon([c+new Vector2(-4,-7),c+new Vector2(7,0),c+new Vector2(-4,7)],col);
                else { _hud.DrawRect(new(c.X-5,c.Y-6,3,12),col); _hud.DrawRect(new(c.X+2,c.Y-6,3,12),col); } break;
            case "more": for(int i=-1;i<=1;i++) _hud.DrawCircle(c+new Vector2(i*6,0),1.8f,col); break;
            case "prefs":
                O(0,0,3); O(0,0,7);
                for (int i=0;i<8;i++) { var v = Vector2.Right.Rotated(i*Mathf.Pi/4); Stroke(c+v*7,c+v*9.6f,col,2.2f); } break;
            case "save":
                Mark(-7,-8,4,-8); Mark(4,-8,7,-5); Mark(7,-5,7,8); Mark(7,8,-7,8); Mark(-7,8,-7,-8);
                Mark(-3,-7,-3,-2); Mark(-3,-2,3,-2); Mark(3,-2,3,-7); Mark(-3,8,-3,3); Mark(-3,3,3,3); Mark(3,3,3,8); break;
            case "watch": case "follow":
                O(0,-4,3.7f); _hud.DrawArc(c+new Vector2(0,8),7,Mathf.Pi,Mathf.Tau,22,col,1.8f,true); break;
            case "past": case "history":
                O(0,0,8); Mark(0,-5,0,0); Mark(0,0,4,2); break;
            case "nature":
                O(0,0,4.3f);
                for (int i=0;i<8;i++) {var v=Vector2.Right.Rotated(i*Mathf.Pi/4); Stroke(c+v*7,c+v*10,col,1.5f);} break;
            case "dismiss": case "close": Mark(-5,-5,5,5); Mark(-5,5,5,-5); break;
            case "near": Mark(0,-6,0,6); goto case "far";
            case "far": Mark(-6,0,6,0); break;
            case "center": O(0,0,6); Mark(0,-9,0,-5);Mark(0,5,0,9);Mark(-9,0,-5,0);Mark(5,0,9,0);break;
            case "down": Mark(0,-8,0,8); Mark(-6,2,0,8); Mark(6,2,0,8);break;
            case "land": Mark(-9,0,9,0); Mark(3,-6,9,0);Mark(3,6,9,0);break;
            case "mark":
                _hud.DrawColoredPolygon([c+new Vector2(0,-9),c+new Vector2(2,-2),c+new Vector2(8,0),
                    c+new Vector2(2,2),c+new Vector2(0,9),c+new Vector2(-2,2),c+new Vector2(-8,0),c+new Vector2(-2,-2)],col);
                break;
            case "die":
                Mark(-8,-8,8,-8); Mark(8,-8,8,8); Mark(8,8,-8,8); Mark(-8,8,-8,-8);
                _hud.DrawCircle(c,1.3f,col);
                for (int i=-1;i<=1;i+=2)
                    for (int j=-1;j<=1;j+=2) _hud.DrawCircle(c+new Vector2(i*4,j*4),1.35f,col);
                break;
        }
    }

    private void Chip(string key,string label,Rect2 r,int look=0,string glyph="",int px=15)
    {
        bool hover = r.HasPoint(_pointer);
        bool lit = look == VLight;
        var background = lit ? hover ? VPaper : VGold : hover ? new Color("32505cf8") :
            look == VActive ? new Color("265454f2") : look == VPlain ? Colors.Transparent : look == VMuted ? VClear : VGlass;
        var foreground = lit ? VText : look == VActive ? VSea : VPale;
        Plate(r,background,lit || look == VPlain ? Colors.Transparent : hover ? new Color("96c8c29c") : VBorder,10);
        Vector2 c = r.GetCenter();
        if (glyph.Length > 0) Emblem(glyph,label.Length == 0 ? c : r.Position + new Vector2(23,r.Size.Y / 2),lit ? VText : VGold);
        if (label.Length > 0) Caption(label,c.X+(glyph.Length>0 ? 12 : 0),c.Y,px,foreground,r.Size.X-(glyph.Length>0 ? 41 : 14),true);
        _zones.Add((r,key));
    }

    private void DrawVista()
    {
        _zones.Clear();
        float w = Size.X, h = Size.Y;
        if(_preparingWeather!=null || _preparingSurvey!=null || _buildingStation!=null || _icePreparing!=null || _forgePreparing!=null || _havenPreparing!=null || _lakePreparing!=null || _emberPreparing!=null)
        {
            Plate(new(w/2-230,h/2-49,460,98),VGlass,VBorder);
            Caption("正在重演白湾的历史",w/2,h/2-15,20,VPale,415,true);
            Caption(_emberPreparing!=null?"追溯造船厂与首批工匠   ·   Esc 取消":_lakePreparing!=null?"在远汐定位同一片冰原   ·   Esc 取消":_havenPreparing!=null?"寻找第一张去旋转城的船票   ·   Esc 取消":_forgePreparing!=null?"追溯第一批太空矿料   ·   Esc 取消":_icePreparing!=null?"等待行星际探索提案   ·   Esc 取消":_buildingStation!=null?"等到白湾与石脊共同出资   ·   Esc 取消":_preparingSurvey!=null?"等到三颗卫星入轨   ·   Esc 取消":"等到第一次装车   ·   Esc 取消",w/2,h/2+19,15,VMist,415,true);
            return;
        }
        if(EmberOpen){DrawEmber(w,h);return;}
        if(LakeOpen){DrawLake(w,h);return;}
        if(HavenOpen){DrawHaven(w,h);return;}
        if(ForgeOpen){DrawForge(w,h);return;}
        if(IceOpen){DrawIce(w,h);return;}
        if(AtStation){DrawStation(w,h);return;}
        if(SurveyOpen){DrawSurvey(w,h);return;}
        if(WeatherOpen){DrawWeather(w,h);return;}
        if(_lens==Lens.Paths){DrawPaths(w,h);BayFilmText();return;}
        if(_lens==Lens.Chapters){DrawGallery(w,h);return;}
        if(_campFrame>=0)
        {
            DrawCampClip(w,h);
            return;
        }
        if(_lens==Lens.Forks && _forks is {} forks)
        {
            DrawForks(forks,w,h);
            return;
        }
        if(_lens==Lens.Woodland && _trial is {} trial)
        {
            DrawTrial(trial,w,h);
            FilmCaption();
            return;
        }
        if (!_hideHud)
        {
            if (Tracking && (InSpaceTour || VisitingStar || _lens==Lens.None || _lens==Lens.Journal && _journalTopic==7))FlightGuide(w,h);
            else if (!Landed) SkyGuide(w,h);
            else {DrawLocalWeather(w,h);GroundGuide(w,h);}
            if(Episode!=null && !WaitingForChoice && !FlightFilm && _transit<=0)DrawSwitchboard(w,h);
            if(_lens==Lens.None && _transit<=0 && CanWatchWeather)
            {
                Chip("wx:open","气象卫星   O",new(w-200,80,176,42),VActive,"system");
                if(ActiveBay!=null)Chip("wx:return","回原世界",new(w-200,130,176,42));
                WeatherNotice(w,h);
            }
            if(_lens==Lens.None && _transit<=0 && CanSurvey && (!Landed || IsSurveySample))
            {
                Chip("sv:open","在轨追踪   I",new(w-200,CanWatchWeather?ActiveBay!=null?180:130:80,176,42),VActive,"system");
                if(IsSurveySample)Chip("sv:home","回原世界",new(w-200,180,176,42));
                if(!Landed && (!_sky.ChartVisible || _chartPaths))MarkSpacecraft(w,h);
            }
            if(_lens==Lens.None && _transit<=0 && _world.Outpost!=null && !Tracking && !_choosingStart)
                DrawStationReturn(w,h);
            if(_lens==Lens.None && _transit<=0 && CanSeeIce)IceEntrance(w,h);
            if(_lens==Lens.None && _transit<=0 && CanSeeForge)ForgeEntrance(w,h);
            if(_lens==Lens.None && _transit<=0 && CanSeeHaven)HavenEntrance(w,h);
            if (_lens != Lens.None && _transit <= 0) DrawSheet(w,h);
        }
        float t = Mathf.Clamp(Math.Max(_fading / .48f, _transit > 0 ? 1 - _transit / .47f : 0),0,1);
        if (!ReduceFlash && t > 0) _hud.DrawRect(new Rect2(0,0,w,h),new Color(.035f,.092f,.145f,t*t));
        FilmCaption();
        BayFilmText();
    }

    private void Nav(float w)
    {
        Chip("save","存档",new(w-259,22,92,40),0,"save");
        Chip("prefs","设置",new(w-159,22,90,40),0,"prefs");
        Chip("more","",new(w-61,22,40,40),0,"more");
    }

    private void ClockBar(float w)
    {
        if(_choosingStart)
        {
            if(!WaitingForChoice)
                Chip("playBay","双城合作   ·   播放公转",new(w/2-115,22,230,42),VActive,"watch",15);
            return;
        }
        if(FlightFilm)
        {
            Plate(new(w/2-165,22,330,42),VGlass,VBorder,13);
            Caption(FlightDate(_world.Seconds)+"   ·   变速观察",w/2,43,16,VPale,307,true);
            return;
        }
        if(_filmSecond>=0 && Landed)
        {
            Plate(new(w/2-151,22,302,42),VGlass,VBorder,13);
            Caption(When(_world)+"   ·   变速观察",w/2,43,16,VPale,279,true);
            return;
        }
        float a = w/2 - 210;
        Plate(new(a,22,420,42),VGlass,VBorder,13);
        int season=_world.Ecological?Math.Min(3,(_world.Day-1)/91):(_world.Day-1)*4/365;
        string date = _world.Geological ? EpochLabel : $"第 {_world.Year} 年   {"春夏秋冬"[season]}";
        Caption(date,a+81,43,16,VPale,145,true);

        float pct = _world.Geological ? 0 : (_world.Day-1) / 365f;
        _hud.DrawRect(new(a+16,59,pct*127,1.8f),VGold);
        if (WaitingForChoice) Caption("已暂停",a+202,43,14,VGold,80,true);
        else Chip("pause",_world.Paused?"继续":"暂停",new(a+160,25,86,36),_world.Paused ? VActive : VPlain,"pause",14);
        for(int i=0;i<3;i++)
            Chip($"rate{i}",Pace[i]+"×",new(a+251+i*55,26,52,34),i==_lensSpeed?VActive:VPlain,"",14);
    }

    private void SkyGuide(float w, float h)
    {
        bool wide = _targetSky < .36f;
        if (!wide && !LowOrbit && _transit <= 0) Shade(new Rect2(0,0,w*.48f,h),true);
        Shade(new Rect2(0,0,w,110),false);
        Emblem("system",new(42,43),VGold);
        Caption("岁灯星系",65,43,18,VPale);
        if (_transit > 0) return;
        if (!_openingSky) ClockBar(w);
        if (_bulletinLife>0 && _lens==Lens.None && !LowOrbit) Caption(_bulletin,w/2,94,16,VPaper,530,true,true);
        Nav(w);
        if (wide)
        {
            if (_zoomSky>.22f) return;
            // Attach light, unboxed names to the visible surfaces. Never label a
            // hidden body across the silhouette of a foreground planet.
            for(int i=0;i<5;i++)
            {
                var p=_sky.Center(i);
                float rad=_sky.Radius(i);
                if(p.X<0 || p.X>w || p.Y<0 || p.Y>h || _sky.Pick(p)!=i) continue;
                Vector2 side=new Vector2(rad+38,0);
                Vector2 down=new Vector2(0,rad+(i==0?29:21));
                Vector2 direction=i==4 ? -down : down;
                foreach(Vector2 d in new[] {direction,-direction,side,-side})
                {
                    var c=p+d;
                    Rect2 tag=new(c-new Vector2(29,15),new Vector2(58,30));
                    if(tag.Position.X<8 || tag.End.X>w-8 || tag.Position.Y<67 || tag.End.Y>h-70 ||
                       _zones.Any(z=>z.Rect.Intersects(tag.Grow(4))) ||
                       Enumerable.Range(0,5).Any(j=>j!=i && tag.Grow(_sky.Radius(j)+4).HasPoint(_sky.Center(j)))) continue;
                    bool hover=tag.HasPoint(_pointer) || _pointer.DistanceTo(p)<rad;
                    Color ink=hover?VPaper:i==0?VGold:i==_body?VSea:VPale;
                    Caption(_world.Bodies[i].Name,c.X,c.Y,i==4?14:16,ink,58,true,true);
                    if(hover) Stroke(c+new Vector2(-14,13),c+new Vector2(14,13),VGold);
                    _zones.Add((tag,"planet"+i));
                    break;
                }
            }
            Caption("拖动环视    ·    中键平移    ·    滚轮推近    ·    Home 复位    ·    H 隐藏界面    ·    示意比例",w/2,h-40,14,VMist,760,true,true);
            Chip("planet2",_choosingStart?"岬海 · 选开局":"回到岬海",new(26,h-65,_choosingStart?160:134,43),0,"center");
            Chip("tracks",_chartPaths?"隐藏轨道":"显示轨道",new(w-160,h-65,134,43),0,"system");
            return;
        }
        if (_zoomSky<.83f) return;
        if (LowOrbit)
        {
            Caption(_world.Bodies[_body].Name+"   /   低轨飞行",w/2,_openingSky?43:93,17,VPale,260,true,true);
            Chip("center","返回远景",new(w/2-238,h-74,148,46),0,"up",16);
            Chip("sunrise",_sunrise<0?"看日出":"停止环视",new(w/2-78,h-74,146,46),_sunrise<0?0:VActive,"nature",16);
            Chip("land",PathOpening?"从部落开始":IsPlanet?"降落地表":"前往岬海",new(w/2+80,h-74,158,46),VLight,"land",16);
            return;
        }
        float x = w*.066f, mid = (_openingSky || PathOpening) && UseChapters?Math.Min(h*.49f,h-366):h*.49f;
        string intro = _body switch { 0 => "恒星", 4 => "岬海的卫星", _ => _body + " 号行星" };
        Stroke(new(x,mid-133),new(x+38,mid-133),VGold);
        Caption(intro,x+50,mid-133,15,VGold);
        string name = _world.Bodies[_body].Name;
        Caption(name[0]+" "+name[1],x-4,mid-67,72,VPale,330,false,true);
        string line1, line2;
        int pop = _world.Settlements.Where(s => s.PlanetId == _body).Sum(s => s.Population);
        if(_world.Frontier)pop+=_world.Expeditions.Where(t=>t.PlanetId==_body).Sum(t=>t.People);
        if (_body==2 && _world.Settings.Cooperation && _world.Reports.Count==0 && Town(0)?.Stock==0 && _world.Climate(2,0).Cold)
        {
            line1 = "寒潮来袭，白湾的粮仓已经空了。";
            line2 = _world.Ecological?"两城共用一片渔场，够他们过冬吗？":"河对岸的石脊人，会送粮来吗？";
        }
        else if (pop > 0)
        {
            line1 = $"{pop:N0} 人生活在这颗星球上。";
            line2 = "走近他们，看看这里发生了什么。";
        }
        else if (!IsPlanet)
        {
            line1 = _body==0 ? "三颗行星围绕它公转。" : "它每 27 天绕岬海一周。";
            line2 = _body==0 ? "它的光决定着远方的收成。" : "在它下方，云层越过海岸。";
        }
        else
        {
            line1 = _body==1 ? "广袤岩地上，水源寥寥。" : _body==3 ? "这里是星系最遥远的行星。" : "海水与陆地之间，还没有城镇。";
            line2 = $"生命状况    {Stages[(int)_world.Life(_body).Stage]}";
        }
        if(PathOpening)
        {
            line1="从第一座村子，看到第一次升空。";
            line2=$"{TribeStyle}    ·    常速约 2–3 小时";
        }
        Caption(line1,x,mid+6,19,VPale,405,false,true);
        Caption(line2,x,mid+41,17,VMist,405,false,true);
        Chip(PathOpening?"tribe":"land",PathOpening?"从部落开始":!IsPlanet?"前往岬海":_openingSky ? "走进白湾" : "降落到地表",new(x,mid+91,186,54),VLight,"land",18);
        Chip("system","星系全景",new(x+198,mid+91,138,54),0,"system",16);
        if (PathOpening || _openingSky && _body==2 && _world.Seconds==0 && _lens==Lens.None && _filmSecond<0)
        {
            Chip(PathOpening?"quickBay":"tribe",PathOpening?"快速体验    ·    双城合作":$"从部落开始    ·    {TribeStyle}",new(x,mid+159,336,46),VActive,"watch",16);
            float seedY=mid+215;
            Caption($"种子  {TribeSeed}",x+2,seedY+19,14,VMist,142,false,true);
            Chip("tribeRoll","换个世界",new(x+144,seedY,122,38),VMuted,"die",15);
            Chip("tribeReset","还原",new(x+274,seedY,62,38),VMuted,"",14);
            if(UseChapters)Chip("jour:gallery","文明故事    ·    同一个世界，两种选择",new(x,seedY+46,336,40),VActive,"past",15);
            if(PathOpening && _world.HasOrbital)Chip("wx:start","白湾的第一颗气象卫星",new(w-293,h-117,268,44),VActive,"system",16);
            if(PathOpening && _world.HasSurvey)Chip("sv:start","三颗卫星与探路船",new(w-293,h-170,268,44),VActive,"system",16);
            if(PathOpening && _world.HasStation)Chip("st:start","少到的一节舱段",new(w-293,h-223,268,44),VActive,"system",16);
            if(PathOpening && _world.HasIce)Chip("ice:start","远汐的两处冰原",new(w-293,h-276,268,44),_world.HasForge?VActive:VLight,"system",16);
            if(PathOpening && _world.HasForge)Chip("fg:start","一块矿石的去向",new(w-293,h-329,268,44),_world.HasHaven?VActive:VLight,"system",16);
            if(PathOpening && _world.HasHaven)Chip("hv:start","出生在旋转城的孩子",new(w-293,h-382,268,44),_world.HasLake?VActive:VLight,"system",16);
            if(PathOpening && _world.HasLake)Chip("lk:start","冰原上出现的第一片湖",new(w-293,h-488,268,44),_world.HasEmber?VActive:VLight,"down",16);
            if(PathOpening && _world.HasEmber)Chip("em:start","熄灭后又亮起的码头",new(w-293,h-541,268,44),VLight,"system",16);
            if(PathOpening && _world.HasHaven)Chip("helio","戴森球   ·   模型展厅    F6",new(w-293,h-435,268,44),VActive,"system",15);
        }
        string guide=_body==0 ? "拖动环视   ·   滚轮缩放   ·   H 隐藏界面" : "拖动环视   ·   滚轮靠近   ·   Home 复位   ·   H 隐藏界面";
        Caption(guide+(_access.FullWindow?"   ·   F11 窗口":"   ·   F11 全屏"),x,h-42,14,VMist,610,false,true);
        if(!Landed && !_openingSky && !_choosingStart && _world.HasPaths && IsPlanet && _lens==Lens.None)
            Chip("nature","星球干涉",new(w-165,h-116,140,42),0,"nature",15);
        if (_body!=0) Chip("low","低轨飞行",new(w-165,h-64,140,42),0,"system",15);
        if(_world.HasPassage && !_openingSky && _lens==Lens.None && (_world.IsDistant || _world.Fleet.Count>0))
        {
            Chip("jour:flight:resume","查看远航",new(x,mid+157,161,43),VActive,"past",15);
            if(_world.Colony is {} c && c.Port.Planet==_body && _world.ResolvePort(c.Port) is {Active:true})
            {
                Chip("jour:flight:lights","查看城市灯光",new(x+174,mid+157,162,43),VActive,"",15);
                if(_sky.HarbourPixel(c.Port,out var lamp) && lamp.X>w*.414f && lamp.Y>115 && lamp.Y<h-118)
                {
                    _zones.Add((new(lamp-Vector2.One*18,Vector2.One*36),"jour:flight:dock"));
                    TagLanding(lamp,Place(c.Port.Region),"jour:flight:dock",VGold,w-26,h,14);
                }
            }
        }
        if (_body == 2 && _openingSky && _sky.BayVisible())
        {
            var c = _sky.BayAnchor();
            float rr = ReduceFlash ? 12 : 12 + 4 * Mathf.Sin(_wallTime*2);
            _hud.DrawArc(c,rr,0,Mathf.Tau,40,new Color(1,.9f,.7f,.78f),1.3f,true);
            _hud.DrawCircle(c,4,VPaper,true,-1,true);
            Stroke(c+new Vector2(9,-9),c+new Vector2(45,-45),VPaper,1);
            Stroke(c+new Vector2(45,-45),c+new Vector2(111,-45),VPaper,1);
            Caption("白湾",c.X+49,c.Y-64,18,VPale,92,false,true);
            _zones.Add((new Rect2(c.X+38,c.Y-80,87,42),"bay"));
        }
    }
}
