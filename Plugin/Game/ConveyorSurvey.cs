using System.Diagnostics;
using System.Runtime.CompilerServices;
using Keen.VRage.Core.Game.Systems;
using HaxBuildHelper.Core;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.MechanicalBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Conveyors;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Conveyors;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using Keen.VRage.Multiplayer.Replications.InProcess;

namespace HaxBuildHelper.Game;

// Discover the mechanical construct before tracing any conveyor paths.
internal sealed partial class ConveyorSurvey
{
    static readonly Guid GearForge=new("e79b60fd-a435-40e1-88b7-36379c9385f5");
    readonly Dictionary<long,string> forgeReports=new();

    // Record only changes. Recheck the live port definitions and SE2's own
    // path lookup without changing routing, initiating transfers or logging names.
    void InspectForge(ConveyorComponent part,NetworkRow entry,long anchor)
    {
        if(!part.IsRegistered || !part.IsFunctional || !Selection.Valid(server,part.Block))return;
        var system=part.ConveyorSystem;
        var graph=system.ConveyorGraph;
        var pose=part.Data.Get<RelativeTransform>();
        var details=new List<string>();
        foreach(var inv in part.Entity.Components.OfType<InventoryComponent>()){
            if(!graph.IsInventoryRegistered(inv)){details.Add("unregistered inventory");continue;}
            var node=graph.GetNode(graph.GetNodeByInventory(inv));
            details.Add($"inventory node {node.NodeId} enabled={node.IsEnabled} neighbors={Adjacent(new(system,node.NodeId)).Count()}");
        }
        foreach(var port in part.Model.Definition.Dummies){
            if(!system.Configuration.PipeableDummies.Contains(port.Type))continue;
            var at=pose*port.Transform.Transform;
            var facing=at.Orientation.GetForward();
            var neighbor=part.Block.Grid.GetBlock(Vector3I.Round(at.Position*4f+facing*.5f));
            var target=neighbor?.TryGet<CubeBlockComponent>()?.Definition.Guid.ToString()??"empty";
            bool path=ConveyorElementTranslator.GetConveyorPath(part.Entity,part.Block.Grid,at.Position,
                facing,port.Scale,out _,out _,out _,out _,out bool enabled);
            details.Add($"{port.Name} {port.Scale.X}x{port.Scale.Y} facing={target} path={path} enabled={path && enabled}");
        }
        string report=$"Gear Forge [{entry.Cell}] anchor={anchor} {entry.Status} {entry.Fault} "+string.Join(" | ",details);
        if(forgeReports.TryGetValue(entry.Id,out var previous) && previous==report)return;
        forgeReports[entry.Id]=report;
        SE2Core.Log.Write(report);
    }
    sealed record Identity(long Id);
    static long serial;
    readonly ConditionalWeakTable<CubeBlockComponent,Identity> identities=new();
    readonly record struct Address(ConveyorSystemComponent System,int Index);
    readonly ConveyorRoutes<Address> routes=new();
    readonly MechanicalScope<CubeGridComponent,DEntity> scope=new();
    readonly Dictionary<DEntity,ConveyorComponent> ends=new();
    readonly List<ConveyorComponent> candidates=new();
    bool discovered;
    int row;
    Session server=null!;
    readonly List<ConveyorBlock> blocks=new();
    readonly Dictionary<long,Entity> peers=new();
    CubeBlockComponent?[]? snapshot;
    int cursor;
    readonly ConveyorCheck check=new();
    internal bool Active=>check.Active || destination!=0;
    internal bool Scanning=>snapshot!=null;
    internal Checklist? Result {get;private set;}

    internal void Apply(Channel link,Request command)
    {
        if(command.Order==Order.Lights)check.Illuminate(command.Lights);
        if(command.Order==Order.Anchor){
            if(command.Block!=0 && Result?.Rows.Any(r=>r.Id==command.Block && r.Options.Contains(command.Port))!=true)return;
            check.Select(command.Block,command.Port);
            destination=0;
        }
        if(command.Order==Order.Path && (command.Block==0 ||
            Result?.Rows.Any(r=>r.Id==command.Block && r.Status==Connection.Connected)==true))
            destination=command.Block;
        if(command.Order==Order.Lights)destination=0;
        if(command.Order==Order.Allow)check.Allow(command.Block,command.Allow);
        if(!check.Active || command.Order==Order.Anchor)link.Marks=null;
        snapshot=null;
    }

