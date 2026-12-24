using HaxBuildHelper.Core;
using static HaxBuildHelper.Core.Flight;

int passed=0;
void Check(bool value,string test)
{
    if(!value)throw new Exception(test);
    passed++;
}
void Near(double? actual,double expected,string test)=>Check(actual.HasValue &&
    Math.Abs(actual.Value-expected)<=1e-7*Math.Max(1,Math.Abs(expected)),test+" got "+actual);
string Text(Ship s)=>string.Join("\n",Readout.Build(s,new()).SelectMany(p=>new[]{p.Title}.Concat(p.Rows)));
string[] Keys(Ship s)=>Readout.Build(s,new()).Select(p=>p.Key).ToArray();
var ship=new Ship{Name="Wayfarer", Mass=10000,Gravity=10,WeightDirection=new(0,-10,0),
    Gyros=2,Torque=100000,GyroUnit=50000,AngularLimit=2,Inertia=new(100000,150000,80000),Size=new(5,6,15)};
ship.Bays.Add(new(2000,8000,new(0,0,3)));
ship.Drives[4]=new(){Force=150000,Count=3,Electric=300};
ship.Drives[0]=new(){Force=50000,Count=1,Electric=100};
ship.Battery=new(){Count=2,Capacity=360000,Stored=180000,AccessibleCapacity=360000,Accessible=180000,
    Demand=200,ActiveDrive=100,Drain=50,OutLimit=500,ProjectedLimit=500};
var lcdPages=Readout.Build(ship,new());
Check(Readout.TryLcdTag("[HaxBuild]",lcdPages,out var follow) && follow==null,"Follow the active page");
Check(Readout.TryLcdTag("[HaxBuild: thrust ]",lcdPages,out var pinned) && pinned=="Thrust","Pin a stock LCD");
foreach(string content in new[]{"", "Crew checklist", "[HaxBuild:]","[HaxBuild:missing]","[HaxBuild:Thrust]\nNotes","[HaxBuild:\rThrust]"})
    Check(!Readout.TryLcdTag(content,lcdPages,out _),"Leave untagged and invalid panels alone");
