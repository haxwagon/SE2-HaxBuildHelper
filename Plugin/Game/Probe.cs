using Keen.Game2.Simulation;
using Keen.VRage.Voxels.Components;
using Keen.Game2.Simulation.GameSystems.Movement;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Lcd;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Movement;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.ResourceDistribution.Resources;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.Physicss;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.ResourceDistribution.Resources;
using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.Game2.Simulation.WorldObjects.Movement;
using Keen.Game2.Simulation.WorldObjects.Shared.Movement;
using Keen.Game2.Simulation.Utils;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.GameSystems.Gravity;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Core.Game.Utils;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Physics.Data;
using Keen.Game2.Simulation.GameSystems.RangedAffectGenerators.Atmosphere;
using Keen.Game2.Simulation.GameSystems.RangedAffectGenerators.Gravity;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.Movement;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Utils;
using HaxBuildHelper.Core;
using D=Keen.VRage.Library.Mathematics.Base6Directions.Direction;

namespace HaxBuildHelper.Game;

internal static class Probe
{
    static readonly Guid Electricity=new("bcded093-f5c0-4997-af3a-a6fbd853ad66");
    static readonly Guid Hydrogen=new("a0e12811-7f81-4735-aef4-b74ef0c2d395");
    static readonly D[] GridAxes=[D.Forward,D.Backward,D.Left,D.Right,D.Up,D.Down];

