using System.Diagnostics;
using System.Runtime.CompilerServices;
using HaxBuildHelper.Core;
using Keen.Game2.Simulation;
using Keen.Game2.Simulation.GameSystems.Identities;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.Game2.Simulation.Utils;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Doors;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.Shared;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Core.Game.Utils;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using SE2Core;

namespace HaxBuildHelper.Game;

internal sealed record AirReport(string Title,string Detail="",AirStatus? Status=null,
    bool Showing=false);
internal sealed class AirTrace(AirCell start,AirCurve curve,WorldTransform pose)
{
    internal readonly AirCell Start=start;
    internal readonly AirCurve Curve=curve;
    internal readonly long Began=Environment.TickCount64;
    internal long Until=>Began+90000;
    internal int Submitted;
    readonly object gate=new();
    WorldTransform transform=pose;
    internal WorldTransform Pose { get{lock(gate)return transform;} set{lock(gate)transform=value;} }
}

// Access grid storage only on the owning simulation thread. Keep all published results immutable.
internal sealed class AirSurvey
{
    internal AirReport Result {get;private set;}=new("Ready to check the cabin");
    internal bool Busy=>snapshot!=null;
    CubeBlockComponent?[]? snapshot;
    CubeGridComponent? grid;
    AirSearch? search;
    AirCell start;
    Vec offset;
    CubeBlockComponent? seat;
    Vector3I low,high;
    int cursor,count;
    long started;
    readonly List<CubeBlockComponent> boundary=new();
    int validated;
    readonly record struct Material(Seal Kind,float Stroke=float.NaN);
    readonly Dictionary<CubeBlockComponent,Material> observed=new();
    readonly Dictionary<CubeBlockComponent,Material> routeDoors=new();
    long checkDoors;
    internal static Vector3I GridPoint(AirCell c)=>new(c.X,c.Y,c.Z);
    static AirCell Cell(Vector3I v)=>new(v.X,v.Y,v.Z);

