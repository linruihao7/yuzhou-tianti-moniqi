namespace Cosmos.Core;

// Metres in the tangent frame at the alternate touchdown pad. Both the foot
// tests and the client mesh sample this surface. The ridge is not a decal.
public static class IceTerrain
{
    public static double Height(double x,double z)
    {
        double ridge=Math.Max(0,1-((x-7)*(x-7)+z*z)/7.84);
        return 2.75*ridge*ridge+.055*Math.Sin(.73*x)*Math.Cos(.51*z)+.018*z;
    }

    public static bool Supported(double x,double z)
    {
        const double span=1.55;
        double low=Height(x,z),high=low;
        foreach(int i in new[]{-1,1})
        foreach(int j in new[]{-1,1})
        {
            double h=Height(x+i*span,z+j*span);
            low=Math.Min(low,h);high=Math.Max(high,h);
        }
        return high-low<=.30;
    }

    // Test the whole wheel envelope along each candidate segment, including
    // the two rear tracks. An otherwise flat ridge summit is not reachable.
    public static bool Drivable(IcePoint from,IcePoint to)
    {
        double x=to.X-from.X,z=to.Z-from.Z;
        int n=Math.Max(1,(int)Math.Ceiling(Math.Sqrt(x*x+z*z)*8));
        for(int i=0;i<=n;i++)
        {
            double a=from.X+i*x/n,b=from.Z+i*z/n;
            for(int dx=-1;dx<=1;dx++)
            for(int dz=-1;dz<=1;dz++)
            {
                double px=a+dx*.9,pz=b+dz*.78;
                double gx=Height(px+.1,pz)-Height(px-.1,pz),gz=Height(px,pz+.1)-Height(px,pz-.1);
                if(gx*gx+gz*gz>.0025)return false;
            }
        }
        return true;
    }
}