    internal static Ship Sample(Session session,CubeBlockComponent anchor,List<CubeBlockComponent>? panels)
    {
        var grid=anchor.Grid;
        var blocks=grid.CubeBlockStorage.GetAllCubeBlocks();
        if(blocks.Length>32768)throw new InvalidOperationException("Grid exceeds 32768 blocks");
        var s=new Ship {Name=grid.DisplayName.EvaluateText()};
        s.Installed=Enumerable.Range(0,6).Select(_=>new Drive()).ToArray();
        bool cockpit=anchor.Entity.Components.OfType<Keen.Game2.Simulation.WorldObjects.CubeBlocks.Pilotable.SeatComponent>().Any();
        if(cockpit)s.Frame="seat";
        D[] dirs=cockpit?GridAxes.Select(d=>anchor.BlockOrientation.TransformDirection(d)).ToArray():GridAxes;
        static double Axis(Vec v,D dir)=>dir switch {
            D.Left=>-v.X,D.Right=>v.X,D.Up=>v.Y,D.Down=>-v.Y,D.Forward=>-v.Z,_=>v.Z};
        Vec Rotate(Vec v)=>new(Axis(v,dirs[3]),Axis(v,dirs[4]),Axis(v,dirs[1]));
        Vec Diagonal(Vec v){
            var a=Rotate(v);
            return new(Math.Abs(a.X),Math.Abs(a.Y),Math.Abs(a.Z));
        }
        if(grid.Data.TryGet<GravityEffectData>(out var gravity))
        {
            var g=gravity.GravitySum;
            s.Gravity=g.Length();
            MatrixD world=grid.Data.GetWorldTransform();
            var local=Vector3D.TransformNormal((Vector3D)g,MatrixD.Invert(world));
            s.WeightDirection=Rotate(new(local.X,local.Y,local.Z));
        }
        bool simulated=grid.Data.TryGet<RigidBodyMassProperties>(out var mp) && mp.InvMass>0;
        if(simulated)
        {
            s.Gravity??=0;
            s.Mass=mp.Mass;
            if(mp.InvInertiaTensor.X>0 && mp.InvInertiaTensor.Y>0 && mp.InvInertiaTensor.Z>0)
            {
                var m=mp.CalculateMomentOfInertia();
                s.Inertia=Diagonal(new(m.M11,m.M22,m.M33));
            }
        }
        else
        {
            s.EstimatedMass=true;
            var computer=grid.Entity.Components.OfType<GridMassComputerComponent>().FirstOrDefault();
            if(computer!=null)s.Mass=(double)computer.ComputedMass;
        }
        var limits=session.TryGet<IVelocityLimitProvider>();
        if(limits!=null){s.AngularLimit=limits.AngularVelocityLimit;s.LinearLimit=limits.LinearVelocityLimit;}
        if(grid.Data.TryGet<MovementData>(out var motion) && motion.Definition.Value is {} movement)
        {
            var gyro=movement.AngularGyroRotation;
            s.DecelLimit=gyro.MaximumAngularDeceleration;
            s.Damping=gyro.TorqueDampenerPowerMultiplier;
        }
        if(grid.Data.TryGet<MaxTorqueData>(out var torque))s.Torque=torque.MaxTorque;
        bool live=grid.Data.TryGet<MaxThrustData>(out var max);
        if(live)for(int i=0;i<6;i++)s.Drives[i].Force=Math.Max(0,max.Regular.GetDirectionValue(dirs[i]));
        s.RatedOnly=!live;
        s.AirDensity=grid.Data.TryGet<AirData>(out var air)?air.Density:0;
        var classes=Singleton<DefinitionManager>.Instance.GetConfiguration<ThrustClassesConfiguration>().ThrustClasses;
        var curves=new Dictionary<string,double[]>();
        var distributor=grid.Entity.Components.OfType<ResourceDistributorComponent>().FirstOrDefault();
        double structure=0,items=0,resources=0;
        int seen=0;
        double xmin=0,ymin=0,zmin=0,xmax=0,ymax=0,zmax=0;
        var timer=System.Diagnostics.Stopwatch.StartNew();
        foreach(var b in blocks)
        {
            if(b==null || b.IsDestroyed)continue;
            if((seen & 63)==63 && timer.ElapsedMilliseconds>=8)
                throw new TimeoutException("Ship scan exceeded the flight data budget.");
            if(panels!=null && b.Entity.Components.OfType<LcdMultiPanelComponent>().Any())panels.Add(b);
            if(b.BuildProgress<1)s.Incomplete++;
            var a=b.AABB;
            if(seen++==0){xmin=a.Min.X;ymin=a.Min.Y;zmin=a.Min.Z;xmax=a.Max.X;ymax=a.Max.Y;zmax=a.Max.Z;}
            xmin=Math.Min(xmin,a.Min.X);xmax=Math.Max(xmax,a.Max.X);
            ymin=Math.Min(ymin,a.Min.Y);ymax=Math.Max(ymax,a.Max.Y);
            zmin=Math.Min(zmin,a.Min.Z);zmax=Math.Max(zmax,a.Max.Z);
            structure+=(double)b.Definition.Mass;
            if(b.Data.TryGet<GyroscopeData>(out var gyroData))
            {
                s.Gyros++;
                if(gyroData.MaxTorque>0)s.GyroUnit=Math.Max(s.GyroUnit,gyroData.MaxTorque);
            }
            foreach(var inv in b.Entity.Components.OfType<InventoryComponent>())
            {
                var mass=inv.Mass;
                items+=(double)mass.Current;
                if(inv.Definition.ExcludeFromCapacityStats || mass.Max<=0)continue;
                var pos=b.Data.GetRelativeTransform().Position-mp.CenterOfMass;
                s.Bays.Add(new((double)mass.Current,Math.Max((double)mass.Current,(double)mass.Max),Rotate(new(pos.X,pos.Y,pos.Z))));
            }
            foreach(var container in b.Entity.Components.OfType<ResourceContainerComponent>())
            {
                var type=container.ResourceType;
                var bank=type.Guid==Electricity?s.Battery:type.Guid==Hydrogen?s.Gas:null;
                resources+=container.DynamicMass;
                if(bank==null)continue;
                bank.KgPerUnit=(double)type.MassPerUnit;
                bool active=container.ResourceEntity.TryGet<ResourceNode>(out var node) && !b.Data.Has<DisabledTag>();
                double liveRate=active?(double)node.MaxResourcesOut:0;
                double ratedRate=container.ResourceEntity.TryGet<ResourceContainerComponent.ResourceContainerData>(out var meta)
                    ?(double)meta.Definition.Value.MaxDischargeRate:liveRate;
                bank.Record((double)container.CurrentChargeValue,(double)container.MaxChargeValue,
                    (double)container.CurrentChargeFlowRate,liveRate,ratedRate,active,
                    container.Mode!=ContainerMode.Charge,container.Mode!=ContainerMode.Discharge);
                if(bank.Demand==null && distributor?.TryGetResourceStats(type.Name) is {} stats)
                {
                    bank.Demand=(double)stats.ConsumedResources;
                    bank.Available=(double)stats.AvailableResources;
                }
            }
            foreach(var thruster in b.Entity.Components.OfType<ThrusterComponent>())
            {
                var def=thruster.Definition;
                int index=Array.IndexOf(dirs,b.BlockOrientation.TransformDirection(def.ThrustDirection));
                if(index<0)continue;
                var drive=s.Drives[index];
                var power=b as PowerableBlockComponent ?? b.Entity.Components.OfType<PowerableBlockComponent>().FirstOrDefault();
                var resource=power?.Definition.ConsumedResource;
                drive.HydrogenInstalled|=resource?.Type.Guid==Hydrogen;
                bool enabled=drive.Register(def.ThrustPower,!b.Data.Has<DisabledTag>(),b.Data.Has<ThrusterOverrideData>());
                if(b.BuildProgress<1)continue;
                var kind=def.ThrustClass.ToString();
                if(!curves.TryGetValue(kind,out var curve)){
                    var data=classes[def.ThrustClass];
                    curves[kind]=curve=new double[101];
                    for(int j=0;j<=100;j++)curve[j]=GridMovementCollectorComponent.GetThrustEfficiency(in data,j/100f,0);
                }
                var bank=resource?.Type.Guid==Electricity?s.Battery:resource?.Type.Guid==Hydrogen?s.Gas:null;
                if(bank!=null)bank.ActiveDrive+=(double)thruster.RecomputeConsumedResource();
                void Add(Drive dest,double thrust){
                    if(!dest.Classes.TryGetValue(kind,out var output))dest.Classes[kind]=output=new double[101];
                    for(int j=0;j<=100;j++)output[j]+=thrust*curve[j];
                    if(!dest.Costs.TryGetValue(kind,out var cost))dest.Costs[kind]=cost=new();
                    if(bank==null||def.ResourcesRequiredToThrust is not {} burn){dest.UnknownCost=cost.Unknown=true;return;}
                    if(bank==s.Gas){dest.Fuel+=(double)burn;cost.Fuel+=(double)burn;}
                    else{dest.Electric+=(double)burn;cost.Electric+=(double)burn;}
                }
                Add(s.Installed[index],def.ThrustPower);
                if(enabled&&b.Data.TryGet<ThrustData>(out var td)&&td.MaxThrustPower>0)Add(drive,td.MaxThrustPower);
            }
        }
        if(s.Mass<=0){s.Mass=structure+items+resources;s.EstimatedMass=true;}
        s.Size=Diagonal(new((xmax-xmin+1)*.25,(ymax-ymin+1)*.25,(zmax-zmin+1)*.25));
        if(s.RatedOnly)foreach(var d in s.Drives)d.Force=d.Rated;
        if(s.Inertia==null && s.Mass>0)
        {
            s.EstimatedInertia=true;
            s.Inertia=new(s.Mass*s.Size.R2(0)/12,s.Mass*s.Size.R2(1)/12,s.Mass*s.Size.R2(2)/12);
        }
        if(curves.Count>0){
            var position=grid.Data.GetWorldTransform().Position;
            double nearest=double.PositiveInfinity;
            foreach(var e in session.GetEntitiesOfType<VoxelPlanetComponent>()){
                var planet=e.Components.OfType<VoxelPlanetComponent>().FirstOrDefault();
                if(planet==null||planet.Radius<=0)continue;
                double alt=Math.Max(0,(position-planet.Data.GetWorldTransform().Position).Length()-planet.Radius);
                if(alt>=nearest)continue;
                nearest=alt;
                var atmosphere=e.Components.OfType<AtmosphereGeneratorComponent>().FirstOrDefault();
                double top=atmosphere==null?0:Math.Max(0,atmosphere.AffectDistance-planet.Radius);
                // Match the observed density at the ship. The fully dense band is estimated
                // when the ship is outside the atmosphere or below its falloff.
                double plateau=0,density=Math.Clamp(s.AirDensity,0,1);
                if(alt<top&&density>0)plateau=Math.Clamp(top-(top-alt)/density,0,alt);
                s.Column=new(alt,top,plateau,top>0?1:0,top>0?"Local atmosphere estimate":"Airless body");
            }
        }
        if(curves.Count>0 && s.AirDensity>0){
            var here=grid.Data.GetWorldTransform().Position;
            foreach(var e in session.GetEntitiesOfType<AtmosphereGeneratorComponent>()){
                var atmosphere=e.Components.OfType<AtmosphereGeneratorComponent>().FirstOrDefault();
                if(atmosphere==null || e.Components.OfType<GravityGeneratorComponent>().FirstOrDefault() is not {} field)continue;
                var delta=here-atmosphere.Data.GetWorldTransform().Position;
                double radius=delta.Length(),height=atmosphere.AffectDistance-radius;
                if(radius<1 || height<=0)continue;
                double[] g=new double[Climb.Steps+1];
                // Interpolate the smooth radial gravity curve between engine samples.
                for(int j=0;j<=Climb.Steps;j+=5){
                    g[j]=field.GetGravityAtPoint(here+delta*(height*j/(radius*Climb.Steps))).GravitySum.Length();
                    if(j>0)for(int k=1;k<5;k++)g[j-5+k]=g[j-5]+(g[j]-g[j-5])*k/5;
                }
                s.Profile=new("Local",height,s.AirDensity,g);
                break;
            }
        }
        return s;
    }
}
