namespace HaxBuildHelper.Core;

// Samples run from the launch point to the edge of the air column.
public sealed record Climb(string Source,double Height,double StartDensity,double[] Gravity)
{
    public const int Steps=100;
    public static Climb Reference(double g)=>new("Reference",10000,1,Enumerable.Repeat(g,Steps+1).ToArray());
    public int Density(int step)=>(int)Math.Round(Math.Clamp(StartDensity,0,1)*(Steps-step));
    public record Result(string Verdict,double Height,double Seconds,double Weakest,double Gross,double? Supply);
    public Result Assess(Ship ship,double mass)
    {
        var drive=ship.Drives[4];
        double weakest=double.PositiveInfinity,gross=double.PositiveInfinity;
        for(int i=0;i<=Steps;i++){
            if(Gravity[i]<=1e-6)continue;
            gross=Math.Min(gross,drive.At(Density(i))/Gravity[i]);
            weakest=Math.Min(weakest,gross/mass);
        }
        Result Report(string verdict,double reached=0,double elapsed=0,double? supply=null)=>
            new(verdict,reached,elapsed,weakest,gross,supply);
        if(ship.RatedOnly || ship.Drives.Any(d=>d.Overridden))return Report("Check overrides / live power");
        if(mass<=0 || Height<=0 || !double.IsFinite(weakest))return Report("Profile unavailable");
        if(drive.At(Density(0))<=mass*Gravity[0])return Report("Cannot lift off");
        // Conservatively budget all enabled upward engines for the entire burn.
        var burn=Flight.Range(ship,new Drive{Force=drive.At(Density(0)),Electric=drive.Electric,
            Fuel=drive.Fuel,UnknownCost=drive.UnknownCost},out var reason);
        double v=0,t=0,dh=Height/Steps;
        double limit=ship.LinearLimit>0?ship.LinearLimit:double.PositiveInfinity;
        for(int i=0;i<Steps;i++){
            double a=(drive.At(Density(i))+drive.At(Density(i+1)))/(2*mass)-(Gravity[i]+Gravity[i+1])/2;
            double vv=v*v+2*a*dh;
            if(vv<=0)return Report("Loses lift",i*dh+(a<0?v*v/(-2*a):0),t,burn?.Seconds);
            double end=Math.Sqrt(vv);
            if(end>limit){
                double accelTime=(limit-v)/a;
                t+=accelTime+Math.Max(0,dh-(limit+v)*accelTime/2)/limit;
                v=limit;
            }else{t+=2*dh/(end+v);v=end;}
        }
        if(burn==null)return Report(reason,Height,t);
        return Report(burn.Seconds<t?"Short on "+burn.Limit:
            weakest<1?"Uncertain · must coast":"Likely clears air",Height,t,burn.Seconds);
    }
}