    IEnumerable<Address> Adjacent(Address address)
    {
        var graph=address.System.ConveyorGraph;
        var node=graph.GetNode(address.Index);
        foreach(var (index,edge) in node.Edges)
            if(edge.IsEnabledMultiplicity>0 && graph.GetNode(index).IsEnabled)
                yield return new(address.System,index);
        if(node.LinkDecoration is not int id)yield break;
        var link=graph.GetLink(id);
        var peer=link.OtherSystem;
        if(!server.Scene.IsEntityAlive(peer.Entity.DEntity) ||
            peer.Entity.TryGet<CubeGridComponent>() is not {} other || !scope.Contains(other))yield break;
        var far=peer.ConveyorGraph.GetNode(link.OtherNodeId);
        if(far.IsEnabled && scope.Allows(node.Owner,far.Owner))
            yield return new(peer,link.OtherNodeId);
    }

    void Discover(CubeBlockComponent block)
    {
        var entity=block.Entity;
        if(entity.TryGet<ConveyorComponent>() is {} part){
            ends[entity.DEntity]=part;
            candidates.Add(part);
        }
        // Inspect even unplumbed joints. A disconnected subgrid is important feedback.
        foreach(var joint in entity.Components.OfType<MechanicalBlockComponent>()){
            if(joint is ConnectorComponent || !joint.IsConnected || joint.ConnectedEntity is not {} peer ||
                !server.Scene.IsEntityAlive(peer.DEntity) || peer.TryGet<CubeBlockComponent>() is not {} head ||
                !Selection.Valid(server,head) || head.Grid==block.Grid)continue;
            var reverse=peer.Components.OfType<MechanicalBlockComponent>()
                .FirstOrDefault(m=>m.IsConnected && m.ConnectedEntity==entity);
            if(reverse==null)continue;
            scope.Joint(entity.DEntity,peer.DEntity,head.Grid,reverse is ConnectorComponent,
                Selection.Authorized(server,head.Grid),
                entity.TryGet<MechanicalConveyorComponent>()?.IsConnected==true &&
                peer.TryGet<MechanicalConveyorComponent>()?.IsConnected==true);
        }
    }

    int Group(ConveyorSystemComponent system,ConveyorNode node)=>
        node.IsEnabled?routes.Network(new(system,node.NodeId),Adjacent):0;

    // Inventory-only access dummies cannot mate with a conveyor. Only consider
    // external ports that SE2's own path finder can actually traverse.
    static bool HasPorts(ConveyorSystemComponent system,ConveyorComponent part)
    {
        var map=part.ConveyorSubgraph;
        foreach(var d in part.Model.Definition.Dummies)
            if(system.Configuration.PipeableDummies.Contains(d.Type) &&
                (map==null || !string.IsNullOrEmpty(d.Name) && map.ExternalEdges.ContainsKey(d.Name)))return true;
        return false;
    }

    Port[] Read(ConveyorSystemComponent system,ConveyorComponent part,out string fault)
    {
        fault="Inactive";
        if(!part.IsRegistered || !part.IsFunctional)return [];
        var graph=system.ConveyorGraph;
        if(!part.IsConveyorLine){
            var ports=new List<Port>();
            // Production blocks can register their input and output separately.
            // Only consider nodes SE2 explicitly assigns to this block.
            foreach(var inv in part.Entity.Components.OfType<InventoryComponent>()){
                if(!graph.IsInventoryRegistered(inv))continue;
                var node=graph.GetNode(graph.GetNodeByInventory(inv));
                if(node.Owner==part.Entity.DEntity && !ports.Any(p=>p.Local==node.SubgraphId) &&
                    Group(system,node) is >0 and var group)ports.Add(new(node.SubgraphId,group));
            }
            foreach(var dummy in part.Model.Definition.Dummies){
                if(!system.Configuration.PipeableDummies.Contains(dummy.Type) ||
                    !ConveyorElementTranslator.TryGetSubgraphNodeIdFromDummy(dummy,part.Entity,out int local) ||
                    !graph.TryGetNodeIndex(part.Entity.DEntity,local,out int index) ||
                    ports.Any(p=>p.Local==local))continue;
                var node=graph.GetNode(index);
                if(Group(system,node) is >0 and var group)ports.Add(new(node.SubgraphId,group));
            }
            if(ports.Count>0)fault="";
            if(ports.Count==1 && graph.TryGetNodeIndex(part.Entity.DEntity,ports[0].Local,out int only) &&
                !Adjacent(new(system,only)).Any()){
                // Geometry can explain a missing edge, but never creates a route.
                Neighbors(new(part,ports[0].Local),out fault);
            }
            return ports.ToArray();
        }

        // A branch with a free end still belongs to its attached network.
        fault="Open run";
        // Check both paths separately. Another intact parallel pipe can keep the
        // shared graph edge enabled even when this particular run is damaged.
        var pose=part.Data.Get<RelativeTransform>();
        int a=-1,b=-1;
        foreach(var dummy in part.Model.Definition.Dummies){
            if(!system.Configuration.PipeableDummies.Contains(dummy.Type))continue;
            var at=pose*dummy.Transform.Transform;
            if(!ConveyorElementTranslator.GetConveyorPath(part.Entity,part.Block.Grid,at.Position,
                at.Orientation.GetForward(),dummy.Scale,out _,out int edgeId,out var fracture,
                out var end,out bool enabled))continue;
            if(!enabled || fracture is {IsValid:true} support &&
                !end.Get<ConveyorComponent>().IsSupportingFractureAlive(support)){
                fault="Inactive";continue;
            }
            int local=ConveyorElementTranslator.GetSubgraphNodeIdFromOutsideEdgeId(end,edgeId);
            if(!graph.TryGetNodeIndex(end.DEntity,local,out var nodeId) || !graph.GetNode(nodeId).IsEnabled)continue;
            if(a<0)a=nodeId;
            else{b=nodeId;break;}
        }
        if(a<0)return [];
        if(b<0)return [new(0,Group(system,graph.GetNode(a)))];
        fault="Inactive";
        var start=graph.GetNode(a);
        if(!start.Edges.TryGetValue(b,out var edge) || edge.IsEnabledMultiplicity<=0)return [];
        int shared=Group(system,start);
        if(shared==0 || shared!=Group(system,graph.GetNode(b)))return [];
        fault="";
        return [new(0,shared)];
    }

