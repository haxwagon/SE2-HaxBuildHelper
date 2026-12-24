using System.Globalization;
using static HaxBuildHelper.Core.Flight;

namespace HaxBuildHelper.Core;

public sealed record Page(string Key,string Title,string[] Columns,string[][] Data,string[] Notes)
{
    public string[] Rows {get;}=Data.Prepend(Columns).Select(r=>string.Join("   ",r)).Concat(Notes).ToArray();
}
public static partial class Readout
{
    public static bool TryLcdTag(string text,IEnumerable<Page> pages,out string? key)
    {
        key=null;
        if(text.Equals("[HaxBuild]",StringComparison.OrdinalIgnoreCase))return true;
        const string prefix="[HaxBuild:";
        if(!text.StartsWith(prefix,StringComparison.OrdinalIgnoreCase) || !text.EndsWith(']') ||
           text.Contains('\n') || text.Contains('\r'))return false;
        var name=text[prefix.Length..^1].Trim();
        key=pages.FirstOrDefault(page=>string.Equals(page.Key,name,StringComparison.OrdinalIgnoreCase))?.Key;
        return key!=null;
    }

    static string N(double n,string f="0.##")=>double.IsFinite(n)?n.ToString(f,CultureInfo.InvariantCulture):"n/a";
    static string Qty(double n)=>Math.Abs(n)>=1e9?N(n/1e9)+"G":Math.Abs(n)>=1e6?N(n/1e6)+"M":
        Math.Abs(n)>=1000?N(n/1000)+"k":N(n);
    static string Duration(double? seconds)=>seconds is not double n?"no drain":
        n>=3600?N(n/3600)+" h":n>=60?N(n/60)+" min":N(n)+" s";
    static string RatioText(double force,Load l,double g)=>Ratio(force,l.Mass,g) is double t?N(t,"0.00"):N(force/l.Mass);
    static string Signed(double n)=>(n>0?"+":"")+Qty(n);
    public static List<Page> Build(Ship s,Settings input)
    {
        var opt=input.Validate();
        var loads=Loads(s,opt);
        var now=loads[0];var empty=loads.Count>1?loads[1]:now;
        var g=opt.Gravity??s.Gravity??0;
        string reference=opt.Gravity.HasValue?"Design "+N(g/G)+" g":s.Gravity.HasValue?"Local "+N(g/G)+" g":"Gravity unknown";
        bool weight=g>1e-6;
        double free=Capacity(s)-Cargo(s);
        var pages=new List<Page>();
        void Table(string key,string title,string[] columns,IEnumerable<string[]> data,params string[] notes)
            =>pages.Add(new(key,title,columns,data.ToArray(),notes));
        string mass=N(s.Mass,"#,0")+" kg"+(s.EstimatedMass?" est.":"");
        var lift=s.Drives[4].Force;
        bool propulsion=s.Drives.Any(d=>d.Count>0 || d.Force>0);
        bool overrides=s.Drives.Any(d=>d.Overridden);
        double? room=Headroom(lift,s.Mass,g);
        bool environment=s.Drives.Any(d=>d.Classes.Count>0);
        var summary=new List<string[]>{new[]{"Mass",mass},new[]{"Gravity",reference},new[]{"Frame",s.Frame},
            new[]{"Thrust",s.RatedOnly?"Rated":"Current"}};
        if(Capacity(s)>0)summary.Add(["Payload",Qty(Cargo(s))+" / "+Qty(Capacity(s))+" kg"]);
        if(propulsion && room is double head){
            summary.Add(["Up TWR",N(lift/(s.Mass*g))]);
            summary.Add([head<0?"Over by":"Lift spare",Qty(Math.Abs(head))+" kg"]);
            if(Capacity(s)>0)summary.Add(["Can add",Qty(Math.Max(0,Math.Min(free,head)))+" kg · "+(head<free?"lift limit":"storage limit")]);
            summary.Add(["At "+N(opt.Margin)+" TWR",Signed(Headroom(lift,s.Mass,g,opt.Margin)!.Value)+" kg"]);
        }else if(propulsion)summary.Add(["Up acceleration",N(lift/s.Mass)+" m/s²"]);
        if(propulsion && !opt.Gravity.HasValue && HoldMass(s) is double hold)
            summary.Add(["Attitude hover margin",Signed(hold-s.Mass)+" kg"]);
        var profile=opt.Gravity.HasValue?Climb.Reference(g):s.Profile??Climb.Reference(G);
        if(environment){
            summary.Add(["Air density here",N(s.AirDensity)]);
            summary.Add([profile.Source+" ascent",profile.Assess(s,s.Mass).Verdict+" · see Ascent"]);
        }
        var overview=new List<string>();
        if(overrides)overview.Add("Thrust override active | burn unavailable");
        if(s.Gas.Count==0 && s.Drives.Any(d=>d.HydrogenInstalled || d.Fuel>0))
            overview.Add("Hydrogen thrusters | no tank on this grid");
        if(s.Incomplete>0)overview.Add(s.Incomplete+" unfinished blocks");
        if(s.Drives.Sum(d=>d.Count)>0 && s.Drives.Any(d=>d.Force==0))
            overview.Add("No thrust: "+string.Join(" ",Axes.Where((_,i)=>s.Drives[i].Force==0)));
        if(s.Torque<=0)overview.Add("No active gyro torque");
        Table("Summary","Ship overview",["Metric","Current"],summary,overview.ToArray());
        if(propulsion)
        {
            void AddThrust(bool rated)
            {
                List<string[]> table=[];
                for(int i=0;i<6;i++){
                    var force=rated?s.Drives[i].Rated:s.Drives[i].Force;
                    var line=new List<string>{Axes[i],Qty(force)};
                    if(loads.Count>1)line.Add(RatioText(force,empty,g));
                    line.Add(RatioText(force,now,g));
                    if(loads.Count>1)line.Add(RatioText(force,loads[3],g));
                    table.Add(line.ToArray());
                }
                Table(rated?"Rated":"Thrust",(rated||s.RatedOnly?"Rated · ":"")+(weight?"Thrust / weight":"Acceleration in m/s²"),
                    loads.Count>1?["Axis","Force N","Empty","Now","Full"]:["Axis","Force N","Now"],table,
                    (rated||s.RatedOnly?"Nameplate":"Current")+" · "+reference+
                    (rated && weight?" · Up lift margin "+Signed(s.Drives[4].Rated/g-s.Mass)+" kg":""));
            }
            AddThrust(false);
            if(environment){
                var axes=Enumerable.Range(0,6);
                var up=s.Drives[4];
                double testG=opt.Gravity is >0?opt.Gravity.Value:G;
                Table("Air vs space","Available thrust · current mass",["Axis","Here N","Air N","Air TWR","Space N","Space m/s²"],
                    axes.Select(i=>{var d=s.Drives[i];return new[]{Axes[i],Qty(d.Force),Qty(d.At(100)),
                        N(d.At(100)/(s.Mass*testG)),Qty(d.At(0)),N(d.At(0)/s.Mass)};}),
                    $"Air at density 1 and {N(testG/G)} g · space at density 0 · enabled, supplied engines",
                    "Air lift margin "+Signed(up.At(100)/testG-s.Mass)+" kg · space column assumes zero gravity");
                if(loads.Count>1){
                    Table("Payload","Cargo effects · Up axis",["Load","Mass kg","Air TWR","Air spare kg","Space m/s²"],
                        loads.Select(l=>new[]{l.Name,Qty(l.Mass),N(up.At(100)/(l.Mass*testG)),
                            Signed(up.At(100)/testG-l.Mass),N(up.At(0)/l.Mass)}),
                        $"Full-density air at {N(testG/G)} g · negative spare mass means insufficient lift");
                }
                var types=s.Drives.SelectMany(d=>d.Classes.Keys).Distinct().Order();
                Table("Engines","Engine output across air densities",["Engine","Axis","Air N","Half air N","Space N"],
                    types.SelectMany(k=>axes.Where(i=>s.Drives[i].Classes.ContainsKey(k)).Select(i=>{
                        var c=s.Drives[i].Classes[k];return new[]{k,Axes[i],Qty(c[100]),Qty(c[50]),Qty(c[0])};})),
                    "SE2 engine curves · dry flight · density 1, 0.5 and 0");
                var results=loads.Select(l=>(load:l,check:profile.Assess(s,l.Mass))).ToArray();
                var check=results[0].check;
                Table("Ascent",profile.Source+" vertical ascent · "+check.Verdict,
                    ["Load","Min TWR","Climb","Supply","Assessment"],results.Select(x=>new[]{x.load.Name,N(x.check.Weakest),
                        x.check.Verdict=="Loses lift"?"Stall "+Qty(x.check.Height)+" m":x.check.Seconds>0?Duration(x.check.Seconds):"—",
                        x.check.Supply.HasValue?Duration(x.check.Supply):"—",x.check.Verdict}),
                    $"{Qty(profile.Height)} m to vacuum · {N(profile.Gravity[0]/G)} g at start · density {N(profile.StartDensity)} to 0",
                    "Continuous hover margin "+Signed(check.Gross-s.Mass)+" kg at the weakest point",
                    "Level ship, Up thrust from rest, linear air falloff, fixed mass and no drag. Supply assumes full draw and no generation.",
                    "Reaching vacuum can still leave the ship inside gravity. Orbit requires horizontal speed.");
            }
            if(!s.RatedOnly && s.Drives.Any(d=>d.Rated>0 && Math.Abs(d.Rated-d.Force)>d.Rated*.001))AddThrust(true);
            List<string[]> rows;
            if(weight)
            {
                rows=[];
                for(int i=0;i<6;i++)
                {
                    double n=s.Drives[i].Force;
                    rows.Add([Axes[i],Qty(n/g),Signed(n/g-s.Mass),Signed(n/g/opt.Margin-s.Mass)]);
                }
                Table("Lift",(s.RatedOnly?"Rated ":"")+"Lift limits · "+reference,["Axis","Gross kg","Extra kg","At "+N(opt.Margin)+"× kg"],rows,"Each axis pointed straight up");
            }
            var speed=s.LinearLimit>0?Math.Min(s.LinearLimit,opt.Speed):opt.Speed;
            rows=[];
            for(int i=0;i<6;i++)
            {
                var opposite=s.Drives[i^1].Force;
                var stop=Stop(speed,opposite,s.Mass);
                rows.Add(stop is {} r?[Axes[i],N(opposite/s.Mass),Duration(r.Time),Qty(r.Distance)+" m"]:[Axes[i],"—","—","NO REVERSE THRUST"]);
            }
            var notes=new List<string>{"Manual reverse | no drag or gravity"};
            if(weight && s.Drives[4].Count>0)
            {
                notes.Add("Down in gravity: "+(Stop(speed,lift,s.Mass,g) is {} fall?Qty(fall.Distance)+" m":"CANNOT ARREST"));
                if(loads.Count>1)
                    notes.Add("Full load descent: "+(Stop(speed,lift,loads[3].Mass,g) is {} full?Qty(full.Distance)+" m":"CANNOT ARREST"));
            }
            Table("Brake",(s.RatedOnly?"Rated ":"")+"Braking from "+N(speed)+" m/s",["Travel","Decel m/s²","Time","Distance"],rows,notes.ToArray());
        }
        if(s.Inertia.HasValue)
        {
            var unit=opt.GyroNm??(s.GyroUnit>0?s.GyroUnit:44376940);
            var goal=opt with{GyroNm=unit};
            var rows=new List<string[]>();
            foreach(var l in loads)
            {
                if(l.Moment is not Vec m){rows.Add([l.Name,Qty(l.Mass),"—","—","—","—"]);continue;}
                var t=Enumerable.Range(0,3).Select(i=>Turn(m[i],s.Torque,s)).ToArray();
                var add=Extra(Math.Max(m.X,Math.Max(m.Y,m.Z)),s,goal);
                rows.Add([l.Name,Qty(l.Mass),N(t[0],"0.0"),N(t[1],"0.0"),N(t[2],"0.0"),add.HasValue?"+"+add:"limit"]);
            }
            Table("Turn","90° turn + stop · seconds",["Load","kg","Pitch","Yaw","Roll","Add"],rows,
                s.Gyros+" fitted · goal "+N(goal.TurnSeconds)+" s · "+Qty(unit)+" Nm each",
                s.EstimatedInertia?"Box estimate":"Axis estimate | bay-weighted cargo");
            rows=[];
            var notes=new List<string>{"Active torque "+Qty(s.Torque)+" Nm"};
            string[] axes=["Pitch","Yaw","Roll"];
            for(int i=0;i<3;i++)
            {
                double inertia=s.Inertia.Value[i];
                var extra=Extra(inertia,s,goal);
                rows.Add([axes[i],Qty(inertia),N(s.Torque/inertia*180/Math.PI),extra?.ToString()??"limit"]);
            }
            if(s.AngularLimit>0)notes.Add("Rate cap "+N(s.AngularLimit*180/Math.PI)+" deg/s");
            if(loads.Count>1)notes.Add("Full cargo center shift ~"+N(loads[3].Shift)+" m");
            notes.Add("Size "+N(s.Size.X)+" × "+N(s.Size.Y)+" × "+N(s.Size.Z)+" m");
            Table("Gyros","Steering authority",["Axis","kg·m²","Peak deg/s²","Add"],rows,notes.ToArray());
        }
        var b=s.Battery;
        if(b.Count>0)
        {
            var rows=new List<string[]>{new[]{"Stored · "+b.Count+" fitted",Qty(b.Stored/3600)+" / "+Qty(b.Capacity/3600)+" kWh"}};
            if(b.Capacity>0)rows.Add(["Charge",N(100*b.Stored/b.Capacity)+"%"]);
            rows.Add([b.Drain>0?"Net drain":b.Drain<0?"Charging":"Idle",Qty(Math.Abs(b.Drain))+" kW"]);
            if(b.Demand.HasValue)rows.Add(["Grid load",Qty(b.Demand.Value)+" kW"]);
            rows.Add(["Battery output limit",Qty(b.OutLimit)+" kW"]);
            if(b.Drain>0)rows.Add(["At net drain",Duration(Runtime(b.Accessible,b.Drain))]);
            else if(b.Drain<0)rows.Add(["To full",Duration(Runtime(b.ChargeRoom,-b.Drain))]);
            if(b.Demand>b.OutLimit)rows.Add(["Warning","Grid needs other generation"]);
            if(b.Capacity<=0)rows.Add(["Warning","No usable cell capacity"]);
            Table("Battery","Battery state",["Metric","Current"],rows);
            if(b.AccessibleCapacity>0 && (b.Demand>0 || b.Drain>0 || s.Drives.Any(d=>d.Electric>0)))
            {
                var burn=s.Drives.Max(d=>d.Electric);
                bool forecast=burn>0 && b.BaseDemand.HasValue && !overrides && !s.Drives.Any(d=>d.UnknownCost);
                double demand=b.Demand??Math.Max(0,b.Drain);
                double high=(b.BaseDemand??0)+burn;
                string Life(double kJ,double kw)=>kw>b.ProjectedLimit+1e-6?"rate limit":Duration(Runtime(kJ,kw));
                rows=[];
                foreach(var frac in new[]{1d,.75,.5,.25,.1}){
                    var energy=b.AccessibleCapacity*frac;
                    rows.Add(forecast?[N(frac*100)+"%",Life(energy,demand),Life(energy,high)]:[N(frac*100)+"%",Life(energy,demand)]);
                }
                Table("Endurance","Battery endurance",forecast?["Charge","Current load","Peak axis"]:["Charge","Current load"],rows,
                    "Discharge-enabled cells only · assumes no generation");
            }
        }
        var gas=s.Gas;
        if(gas.Count>0)
        {
            List<string[]> rows=[["Stored · "+gas.Count+" tanks",Qty(gas.Stored)+" / "+Qty(gas.Capacity)+" L"],
                ["Available",Qty(gas.Accessible)+" L"],["Outlet limit",Qty(gas.OutLimit)+" L/s"]];
            if(gas.Drain>0)rows.Add(["At net drain",Duration(Runtime(gas.Accessible,gas.Drain))]);
            if(gas.Drain<0)rows.Add(["Filling at",N(-gas.Drain)+" L/s"]);
            Table("Fuel","Hydrogen storage",["Metric","Current"],rows,s.Drives.Any(d=>d.Fuel>0)?["Assumes reachable tanks"]:[]);
        }
        if(!s.RatedOnly && !overrides && s.Drives.Any(d=>d.Force>0 && (d.Electric>0 || d.Fuel>0)))
        {
            bool electric=s.Drives.Any(d=>d.Electric>0),fuel=s.Drives.Any(d=>d.Fuel>0);
            List<string[]> demand=[];
            string[] Demand(string name,double? power,double? gasRate){
                var line=new List<string>{name};
                if(electric)line.Add(power.HasValue?Qty(power.Value):"—");
                if(fuel)line.Add(gasRate.HasValue?Qty(gasRate.Value):"—");
                return line.ToArray();
            }
            for(int i=0;i<6;i++){
                var d=s.Drives[i];
                if(d.Force>0 && !d.UnknownCost && (d.Electric>0 || d.Fuel>0))demand.Add(Demand(Axes[i],d.Electric,d.Fuel));
            }
            if(electric && b.BaseDemand.HasValue || fuel && gas.BaseDemand.HasValue)
                demand.Add(Demand("Other loads",b.BaseDemand,gas.BaseDemand));
            if(demand.Count>0)Table("Demand","Full thrust demand by axis",
                electric && fuel?["Axis","Power kW","Fuel L/s"]:["Axis",electric?"Power kW":"Fuel L/s"],demand);
            List<string[]> rows=[];
            for(int i=0;i<6;i++)
            {
                var d=s.Drives[i];if(d.Force<=0)continue;
                var burn=Range(s,d,out var reason);
                rows.Add(burn!=null?[Axes[i],Duration(burn.Seconds),Qty(burn.DeltaV)+" m/s",burn.Limit]:[Axes[i],"—","—",reason]);
            }
            Table("Range","Full burn · ideal Δv",["Axis","Burn time","Ideal Δv","Limit"],rows,
                "Stored supply · one axis at a time · no gravity, drag or regen");
        }
        return pages;
    }
}