if(args.Contains("--example"))
{
    ship.AirDensity=1;
    ship.LinearLimit=100;
    ship.Drives[4].Classes["Atmospheric"]=Curve(d=>150000*Math.Clamp((d-.2)/.6,0,1));
    ship.Drives[4].Classes["Ion"]=Curve(d=>120000*(1-Math.Clamp((d-.2)/.6,0,1)));
    ship.Drives[0].Classes["Atmospheric"]=Curve(d=>50000*Math.Clamp((d-.2)/.6,0,1));
    Console.WriteLine("# Wayfarer — sample flight report\n");
    Console.WriteLine("This synthetic electric ship has atmospheric and ion lift engines. At its current mass of 10 tonnes it can climb through the reference atmosphere. With all 8 tonnes of cargo aboard it cannot lift off. It also lacks reverse thrust for braking.\n");
    foreach(var page in Readout.Build(ship,new()))
    {
        Console.WriteLine("## "+page.Key+" · "+page.Title+"\n");
        void Print(string[] row)=>Console.WriteLine("| "+string.Join(" | ",row.Select(c=>c.Replace("|","\\|")))+" |");
        Print(page.Columns);
        Print(page.Columns.Select((_,i)=>i==0?"---":"---:").ToArray());
        foreach(var row in page.Data)Print(row);
        Console.WriteLine();
        foreach(var note in page.Notes)Console.WriteLine(note+"\n");
    }
    return;
}
var loads=Loads(ship,new(TestCargoKg:3000));
Near(loads[1].Mass,8000,"empty mass");
Near(loads[2].Mass,12000,"half mass");
Near(loads[3].Mass,16000,"full mass");
Near(loads[4].Mass,11000,"custom payload");
Near(loads[1].Shift,.75,"unload center shift");
Near(loads[3].Shift,1.125,"load center shift");
Near(loads[1].Moment!.Value.X,77500,"point mass pitch");
Near(loads[3].Moment!.Value.Y,150000+54000-16000*1.125*1.125,"parallel axis");
Near(loads[3].Moment!.Value.Z,80000,"axial load");
Near(Ratio(150000,8000,10),1.875,"empty TWR");
Near(Ratio(150000,16000,10),.9375,"full TWR");
Near(Headroom(150000,10000,10),5000,"spare");
Near(Headroom(150000,10000,10,1.2),2500,"reserve");
Near(Headroom(150000,16000,10),-1000,"overweight");
Near(HoldMass(ship),15000,"level hover");
ship.WeightDirection=new Vec(5,-5,0);
Near(HoldMass(ship),0,"missing lateral thrusters");
ship.WeightDirection=new Vec(0,0,10);
Near(HoldMass(ship),5000,"nose up");
ship.WeightDirection=new Vec(0,-10,0);
Check(Stop(100,0,10000)==null,"no reverse");
Near(Stop(100,150000,10000,10)?.Distance,1000,"vertical arrest");
Near(Stop(100,150000,10000,10)?.Time,20,"arrest time");
Check(Stop(100,100000,10000,10)==null,"no net braking");
Near(Turn(100000,100000,ship),2*Math.Sqrt(Math.PI/2),"bang bang turn");
ship.AngularLimit=.5;
Near(Turn(100000,100000,ship),Math.PI+.5,"rate cap");
Check(Extra(100000,ship,new(TurnSeconds:3))==null,"unreachable turn");
ship.AngularLimit=2;
Check(Extra(100000,ship,new(TurnSeconds:2))==2,"minimum extra gyros");
Check(Extra(100000,ship,new(TurnSeconds:3))==0,"already enough gyros");
Near(Runtime(3600,1),3600,"kJ / kW");
Check(Runtime(3600,0)==null,"zero net drain");
Check(!Text(ship).Contains("Hydrogen") && !Keys(ship).Contains("Fuel"),"no unrelated fuel data");
Check(Text(ship).Contains("NO REVERSE THRUST"),"failed braking visible");
Check(Text(ship).Contains("Full load descent: CANNOT ARREST"),"loaded descent warning");
var electric=Range(ship,ship.Drives[0],out _);
Near(electric?.Seconds,900,"do not double count active thrusters");
Near(electric?.DeltaV,4500,"stored electric delta-v");
ship.Battery.OutLimit=110;
Check(Range(ship,ship.Drives[0],out var reason)==null && reason.Contains("rate"),"power shortage");
ship.Battery.OutLimit=500;
ship.Gravity=0;ship.WeightDirection=new();
Check(!Keys(ship).Contains("Lift") && !Text(ship).Contains("TWR"),"zero g hides weight");
Check(Readout.Build(ship,new(Gravity:G)).Any(p=>p.Key=="Lift"),"design gravity");
ship.Gas=new(){Count=1,Capacity=1000,Stored=800,Accessible=800,Demand=0,OutLimit=80};
ship.Drives[0].Fuel=20;
var combo=Range(ship,ship.Drives[0],out _);
Near(combo?.Seconds,40,"shorter burn is binding");
Near(combo?.DeltaV,200,"massless fuel");
ship.Gas.KgPerUnit=.1;
Near(Range(ship,ship.Drives[0],out _)?.DeltaV,25000*Math.Log(10000d/9920),"changing mass");
ship.Gas.KgPerUnit=0;
ship.Drives[0].Electric=0;
ship.Drives[4]=new();
ship.Battery=new();
Check(Keys(ship).Contains("Fuel") && !Text(ship).Contains("attery"),"hydrogen only");
Check(!Keys(ship).Contains("Endurance"),"no battery data");
ship.Gas=new();
ship.Drives[0]=new();
Check(!Keys(ship).Intersect(new[]{"Range","Fuel","Thrust","Brake","Battery","Endurance"}).Any(),"hardware removed");
var bare=new Ship{Mass=10};
Check(!Text(bare).Contains("NaN") && !Text(bare).Contains("Infinity"),"invalid arithmetic hidden");
Check(!Text(bare).Contains("no weight limit"),"unknown gravity is not vacuum");
var unpowered=new Ship{Mass=10000,Gravity=G};
var engine=unpowered.Drives[0];
Check(!engine.Register(10000,false,false),"disabled thruster excluded from consumption");
Check(Keys(unpowered).Contains("Rated"),"unpowered design still shows rated thrust");
Check(!engine.Register(20000,true,true),"override excluded from normal demand");
Near(engine.Rated,30000,"all nameplates counted");
Check(engine.Register(5000,true,false),"active engine counted");
engine.Force=5000;
engine.Electric=10;
Check(!Keys(unpowered).Contains("Range"),"overrides suppress burn");
engine.Overridden=false;
var bank=unpowered.Battery;
bank.Demand=20;
bank.Record(0,3600,0,0,100,true,true,true);
bank.Record(3600,3600,-80,80,80,false,true,true);
bank.Record(1200,2400,5,0,80,true,false,true);
Near(bank.Accessible,0,"offline and charge-only storage excluded");
Near(bank.AccessibleCapacity,3600,"discharge capacity");
Near(bank.ChargeRoom,4800,"room in charge-enabled cells");
Near(bank.Drain,-5,"disabled flow excluded");
Near(bank.OutLimit,0,"no live output from empty battery");
Near(bank.ProjectedLimit,100,"nameplate output when charged");
Check(Text(unpowered).Contains("100%   3 min   2 min"),"empty battery predicts charged endurance");
Check(Range(unpowered,engine,out _)==null,"empty battery does not supply actual burn");
Check(!Text(unpowered).Contains("L/s") && !Text(unpowered).Contains("Hydrogen"),"all demand columns relevant");
unpowered.Gas.Record(400,1000,0,10,10,true,true,true);
Check(Keys(unpowered).Contains("Fuel") && !Text(unpowered).Contains("reachable tanks"),"tank without engine");
unpowered.Gas=new();
engine.Fuel=1;
Check(!Keys(unpowered).Contains("Fuel") && Text(unpowered).Contains("L/s"),"engine without tank");
engine.Fuel=0;
engine.HydrogenInstalled=true;
Check(Text(unpowered).Contains("no tank on this grid"),"unpowered hydrogen engine detected");
engine.HydrogenInstalled=false;
Check(!Text(unpowered).Contains("Hydrogen"),"last hydrogen engine removed");
Check(!Readout.Build(unpowered,new(Gravity:0)).Any(p=>p.Key=="Lift"),"flight in design vacuum");
for(int i=1;i<=200;i++)
{
    var moment=i*12871d;
    var count=Extra(moment,ship,new(TurnSeconds:2));
    Check(count.HasValue && Turn(moment,ship.Torque+count.Value*ship.GyroUnit,ship)<=2,"gyro count fits");
    Check(count==0 || Turn(moment,ship.Torque+(count!.Value-1)*ship.GyroUnit,ship)>2,"no smaller count fits");
}
var shuttle=new Ship{Mass=10000,Gravity=G,AirDensity=1,LinearLimit=100};
shuttle.Bays.Add(new(1000,8000,default));
var lift=shuttle.Drives[4];
lift.Count=2;lift.Force=150000;lift.Electric=300;
shuttle.Battery=new(){Count=1,Demand=0,Accessible=60000,OutLimit=350};
double[] Curve(Func<double,double> fn)=>Enumerable.Range(0,101).Select(i=>fn(i/100d)).ToArray();
var test=Climb.Reference(G);
lift.Classes["Atmospheric"]=Curve(d=>150000*Math.Clamp((d-.2)/.6,0,1));
Near(lift.At(0),0,"atmosphere engines quit in space");
Check(test.Assess(shuttle,shuttle.Mass).Verdict=="Loses lift","atmospheric stall despite positive initial TWR");
var air=lift.Classes["Atmospheric"];
lift.Classes.Clear();
lift.Classes["Ion"]=Curve(d=>150000*(1-Math.Clamp((d-.2)/.6,0,1)));
Check(test.Assess(shuttle,shuttle.Mass).Verdict=="Cannot lift off","ion cannot launch from dense air");
lift.Classes["Atmospheric"]=air;
Near(lift.At(50),150000,"half density crossover");
var ascent=test.Assess(shuttle,shuttle.Mass);
Check(ascent.Verdict=="Likely clears air" && ascent.Seconds>100 && ascent.Seconds<112,"mixed lift reaches speed cap");
Check(test.Assess(shuttle,17000).Verdict=="Cannot lift off","payload changes ascent");
shuttle.Battery.Accessible=100;
Check(test.Assess(shuttle,shuttle.Mass).Verdict=="Short on battery","battery depleted");
shuttle.Battery.OutLimit=299;
Check(test.Assess(shuttle,shuttle.Mass).Verdict=="Battery rate low","ascent peak demand");
Check(!Text(shuttle).Contains("Hydrogen"),"electric tables omit fuel");
lift.Classes.Clear();
lift.Classes["Hydrogen"]=Curve(_=>150000);
lift.Electric=0;lift.Fuel=25;
shuttle.Gas=new(){Count=1,Demand=0,Accessible=3500,OutLimit=30};
Near(lift.At(100),lift.At(0),"constant hydrogen thrust");
Check(test.Assess(shuttle,shuttle.Mass).Verdict=="Likely clears air","hydrogen ascent");
shuttle.Gas.Accessible=10;
Check(test.Assess(shuttle,shuttle.Mass).Verdict=="Short on fuel","insufficient stored fuel");
var report=Readout.Build(shuttle,new());
Check(report.Any(p=>p.Key=="Air vs space") && report.Any(p=>p.Key=="Ascent"),"comparison and ascent pages");
Check(report.All(p=>p.Columns.Length>=2 && p.Data.All(row=>row.Length==p.Columns.Length)),"rectangular tables");
Check(!Keys(bare).Contains("Ascent"),"unpowered grid has no ascent table");
lift.Overridden=true;
Check(!Text(shuttle).Contains("Stall") && Text(shuttle).Contains("Check overrides"),"overrides are not stalls");
lift.Overridden=false;
shuttle.Gas.Accessible=3500;
var thin=Climb.Reference(G) with{Height=2500,StartDensity=.2};
Check(thin.Assess(shuttle,shuttle.Mass).Seconds<ascent.Seconds,"a local atmosphere can be shorter");
Check(report.Single(p=>p.Key=="Payload").Data.Length==4,"payload comparison shows four loads");
var audit=new ConveyorCheck();
Check(!PortFit.Matches(.4f,.4f,.5f,.5f),"Gear Forge bottom and standard junction have different sizes");
Check(!PortFit.Matches(.5f,.4f,.5f,.5f),"one mismatched dimension prevents mating");
Check(PortFit.Matches(.50005f,.5f,.5f,.5f),"SE2 port comparison tolerance");
Check(PortFit.Mismatch(1.5f,1.5f,1.5f,1.5f)=="","matching large rear port");
var forge=new ConveyorCheck();
forge.Select(1,0);
var forgeReason=PortFit.IsolatedPort("SmallConveyor_Bottom_01",.4f,.4f,.5f,.5f);
Check(forgeReason.Contains("1.5 m rear port"),"give the correct alternate route on a stock forge");
Check(PortFit.IsolatedPort("SmallConveyor_Bottom_01",.5f,.5f,.5f,.5f)=="","no warning for a corrected stock forge");
Check(PortFit.IsolatedPort("LargeConveyor_Back_01",1.5f,1.5f,.5f,.5f)==PortFit.Mismatch(1.5f,1.5f,.5f,.5f),"rear mismatch has no bottom port advice");
var sampleForge=forge.Evaluate([new(1,"Cargo","",[new(0,1)]),new(2,"Forge","",[new(0,2)],forgeReason)]);
Check(forgeReason.Length>0 && sampleForge.Rows[1].NeedsWork && sampleForge.Rows[1].Fault==forgeReason,"retain mismatch on isolated forge");
Check(forge.Evaluate([new(1,"Cargo","",[new(0,1)]),new(2,"Forge","",[new(0,2),new(1,1)])]).Rows[1].Status==Connection.Connected,"another working port connects a production block");
ConveyorBlock[] network=[
    new(1,"Cargo","0,0,0",[new(0,1)]),
    new(2,"Cargo","0,1,0",[new(0,2)]),
    new(3,"Pipe","0,2,0",[new(0,1)]),
    new(4,"Pipe","0,3,0",[],"Open run"),
    new(5,"Dual","0,4,0",[new(1,1),new(2,1),new(3,2)]),
    new(6,"Offline","0,5,0",[new(0,0)],"Inactive")
];
var list=audit.Evaluate(network);
Check(list.Anchor==null && !audit.Active && list.Rows[0].Status==Connection.Unchecked,"no implicit anchor");
audit.Select(1,0);
audit.Illuminate(NetworkLights.Red);
list=audit.Evaluate(network);
Check(list.Anchor?.Id==1 && list.Rows.Count(r=>r.NeedsWork)==3,"disconnected and inactive count");
Check(list.Rows[1].Status==Connection.Separate && list.Rows[2].Status==Connection.Connected,"group identity over shared names");
Check(list.Rows[4].Options.SequenceEqual(new[]{1,3}) && !list.Rows[4].NeedsWork,"distinct subnets, no bridge");
Check(list.Matches(audit.Evaluate(network)),"unchanged refresh preserves controls");
Check(!list.Matches(audit.Evaluate(network.Select(b=>b with {Here=b.Id==1}).ToArray())),"terminal block indication");
Check(list.Rows[3].Fault=="Open run" && list.Rows[5].Status==Connection.Unavailable,"invalid groups never match");
int Lit(Checklist l)=>l.Rows.Count(r=>(r.Color&l.Lights)!=0);
Check(Lit(list)==3,"red only");
audit.Allow(2,true);
list=audit.Evaluate(network);
Check(list.Rows[1].Allowed && !list.Rows[1].NeedsWork && Lit(list)==2,"intentional separation");
audit.Allow(2,false);
Check(Lit(audit.Evaluate(network))==3,"undo allowance");
audit.Allow(2,true);
audit.Illuminate(NetworkLights.Green);
Check(Lit(audit.Evaluate(network))==3,"green only including anchor");
audit.Illuminate(NetworkLights.Both);
Check(Lit(audit.Evaluate(network))==5,"both except allowed");
var joined=network.ToArray();
joined[1]=joined[1] with {Ports=[new(0,1)]};
Check(audit.Evaluate(joined).Rows[1].Status==Connection.Connected && audit.Evaluate(network).Rows[1].NeedsWork,"repaired then broken");
audit.Allow(4,true);
audit.Select(5,3);
list=audit.Evaluate(network);
Check(list.Rows[0].NeedsWork && list.Rows[1].Status==Connection.Connected && !list.Rows[3].Allowed,"anchor uses only chosen network");
audit.Illuminate(NetworkLights.Off);
Check(!audit.Active && audit.Evaluate(network).Anchor?.Id==5,"off preserves anchor");
audit.Illuminate(NetworkLights.Both);
list=audit.Evaluate(network.Where(r=>r.Id!=5).ToArray());
Check(list.Anchor==null && list.Notice!="" && !audit.Active && Lit(list)==0,"removing anchor clears highlights");
audit.Select(6,0);
Check(audit.Evaluate(network).Anchor==null,"unusable anchor rejected");
audit.Select(1,0);
audit.Allow(2,true);
audit.Illuminate(NetworkLights.Green);
audit.Select(0,0);
audit.Select(1,0);
Check(!audit.Active && audit.Evaluate(network).Rows[1].NeedsWork,"clearing also resets exceptions and lights");
var routes=new ConveyorRoutes<(int grid,int node)>();
var edges=new Dictionary<(int,int),List<(int,int)>>();
void Edge((int,int) a,(int,int) b){
    if(!edges.ContainsKey(a))edges[a]=new();
    if(!edges.ContainsKey(b))edges[b]=new();
    edges[a].Add(b);edges[b].Add(a);
}
int Route(int grid,int node)=>routes.Network((grid,node),n=>edges.GetValueOrDefault(n)??[]);
Edge((1,1),(1,2));Edge((1,2),(1,3));Edge((1,3),(1,4));
Edge((1,4),(2,1));Edge((2,1),(2,2));Edge((2,2),(1,5));
Edge((1,3),(1,6));Edge((1,6),(1,1));
Check(Route(1,1)==Route(1,4),"multi-hop route through junctions");
Check(Route(1,1)==Route(1,5),"route out and back across an owned grid");
Check(Route(1,3)==Route(1,6),"parallel branches with cycles");
Check(Route(1,2)!=Route(3,2),"unlinked systems with equal local node numbers");
edges[(1,2)].Remove((1,3));edges[(1,3)].Remove((1,2));routes.Reset();
Check(Route(1,1)==Route(1,5),"an alternate path remains after cutting one branch");
edges[(1,6)].Remove((1,3));edges[(1,3)].Remove((1,6));routes.Reset();
Check(Route(1,1)!=Route(1,5),"removed last route on rescan");
PathBlock[] stops=[new(1,"Cargo A",false),new(2,"Pipe",true),new(3,"Bend",true),
    new(4,"Refinery",false),new(4,"Refinery",false),new(5,"Junction",true),new(6,"Cargo B",false),
    new(7,"Alternative",false),new(8,"Other",false)];
