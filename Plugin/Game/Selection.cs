using System.Diagnostics;
using Keen.Game2.Simulation;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.Game2.Simulation.GameSystems.Identities;
using Keen.VRage.Multiplayer;
using Keen.Game2.Simulation.GameSystems.Permissions;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Pilotable;
using Keen.Game2.Simulation.WorldObjects.Shared;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Conveyors;
using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.Game2.Simulation.Utils;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Core.Game.Utils;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Multiplayer.SecureIds;
using HaxBuildHelper.Core;
using SE2Core;

namespace HaxBuildHelper.Game;

internal static class Selection
{
    internal static bool Alive(Session session,Component? component) => component?.Entity is { } entity &&
        ReferenceEquals(entity.Scene,session.Scene) && session.Scene.IsEntityAlive(entity.DEntity);
    internal static bool Valid(Session session,CubeBlockComponent? block) => block!=null &&
        Alive(session,block) && !block.IsDestroyed && Alive(session,block.Grid) && !block.Grid.GridClosing;
    internal static CubeBlockComponent Find(Session server,Target point)
    {
        CubeBlockComponent? candidate=null;
        if(!point.Seated && point.ServerBlock is {} matched && matched.Scene==server.Scene && server.Scene.IsEntityAlive(matched.DEntity) &&
            matched.TryGet<CubeBlockComponent>() is {} exact && Valid(server,exact) &&
            exact.Definition.Guid==point.Definition)return exact;
        if(point.Seated)
        {
            var ids=server.SessionComponents.Components.OfType<IdentitiesSessionComponent>().Single();
            var pilots=new List<Entity>();
            server.TryFillAliveCharacters(pilots);
            foreach(var pilot in pilots)
            {
                if(pilot.AsInterface<IOwnerProvider>()?.Owner!=ids.LocalIdentity)continue;
                var seat=pilot.TryGet<SeatableComponent>()?.CurrentSeat;
                var block=seat?.Entity.TryGet<CubeBlockComponent>();
                if(block==null || !Valid(server,block) || block.Definition.Guid!=point.Definition ||
                    !block.Entity.Components.OfType<SeatComponent>().Any(s=>s.HasPilot && s.Pilot==pilot))continue;
                if(candidate!=null)throw new InvalidOperationException("Multiple occupied seats found. Reselect Ship Info.");
                candidate=block;
            }
            return candidate??throw new InvalidOperationException("Seat changed. Reopen Ship Info from your cockpit.");
        }
        int hits=0,visited=0;
        foreach(var entity in server.GetEntitiesOfType<CubeGridComponent>())
        {
            if(++visited>128)throw new InvalidOperationException("Too many grids to identify the ship.");
            var grid=entity.TryGet<CubeGridComponent>();
            if(grid==null || grid.GridClosing)continue;
            MatrixD transform=grid.Data.GetWorldTransform();
            var p=(Vector3)Vector3D.Transform(point.Position,MatrixD.Invert(transform));
            // Probe the block centre along all three local axes, then verify
            // definition and centre independently. Reject ambiguous overlaps.
            foreach(var axis in new[]{Vector3.UnitX,Vector3.UnitY,Vector3.UnitZ})
            {
                if(!grid.TryGetClosestIntersectedBlock(p-axis*.12f,p+axis*.12f,out _,out var block).HasValue ||
                    block==null || block.IsDestroyed || block.Definition.Guid!=point.Definition ||
                    (block.Data.GetWorldTransform().Position-point.Position).Length()>.05)continue;
                candidate=block;hits++;break;
            }
        }
        return hits==1 ? candidate! : throw new InvalidOperationException("Could not identify that ship. Open a terminal on a stationary grid and refresh.");
    }
    internal static bool Authorized(Session server,CubeGridComponent grid)
    {
        if(!server.SessionComponents.Components.OfType<SinglePlayerSecureEntityIdsSessionComponent>().Any())
            return false;
        var ids=server.SessionComponents.Components.OfType<IdentitiesSessionComponent>().SingleOrDefault();
        var local=server.TryGet<IInProcessClientProvider>();
        if(ids==null || local==null || ids.TryGetClientFromIdentity(ids.LocalIdentity)!=local.LocalClientId ||
            ids.GetClientIds().Any(id=>id!=local.LocalClientId))return false;
        var actor=ids.LocalIdentity;
        var permissions=server.SessionComponents.Components.OfType<PermissionsSessionComponent>().FirstOrDefault();
        return actor.IsValid() && permissions?.IsOwner(grid.Entity,actor)==true;
    }

}

