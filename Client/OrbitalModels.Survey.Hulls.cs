using Godot;

internal sealed partial class OrbitalModels
{
    private sealed partial class Geometry
    {
        private void Drive(float bottom, float top, float radius, int engines, Color band)
        {
            float throat = bottom + (top-bottom)*.42f;
            Drum(throat,top,radius*.94f,radius,Slate);
            Drum(throat+.028f,top-.032f,radius*1.01f,radius*1.03f,Alloy);
            Drum(top-.068f,top-.034f,radius*1.06f,radius*1.06f,band);
            for (int i = 0; i < engines; ++i)
            {
                var r = Polar(Mathf.Tau*i/engines);
                Bell(r*(radius*.618f)+Vector3.Up*bottom, radius*(engines>4 ? .294f : .382f), throat-bottom);
                if (Mid)
                    Beam(r*radius+Vector3.Up*(throat+.03f),r*(radius*1.03f)+Vector3.Up*top,.021f,Rib);
            }
        }

        private void ScoutBus(int style)
        {
            Drive(-.997f,-.604f,.241f,3+style,Stripe(style));
            Bays(-.618f,-.205f,.226f,8,Foil);
            // An open spine separates the hot drive module from the guidance
            // deck. The launch cup stays attached when the probe departs.
            Drum(-.224f,.178f,.065f,.069f,Rib);
            for (int i = 0; i < 3+style; ++i)
            {
                var a = new Basis(Vector3.Up, Mathf.Tau*i/(3+style)+.47f);
                Beam(a.Z*.186f-Vector3.Up*.22f,a.Z*.185f+Vector3.Up*.188f,.036f,Alloy);
                Beam(a.Z*.185f-Vector3.Up*.19f,a.Z*.063f+Vector3.Up*.14f,.018f,Copper);
                Box(a.Z*.235f-Vector3.Up*.426f,new(.131f,.317f,.061f),Enamel,a);
                if (Mid)
                    for (int k = -2; k <= 2; ++k)
                        Box(a.Z*.267f+Vector3.Up*(-.419f+.041f*k),new(.111f,.018f,.012f),Slate,a);
            }
            Bays(.161f,.407f,.214f,8,Teal);
            Drum(.399f,.482f,.204f,.133f,Alloy);
            Ring(.469f,.553f,.081f,.13f,Dark);
            Ring(.542f,.583f,.063f,.148f,Foil);
            Ring(.577f,ProbeSeat-.5f*ProbeScale,.026f,.069f,Enamel);
            for (int s = -1; s <= 1; s += 2)
            {
                var mount = new Vector3(0,.235f,.198f*s);
                Drum(0,.105f,.063f,.053f,Slate,mount, s>0 ? AlongZ : new Basis(Vector3.Right,-Mathf.Pi/2));
                Box(new(0,.235f,.305f*s),new(.063f,.059f,.011f),Lens);
            }
        }

        internal void SurveyLoad(SurveyKind kind, int style)
        {
            if (kind == SurveyKind.Cleaner)
            {
                // A single compressed salvage load. Its long axis fits the
                // transverse jaws and its casing bears on the inboard pads.
                Mount(Vector3.Up*.931f, new Basis(Vector3.Up,Mathf.Pi*.5f), .24f, () => BrokenBus(style));
                return;
            }
            if (kind == SurveyKind.Scout)
            {
                // In the cup the entire payload is one unpowered rigid body.
                // The released instance reuses the two geometry generators.
                Mount(Vector3.Up*ProbeSeat, Basis.Identity, ProbeScale, () =>
                {
                    FlybyBus(style);
                    Mount(Vector3.Up*.175f, Basis.Identity, 1, () => SurveyInstrument(SurveyKind.Probe,style));
                });
                return;
            }
            for (int i = 0; i < 6; ++i)
            {
                var b = new Basis(Vector3.Up,i*Mathf.Tau/6);
                for (int k = 0; k < 3; ++k)
                {
                    var p = b.Z*.216f+Vector3.Up*(.004f+.176f*k);
                    Box(p,new(.183f,.159f,.128f),(i+k)%3==0 ? Stripe(style) : Enamel,b);
                    if (!Mid) continue;
                    Box(p+b.Z*.064f,new(.162f,.133f,.009f),Slate,b);
                    Box(p+b.Z*.069f,new(.137f,.11f,.009f),(i+k)%2==0 ? Teal : Foil,b);
                    if (Fine)
                        for (int s = -1; s <= 1; s += 2)
                            Box(p+b.Z*.076f+b.X*(.047f*s),new(.012f,.122f,.008f),Alloy,b);
                }
            }
        }