int[][] links=[[1],[0,2],[1,3],[2,4],[3,5],[4,6],[5],[],[]];
ConveyorPath PathTo(long id)=>ConveyorPath.Find(0,id,i=>stops[i],i=>links[i]);
var way=PathTo(6);
Check(way.Text=="Cargo A  →  2 conveyors  →  Refinery  →  1 conveyor  →  Cargo B","compressed run with purpose block");
Check(way.Blocks.SequenceEqual(new long[]{1,2,3,4,5,6}),"one block with two internal ports counted once");
Check(PathTo(2).Text=="Cargo A  →  Pipe","tube endpoint stays visible");
Check(PathTo(8).Blocks.Length==0,"no invented route");
links[0]=[1,7];links[7]=[0,6];links[6]=[5,7];
Check(PathTo(6).Text=="Cargo A  →  Alternative  →  Cargo B","shorter branch wins over earlier branch");
var scope=new MechanicalScope<int,int>();
scope.Start(1);
scope.Joint(10,20,2,false,true,true);
scope.Joint(20,10,1,false,true,true);
scope.Joint(21,30,3,false,true,false);
scope.Joint(11,40,4,true,true,true);
scope.Joint(12,22,2,true,true,true);
scope.Joint(13,50,5,false,false,true);
Check(scope.Count==3 && scope.Contains(3),"include nested unplumbed subgrid");
Check(!scope.Contains(4) && !scope.Contains(5),"exclude docked or unowned grid");
Check(scope.Allows(10,20) && scope.Allows(20,10),"mechanical bridge in both directions");
Check(!scope.Allows(21,30),"no virtual bridge for unplumbed joint");
Check(!scope.Allows(12,22) && !scope.Allows(22,12),"no connector shortcut even inside one ship");
Check(scope.Next(out int first) && first==1 && scope.Next(out _) && scope.Next(out _) && !scope.Next(out _),"avoid duplicate grids");
scope.Start(2);
Check(!scope.Allows(10,20) && !scope.Contains(1),"detachment removes next scan");
// Cabins use inclusive grid bounds. Edge and corner contact alone cannot leak.
static AirCell Point(int x,int y,int z)=>new(x,y,z);
var center=Point(0,0,0);
var hole=Point(-2,0,0);
Seal Wall(AirCell p)=>Math.Max(Math.Abs(p.X),Math.Max(Math.Abs(p.Y),Math.Abs(p.Z)))==2?Seal.Solid:Seal.Empty;
AirSearch Room(Func<AirCell,Seal> lookup,AirCell? seed=null,int cap=10000,int bound=2){
    var scan=new AirSearch(seed??center,new(-bound,-bound,-bound),new(bound,bound,bound),lookup,cap);
    for(int i=0;i<=cap&&scan.Status==AirStatus.Running;i++)scan.Advance(1);
    return scan;
}
var cabin=Room(Wall);
Check(cabin.Smooth(default) is {Points.Length:0,Gap:-1},"sealed cabin has no guide");
Check(cabin.Status==AirStatus.Enclosed&&cabin.VolumeCells==27&&cabin.Route.Length==0,"sealed room volume");
Check(Room(p=>p==new AirCell(2,2,2)?Seal.Empty:Wall(p)).Status==AirStatus.Enclosed,"diagonal only");
Check(Room(Wall,hole).Status==AirStatus.Blocked,"start in hull");
var doorwayStart=Room(p=>p==hole?Seal.OpenDoor:Wall(p),hole);
Check(doorwayStart.Status==AirStatus.Escape && doorwayStart.GapKind==Seal.OpenDoor &&
    doorwayStart.Smooth(default).GapMetres==0,"scan from an open doorway");