    internal void Step(Channel link,CubeGridComponent grid,CubeBlockComponent terminal)
    {
        var watch=Stopwatch.StartNew();
        if(snapshot==null){
            snapshot=[];scope.Start(grid);discovered=false;row=0;
            candidates.Clear();ends.Clear();
            server=link.Server;
            routes.Reset();blocks.Clear();peers.Clear();cursor=0;
            parts.Clear();labels.Clear();
        }
        while(!discovered){
            if(cursor==snapshot.Length){
                if(!scope.Next(out var member)){discovered=true;break;}
                if(!server.Scene.IsEntityAlive(member.Entity.DEntity) || member.GridClosing ||
                    !Selection.Authorized(server,member))continue;
                var all=member.CubeBlockStorage.GetAllCubeBlocks();
                if(all.Length>32768)throw new InvalidOperationException("Grid exceeds 32768 blocks");
                snapshot=all.ToArray();cursor=0;
                continue;
            }
            var piece=snapshot[cursor++];
            if(piece!=null && Selection.Valid(server,piece) && scope.Contains(piece.Grid))Discover(piece);
            if(watch.ElapsedMilliseconds>=3)return;
        }
        var pairs=Active?link.Server.SessionComponents.Components.OfType<IInProcessReplicationPairingProvider>().FirstOrDefault():null;
        while(row<candidates.Count){
            var part=candidates[row++];
            var block=part.Block;
            if(Selection.Valid(server,block) && scope.Contains(block.Grid) &&
                block.Grid.Entity.TryGet<ConveyorSystemComponent>() is {} system && HasPorts(system,part)){
                long id=Id(block);
                parts[id]=part;
                string name=Display(block);
                var p=block.AABB.Min;
                var ports=Read(system,part,out var fault);
                blocks.Add(new(id,name,$"{p.X}, {p.Y}, {p.Z}",ports,fault,block==terminal));
                if(pairs!=null && destination==0){
                    try{if(pairs.GetPairedObject(block.Entity) is {} client)peers[id]=client;}
                    catch(NoMatchingLocalPairingException){ /* Recheck after replication. */ }
                }
            }
            if(watch.ElapsedMilliseconds>=3)return;
        }
        snapshot=null;
        var next=check.Evaluate(blocks);
        var marks=new Dictionary<Entity,NetworkLights>();
        if(destination!=0 && next.Anchor is {} selected && parts.TryGetValue(selected.Id,out var origin) &&
            next.Rows.Any(r=>r.Id==destination && r.Status==Connection.Connected)){
            var path=ConveyorPath.Find(new Stop(origin,next.Port),destination,Describe,Neighbors);
            next=next with {Path=path};
            if(pairs!=null)foreach(long id in path.Blocks){
                try{if(pairs.GetPairedObject(parts[id].Entity) is {} client)marks[client]=NetworkLights.Green;}
                catch(NoMatchingLocalPairingException){ }
            }
        }else{
            destination=0;
        }
        if(!next.Matches(Result)){
            Result=next;
            forgeReports.Keys.Where(k=>!parts.ContainsKey(k)).ToList().ForEach(k=>forgeReports.Remove(k));
            foreach(var entry in next.Rows)
                if(parts.TryGetValue(entry.Id,out var part) && part.Block.Definition.Guid==GearForge)
                    InspectForge(part,entry,next.Anchor?.Id??0);
        }
        if(check.Active && destination==0)
            foreach(var row in next.Rows)
                if((row.Color & next.Lights)!=0 && peers.TryGetValue(row.Id,out var entity))
                    marks[entity]=row.Color;
        link.Marks=marks.Count==0?null:marks;
    }
}
