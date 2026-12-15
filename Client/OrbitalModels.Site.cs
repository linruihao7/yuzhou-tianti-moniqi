using Godot;

internal sealed partial class OrbitalModels
{
    private sealed partial class Geometry
    {
        internal void LaunchSite()
        {
            Coast();
            // Road and launch fixtures meet the ground at local Y=0. The
            // marked bay lines up with the moving truck at (-1.6, 0, 1.6).
            var concrete = new Color("818e92");
            Box(new(-3.68f, -.062f, 1.6f), new(10.2f, .124f, 1.34f), Slate);
            Box(new(.114f, -.19f, -.69f), new(5.33f,.36f,3.58f), concrete);
            Box(new(-.87f,-.182f,1.66f), new(3.52f,.338f,1.56f), concrete);
            Box(new(-3.69f,.003f,2.181f),new(10.07f,.006f,.038f), Ivory);
            Box(new(-3.69f,.003f,1.013f),new(10.07f,.006f,.038f), Ivory);
            Box(new(-.834f,.005f,1.6f),new(.072f,.01f,1.12f), Yellow);
            if (Mid)
            {
                for (int i = 0; i < 9; ++i)
                    Box(new(-8.356f+i*.658f,.004f,1.6f), new(.318f,.008f,.046f), Yellow);
                for (int s = -1; s <= 1; s += 2)
                {
                    Box(new(-1.6f,.004f,1.6f+s*.443f),new(1.55f,.008f,.04f), Yellow);
                    for (int k = 0; k < 3; ++k)
                        Beam(new(-3.45f+k*.365f,.01f,1.6f+s*.207f),
                            new(-3.27f+k*.365f,.01f,1.6f), .029f, Enamel);
                }
                for (int i = 0; i < 7; ++i)
                    Box(new(-.639f+i*.271f,.005f,1.6f),new(.118f,.01f,.96f), Yellow, new Basis(Vector3.Up,-.319f));
            }

            // Circular blast well and four elevated hold-down pads.
            Drum(-.025f,-.005f,.942f,.942f, Dark, count:Sides);
            Ring(-.017f,.053f,.531f,.986f, Rib, count:Sides);
            Ring(.05f,.073f,.535f,.597f, Black, count:Sides);
            Ring(.051f,.061f,.86f,.911f, Yellow, count:Sides);
            for (int i = 0; i < 4; ++i)
            {
                var b = new Basis(Vector3.Up, i * Mathf.Pi / 2 + Mathf.Pi / 4);
                Box(b.Z*.679f+b.Y*.157f, new(.193f,.205f,.286f), Slate,b);
                Box(b.Z*.517f+b.Y*.164f, new(.139f,.076f,.224f), Copper,b);
                Box(b.Z*.692f+b.Y*.277f, new(.185f,.046f,.292f), Yellow,b);
                if (Mid)
                {
                    Box(b.Z*.774f+b.Y*.302f, new(.096f,.021f,.045f), Amber,b);
                    Beam(b.Z*.804f+b.Y*.072f, b.Z*.91f+b.Y*.074f, .043f, Alloy);
                }
            }
            Gantry();
            ReceivingStation();
        }

