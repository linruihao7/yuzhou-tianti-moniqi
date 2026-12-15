using Godot;
using System;

internal sealed partial class OrbitalModels
{
    private sealed partial class Geometry
    {
        internal void SurveyInstrument(SurveyKind kind, int style)
        {
            switch (kind)
            {
                case SurveyKind.Weather:
                    Mount(Vector3.Zero, Basis.Identity, .54f, Imager);
                    break;
                case SurveyKind.Communication:
                    Drum(-.104f, .02f, .134f, .078f, Alloy);
                    Drum(-.073f, -.044f, .121f, .121f, Teal);
                    Dish(new(0,-.093f,0), new Basis(Vector3.Right, Mathf.Pi), 2.37f+.2f*style);
                    break;
                case SurveyKind.Mapping:
                    Telescope(style);
                    break;
                case SurveyKind.Probe:
                    Drum(-.028f, .11f, .095f, .055f, Rib);
                    Dish(new(0,.096f,0), Basis.Identity, 1.97f+.19f*style);
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        private void CommunicationBus(int style)
        {
            Bays(-.085f,.38f,.214f,8,Stripe(style));
            Drum(-.158f,-.077f,.079f,.188f,Slate);
            Drum(.375f,.435f,.201f,.154f,Alloy);
            Drum(.431f,.514f,.141f,.109f,Teal);
            // Separate narrow-beam aerials form a crown above the downlink bowl.
            int booms = 3 + style;
            for (int i = 0; i < booms; ++i)
            {
                var p = Polar(i*Mathf.Tau/booms);
                var end = p*(.29f+.04f*style) + Vector3.Up*(.73f-.052f*style);
                Mast(p*.109f+Vector3.Up*.429f, end, .018f);
                Drum(-.039f,.043f,.03f,.057f,Enamel,end);
                Drum(.042f,.051f,.048f,.047f,Glass,end);
            }
            if (Mid)
                for (int s = -1; s <= 1; s += 2)
                    Box(new(0,.117f,s*.202f),new(.112f,.049f,.014f),Dark);
        }

        private void MappingBus(int style)
        {
            Bays(-.048f,.438f,.219f,8,Teal);
            Drum(-.142f,-.041f,.106f,.209f,Rib);
            Drum(.429f,.491f,.214f,.201f,Stripe(style));
            Drum(.48f,.57f,.14f,.076f,Slate);
            Dish(new(0,.561f,0), Basis.Identity, .81f);
            // A pair of fixed interferometer spars projects fore and aft of
            // the scanner's gimbal, clear of both moving wings at every angle.
            for (int s = -1; s <= 1; s += 2)
            {
                float reach = .58f+style*.085f;
                var tip = new Vector3(0,.022f,s*reach);
                for (int d = -1; d <= 1; d += 2)
                    Beam(new(.127f*d,.08f,s*.11f), tip+Vector3.Right*(.047f*d), .028f, Rib);
                Box(tip, new(.172f,.135f,.13f), Enamel);
                Box(tip+Vector3.Up*.042f, new(.183f,.026f,.137f), Stripe(style));
                Drum(-.111f,-.063f,.067f,.064f,Dark,tip);
                Drum(-.12f,-.109f,.055f,.059f,Lens,tip);
                if (Mid)
                    Beam(new(0,.22f,s*.20f),tip+Vector3.Up*.052f,.016f,Copper);
            }
        }

        private void Telescope(int style)
        {
            Drum(-.101f,.028f,.236f,.091f,Alloy);
            Drum(-.452f,-.098f,.234f,.237f,Enamel);
            Drum(-.195f,-.116f,.245f,.245f,Teal);
            Ring(-.698f,-.433f,.195f,.238f,Dark,count:Sides);
            Ring(-.711f,-.672f,.196f,.254f,Stripe(style),count:Sides);
            // The sensor and the secondary mirror sit inside the open hood.
            Drum(-.531f,-.449f,.197f,.197f,Glass,count:Sides);
            Drum(-.549f,-.528f,.149f,.185f,Lens,count:Sides);
            Drum(-.629f,-.593f,.054f,.061f,Slate);
            for (int j = 0; j < 3; j++)
            {
                var d = Polar(j*Mathf.Tau/3);
                Beam(new(0,-.61f,0), d*.21f-Vector3.Up*.626f,.012f,Alloy);
            }
            if (!Mid) return;
            for (int j = 0; j < 10; j++)
            {
                var d = Polar(j*Mathf.Tau/10);
                Beam(d*.239f-Vector3.Up*.18f, d*.236f-Vector3.Up*.436f, .015f, Rib);
            }
            Ring(-.466f,-.428f,.226f,.25f,Alloy,count:Sides);
            if (Fine)
                for (int k = 0; k < 4; k++)
                    Ring(-.65f+.028f*k,-.645f+.028f*k,.184f,.199f,Slate,count:Sides);
        }

        private void FlybyBus(int style)
        {
            Bays(-.174f,.15f,.264f,8,Foil);
            Drum(.145f,.187f,.224f,.107f,Alloy);
            Drum(-.284f,-.169f,.18f,.236f,Rib);
            // Annular mounting shoe bears on the transport's launch cup.
            Ring(-.5f,-.274f,.116f,.148f,Enamel);
            Ring(-.505f,-.461f,.115f,.164f,Copper);
            Drum(-.439f,-.28f,.119f,.121f,Dark);
            Drum(-.454f,-.431f,.087f,.115f,Lens);
            for (int s = -1; s <= 1; s += 2)
            {
                var heel = new Vector3(.225f*s,-.061f,0);
                var tip = new Vector3(.952f*s,-.22f-.076f*style,.086f*s);
                Mast(heel, tip, .024f);
                Beam(new(.224f*s,.071f,0),heel.Lerp(tip,.61f),.019f,Rib);
                Drum(-.041f,.041f,.064f,.064f,Slate,tip,AlongX,8);
                if (Mid) Drum(-.021f,.021f,.071f,.071f,Foil,tip,AlongX,8);
            }
            for (int j = 0; j < 2+style; ++j)
            {
                var b = new Basis(Vector3.Up, .46f + j*Mathf.Tau/(2+style));
                var origin = b.Z*.223f - Vector3.Up*.19f;
                Drum(-.138f,.081f,.054f,.064f,Slate,origin);
                Drum(-.156f,-.126f,.045f,.051f,Teal,origin);
            }
        }

        private void RelayBus(int style)
        {
            // The old repeater retains its two opposing horns and a clear
            // truss around the service core, including while powered down.
            Bays(-.231f,.231f,.232f,8,Teal);
            Ring(-.043f,.043f,.371f,.422f,Stripe(style),count:Sides);
            for (int j = 0; j < 6+style*2; ++j)
            {
                var r = Polar(Mathf.Tau*j/(6+style*2));
                Beam(.181f*r + Vector3.Up*.152f, .406f*r, .022f, Alloy);
                Beam(.181f*r - Vector3.Up*.152f, .406f*r, .022f, Rib);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                var side = s>0 ? Basis.Identity : new Basis(Vector3.Right,Mathf.Pi);
                Drum(.221f,.448f,.195f,.149f,Enamel,frame:side);
                Drum(.289f,.332f,.191f,.182f,Copper,frame:side);
                Drum(.436f,.58f,.123f,.076f,Slate,frame:side);
                Dish(side.Y*.566f, side, 1.48f+.13f*style);
                if (Mid)
                    for (int j = 0; j < 4; j++)
                    {
                        var r = Polar(j*Mathf.Pi*.5f+Mathf.Pi*.25f);
                        Beam(.171f*r+side.Y*.38f, .362f*r, .019f, Rib);
                    }
            }
        }
    }
}