Check(Room(Wall,new(0,-3,0)).Status==AirStatus.Outside,"start outside");
Check(Room(Wall,cap:5).Status==AirStatus.Limit,"never claim sealed when capped");
foreach(var direction in AirSearch.Directions){
    var opening=direction+direction;
    foreach(var kind in new[]{Seal.Empty,Seal.Incomplete,Seal.Porous,Seal.OpenDoor,Seal.Unverified}){
        var result=Room(p=>p==opening?kind:Wall(p));
        Check(result.Status==AirStatus.Escape&&result.GapKind==kind,"door or gap classification");
        Check(result.Route.SequenceEqual(new[]{center,direction,opening,opening+direction}),"shortest face route");
        Check(result.Route[result.GapIndex]==opening&&result.Waypoints().Contains(opening),"mark breach rather than exterior");
        var guide=result.Smooth(default);
        var axis=new Vec(direction.X,direction.Y,direction.Z);
        Check(guide.Points[guide.Gap]==axis*.5 && guide.Points[^1]==axis*1.5,"guide exits past the hull in all six directions");
    }
}
var uncertain=Room(p=>p==hole?Seal.Unverified:p==new AirCell(-1,0,0)?Seal.OpenDoor:Wall(p));
Check(uncertain.GapKind==Seal.OpenDoor&&uncertain.Unverified,"uncertain seal after open door");
var yard=Room(p=>p==hole?Seal.Empty:Wall(p),bound:8);
Check(yard.Status==AirStatus.Escape&&yard.Route[yard.GapIndex]==hole,"hull gap inside long grid bounds");
var maze=Room(p=>p==Point(2,-1,1)?Seal.Empty:Wall(p));
Check(maze.Route.Length==6&&maze.Waypoints().Length>=4,"turns preserved");
var pilotOffset=new Vec(.122,-.12,.119);
var rounded=maze.Smooth(pilotOffset);
Check(rounded.At(0)==pilotOffset && rounded.At(rounded.Length)==rounded.Points[^1],"flow direction from pilot to exterior");
double travelled=0;
Check(rounded.Points[0]==pilotOffset && rounded.Points.Length>maze.Route.Length+10,"start at pilot with rounded turns");
for(int i=1;i<rounded.Points.Length;i++){
    var a=rounded.Points[i-1];var b=rounded.Points[i];
    double leg=(b+a*(-1)).Length;
    Check((rounded.At(travelled+leg*.5)+(a+b)*(-.5)).Length<1e-7,"flow follows segment arc length");
    travelled+=leg;
    Check((a+b*(-1)).Length>1e-5,"no degenerate ribbon");
    for(int j=0;j<=16;j++){
        var p=a*(1-j/16d)+b*(j/16d);
        var cell=Point((int)Math.Round(p.X*4),(int)Math.Round(p.Y*4),(int)Math.Round(p.Z*4));
        Check(cell.X>2||maze.Route.Contains(cell),"curve stays in scanned air cells");
    }
}
var stairs=new AirSearch(center,new(-1,-1,-1),new(180,181,1),
    p=>p.Z==0 && p.Y>=0 && (p.X==p.Y||p.X==p.Y+1)?Seal.Empty:Seal.Solid);
