using HaxBuildHelper.Core;
using Keen.Game2.Client.WorldObjects.CubeBlocks.Render;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Game.Client.Render;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Render.Data;
using SE2Core;

namespace HaxBuildHelper.Game;

// Client scene only. Keep each effect until its block changes state. BlockRenderComponent
// also disposes its handles on despawn and reapplies them when replacing the model.
internal sealed class ConveyorLights
{
    readonly Dictionary<Entity,(NetworkLights Color,IDisposable Handle)> live=new();
    Dictionary<Entity,NetworkLights>? current;
    IEnumerator<KeyValuePair<Entity,NetworkLights>>? adding;
    bool reported;

    internal void Tick(Channel link)
    {
        var marks=link.Error==null && link.Trace==null?link.Marks:null;
        if(!ReferenceEquals(current,marks)){
            current=marks;
            adding?.Dispose();
            adding=marks?.GetEnumerator();
            foreach(var (entity,lit) in live.ToArray()){
                if(marks!=null && marks.TryGetValue(entity,out var color) && color==lit.Color &&
                    link.Client.Scene.IsEntityAlive(entity.DEntity))continue;
                live.Remove(entity);
                lit.Handle.Dispose();
            }
        }
        if(adding==null)return;
        for(int n=0;n<64;n++){
            if(!adding.MoveNext()){adding.Dispose();adding=null;return;}
            var (entity,color)=adding.Current;
            if(live.ContainsKey(entity) || entity.Scene!=link.Client.Scene ||
                !link.Client.Scene.IsEntityAlive(entity.DEntity))continue;
            try{
                if(entity.TryGet<BlockRenderComponent>() is not IHighlightable model)continue;
                // Whole-block inspection stays visible while building. Use a faint fill
                // and lower RGB as well, since the outline pass also adds light.
                var tint=color==NetworkLights.Green?new ColorSRGB(20,130,53,36):new ColorSRGB(151,25,25,36);
                if(model.AddHighlight(new HighlightProperties(tint,0),null) is {} handle)
                    live.Add(entity,(color,handle));
            }catch(Exception e){
                if(!reported)Log.Write("Conveyor highlight unavailable: "+e.Message);
                reported=true;
            }
        }
    }
}