        private void Gantry()
        {
            var origin = new Vector3(1.146f,0,-.443f);
            const float step = .766f, top = 7*step;
            for (int i = 0; i < 4; ++i)
            {
                var axis = new Basis(Vector3.Up, i * Mathf.Pi / 2);
                var a = origin + (axis.Z + axis.X)*.302f;
                var b = origin + (axis.Z - axis.X)*.302f;
                Box(a+Vector3.Up*(top*.5f),new(.079f, top+.05f, .079f), Enamel);
                Box(a+Vector3.Up*.118f,new(.156f,.272f,.156f), Slate);
                for (int k = 0; k < 7; ++k)
                {
                    var y = Vector3.Up * (step * k);
                    var tint = k % 3 == 0 ? Orange : Rib;
                    Beam(a+y,b+y+Vector3.Up*step, .046f, tint);
                    if (Mid) Beam(b+y,a+y+Vector3.Up*step, .04f, tint);
                }
            }
            for (int k = 1; k <= 7; ++k)
            {
                var p = origin + Vector3.Up * (step * k);
                Box(p, new(.761f,.073f,.761f), k % 3 == 1 ? Orange : Slate);
                if (k == 2 || k == 4 || k == 6)
                {
                    var end = new Vector3(.514f, p.Y, -.179f);
                    Beam(p, end, .114f, Yellow);
                    Beam(p-Vector3.Up*.388f, end, .041f, Alloy);
                    Box(end, new(.061f,.154f,.147f), Dark);
                }
                if (!Fine) continue;
                for (int i = 0; i < 4; i++)
                {
                    var b = new Basis(Vector3.Up, i * Mathf.Pi / 2);
                    Box(p + b.Z*.36f + b.Y*.159f, new(.739f,.019f,.019f), Yellow,b);
                    Box(p + b.Z*.36f + b.Y*.091f + b.X*.36f, new(.019f,.142f,.019f), Yellow,b);
                }
            }
            Drum(-.02f,top+.06f,.105f,.105f, Slate, origin);
            Drum(top,top+.28f,.065f,.025f, Alloy, origin);
            Drum(top+.28f,top+.383f,.042f,.039f, Red, origin);
            if (!Mid) return;
            for (int s = -1; s <= 1; s += 2)
            {
                var pipe = origin + new Vector3(.38f,0,s*.122f);
                Drum(0,top-.19f,.048f,.048f, s > 0 ? Copper : Enamel, pipe);
                Beam(pipe+Vector3.Up*.05f, new(1.97f,.05f,-1.29f+s*.122f),.078f,Rib);
                Box(origin+new Vector3(s*.251f,top+.093f,.225f),new(.119f,.126f,.079f), Amber);
            }
            if (!Fine) return;
            for (int k = 0; k < 35; ++k)
                Box(origin + new Vector3(0,.087f + k*.149f,.367f),new(.196f,.024f,.027f), Alloy);
            for (int s = -1; s <= 1; s += 2)
                Box(origin + new Vector3(s*.098f,top*.5f,.367f),new(.019f,top,.024f), Rib);
        }

        private void ReceivingStation()
        {
            var room = new Vector3(-1.664f,0,-.857f);
            Box(room+Vector3.Up*.357f,new(1.29f,.754f,1.04f), Enamel);
            Box(room+Vector3.Up*.631f,new(1.304f,.149f,1.06f), Teal);
            Box(room+Vector3.Up*.752f,new(1.376f,.088f,1.119f), Slate);
            Drum(.77f,.997f,.201f,.127f, Rib,room);
            var dishCentre = room + new Vector3(0,1.066f,0);
            Dish(dishCentre,new Basis(Vector3.Right,.48f),1.9f);
            Beam(room + Vector3.Up*.967f, dishCentre, .156f, Alloy);
            for (int k = 0; k < 2; ++k)
            {
                var tank = new Vector3(1.407f+k*.711f,0,-1.697f);
                Drum(-.022f,.14f,.327f,.327f, Slate,tank);
                Drum(.138f,.972f,.28f,.28f, Enamel,tank);
                Drum(.969f,1.121f,.28f,.158f, Alloy,tank);
                Drum(1.118f,1.193f,.097f,.08f, Orange,tank);
                Drum(.621f,.74f,.284f,.284f, Teal,tank);
            }
            if (!Mid) return;
            for (int k = -1; k <= 1; ++k)
                Box(room+new Vector3(k*.384f,.603f,.536f),new(.28f,.115f,.021f), Glass);
            Box(room+new Vector3(-.379f,.217f,.531f),new(.265f,.47f,.033f), Slate);
            Box(room+new Vector3(-.379f,.486f,.559f),new(.258f,.042f,.072f), Amber);
            for (int i = 0; i < 5; ++i)
                Box(room+new Vector3(.238f,.137f+i*.067f,.537f),new(.533f,.033f,.044f), Rib);
            // Loading apron and bollards adjacent to the stopping position.
            Box(new(-1.637f,.067f,.429f),new(1.428f,.173f,.739f),Rib);
            Box(new(-1.637f,.14f,.77f),new(1.465f,.053f,.073f),Yellow);
            for (int s=-1; s<=1; s+=2)
            {
                var post = new Vector3(-1.637f+s*.657f,0,.703f);
                Drum(.123f,.334f,.042f,.042f,Dark,post);
                Drum(.332f,.399f,.043f,.043f,Amber,post);
            }
        }

