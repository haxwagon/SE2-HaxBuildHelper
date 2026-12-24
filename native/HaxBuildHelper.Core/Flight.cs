namespace HaxBuildHelper.Core;

// All vectors are in ship axes. Thrust slots are paired so (i ^ 1) is the opposite.
public readonly record struct Vec(double X,double Y,double Z)
{
    public static Vec operator +(Vec a,Vec b)=>new(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
    public static Vec operator *(Vec a,double s)=>new(a.X*s,a.Y*s,a.Z*s);
    public double this[int axis]=>axis==0?X:axis==1?Y:Z;
    public double R2(int axis)=>this[(axis+1)%3]*this[(axis+1)%3]+this[(axis+2)%3]*this[(axis+2)%3];
    public double Length=>Math.Sqrt(X*X+Y*Y+Z*Z);
}
public sealed record Bay(double Kg,double Limit,Vec FromCenter);
public sealed class Bank
{
    public int Count;
    public double Stored, Capacity, Drain, Accessible, AccessibleCapacity, OutLimit, ActiveDrive, KgPerUnit;
    public double ProjectedLimit, ChargeRoom;
    public double? Demand, Available;
    public double? BaseDemand=>Demand.HasValue?Math.Max(0,Demand.Value-ActiveDrive):null;
    public void Record(double stored,double capacity,double flow,double liveRate,double ratedRate,
        bool enabled,bool discharge,bool charge)
    {
        Count++;
        Stored+=stored;
        Capacity+=capacity;
        if(!enabled)return;
        Drain-=flow;
        if(charge)ChargeRoom+=Math.Max(0,capacity-stored);
        if(!discharge)return;
        Accessible+=stored;
        AccessibleCapacity+=capacity;
        OutLimit+=liveRate;
        ProjectedLimit+=ratedRate;
    }
}
public sealed class Drive
{
    public double Force, Rated, Electric, Fuel;
    // Nominal supply before environmental losses, sampled in 1% density increments.
    public readonly Dictionary<string,double[]> Classes=new();
    public readonly Dictionary<string,EngineCost> Costs=new();
    public double At(int density)=>Classes.Values.Sum(curve=>curve[density]);
    public bool UnknownCost;
    public bool Overridden;
    public bool HydrogenInstalled;
    public int Count;
    public bool Register(double rated,bool enabled,bool overridden)
    {
        Count++;
        Rated+=rated;
        Overridden|=enabled && overridden;
        return enabled && !overridden;
    }
}
public sealed class Ship
{
    public string Name="Ship";
    public string Frame="grid";
    public double Mass;
    public double? Gravity;
    public double AirDensity;
    public Climb? Profile;
    public Column Column=new(null,10000,0,1,"Reference atmosphere");
    public Vec? Inertia;
    public Vec? WeightDirection;
    public Vec Size;
    public double Torque, GyroUnit, AngularLimit, LinearLimit;
    public double Damping=1, DecelLimit;
    public int Gyros, Incomplete;
    public bool EstimatedMass, EstimatedInertia, RatedOnly;
    public Bank Battery=new(), Gas=new();
    public List<Bay> Bays=new();
    public Drive[]? Installed;
    public Drive[] Drives=Enumerable.Range(0,6).Select(_=>new Drive()).ToArray();
}
public sealed record Settings(double? Gravity=null, double Margin=1.2, double Speed=100, double TurnSeconds=10,
    double? GyroNm=null, double? TestCargoKg=null)
{
    public Settings Validate()
    {
        if (Gravity is <0 or >500 || Margin is <1 or >10 || Speed is <=0 or >100000 ||
            TurnSeconds is <=0 or >3600 || GyroNm is <=0 or >1e14 || TestCargoKg is <0 or >1e14)
            throw new ArgumentException("Invalid design settings");
        return this;
    }
}
public sealed record Load(string Name,double Mass,Vec? Moment,double Shift);
public sealed record Burn(double Seconds,double DeltaV,string Limit);
public static class Flight
{
    public static readonly string[] Axes=["Fwd","Back","Left","Right","Up","Down"];
    public const double G=9.80665;
    public static double Cargo(Ship s)=>s.Bays.Sum(b=>b.Kg);
    public static double Capacity(Ship s)=>s.Bays.Sum(b=>b.Limit);

    // Redistribute projected cargo proportionally to bay capacity. Shift inertia
    // from the old mass center to the predicted one using the parallel-axis theorem.
    public static Load Project(Ship s,string name,double? target)
    {
        if (s.Mass<=0 || !double.IsFinite(s.Mass)) throw new ArgumentException("Mass unavailable");
        if (target==null) return new(name,s.Mass,s.Inertia,0);
        double cap=Capacity(s);
        if (target<0 || target>cap) throw new ArgumentOutOfRangeException(nameof(target));
        double mass=s.Mass-Cargo(s)+target.Value;
        if (mass<=0) throw new ArgumentException("Mass and cargo samples disagree");
        var shift=new Vec();
        var moment=s.Inertia;
        foreach(var b in s.Bays)
        {
            double change=(cap>0?target.Value*b.Limit/cap:0)-b.Kg;
            shift+=b.FromCenter*change;
            var r=b.FromCenter;
            moment+=new Vec(r.R2(0),r.R2(1),r.R2(2))*change;
        }
        shift*=1/mass;
        moment+=new Vec(shift.R2(0),shift.R2(1),shift.R2(2))*(-mass);
        if (moment is Vec m && (m.X<=0 || m.Y<=0 || m.Z<=0)) moment=null;
        return new(name,mass,moment,shift.Length);
    }
    public static List<Load> Loads(Ship s,Settings opt)
    {
        List<Load> result=[Project(s,"Now",null)];
        var cap=Capacity(s);
        if(cap>0)
        {
            result.Add(Project(s,"Empty",0));
            result.Add(Project(s,"Half",cap/2));
            result.Add(Project(s,"Full",cap));
            if(opt.TestCargoKg is double test && test<=cap) result.Add(Project(s,"Test",test));
        }
        return result;
    }
    public static double? Ratio(double force,double mass,double g)=>g>1e-6?force/(mass*g):null;
    public static double? Headroom(double force,double mass,double g,double ratio=1)=>g>1e-6?force/(ratio*g)-mass:null;
    public static (double Time,double Distance)? Stop(double speed,double opposingN,double mass,double alignedGravity=0)
    {
        double a=opposingN/mass-alignedGravity;
        return a>0 ? (speed/a,speed*speed/(2*a)) : null;
    }
    public static double? Runtime(double stored,double draw)=>draw>1e-8?Math.Max(0,stored)/draw:null;

    // Minimum rest-to-rest slew under constant angular acceleration and braking.
    public static double Turn(double inertia,double torque,Ship s)
    {
        if(torque<=0||inertia<=0)return double.PositiveInfinity;
        double accel=torque/inertia;
        double decel=accel*(s.Damping>0?s.Damping:1);
        if(s.DecelLimit>0)decel=Math.Min(decel,s.DecelLimit);
        double inverse=1/accel+1/decel;
        const double angle=Math.PI/2;
        double peak=Math.Sqrt(2*angle/inverse);
        if(s.AngularLimit>0)peak=Math.Min(peak,s.AngularLimit);
        return angle/peak+0.5*peak*inverse;
    }
    public static int? Extra(double inertia,Ship s,Settings opt)
    {
        double unit=opt.GyroNm??s.GyroUnit;
        if(Turn(inertia,s.Torque,s)<=opt.TurnSeconds)return 0;
        if(unit<=0)return null;
        int lo=0,hi=1;
        bool Fits(int count)=>Turn(inertia,s.Torque+count*unit,s)<=opt.TurnSeconds;
        while(hi<1048576 && !Fits(hi))hi*=2;
        if(!Fits(hi))return null;
        while(hi-lo>1){int mid=lo+(hi-lo)/2;if(Fits(mid))hi=mid;else lo=mid;}
        return hi;
    }

    // Level hover at the measured attitude requires simultaneous force on all nonzero axes.
    public static double? HoldMass(Ship s)
    {
        if(s.WeightDirection is not Vec g || g.Length<=1e-6 || s.RatedOnly)return null;
        double result=double.PositiveInfinity;
        double[] need=[g.Z,-g.Z,g.X,-g.X,-g.Y,g.Y];
        // Positive X is right, positive Y up and positive Z aft.

        for(int i=0;i<6;i++) if(need[i]>1e-5)result=Math.Min(result,s.Drives[i].Force/need[i]);
        return double.IsFinite(result)?result:null;
    }

    public static Burn? Range(Ship s,Drive drive,out string reason,double? designMass=null,bool planning=false)
    {
        reason="";
        double mass=designMass??s.Mass;
        if(!planning&&s.Drives.Any(d=>d.Overridden)){reason="Clear thrust overrides";return null;}
        if(drive.Force<=0 || (!planning&&s.RatedOnly) || drive.UnknownCost){reason="No verified burn";return null;}
        var b=s.Battery;var h=s.Gas;
        double time=double.PositiveInfinity;
        string limit="";
        if(drive.Electric>0)
        {
            if(b.Count==0){reason="No stored power";return null;}
            if(!b.BaseDemand.HasValue){reason="Load unknown";return null;}
            double draw=b.BaseDemand.Value+drive.Electric;
            if(draw>b.OutLimit+1e-6){reason="Battery rate low";return null;}
            time=b.Accessible/draw;limit="battery";
        }
        double rate=0;
        if(drive.Fuel>0)
        {
            if(h.Count==0){reason="No fuel storage";return null;}
            if(!h.BaseDemand.HasValue){reason="Fuel load unknown";return null;}
            rate=drive.Fuel+h.BaseDemand.Value;
            if(rate>h.OutLimit+1e-6){reason="Fuel rate low";return null;}
            double fuelTime=h.Accessible/rate;
            if(fuelTime<time){time=fuelTime;limit="fuel";}
        }
        if(!double.IsFinite(time)){reason="Unknown demand";return null;}
        double loss=rate*h.KgPerUnit;
        if(loss*time>=mass){reason="Mass mismatch";return null;}
        double dv=loss>0 && loss*time>1e-8*mass
            ?drive.Force/loss*Math.Log(mass/(mass-loss*time)):drive.Force*time/mass;
        return new(time,dv,limit);
    }
}
