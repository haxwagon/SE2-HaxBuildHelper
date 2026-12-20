using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using HaxBuildHelper.Core;
using Keen.Game2.Simulation;
using Keen.Game2.Simulation.Utils;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.GameSystems.GameTimes;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Core.Game.Utils;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using SE2Core;

namespace HaxBuildHelper.Game;

// The server owns the selection. Only immutable text crosses to the client.
internal sealed class Manager
{
    static readonly ConditionalWeakTable<Channel,Manager> Instances=new();
    CubeGridComponent? grid;
    CubeBlockComponent? anchor;
    Settings settings=new();
    bool publishing,design;
    long next;
    string key="Summary";
    static Settings ReadSettings()
    {
        string file=Path.Combine(Path.GetDirectoryName(typeof(Manager).Assembly.Location)!,"HaxBuildHelper.json");
        if(!File.Exists(file))return new();
        var options=new JsonSerializerOptions{UnmappedMemberHandling=JsonUnmappedMemberHandling.Disallow};
        return (JsonSerializer.Deserialize<Settings>(File.ReadAllText(file),options)
            ?? throw new InvalidDataException("Check HaxBuildHelper.json")).Validate();
    }
    internal static void Tick(Channel link)
    {
        var cmd=Interlocked.Exchange(ref link.Pending,null);
        if(cmd==null && !Instances.TryGetValue(link,out _))return;
        var state=Instances.GetValue(link,_=>new Manager());
        long now=Environment.TickCount64;
        if(cmd==null && (now<state.next || (!state.publishing && now-Interlocked.Read(ref link.LastDisplay)>1000)))return;
        try
        {
            if(link.Server.TryGet<ILoadingPhase>()?.SyncLoading==true ||
                link.Server.Get<IGameTime>().DeltaTime!=UpdateTime.TIME_PER_FRAME){
                if(cmd!=null)Interlocked.CompareExchange(ref link.Pending,cmd,null);
                return;
            }
            state.Update(link,cmd,now);
        }
        catch(Exception e)
        {
            Instances.Remove(link);
            Log.Write("Stopped: "+e);
            link.Result=null;
            link.Error=e.Message;
        }
    }
    void Update(Channel link,Request? cmd,long now)
    {
        next=now+1000;
        if(cmd?.Order==Order.Select && cmd.Target is {} target)
        {
            anchor=Selection.Find(link.Server,target);
            if(anchor.Grid!=grid){publishing=false;design=false;key="Summary";}
            grid=anchor.Grid;
            settings=ReadSettings();
        }
        if(anchor==null || grid==null || !Selection.Valid(link.Server,anchor) || grid!=anchor.Grid ||
            !Selection.Authorized(link.Server,grid))
            throw new InvalidOperationException("Open a terminal on a ship you own in single-player.");
        if(cmd?.Order==Order.Gravity)design=!design;
        if(cmd?.Order==Order.Publish)publishing=!publishing;
        if(cmd?.Page!=null)key=cmd.Page;
        List<CubeBlockComponent>? candidates=publishing?new():null;
        var ship=Probe.Sample(link.Server,anchor,candidates);
        var pages=Readout.Build(ship,design?settings with {Gravity=Flight.G}:settings);
        var page=pages.FirstOrDefault(p=>p.Key==key)??pages[0];
        key=page.Key;
        if(link.Closed||link.Server.IsUnloading||link.Server!=Sessions.Server||Volatile.Read(ref link.Pending)!=null)return;
        int panels=candidates!=null?Panel.Publish(link.Server,grid,candidates,pages,page):0;
        link.Result=new(ship.Name,pages.ToArray(),key,design,publishing,panels);
    }
}
