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
using Keen.VRage.Library.Utils;
using SE2Core;

namespace HaxBuildHelper.Game;

// The server owns selection and surveys. The terminal only reads completed reports.
internal sealed class Manager
{
    static readonly ConditionalWeakTable<Channel,Manager> Instances=new();
    CubeGridComponent? grid;
    CubeBlockComponent? anchor;
    Settings settings=new();
    bool publishing,design;
    bool inspecting,airPage;
    readonly AirSurvey air=new();
    ConveyorSurvey survey=new();
    long next;
    string key="Summary";
    static Settings ReadSettings()
    {
        string file=Path.Combine(Log.Folder,"HaxBuildHelper.json");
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
        try
        {
            if(link.Trace is {} trace)state.air.Follow(link,state.grid,trace,now);
            if(cmd==null && !state.air.Busy && !state.survey.Scanning && (now<state.next ||
                (!state.publishing && !state.survey.Active && now-Interlocked.Read(ref link.LastDisplay)>1000)))return;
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
            link.Marks=null;link.Trace=null;
            Log.Write("Stopped: "+e);
            link.Result=null;
            link.Error=e.Message;
        }
    }
    void Update(Channel link,Request? cmd,long now)
    {
        bool continuing=(survey.Scanning||air.Busy) && cmd==null && now<next;
        if(cmd?.Order==Order.Select && cmd.Target is {} target)
        {
            anchor=Selection.Find(link.Server,target);
            if(anchor.Grid!=grid){
                air.Clear(link);
                publishing=false;design=false;key="Summary";
                inspecting=airPage=false;survey=new();link.Marks=null;
            }
            grid=anchor.Grid;
            settings=ReadSettings();
        }
        if(anchor==null || grid==null || !Selection.Valid(link.Server,anchor) || grid!=anchor.Grid ||
            !Selection.Authorized(link.Server,grid))
            throw new InvalidOperationException("Open a terminal on a ship you own in single-player.");
        if(cmd?.Order==Order.Gravity)design=!design;
        if(cmd?.Order==Order.Publish)publishing=!publishing;
        if(cmd?.Page!=null){
            inspecting=cmd.Page=="Conveyors";
            airPage=cmd.Page=="Airtightness";
            if(!inspecting&&!airPage)key=cmd.Page;
        }
        if(cmd?.Order is Order.Anchor or Order.Allow or Order.Lights or Order.Path)survey.Apply(link,cmd);
        bool displayed=now-Interlocked.Read(ref link.LastDisplay)<=1000;
        if(survey.Scanning || !continuing && (survey.Active || inspecting && displayed)){
            survey.Step(link,grid,anchor);
            if(!survey.Scanning && link.Result is {} prior)
                link.Result=prior with {Network=survey.Result};
        }
        if(airPage || air.Busy){
            if(cmd?.Order==Order.ScanAir || (cmd?.Page=="Airtightness" && !air.Busy && link.Trace==null))
                air.Begin(link,anchor);
            if(cmd?.Order==Order.ClearAir)air.Clear(link);
            air.Step(link,anchor);
            if(airPage && link.Result is {} report && report.Air!=air.Result)
                link.Result=report with {Air=air.Result,Inspecting=false};
        }
        if(continuing)return;
        next=now+1000;
        // While building with highlights, skip unrelated flight probes and LCD work.
        Report Summary(string note)=>new(grid.DisplayName.EvaluateText(),
            [new Page("Summary","Ship Info",[],[],[note])],"Summary",design,publishing,0,inspecting,survey.Result,airPage?air.Result:null);
        if(!publishing && (airPage || inspecting || !displayed && cmd?.Order!=Order.Select)){
            link.Result=link.Result is {} last ? last with {Inspecting=inspecting,Network=survey.Result,Air=airPage?air.Result:null}
                : Summary("Select Summary to read flight data.");
            return;
        }
        List<CubeBlockComponent>? candidates=publishing?new():null;
        Ship ship;
        try{ship=Probe.Sample(link.Server,anchor,candidates);}
        catch(TimeoutException){
            // Preserve the anchor and any LCD text. Retry on the next scheduled scan.
            link.Result=Summary("Flight scan timed out. Retrying shortly. Conveyors is still available.");
            return;
        }
        var pages=Readout.Build(ship,design?settings with {Gravity=Flight.G}:settings);
        var page=pages.FirstOrDefault(p=>p.Key==key)??pages[0];
        key=page.Key;
        if(link.Closed||link.Server.IsUnloading||link.Server!=Sessions.Server||Volatile.Read(ref link.Pending)!=null)return;
        var display=page;
        if(candidates!=null&&Planner.Types(ship).Length>0){
            try{
                var planner=Readout.FlightTables(ship,settings,link.Plan);
                pages.AddRange(planner);
                if(page.Key=="Thrust")display=planner[0];
            }catch(ArgumentException){ /* The live starting altitude has passed the target. */ }
        }
        int panels=candidates!=null?Panel.Publish(link.Server,grid,candidates,pages,display):0;
        link.Result=new(ship.Name,pages.ToArray(),key,design,publishing,panels,inspecting,survey.Result,airPage?air.Result:null,ship,settings);
    }
}