stairs.Advance(5000);
var full=stairs.Smooth(default);
Check(full.Points.Length>2000 && full.Points[0]==default && full.Points[^1].X>45,"long route includes both ends and every bend");
var nearest=Room(p=>p==hole||p==Point(2,1,1)?Seal.Empty:Wall(p));
Check(nearest.Route.Length==4&&nearest.Route[2]==hole,"shorter breach wins");
var largeRoom=new AirSearch(center,new(-30,-30,-30),new(30,30,30),p=>Seal.Empty);
largeRoom.Advance(64);
Check(largeRoom.Status==AirStatus.Running&&largeRoom.Visited==64,"resumable scan budget");
while(largeRoom.Status==AirStatus.Running)largeRoom.Advance(128);
Check(largeRoom.Status==AirStatus.Escape&&largeRoom.Route.Length==32,"resumed scan reaches exterior");
var craft=new Ship{Mass=10000,Column=new(2000,10000,0,1,"Test"),LinearLimit=100,
    Battery=new(){Count=1,Demand=10,Accessible=11000,OutLimit=150},
    Gas=new(){Count=1,Demand=0,Accessible=1500,OutLimit=25}};
var fwd=craft.Drives[0];
fwd.Classes["Atmospheric"]=Curve(d=>160000*d);
fwd.Classes["Hydrogen"]=Curve(d=>130000);
fwd.Costs["Atmospheric"]=new(){Electric=100};
fwd.Costs["Hydrogen"]=new(){Fuel=10};
craft.Drives[2].Classes["Ion"]=Curve(d=>210000*(1-d));
craft.Drives[2].Costs["Ion"]=new(){Electric=60};
Direction[] Plan(Scenario opt)=>Planner.Evaluate(craft,opt,craft.Mass);
var fullPlan=Plan(new(Target:5000));
Check(fullPlan.Length==6&&fullPlan[0].Reached&&!fullPlan[4].Reached,"compare directions independently");
Near(fullPlan[0].StartN,258000,"default current altitude");
Near(fullPlan[0].TargetN,210000,"target atmosphere");
Near(fullPlan[0].Burn,100,"first bank to run out");
Near(fullPlan[0].GasTime,150,"gas reserve under full thrust");
var gasOnly=Plan(new(Off:["Atmospheric","Ion"]))[0];
Near(gasOnly.StartN,130000,"hydrogen only");
Near(gasOnly.Burn,150,"unselected electric drive draws nothing");
Check(gasOnly.PowerTime==null&&gasOnly.Reached,"hydrogen climb");
var electricOnly=Plan(new(Off:["Hydrogen"]))[0];
Check(!electricOnly.Reached&&electricOnly.Fuel==0,"atmospheric stall");
Check(Plan(new(Start:9000,Target:10000))[2].Reached,"start near space");
Check(!Plan(new(GravityG:3))[0].Reached,"gravity input");
Check(Plan(new(GravityG:0,Start:10000,Target:11000))[2].Reached,"zero gravity");
Check(Plan(new(Off:Planner.Types(craft))).All(r=>r.StartN==0&&!r.Reached),"empty engine set");
Check(Readout.FlightTables(craft,new(),new(Off:["Hydrogen"])).All(t=>!t.Columns.Contains("Tank")&&t.Data.All(row=>row.Length==t.Columns.Length)),"hide unused columns");
craft.Gas.Accessible=5;
Check(Plan(new(Off:["Atmospheric"]))[0].Verdict=="Short on fuel","insufficient reserves");
bool invalid=false;
try{Plan(new(Start:900,Target:400));}catch(ArgumentException){invalid=true;}
Check(invalid,"invalid altitude rejected");
AirCell? Seat(Func<AirCell,Seal> sample)=>AirSearch.BesideSeat(new(1,0,0),new(-1,-1,-1),new(1,1,1),new(-4,-4,-4),new(2,4,4),sample);
Check(Seat(_=>Seal.Empty)==new AirCell(1,2,0),"skip exterior edge and choose nearest cabin cell");
Check(Seat(p=>p==new AirCell(-2,0,0)?Seal.Empty:Seal.Solid)==new AirCell(-2,0,0),"only available seat exit");
Check(Seat(_=>Seal.Solid)==null,"never cross a wall from a seat");
var breach=yard.Smooth(default);
Check(breach.GapMetres>0 && breach.GapMetres<breach.Length && breach.At(breach.GapMetres)==breach.Points[breach.Gap],"marker at breach on curved route");
foreach(int w in new[]{10,14})
foreach(int l in w==10?new[]{20,30}:new[]{26,40})
foreach(int h in new[]{2,w==10?12:14}){
    var bay=new BaySection(w,h,l);
    Check(bay.Known,"supported bay dimensions");
    int mid=w/2;
    int zMid=l/2;
    AirSearch Pit(float fraction,bool cap=true,bool deck=true){
        Seal SampleBay(AirCell c){
            var (x,y,z)=c;
            if(y==-1)return deck?Seal.Solid:Seal.Empty;
            if(h>2 && cap && (z==0 || z==l-1))return Seal.Solid;
            return bay.Sample(x,y,z,fraction);
        }
        var scan=new AirSearch(new(mid,h==2?0:5,zMid),new(0,-1,0),new(w-1,h-1,l-1),SampleBay);
        while(scan.Status==AirStatus.Running)scan.Advance(64);
        return scan;
    }
    Check(Pit(0).Status==AirStatus.Enclosed,"shut leaves with builder's walls");
    Check(Pit(0,deck:false).Status==AirStatus.Escape,"unsealed back");
    if(h>2){
        var ends=Pit(0,cap:false);
        Check(ends.Status==AirStatus.Escape && ends.GapKind==Seal.Empty,"end windows remain open");
        int window=0;
        for(int x=0;x<w;x++)for(int y=0;y<h;y++)if(bay.Sample(x,y,0,0)==Seal.Empty)window++;
        Check(window==(w-4)*10,"1.5 or 2.5 m wide by 2.5 m high ends");
    }
    foreach(float f in new[]{.001f,.33f,.5f,1f}){
        var open=Pit(f);
        Check(open.Status==AirStatus.Escape && open.GapKind==Seal.OpenDoor &&
            open.Route[open.GapIndex].Y==h-1,"escape through actual leaf plane");
        Check(bay.Sample(0,h-1,zMid,f)==Seal.Solid && bay.Sample(mid,h-1,1,f)==Seal.Solid,"rails and headers");
    }
    Check(Pit(float.NaN).Unverified,"unavailable stroke is not a confirmed seal");
    Check(bay.Sample(1,h-1,zMid,.2f)==Seal.Solid,"held leaves still protect the sides");
}
Check(!new BaySection(11,14,26).Known,"unexpected dimensions");
Console.WriteLine($"{passed} flight, conveyor and airtightness checks passed");