    // Moving leaves may cover cells absent from the placement mask. Index
    // only doors, once per scan, in four-metre bins including negative grid coordinates.
    readonly Dictionary<AirCell,List<CubeBlockComponent>> portals=new();
    static AirCell Bin(AirCell c)=>new(c.X>>4,c.Y>>4,c.Z>>4);
    static bool Bay(CubeBlockComponent b)=>b.Definition.UIData.Name.TextId.ToString()
        .StartsWith("HaxBayDoors_",StringComparison.Ordinal);
    void IndexPortal(CubeBlockComponent b)
    {
        if(b.BuildProgress<1 || b.Entity.TryGet<DoorComponent>()==null && !Bay(b))return;
        var a=Bin(Cell(b.AABB.Min));var z=Bin(Cell(b.AABB.Max));
        if(z.X-a.X>12||z.Y-a.Y>12||z.Z-a.Z>12)return;
        for(int x=a.X;x<=z.X;x++)for(int y=a.Y;y<=z.Y;y++)for(int k=a.Z;k<=z.Z;k++){
            var bin=new AirCell(x,y,k);
            if(!portals.TryGetValue(bin,out var list))portals[bin]=list=new();
            list.Add(b);
        }
    }
    static Material Classify(CubeBlockComponent block)
    {
        if(block.IsDestroyed)return new(Seal.Empty);
        if(block.BuildProgress<1)return new(Seal.Incomplete);
        if(block.Entity.TryGet<DoorComponent>() is {} door)
            return new(door.DoorState==DoorState.Closed && door.DoorOpeningData.OpenRatio==0?Seal.Solid:Seal.OpenDoor);
        if(Bay(block)){
            const string key="SE2.HaxBayDoors.Server.OpenFraction.v1";
            float stroke=AppContext.GetData(key) is ConditionalWeakTable<Entity,StrongBox<float>> values &&
                values.TryGetValue(block.Entity,out var n)?Volatile.Read(ref n.Value):float.NaN;
            return new(Seal.Unverified,stroke);
        }
        var id=block.Definition.UIData.Name.TextId.ToString();
        if(id.StartsWith("HaxDocking_",StringComparison.Ordinal)||
           id.StartsWith("HaxCollars_RotorFly",StringComparison.Ordinal)||
           id.StartsWith("HaxCollars_RotorLarge",StringComparison.Ordinal))return new(Seal.Unverified);
        return new(block.EffectivePermeability>0?Seal.Porous:Seal.Solid);
    }
    static Seal BayCell(CubeBlockComponent b,AirCell p,float stroke)
    {
        var lo=b.AABB.Min;var hi=b.AABB.Max;
        (int Index,int Count) Axis(Base6Directions.Direction local){
            var dir=Base6Directions.GetIntVector(b.BlockOrientation.TransformDirection(local));
            if(dir.X!=0)return (dir.X>0?p.X-lo.X:hi.X-p.X,hi.X-lo.X+1);
            if(dir.Y!=0)return (dir.Y>0?p.Y-lo.Y:hi.Y-p.Y,hi.Y-lo.Y+1);
            return (dir.Z>0?p.Z-lo.Z:hi.Z-p.Z,hi.Z-lo.Z+1);
        }
        var (x,w)=Axis(Base6Directions.Direction.Right);
        var (y,h)=Axis(Base6Directions.Direction.Up);
        var (z,l)=Axis(Base6Directions.Direction.Backward);
        return new BaySection(w,h,l).Sample(x,y,z,stroke);
    }
    CubeBlockComponent? Owner(AirCell cell)
    {
        // Explicit construction in an opening takes priority over a virtual leaf.
        var block=grid!.CubeBlockStorage.TryGetCubeBlock(GridPoint(cell));
        if(block!=null)return block;
        if(portals.TryGetValue(Bin(cell),out var list))foreach(var b in list){
            var lo=b.AABB.Min;var hi=b.AABB.Max;
            if(cell.X>=lo.X&&cell.Y>=lo.Y&&cell.Z>=lo.Z&&cell.X<=hi.X&&cell.Y<=hi.Y&&cell.Z<=hi.Z)
                return b;
        }
        return null;
    }
    Seal Sample(AirCell cell)
    {
        var block=Owner(cell);
        if(block==null)return Seal.Empty;
        if(!observed.TryGetValue(block,out var state)){
            observed[block]=state=Classify(block);
            boundary.Add(block);
        }
        if(state.Kind==Seal.Unverified && Bay(block))return BayCell(block,cell,state.Stroke);
        return state.Kind;
    }
    void Stop(AirReport report)
    {
        Result=report;
        snapshot=null;grid=null;seat=null;search=null;observed.Clear();portals.Clear();boundary.Clear();validated=0;
    }
    internal void Clear(Channel link)
    {
        link.Trace=null;routeDoors.Clear();
        Stop(new("Ready to check the cabin"));
    }
    internal void Begin(Channel link,CubeBlockComponent anchor)
    {
        Clear(link);
        var ship=anchor.Grid;
        offset=default;
        {
            var ids=link.Server.SessionComponents.Components.OfType<IdentitiesSessionComponent>().Single();
            var pilots=new List<Entity>();
            link.Server.TryFillAliveCharacters(pilots);
            var pilot=pilots.FirstOrDefault(p=>p.AsInterface<IOwnerProvider>()?.Owner==ids.LocalIdentity);
            if(pilot==null){
                Stop(new("No local engineer found","Stand inside the cabin and scan again."));return;
            }
            seat=pilot.TryGet<SeatableComponent>()?.CurrentSeat?.Entity.TryGet<CubeBlockComponent>();
            var pose=pilot.Data.GetWorldTransform();
            var point=WorldTransform.Transform(new Vector3D(0,.65,0),pose);
            var shipPose=ship.Data.GetWorldTransform();
            start=Cell(CubeGridCoords.WorldToGrid(point,shipPose));
            var delta=point-CubeGridCoords.GridToWorld(GridPoint(start),shipPose);
            double Along(Vector3D axis)=>Vector3D.Dot(delta,WorldTransform.TransformDirection(axis,shipPose));
            offset=new(Along(new(1,0,0)),Along(new(0,1,0)),Along(new(0,0,1)));
        }
        var all=ship.CubeBlockStorage.GetAllCubeBlocks();
        if(all.Length>65536){Stop(new("Grid too large for this preview"));return;}
        started=Environment.TickCount64;
        count=ship.CubeBlockStorage.CubeBlockCount;
        grid=ship;snapshot=all.ToArray();cursor=0;
        low=anchor.AABB.Min;high=anchor.AABB.Max;
        Result=new("Checking the hull…","Following the first path to the exterior.",AirStatus.Running);
    }
    internal void Step(Channel link,CubeBlockComponent anchor)
    {
        try{
            if(snapshot==null||grid==null)return;
            if(grid!=anchor.Grid||grid.CubeBlockStorage.CubeBlockCount!=count){
                Stop(new("Grid changed during scan","Run the check again."));return;
            }
            if(Environment.TickCount64-started>12000){
                Stop(new("Scan timed out","No seal verdict. Try a smaller compartment.",AirStatus.Limit));return;
            }
            var clock=Stopwatch.StartNew();
            while(cursor<snapshot.Length){
                var block=snapshot[cursor++];
                if(block!=null&&!block.IsDestroyed){
                    IndexPortal(block);
                    var box=block.AABB;
                    low=Vector3I.Min(low,box.Min);high=Vector3I.Max(high,box.Max);
                }
                if((cursor&63)==0&&clock.ElapsedMilliseconds>=2)return;
            }
            if(search==null && seat!=null && grid.CubeBlockStorage.TryGetCubeBlock(GridPoint(start))==seat){
                var box=seat.AABB;
                if(AirSearch.BesideSeat(start,Cell(box.Min),Cell(box.Max),Cell(low),Cell(high),Sample) is {} free){
                    var lead=start-free;
                    offset+=new Vec(.25*lead.X,.25*lead.Y,.25*lead.Z);
                    start=free;
                }
            }
            search??=new(start,Cell(low),Cell(high),Sample);
            while(search.Status==AirStatus.Running){
                search.Advance(64);
                if(clock.ElapsedMilliseconds>=2)return;
            }
            // Recheck the visited boundary in slices before publishing. A door may
            // have opened or a hull block may have been ground away during the walk.
            while(validated<boundary.Count){
                var block=boundary[validated++];
                if(!Selection.Valid(link.Server,block)||block.Grid!=grid||Classify(block)!=observed[block]){
                    Stop(new("Hull or door changed during scan","Let the doors stop, then run the check again."));
                    return;
                }
                if((validated&31)==0&&clock.ElapsedMilliseconds>=2)return;
            }
            if(search.Status==AirStatus.Escape){FinishRoute(link,search);return;}
            Stop(search.Status switch{
                AirStatus.Blocked=>new("No clear starting point","Stand in open cabin space and scan again.",search.Status),
                AirStatus.Outside=>new("Outside the ship","Move into the compartment and scan again.",search.Status),
                AirStatus.Enclosed=>new("No route out found",$"Estimated empty volume   {search.VolumeCells/64d:N2} m³",search.Status),
                _=>new("Search limit reached","No seal verdict. Close interior doors to isolate a smaller room.",AirStatus.Limit)
            });
        }catch(Exception ex){
            link.Trace=null;
            Stop(new("Scan unavailable","Refresh the ship and retry."));
            Log.Write("Airtightness preview stopped · "+ex.Message);
        }
    }
    internal void Follow(Channel link,CubeGridComponent? ship,AirTrace trace,long now)
    {
        if(now>=trace.Until || ship==null || !Selection.Alive(link.Server,ship) || ship.GridClosing){
            link.Trace=null;
            routeDoors.Clear();
            Result=Result with {Showing=false};
            return;
        }
        // A scan is a snapshot. Do not keep drawing a path through a door
        // which has since shut, or a newly placed block on the same grid.
        if(now>=checkDoors){
            checkDoors=now+250;
            if(ship.CubeBlockStorage.CubeBlockCount!=count ||
               routeDoors.Any(pair=>!Selection.Valid(link.Server,pair.Key) || pair.Key.Grid!=ship || Classify(pair.Key)!=pair.Value)){
                link.Trace=null;routeDoors.Clear();
                Result=new("Hull or door changed","Scan again to update the route.");
                return;
            }
        }
        trace.Pose=ship.Data.GetWorldTransform();
        if(now-trace.Began>3000 && Interlocked.CompareExchange(ref trace.Submitted,-1,0)==0)
            Log.Write("Leak guide awaiting UI3D draw after 3 seconds.");
    }
    void FinishRoute(Channel link,AirSearch scan)
    {
        string reason=scan.GapKind switch{
            Seal.OpenDoor=>"Open or moving door",
            Seal.Incomplete=>"Unfinished block",
            Seal.Unverified=>"Seal state unknown · check manually",
            Seal.Porous=>"Permeable block",
            _=>"Possible hull gap"
        };
        var gap=scan.Route[scan.GapIndex];
        var at=Owner(gap);
        string Name(CubeBlockComponent b)=>b.Definition.LocalizableBlockTypeDisplayName.EvaluateText();
        if(at!=null && scan.GapKind!=Seal.Empty)reason+=" · "+Name(at);
        else{
            foreach(var d in AirSearch.Directions){
                if(Owner(gap+d) is not {} neighbour || Sample(gap+d)!=Seal.Solid)continue;
                reason+=" beside "+Name(neighbour);break;
            }
        }
        Log.Write($"First exit · {reason} · {gap} · {scan.GapKind} · {scan.Route.Length} cells");
        foreach(var cell in scan.Route){
            if(Owner(cell) is not {} block || !observed.TryGetValue(block,out var state) ||
               routeDoors.ContainsKey(block))continue;
            if(state.Kind==Seal.OpenDoor || Bay(block)){
                routeDoors.Add(block,state);
                Log.Write($"Route door · {block.Definition.Guid} · {block.AABB.Min} to {block.AABB.Max} · {state.Kind} · stroke {state.Stroke}");
            }
        }
        var curve=scan.Smooth(offset);
        link.Trace=new(start,curve,grid!.Data.GetWorldTransform());
        Log.Write($"Leak guide created · {curve.Points.Length} points · {curve.Length:F2} m");
        Stop(new(scan.Unverified?"Possible leak through an unverified seal":"First route to exterior found",
            $"{reason}   ·   {curve.GapMetres:N2} m along the path",scan.Status,true));
    }
}
