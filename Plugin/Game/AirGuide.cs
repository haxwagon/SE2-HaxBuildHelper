using System.Reflection;
using HaxBuildHelper.Core;
using Keen.Game2.Client.GameSystems.UI3D;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Library.Mathematics;
using SE2Core;

namespace HaxBuildHelper.Game;

// Submit to the same single-frame, camera-relative layer as placement outlines.
// World/character component reads stay on the simulation thread.
[FeatureDeclarations]
internal static class AirGuide
{
    static FieldInfo? ready,enabled;
    public static void Declare()=>Feature.Define("Airtightness route",f=>{
        var type=typeof(UI3DSessionComponent);
        ready=f.NeedField(type,"_readyForDrawing");
        enabled=f.NeedField(type,"_ui3DEnabled");
        f.Prefix(type,"Draw",typeof(AirGuide),nameof(Render),args:[]);
    });

    static void Render(UI3DSessionComponent __instance)
    {
        try{
            var link=Hooks.Link;
            if(link==null || link.Closed || link.Trace is not {} trace ||
               link.Client.IsUnloading || !ReferenceEquals(link.Client.SessionComponents,__instance.Entity) ||
               Environment.TickCount64>=trace.Until || ready?.GetValue(__instance) is not true ||
               enabled?.GetValue(__instance) is not true)return;
            Paint(__instance,trace);
        }catch(Exception e){Feature.HookFailed(typeof(AirGuide),nameof(Render),e);}
    }

    static void Paint(UI3DSessionComponent ui,AirTrace trace)
    {
        var pose=trace.Pose;
        var start=CubeGridCoords.GridToWorld(AirSurvey.GridPoint(trace.Start),pose)-ui.CameraTransform;
        if(!(start.LengthSquared()<1600*1600))return;
        Vector3 At(Vec p)=>(Vector3)(start+WorldTransform.TransformDirection(new Vector3D(p.X,p.Y,p.Z),pose));
        var cyan=new ColorSRGB(65,224,255);
        var red=new ColorSRGB(255,77,55);
        var orange=new ColorSRGB(255,174,32);
        var white=new ColorSRGB(255,255,255);
        var hidden=new ColorSRGB(72,101,116);
        var curve=trace.Curve;
        var path=curve.Points;
        int drawn=0;
        void Line(Vector3 a,Vector3 b,ColorSRGB color,float width,bool through=false){
            // Native constant-width strokes normalize the cross product of eye and tangent.
            // Skip end-on or degenerate segments instead of passing invalid vertices.
            var d=b-a;
            float len=d.LengthSquared();
            if(!(len>1e-10f && Vector3.Cross(a,d).LengthSquared()>1e-10f*len*Math.Max(1,a.LengthSquared())))return;
            // Keep a muted guide around bends without projecting a bright leak
            // marker or moving particles onto a closed door in front of it.
            ui.DrawLine(a,color,b,color,width,UI3DSessionComponent.DepthBehavior.InFront,true);
            if(through)
                ui.DrawLine(a,hidden,b,hidden,1.7f,UI3DSessionComponent.DepthBehavior.Behind,true);
            drawn++;
        }
        var a=At(path[0]);
        for(int i=1;i<path.Length;i++){
            var b=At(path[i]);
            var color=i>curve.Gap?red:cyan;
            int steps=Math.Clamp((int)Math.Ceiling((b-a).Length()),1,128);
            for(int j=1;j<=steps;j++)
                Line(a+(b-a)*((j-1f)/steps),a+(b-a)*((float)j/steps),color,3.5f,through:true);
            a=b;
        }
        // Face the breach marker and moving beads toward the viewer even when
        // the escape path runs straight away from the camera.
        void Marker(Vector3 p,bool breach){
            float distance=p.Length();
            if(!(distance>.08f))return;
            var n=p/distance;
            var right=Vector3.Normalize(Vector3.Cross(n,Math.Abs(n.Y)<.9f?Vector3.UnitY:Vector3.UnitX));
            if(!breach){
                var r=right*Math.Clamp(distance*.006f,.009f,.24f);
                Line(p-r,p+r,white,5.5f);
                return;
            }
            var up=Vector3.Cross(n,right);
            float radius=Math.Clamp(distance*.019f,.055f,1.2f);
            var x=right*radius;
            var y=up*radius;
            Line(p+x,p+y,orange,3);Line(p+y,p-x,orange,3);
            Line(p-x,p-y,orange,3);Line(p-y,p+x,orange,3);
        }
        Marker(At(path[curve.Gap]),true);
        double spacing=Math.Max(.75,curve.Length/160);
        double elapsed=(Environment.TickCount64-trace.Began)*.001;
        for(double s=elapsed*1.25%spacing;s<curve.Length;s+=spacing)
            Marker(At(curve.At(s)),false);
        if(drawn>0 && Interlocked.Exchange(ref trace.Submitted,1)!=1)
            Log.Write($"Leak guide submitted · {drawn} UI3D strokes");
    }
}
