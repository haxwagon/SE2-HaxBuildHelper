using HaxBuildHelper.Core;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Conveyors;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Conveyors;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;

namespace HaxBuildHelper.Game;

internal sealed partial class ConveyorSurvey
{
    // Stock pipes, bends, junctions and adapters. Identify by definition, so a
    // renamed junction still counts and a cargo box named "Conveyor" stays named.
    static readonly HashSet<Guid> Tubes=[
        new("20d694c1-b8fb-4d24-9c13-5ad4f962fb11"), // ConveyorAdaptorEnd150
        new("a69874b6-c850-457d-adbd-00e23424ec0d"), // ConveyorAdaptorStraight250
        new("d3367de8-430f-41d6-bbb2-49f1a82bf0a2"), // ConveyorCurve200
        new("17f3719b-b104-450a-9877-172ea3ac7275"), // ConveyorCurve50
        new("642197a5-7068-470a-8b00-7164dbeb335d"), // ConveyorCrossJunction250
        new("d2aa022a-b85b-4044-93bd-841e9b74a3c6"), // ConveyorCrossJunction50
        new("a6d6f88e-be9f-4309-8190-f3fbc8728546"), // ConveyorNodeJunction250
        new("1c7e6ec1-051b-4670-989a-9ce43f60362e"), // ConveyorNodeJunction50
        new("b9bd552f-578a-4e93-accf-f9779491415f"), // ConveyorTJunction250
        new("665c0879-6d45-400a-8774-1ab559579bb2"), // ConveyorTJunction50
        new("b1c1bf68-da3a-44ba-bde3-32812d24b44f"), // ConveyorShort150
        new("f1dcdf5c-bdf0-4c1d-b795-04da6d32164d"), // ConveyorSlice150
        new("666748b1-c2d6-4dce-88da-a055204f7080"), // ConveyorSlice50
        new("c059e5be-9408-4772-b1bc-3d33b2259ba1"), // ConveyorStraight250
        new("159e8bbf-242c-411d-8b98-07ba49da7788"), // ConveyorStraight50
    ];
    readonly record struct Stop(ConveyorComponent Part,int Port);
    long destination;
    readonly Dictionary<long,ConveyorComponent> parts=new();
    readonly Dictionary<ConveyorComponent,PathBlock> labels=new();
    long Id(CubeBlockComponent block)=>identities.GetValue(block,_=>new(Interlocked.Increment(ref serial))).Id;
    static string Name(CubeBlockComponent block)=>block is FunctionalBlockComponent f?f.DisplayName.EvaluateText():
        block.Definition.LocalizableBlockTypeDisplayName.EvaluateText();
    string Display(CubeBlockComponent block)=>scope.Count>1?
        block.Grid.DisplayName.EvaluateText()+" / "+Name(block):Name(block);

    PathBlock Describe(Stop stop)
    {
        if(labels.TryGetValue(stop.Part,out var known))return known;
        var block=stop.Part.Block;
        var p=block.AABB.Min;
        var id=Id(block);
        parts[id]=stop.Part;
        return labels[stop.Part]=new(id,$"{Display(block)} [{p.X}, {p.Y}, {p.Z}]",
            stop.Part.IsConveyorLine || Tubes.Contains(block.Definition.Guid));
    }

    static bool Enabled(ConveyorComponent part,int local)
    {
        if(!part.IsRegistered || !part.IsFunctional)return false;
        if(part.IsConveyorLine)return true;
        var graph=part.ConveyorSystem.ConveyorGraph;
        return graph.TryGetNodeIndex(part.Entity.DEntity,local,out int node) && graph.GetNode(node).IsEnabled;
    }

    // Match the game's facing cell, port center, cross section and live fracture.
    // Unlike GetConveyorPath this returns the very next piece, including bends.
    List<Stop> Neighbors(Stop stop)=>Neighbors(stop,out _);

    List<Stop> Neighbors(Stop stop,out string mismatch)
    {
        mismatch="";
        var part=stop.Part;
        var adj=new List<Stop>();
        if(!Enabled(part,stop.Port))return adj;
        var system=part.ConveyorSystem;
        var graph=system.ConveyorGraph;
        if(!part.IsConveyorLine && graph.TryGetNodeIndex(part.Entity.DEntity,stop.Port,out int index)){
            foreach(var address in Adjacent(new(system,index))){
                var other=address.System.ConveyorGraph.GetNode(address.Index);
                if(address.System==system){
                    if(other.Owner==part.Entity.DEntity)adj.Add(new(part,other.SubgraphId));
                }else if(ends.TryGetValue(other.Owner,out var peer))adj.Add(new(peer,other.SubgraphId));
            }
        }
        var allowed=system.Configuration.PipeableDummies;
        var pose=part.Data.Get<RelativeTransform>();
        foreach(var port in part.Model.Definition.Dummies){
            if(!allowed.Contains(port.Type) || !part.IsConveyorLine &&
                (!ConveyorElementTranslator.TryGetSubgraphNodeIdFromDummy(port,part.Entity,out var from) || from!=stop.Port))continue;
            if(port.SupportingFracture is {IsValid:true} f && !part.IsSupportingFractureAlive(f))continue;
            var at=pose*port.Transform.Transform;
            var cell=Vector3I.Round(at.Position*4f+at.Orientation.GetForward()*.5f);
            var entity=part.Block.Grid.GetBlock(cell);
            if(entity==null || entity==part.Entity || entity.TryGet<ConveyorComponent>() is not {} next)continue;
            var nextPose=next.Data.Get<RelativeTransform>();
            foreach(var hit in next.Model.Definition.Dummies){
                if(!allowed.Contains(hit.Type) ||
                    Vector3.DistanceSquared((nextPose*hit.Transform.Transform).Position,at.Position)>1f/256f)continue;
                if(hit.SupportingFracture is {IsValid:true} g && !next.IsSupportingFractureAlive(g))continue;
                if(!PortFit.Matches(port.Scale.X,port.Scale.Y,hit.Scale.X,hit.Scale.Y)){
                    mismatch=part.Block.Definition.Guid==GearForge
                        ?PortFit.IsolatedPort(port.Name??"",port.Scale.X,port.Scale.Y,hit.Scale.X,hit.Scale.Y)
                        :PortFit.Mismatch(port.Scale.X,port.Scale.Y,hit.Scale.X,hit.Scale.Y);
                    continue;
                }
                int to=0;
                if(!next.IsConveyorLine && !ConveyorElementTranslator.TryGetSubgraphNodeIdFromDummy(hit,entity,out to))continue;
                if(Enabled(next,to))adj.Add(new(next,to));
            }
        }
        return adj;
    }
}
