using Godot;

// Original vector art shared by the orbital marker, project preview and inspector.
internal static class RelayArt
{
    public static void Draw(CanvasItem c, Vector2 center, float scale, bool active, bool complete)
    {
        Color rim = active ? new("c2edf6") : new("96adc6"), dark = new("16243d");
        Color accent = active ? new("77f6db") : new("f2bd72");
        c.DrawSetTransform(center, -.29f, Vector2.One * scale);
        void Box(float x, float y, float w, float h, Color ink) => c.DrawRect(new Rect2(x,y,w,h), ink);
        void Bar(float x, float y, float u, float v, Color ink, float thickness = 1.6f) =>
            c.DrawLine(new(x,y), new(u,v), ink, thickness, true);
        Bar(-62, 2, 62, 2, dark, 8);
        Bar(-62, 0, 62, 0, rim, 4);
        foreach (int side in new[] { -1, 1 })
        {
            if (side == 1 && !complete) continue;
            for (int i = 0; i < 3; i++)
            {
                float x = side * (39 + i * 22) - 10;
                Box(x - 1, -18, 22, 38, dark);
                Box(x, -17, 20, 35, active ? new("236d9b") : new("405777"));
                Box(x, -17, 20, 16, active ? new("378dbc") : new("50698a"));
                c.DrawRect(new Rect2(x,-17,20,35),rim,false,1.1f,true);
                Bar(x+10,-17,x+10,18,dark);
                for (int r = 1; r < 4; r++) Bar(x, -17 + r * 9, x+20, -17 + r * 9, dark, 1);
            }
            Box(side * 22 - 3, -5, 6, 11, new("edb763"));
        }
        Box(-11, -21, 22, 45, dark);
        Box(-10, -19, 20, 39, rim);
        Box(-9, -19, 5, 39, new("f6fbff"));
        Box(5, -19, 5, 39, new("5486a5"));
        Box(-13, -12, 26, 6, new("d28e44"));
        Box(-12, 9, 24, 6, new("e6ad63"));
        Box(-17, -4, 34, 11, dark);
        for (int i = -1; i <= 1; i++) Box(i * 9 - 2, -1, 5, 4, accent);
        Bar(-5,21,-5,34,rim,2.5f);
        Bar(6,21,6,29,rim,2.5f);
        Bar(0,-18,0,-33,rim,4);
        c.DrawColoredPolygon([new(-18,-34), new(17,-34), new(10,-25), new(0,-22), new(-10,-25)], rim);
        Bar(-16,-34,16,-34,dark,3);
        Bar(-11,-33,0,-45,rim); Bar(10,-33,0,-45,rim);
        c.DrawCircle(new(0,-45), 3.6f, accent, true,-1,true);
        if (active)
            for (int i=0; i<2; i++) c.DrawArc(new(0,-43), 10 + 7 * i, -2.22f, -.92f, 18, accent, 1.8f, true);
        c.DrawSetTransform(Vector2.Zero);
    }
}