        // Ordinary-sky counterpart of PassageHull, with the same six bells,
        // forward cupola, docking collar, tank cluster and removable cargo.
        private void PassageBus(int style)
        {
            Drive(-.987f,-.67f,.207f,6,Stripe(style));
            Drum(-.683f,-.056f,.17f,.16f,Slate);
            for (int i = 0; i < 6; ++i)
            {
                var o = Polar(i*Mathf.Tau/6+.25f)*.19f;
                Drum(-.665f,-.156f,.049f,.051f,Enamel,o,count:8);
                Drum(-.165f,-.092f,.052f,.021f,Rib,o,count:8);
                if (Mid) Drum(-.288f,-.249f,.054f,.054f,Stripe(style),o,count:8);
            }
            Drum(-.108f,-.064f,.182f,.246f,Alloy);
            Drum(-.081f,.464f,.169f,.169f,Rib);
            for (int i = 0; i < 6; ++i)
            {
                var p = Polar((i+.5f)*Mathf.Tau/6)*.232f;
                Beam(p-Vector3.Up*.072f,p+Vector3.Up*.47f,.029f,Alloy);
            }
            for (int i = 0; i < 4; ++i)
            {
                float y = -.084f+i*.176f;
                Ring(y-.01f,y+.01f,.16f,.235f, i==0 ? Stripe(style) : Slate);
            }
            Drum(.449f,.612f,.237f,.223f,Enamel);
            Drum(.454f,.494f,.242f,.242f,Stripe(style));
            Drum(.606f,.743f,.223f,.192f,Glass);
            Drum(.739f,.841f,.193f,.114f,Enamel);
            Drum(.832f,.951f,.117f,.093f,Rib);
            Ring(.914f,.949f,.089f,.126f,Foil);
            Ring(.942f,.995f,.071f,.103f,Enamel);
            if (!Mid) return;
            for (int j = 0; j < 8+style*2; ++j)
            {
                var r = Polar((j+.5f)*Mathf.Tau/(8+style*2));
                Beam(.224f*r+Vector3.Up*.59f, .174f*r+Vector3.Up*.779f,.018f,Alloy);
            }
        }

        private void CleanerBus(int style)
        {
            Drive(-.942f,-.566f,.261f,4,Orange);
            Bays(-.577f,.033f,.268f,8,Orange);
            Drum(.023f,.129f,.254f,.177f,Rib);
            Drum(.113f,.169f,.148f,.125f,Dark);
            Drum(.166f,.184f,.11f,.11f,Lens);
            for (int s = -1; s <= 1; s += 2)
            {
                var pivot = new Vector3(s*.31f,.15f,0);
                Beam(new(s*.19f,-.17f,0),pivot,.106f,Alloy);
                Drum(-.135f,.135f,.094f,.094f,Slate,pivot,AlongZ);
                Drum(-.146f,.146f,.058f,.058f,Stripe(style),pivot,AlongZ);
                if (Mid)
                    for (int d = -1; d <= 1; d += 2)
                        Beam(new(s*.113f,-.13f,d*.186f),pivot+Vector3.Back*(d*.091f),.032f,Foil);
            }
        }

        internal void Claw(int sign, int style)
        {
            var elbow = new Vector3(sign*.104f,.382f,0);
            var wrist = new Vector3(sign*.012f,.751f,0);
            var hook = new Vector3(-sign*.092f,.804f,0);
            Beam(Vector3.Zero,elbow,.098f,Orange);
            Beam(elbow,wrist,.071f,Alloy);
            Beam(wrist,hook,.064f,Orange);
            Drum(-.082f,.082f,.074f,.074f,Slate,elbow,AlongZ);
            Drum(-.092f,.092f,.041f,.041f,Stripe(style),elbow,AlongZ);
            int fingers = style+3;
            float span = .14f+style*.04f;
            Beam(hook-Vector3.Back*span,hook+Vector3.Back*span,.04f,Rib);
            Box(hook-Vector3.Right*(.024f*sign),new(.025f,.077f,.105f),Dark);
            for (int j = 0; j < fingers; ++j)
            {
                var pad = hook+Vector3.Back*(span*(2f*j/(fingers-1)-1));
                Box(pad,new(.057f,.092f,.053f),Dark);
                if (Mid) Box(pad-Vector3.Right*(.028f*sign),new(.017f,.071f,.042f),Yellow);
            }
            if (!Mid) return;
            for (int s = -1; s <= 1; s += 2)
            {
                var z = Vector3.Back*(s*.06f);
                Beam(z,elbow+z,.019f,Rib);
                Beam(elbow+z,wrist+z*.42f,.014f,Copper);
            }
        }

        private void BrokenBus(int style)
        {
            // No free-floating decorative particles: the torn blanket, bent
            // spars and fractured tiles are all attached to one salvage item.
            Bays(-.244f,.138f,.258f,8,Copper);
            Ring(.129f,.235f,.189f,.251f,Rib);
            Drum(.121f,.152f,.176f,.179f,Dark);
            for (int i = 0; i < 7+style; ++i)
            {
                var r = Polar(Mathf.Tau*i/(7+style));
                Beam(r*.212f+Vector3.Up*.209f, r*(.235f+.024f*(i%3))+
                    Vector3.Up*(.277f+.061f*((i*3+style)%4)),.027f,i%2==0 ? Foil : Slate);
            }
            Drum(-.372f,-.229f,.16f,.22f,Alloy);
            Ring(-.451f,-.361f,.102f,.163f,Slate);
            Beam(new(-.198f,0,0),new(-.57f,0,0),.047f,Rib);
            Panel(new(-.438f,0,0),.277f,.498f,Basis.Identity,Solar);
            var hinge = new Vector3(-.573f,0,0);
            var twist = new Basis(Vector3.Back,-.46f-.15f*style)*new Basis(Vector3.Right,.65f);
            Panel(hinge-twist.X*.235f,.472f,.356f,twist,SolarB);
            Beam(new(.2f,.014f,0),new(.59f,.11f,.15f),.06f,Slate);
            var end = new Vector3(.59f,.11f,.15f);
            for (int i = 0; i < 3; ++i)
                Beam(end, new(.823f+.064f*i,.158f-.205f*i,.19f-.113f*i),.024f,i==1 ? Copper : Alloy);
            if (Mid)
                for (int i = 0; i < 3; ++i)
                    Beam(new(-.24f,-.159f,.12f),hinge+new Vector3(.006f,-.012f,.09f*i),.012f,Copper);
        }
    }
}