        internal void Chassis()
        {
            Box(new(0,.194f,0),new(1.225f,.105f,.406f), Dark);
            Box(new(-.19f,.261f,0),new(.867f,.046f,.494f), Alloy);
            Box(new(.398f,.304f,0),new(.37f,.163f,.471f), Orange);
            Box(new(.392f,.448f,0),new(.335f,.158f,.443f), Glass);
            Box(new(.384f,.537f,0),new(.389f,.044f,.483f), Ivory);
            Box(new(.604f,.185f,0),new(.079f,.062f,.5f), Alloy);
            Box(new(.583f,.29f,0),new(.02f,.086f,.218f), Slate);
            for (int s=-1; s<=1; s+=2)
            {
                Box(new(.584f,.305f,.168f*s),new(.027f,.055f,.081f), Ice);
                Box(new(-.614f,.236f,.168f*s),new(.027f,.049f,.08f), Red);
                Box(new(-.19f,.239f,.24f*s),new(.86f,.045f,.023f), Yellow);
                if (!Mid) continue;
                Box(new(.249f,.447f,.219f*s),new(.046f,.16f,.024f), Ivory);
                Box(new(.548f,.446f,.219f*s),new(.025f,.16f,.024f), Ivory);
                Box(new(.53f,.425f,.263f*s),new(.041f,.08f,.041f), Slate);
                Beam(new(.525f,.405f,.212f*s),new(.53f,.425f,.263f*s),.017f, Alloy);
                Box(new(.291f,.579f,.131f*s),new(.052f,.049f,.048f), Amber);
                if (Fine)
                    for (int k=0; k<7; ++k)
                        Box(new(-.561f+k*.12f,.239f,.254f*s),new(.048f,.046f,.008f), Black);
            }
            if (Mid) Box(new(.561f,.444f,0),new(.013f,.158f,.019f), Slate);
        }

        internal void Container()
        {
            Box(new(-.201f,.455f,0),new(.754f,.341f,.429f), Teal);
            Box(new(-.201f,.619f,0),new(.774f,.073f,.441f), Ivory);
            for (int i = -1; i <= 1; i += 2)
            {
                Box(new(-.201f+i*.242f,.473f,0),new(.046f,.381f,.459f), Foil);
                if (!Mid) continue;
                Box(new(-.201f,.453f,i*.218f),new(.174f,.124f,.015f), Enamel);
                Box(new(-.201f,.453f,i*.228f),new(.135f,.026f,.01f), Orange);
                if (Fine)
                    for (int k = 0; k < 3; ++k)
                        Box(new(-.582f,.355f+k*.089f,i*.102f),new(.02f,.039f,.13f), Rib);
            }
        }

        internal void Axle()
        {
            Drum(-.24f,.24f,.042f,.042f,Slate,frame:AlongZ);
            for (int s=-1; s<=1; s+=2)
            {
                var p = new Vector3(0,0,.215f*s);
                Drum(-.05f,.05f,TyreRadius,TyreRadius, Black,p,AlongZ);
                Drum(-.054f,.054f,.067f,.067f, Alloy,p,AlongZ);
                Drum(-.059f,.059f,.03f,.03f, Copper,p,AlongZ);
                if (!Fine) continue;
                for (int i = 0; i < 6; ++i)
                {
                    var b = new Basis(Vector3.Back, Mathf.Tau * i / 6);
                    Box(p+b.Y*.05f+b.Z*(s*.056f), new(.016f,.019f,.008f), Slate,b);
                }
            }
        }
    }
}
