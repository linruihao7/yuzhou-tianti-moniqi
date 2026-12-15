using Godot;

internal sealed partial class OrbitalModels
{
    private sealed partial class Geometry
    {
        // A stepped pad cut into a bedrock spur. The shore intersects the
        // spherical ocean below it. Its outside row is buried on every edge.
        internal void EmberHeadland(int site)
        {
            int count=Fine?106:Mid?64:34;
            const float radius=6.8f/.102f,baseY=.067f/.102f;
            var vertices=new Vector3[count+1,count+1];
            var soils=new Color[count+1,count+1];
            Color low=site==1?new("3d6857"):new("947455");
            Color high=site==1?new("a3ae8b"):new("deb085");
            Color bed=site==1?new("768282"):new("796b63");
            for(int j=0;j<=count;j++)
            for(int i=0;i<=count;i++)
            {
                float x=72*(i/(float)count-.5f),z=72*(j/(float)count-.5f);
                float wall=Mathf.Max(Mathf.Abs(x)-11.43f,Mathf.Abs(z)-8.27f);
                float distance=Mathf.Sqrt(x*x+z*z);
                float a=Mathf.Sin(.32f*x+site*7)*Mathf.Cos(.24f*z+site);
                float b=.7f*Mathf.Cos(.42f*z-.251f*x+site)+.38f*Mathf.Sin(.81f*x+.284f*z);
                float grain=.27f*Mathf.Sin(1.53f*x+.62f*z)*Mathf.Cos(1.29f*z+.16f*x);
                float cliff=Mathf.SmoothStep(-.13f,4.67f,wall);
                float descent=Mathf.SmoothStep(4.8f,22.7f,wall);
                float h=-.32f+cliff*(-.71f+1.23f*a+.67f*b+grain);
                // Ridges are higher behind the settlements. Leave gaps in the
                // skyline for a glimpse of the distant water and the sun.
                float rise=Mathf.SmoothStep(1.7f,8.1f,wall)*Mathf.SmoothStep(-2,13,-z+.28f*x);
                h+=rise*(2.37f+2.2f*a+1.12f*b+grain);
                float ocean=Mathf.Sqrt(radius*radius-distance*distance)-radius-baseY;
                h=Mathf.Lerp(h,ocean-1.3f,descent);
                float scree=Mathf.Clamp(.42f+.26f*a-.17f*b+.31f*grain,0,1);
                var ground=low.Lerp(high,scree);
                ground=ground.Lerp(bed,Mathf.Clamp(.23f+.52f*rise+.25f*b,0,1));
                if(wall<.9f)ground=bed.Lerp(ground,.29f);
                if(h-ocean<.32f)ground=ground.Lerp(new Color("baba9d"),.56f);
                vertices[i,j]=new(x,h,z);soils[i,j]=ground;
            }
            for(int j=0;j<count;j++)
            for(int i=0;i<count;i++)
            {
                var p=vertices[i,j];var u=vertices[i+1,j];var v=vertices[i,j+1];var end=vertices[i+1,j+1];
                var color=soils[i,j].Lerp(soils[i+1,j+1],.41f);
                Facet(p,u,v,color);Facet(end,v,u,soils[i+1,j].Lerp(color,.73f));
            }
            void Facet(Vector3 a,Vector3 b,Vector3 c,Color tint)
            {
                var n=(c-a).Cross(b-a).Normalized();
                int k=_positions.Count;
                Put(a,n,tint);Put(b,n,tint);Put(c,n,tint);Triangle(k,k+1,k+2);
            }
        }
    }
}
