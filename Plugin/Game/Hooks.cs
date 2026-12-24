using Keen.VRage.Core.Game.Systems;
using System.Reflection;
using Keen.Game2.Client.UI.TerminalScreen;
using Keen.Game2.Client.GameSystems.PlayerControl;
using Keen.Game2.Simulation.WorldObjects.Shared;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Utils;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.DCS.Scenes;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Multiplayer.Replications.InProcess;
using HaxBuildHelper.Core;
using SE2Core;

namespace HaxBuildHelper.Game;

internal enum Order { Select, Publish, Gravity, Stop, Page, Anchor, Lights, Allow, Path, ScanAir, ClearAir }
internal sealed record Target(Guid Definition,Vector3D Position,bool Seated,Entity? ServerBlock);
internal sealed record Request(Order Order,Target? Target=null,string? Page=null,
    long Block=0,int Port=0,NetworkLights Lights=NetworkLights.Off,bool Allow=false);
internal sealed record Report(string Ship,Page[] Pages,string Key,bool Design,bool Publishing,int Panels,
    bool Inspecting,Checklist? Network,AirReport? Air=null,Ship? Snapshot=null,Settings? Options=null);
internal sealed class Channel(Session client,Session server)
{
    internal readonly Session Client=client,Server=server;
    internal Request? Pending;
    internal volatile Scenario Plan=new();
    internal TerminalScreenViewModel? Lookup;
    internal volatile Report? Result;
    internal volatile Dictionary<Entity,NetworkLights>? Marks;
    internal readonly ConveyorLights Lights=new();
    internal volatile AirTrace? Trace;
    internal volatile string? Error;
    internal volatile bool Closed;
    internal long LastDisplay;
}

[FeatureDeclarations]
internal static class Hooks
{
    static Feature panel=null!, telemetry=null!;
    static FieldInfo? header,visible,content;
    internal static volatile Channel? Link;

    public static void Declare()
    {
        panel=Feature.Define("Ship Info terminal",f=>{
            var tab=typeof(TerminalSubScreen);
            header=f.NeedField(tab,"<LocalizedHeader>k__BackingField");
            visible=f.NeedField(tab,"<IsVisible>k__BackingField");
            content=f.NeedField(tab,"_contentFactory");
            f.Postfix(typeof(TerminalScreenViewModel),".ctor",typeof(Hooks),nameof(AddShipInfo),allOverloads:true);
        });
        telemetry=Feature.Define("HaxBuildHelper telemetry",f=>
            f.Postfix(typeof(Scene),"Tick",typeof(Hooks),nameof(Simulation),args:[typeof(bool)]),panel);
    }

    static void AddShipInfo(TerminalScreenViewModel __instance)
    {
        try { AddShipInfoCore(__instance); }
        catch (Exception failure) { SE2Core.Feature.HookFailed(typeof(Hooks), nameof(AddShipInfo), failure); }
    }

    static void AddShipInfoCore(TerminalScreenViewModel __instance)
    {
        var vm=__instance;
        var info=vm.SubScreens.FirstOrDefault(t=>t.Id.Value=="Grid/Info");
        if(info==null || info.IsVisible || info.ContentStarted)return;
        Func<TerminalSubScreen,object?> make=_=>new ShipInfo(vm);
        content!.SetValue(info,make);
        header!.SetValue(info,"Ship Info");
        visible!.SetValue(info,true);
    }

    static Target? Identify(TerminalScreenViewModel vm,Session client)
    {
        var block=vm.Interacted?.TryGet<CubeBlockComponent>();
        var player=client.SessionComponents.Components.OfType<ClientPlayersSessionComponent>().FirstOrDefault()?.LocalPlayerController;
        var seat=player?.GetBottomControllable()?.Entity.Components.OfType<SeatableComponent>()
            .FirstOrDefault()?.CurrentSeat?.Entity.TryGet<CubeBlockComponent>();
        bool seated=seat!=null && Selection.Valid(client,seat) &&
            (block?.Grid??vm.Interacted?.TryGet<CubeGridComponent>()??seat.Grid)==seat.Grid;
        if(seated)block=seat;
        if(block==null && vm.Interacted?.TryGet<CubeGridComponent>() is {} grid)
            foreach(var item in grid.CubeBlockStorage.GetAllCubeBlocks())
                if(item!=null && !item.IsDestroyed){block=item;break;}
        if(block==null || block.IsDestroyed)return null;
        Entity? paired=null;
        try{
            var provider=client.SessionComponents.Components.OfType<IInProcessReplicationPairingProvider>().FirstOrDefault();
            paired=provider?.GetPairedObject(block.Entity);
        }catch(Exception e){Log.Write("Ship pairing unavailable · "+e.Message);}
        return new(block.Definition.Guid,block.Data.GetWorldTransform().Position,seated,paired);
    }

    public static void Tick()
    {
        var link=Link;
        var client=Sessions.Client;
        var server=Sessions.Server;
        bool active=client!=null && server!=null && panel?.On==true && telemetry?.On==true;
        if(link!=null && (!active || link.Client!=client || link.Server!=server))
        {
            link.Closed=true;link.Trace=null;
            Link=null;
        }
        if(active && Link==null)Link=new Channel(client!,server!);
    }

    static void Simulation(Scene __instance)
    {
        try { SimulationCore(__instance); }
        catch (Exception failure) { SE2Core.Feature.HookFailed(typeof(Hooks), nameof(Simulation), failure); }
    }

    static void SimulationCore(Scene __instance)
    {
        var link=Link;
        if(link!=null && !link.Closed && link.Client.Scene==__instance &&
            __instance.IsCurrentThreadDCS() && !link.Client.IsUnloading)
            link.Lights.Tick(link);
        if(link!=null && !link.Closed && link.Client.Scene==__instance &&
            __instance.IsCurrentThreadDCS() && !link.Client.IsUnloading &&
            Interlocked.Exchange(ref link.Lookup,null) is {} vm)
        {
            link.Marks=null;
            try{
                if(Identify(vm,link.Client) is {} target)
                    Interlocked.Exchange(ref link.Pending,new Request(Order.Select,target));
                else link.Error="Open the terminal from a ship block or cockpit.";
            }catch(Exception e){link.Error="Unable to read this block.";Log.Write(e.ToString());}
        }
        if(link!=null && !link.Closed && link.Server.Scene==__instance &&
            __instance.IsCurrentThreadDCS() && !link.Server.IsUnloading)
            Manager.Tick(link);
    }
}
