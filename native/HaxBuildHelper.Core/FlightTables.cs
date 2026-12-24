using static HaxBuildHelper.Core.Flight;

namespace HaxBuildHelper.Core;

public static partial class Readout
{
    public static Page[] FlightTables(Ship s,Settings settings,Scenario plan)
    {
        var loads=Loads(s,settings);
        var load=loads.FirstOrDefault(l=>l.Name==plan.Load)??loads[0];
        var engines=Planner.Types(s).Except(plan.Off??[]).ToArray();
        var air=s.Column;
        double start=plan.Start??air.Here??0,end=plan.Target??air.DefaultTarget;
        double g=plan.GravityG*G;
        var rows=Planner.Evaluate(s,plan,load.Mass);
        string Time(double? t)=>t.HasValue?Duration(t):"—";
        string RatioAt(double n)=>g>1e-6?N(n/(load.Mass*g),"0.00"):N(n/load.Mass);
        var best=rows.Where(r=>r.Reached).OrderBy(r=>r.Seconds).FirstOrDefault();
        string result=engines.Length==0?"Select a thruster type":
            best==null?"No confirmed climb":$"Fastest climb · {Axes[best.Axis]} in {Time(best.Seconds)}";
        string label=g>1e-6?"TWR":"m/s²";
        var flight=new Page("Flight",result,["Axis","Start "+label,"Min "+label,"End "+label,"Climb","Full burn","Result"],
            rows.Select(r=>new[]{Axes[r.Axis],RatioAt(r.StartN),r.Weakest is double weak?N(weak,"0.00"):"—",
                RatioAt(r.TargetN),Time(r.Seconds),Time(r.Burn),r.Verdict}).ToArray(),
            [$"{load.Name} · {Qty(load.Mass)} kg · {N(plan.GravityG)} g · {N(start,"0")} → {N(end,"0")} m · {s.Frame} axes",
             string.Join(" + ",engines)+"   ·   "+air.Source+"   ·   density "+air.Air(start)+"% → "+air.Air(end)+"%",
             "Each direction points skyward in turn. From rest, fixed mass and gravity, no drag. Coasting needs momentum."]);
        var columns=new List<string>{"Axis"};
        bool power=rows.Any(x=>x.Electric>0),fuel=rows.Any(x=>x.Fuel>0);
        if(power)columns.AddRange(["Power kW","Battery"]);
        if(fuel)columns.AddRange(["Fuel L/s","Tank"]);
        columns.AddRange(["Full burn","Ideal Δv"]);
        var supply=new Page("Supply","Full thrust · available reserves",columns.ToArray(),
            rows.Where(r=>r.StartN>0||r.TargetN>0).Select(r=>{
                var row=new List<string>{Axes[r.Axis]};
                if(power)row.AddRange([r.Electric>0?Qty(r.Electric):"—",Time(r.PowerTime)]);
                if(fuel)row.AddRange([r.Fuel>0?Qty(r.Fuel):"—",Time(r.GasTime)]);
                row.AddRange([Time(r.Burn),r.DeltaV is double dv?Qty(dv)+" m/s":"—"]);
                return row.ToArray();
            }).ToArray(),["Full draw plus other loads, no generation or refills. Ideal Δv uses starting thrust without gravity or drag."]);
        var payload=new Page("Capacity","Thrust and load · at starting altitude",
            ["Axis","Start N","Air N","Space N","Empty "+label,"Full "+label,"Spare kg"],
            rows.Select(r=>{
                string At(Load l)=>RatioText(r.StartN,l,g);
                return new[]{Axes[r.Axis],Qty(r.StartN),Qty(r.AirN),Qty(r.SpaceN),
                    At(loads.Count>1?loads[1]:loads[0]),At(loads.Count>1?loads[3]:loads[0]),
                    r.Payload is double spare?Signed(spare):"—"};
            }).ToArray(),["Spare mass is the lift margin at the selected load. Air and space use full density and vacuum."]);
        return supply.Data.Length>0?[flight,supply,payload]:[flight,payload];
    }
}
