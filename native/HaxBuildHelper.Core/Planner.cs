using static HaxBuildHelper.Core.Flight;

namespace HaxBuildHelper.Core;

public sealed class EngineCost
{
    public double Electric,Fuel;
    public bool Unknown;
}

// Altitudes are measured from the same nominal radius as the atmospheric shell.
public sealed record Column(double? Here,double Top,double Plateau,double Density,string Source)
{
    public int Air(double altitude)=>Top<=0?0:(int)Math.Round(100*Math.Clamp(
        Density*Math.Clamp((Top-altitude)/Math.Max(.001,Top-Plateau),0,1),0,1));
    public double DefaultTarget=>Top>Math.Ceiling(Here??0)?Math.Ceiling(Top):Math.Ceiling(Here??0)+10000;
}
public sealed record Scenario(double GravityG=1,double? Start=null,double? Target=null,string Load="Now",string[]? Off=null);
public sealed record Direction(int Axis,double StartN,double TargetN,double AirN,double SpaceN,
    double? Payload,double? Weakest,double? Seconds,double? PowerTime,double? GasTime,
    double Electric,double Fuel,double? Burn,double? DeltaV,string Verdict,bool Reached);

public static class Planner
{
    public static string[] Types(Ship s)=>(s.Installed??s.Drives).SelectMany(d=>d.Classes.Keys).Distinct().Order().ToArray();
    public static Direction[] Evaluate(Ship s,Scenario input,double mass)
    {
        var air=s.Column;
        double start=input.Start??air.Here??0,end=input.Target??air.DefaultTarget,g=input.GravityG*G;
        if(!double.IsFinite(start+end+g+mass)||mass<=0||input.GravityG is <0 or >50||start<0||end<=start||end>1e9)
            throw new ArgumentException("Use 0–50 g and a target above start, up to 1 billion metres.");
        var rows=new Direction[6];
        for(int axis=0;axis<6;axis++){
            var source=(s.Installed??s.Drives)[axis];
            var d=new Drive();
            foreach(var (kind,curve) in source.Classes){
                if(input.Off?.Contains(kind)==true)continue;
                d.Classes.Add(kind,curve);
                if(!source.Costs.TryGetValue(kind,out var cost)){d.UnknownCost=true;continue;}
                d.Electric+=cost.Electric;d.Fuel+=cost.Fuel;d.UnknownCost|=cost.Unknown;
            }
            d.Force=d.At(air.Air(start));
            double next=d.At(air.Air(end)),low=d.Force;
            double? time=null,power=null,fuel=null;
            string verdict="No thrust";
            Burn? burn=null;
            bool reached=false;
            if(d.Classes.Count>0){
                // Full draw is reserved even while an engine is losing efficiency.
                static double? Life(Bank b,double rate)=>rate<=0||b.BaseDemand is not double other?null:
                    b.OutLimit+1e-6<rate+other?0:b.Accessible/(rate+other);
                if(!d.UnknownCost){power=Life(s.Battery,d.Electric);fuel=Life(s.Gas,d.Fuel);}
                burn=Range(s,d,out var reason,mass,planning:true);
                // Split at every atmospheric sample so a high target cannot skip a thrust gap.
                double h=start,v=0,t=0,force=d.Force;
                bool stalled=false;
                for(int step=0;step<=101;step++){
                    double stop=step==101?end:Math.Min(end,air.Plateau+(air.Top-air.Plateau)*step/100);
                    if(stop<=h)continue;
                    double f=d.At(air.Air(stop)),dh=stop-h;
                    low=Math.Min(low,f);
                    if(!stalled){
                        double a=(force+f)/(2*mass)-g;
                        double vv=v*v+2*a*dh;
                        if(vv<=0)stalled=true;
                        else{
                            double speed=Math.Sqrt(vv);
                            if(s.LinearLimit>0&&speed>s.LinearLimit){
                                double accel=(s.LinearLimit-v)/a;
                                t+=accel+Math.Max(0,dh-(v+s.LinearLimit)*accel/2)/s.LinearLimit;
                                v=s.LinearLimit;
                            }else{t+=2*dh/(speed+v);v=speed;}
                        }
                    }
                    h=stop;force=f;
                }
                if(d.Force<=mass*g)verdict="No liftoff";
                else if(stalled)verdict="Stalls";
                else{
                    time=t;
                    if(burn==null)verdict=reason;
                    else if(burn.Seconds<t)verdict="Short on "+burn.Limit;
                    else{reached=true;verdict=low>mass*g?"Reaches":"Coasts through";}
                }
            }
            rows[axis]=new(axis,d.Force,next,d.At(100),d.At(0),Headroom(d.Force,mass,g),
                Ratio(low,mass,g)??low/mass,time,power,fuel,d.Electric,d.Fuel,burn?.Seconds,burn?.DeltaV,verdict,reached);
        }
        return rows;
    }
}
