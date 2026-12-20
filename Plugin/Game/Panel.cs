using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using HaxBuildHelper.Core;
using Keen.Game2.Simulation.GameSystems.Ownership;
using Keen.Game2.Simulation.GameSystems.Permissions;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Lcd;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.DCS.Scenes;
using Keen.VRage.Library.Utils;
using Keen.VRage.Multiplayer.SecureIds;
using SE2Core;

namespace HaxBuildHelper.Game;

internal static class Panel
{
    static readonly Guid Dedicated = new("d0637913-6be0-8d08-bedf-0d3b1902eb8c");

    // Vanilla/Content/Blocks/LCDPanels/*/*/*LcdMultiPanelDefinition.def.
    // Cockpits and production blocks also carry LcdMultiPanelComponent.
    static readonly HashSet<Guid> Standalone =
    [
        new("8b0ea873-1075-423c-a8cd-4c0b08d8e1fd"), new("d9dc5505-f7ac-4e94-b394-034f52afd1d9"), // corner
        new("387b5386-608d-454c-b03a-af7b7282a78f"), new("c8e83a5c-1599-4b00-a729-c746384913a4"),
        new("19a5b3ef-5d28-452b-8df9-68eb3855233a"), // flat
        new("ffd9444d-55ad-4872-b514-8fd39de4610c"), new("fa3cec6b-051f-4c8e-99c2-fcb242745d27"), // narrow
        new("8f338d48-eb1f-4fcf-8e9e-e23a7e574942"), new("eda61c36-e1c9-4be2-a9be-8fe497d9eff1"),
        new("efaaa2d5-edb0-4715-8cd7-7bdd0b1aa848") // wide
    ];

    sealed record State(string Text,string? Key);
    static readonly ConditionalWeakTable<LcdMultiPanelComponent,State> reports=new();
    internal static int Publish(Session server,CubeGridComponent grid,List<CubeBlockComponent> panels,List<Page> pages,Page active)
    {
        if(!Selection.Authorized(server,grid))return 0;
        var components=server.SessionComponents.Components;
        var actor=components.OfType<IPlayerIdentityProvider>().SingleOrDefault()?.LocalIdentity;
        var permissions=components.OfType<PermissionsSessionComponent>().SingleOrDefault();
        if(actor is not {} owner || permissions==null)return 0;
        int count=0;
        foreach(var b in panels)
        {
            if(b==null || b.BuildProgress<1 || b.IsDestroyed)continue;
            foreach(var lcd in b.Entity.Components.OfType<LcdMultiPanelComponent>())
            {
                if(lcd.SurfaceCount!=1 || !Standalone.Contains(lcd.Definition.Guid))continue;
                ref readonly var surface=ref lcd.GetSurfaceState(0);
                if(surface.Content!=LcdPanelContent.TextAndImage || surface.Images is {Length:>0})continue;
                var text=surface.Text??"";
                string? key=null;
                if(reports.TryGetValue(lcd,out var previous) && previous.Text==text)key=previous.Key;
                else if(text.StartsWith("[HaxBuild:",StringComparison.OrdinalIgnoreCase) && text.EndsWith(']') && !text.Contains('\n'))
                {
                    key=text[10..^1].Trim();
                    if(!pages.Any(p=>string.Equals(p.Key,key,StringComparison.OrdinalIgnoreCase)))continue;
                }
                else if(text!="[HaxBuild]" && !(text.Length==0 && b.Definition.Guid==Dedicated))continue;
                if(lcd.Entity.TryGet<BlockPermissionsComponent>()==null ||
                   !permissions.CanUseBlockAction(lcd.Entity,grid.Entity,owner,StringId.Get("Unrestricted")))continue;
                var page=key==null?active:pages.FirstOrDefault(p=>p.Key.Equals(key,StringComparison.OrdinalIgnoreCase))??pages[0];
                string report="HAX  /  "+page.Title+"\n"+string.Join("\n",page.Rows);
                if(report!=text)
                {
                    lcd.SetSurfaceText(0,report);
                    reports.AddOrUpdate(lcd,new State(report,key));
                }
                if(++count>=12)return count;
            }
        }
        return count;
    }
}
