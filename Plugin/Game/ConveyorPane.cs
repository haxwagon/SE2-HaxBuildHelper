using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using HaxBuildHelper.Core;

namespace HaxBuildHelper.Game;

internal sealed partial class ShipInfo
{
    readonly ScrollViewer scroll;
    readonly StackPanel networkPane=new(){Spacing=9},table=new(){Spacing=2};
    readonly TextBlock source=Label("",20),totals=Label("",16);
    readonly TextBlock path=Label("",17);
    readonly TextBox search=new(){Width=245,MaxLength=96,Watermark="Find block or grid cell",
        Foreground=Brushes.White,Background=Brush.Parse("#102535"),VerticalContentAlignment=VerticalAlignment.Center};
    readonly WrapPanel modes=new(),filters=new();
    Checklist? displayedNetwork;
    enum View { All, ToFix, Connected, Allowed }
    View view;
    int offset;
    const int Count=10;

    static Button Choice(string text,Action click,bool active=false)
    {
        var button=new Button{Content=text,Margin=new Thickness(0,2,6,2),MinHeight=34,
            Padding=new Thickness(10,4),Foreground=Brushes.White,
            Background=Brush.Parse(active?"#12675F":"#294658")};
        button.Click+=(_,_)=>click();
        return button;
    }

    void ShowNetwork(Checklist? report)
    {
        shown=null;
        if(networkPane.Children.Count==0){
            networkPane.Children.Add(source);
            networkPane.Children.Add(modes);
            path.Foreground=Brushes.LightGreen;
            networkPane.Children.Add(path);
            totals.Foreground=Brushes.LightBlue;
            networkPane.Children.Add(totals);
            var find=new WrapPanel();
            find.Children.Add(search);
            search.TextChanged+=(_,_)=>{offset=0;ListRows();};
            find.Children.Add(filters);
            networkPane.Children.Add(find);
            networkPane.Children.Add(table);
        }
        if(!body.Children.Contains(networkPane)){
            body.Children.Clear();body.Children.Add(networkPane);displayedNetwork=null;
        }
        if(report==null){
            source.Text="Reading conveyor routes…";
            totals.Text="";path.IsVisible=false;modes.Children.Clear();filters.Children.Clear();table.Children.Clear();
            return;
        }
        if(ReferenceEquals(report,displayedNetwork))return;
        var anchor=report.Anchor;
        if(displayedNetwork?.Anchor?.Id!=anchor?.Id || displayedNetwork?.Port!=report.Port){
            offset=0;view=anchor==null?View.All:View.ToFix;search.Text="";
        }
        displayedNetwork=report;
        path.IsVisible=report.Path!=null;
        if(report.Path is {} route)path.Text=route.Blocks.Length==0?route.Text:
            $"Shortest path  ·  {route.Blocks.Length} blocks including endpoints\n{route.Text}";
        source.Text=anchor==null?(report.Notice!=""?report.Notice:"Choose a block below as your network anchor"):
            $"Anchor   {anchor.Name}   [{anchor.Cell}]"+(anchor.Fault==""?"":"   •   "+anchor.Fault);
        var rows=report.Rows;
        totals.Text=anchor==null?
            (rows.Length==0?"No conveyor blocks on this grid.":$"{rows.Length} conveyor blocks   •   Only active routes can be anchors."):
            $"{rows.Count(r=>r.NeedsWork)} disconnected     {rows.Count(r=>r.Status==Connection.Connected)} connected     "+
            $"{rows.Count(r=>r.Allowed)} allowed     1 anchor";
        modes.Children.Clear();
        if(anchor!=null){
            modes.Children.Add(Label("Highlight in world    ",16));
            void Mode(NetworkLights light,string label){
                var b=Choice(label,()=>Send(new(Order.Lights,Lights:light)),report.Path==null && report.Lights==light);
                if(light==NetworkLights.Red)b.Foreground=Brushes.LightCoral;
                if(light==NetworkLights.Green)b.Foreground=Brushes.LightGreen;
                modes.Children.Add(b);
            }
            Mode(NetworkLights.Off,"Off");Mode(NetworkLights.Red,"Red · disconnected");
            Mode(NetworkLights.Green,"Green · connected");Mode(NetworkLights.Both,"Both");
            modes.Children.Add(Choice("Clear anchor",()=>Send(new(Order.Anchor))));
            if(report.Path!=null)modes.Children.Add(Choice("Hide path",()=>Send(new(Order.Path)),true));
        }
        ListRows();
    }

    void ListRows()
    {
        if(displayedNetwork is not {} report)return;
        bool selected=report.Anchor!=null;
        filters.Children.Clear();
        void Filter(View kind,string text)=>filters.Children.Add(Choice(text,()=>{
            view=kind;offset=0;ListRows();
        },kind==view));
        if(selected){
            Filter(View.ToFix,"Disconnected");Filter(View.All,"All");
            Filter(View.Connected,"Connected");Filter(View.Allowed,"Allowed");
        }
        var query=search.Text?.Trim()??"";
        var matches=report.Rows.Where(r=>(view switch {
            View.ToFix=>r.NeedsWork, View.Allowed=>r.Allowed,
            View.Connected=>r.Status is Connection.Connected or Connection.Anchor, _=>true
        }) && (query=="" || r.Name.Contains(query,StringComparison.OrdinalIgnoreCase) || r.Cell.Contains(query)))
            .OrderByDescending(r=>selected?r.NeedsWork:r.Here).ThenBy(r=>r.Name,StringComparer.OrdinalIgnoreCase)
            .ThenBy(r=>r.Cell).ToArray();
        offset=Math.Min(offset,Math.Max(0,(matches.Length-1)/Count)*Count);
        table.Children.Clear();
        if(matches.Length==0){
            if(report.Rows.Length>0)table.Children.Add(Label(view==View.ToFix && query==""?
                "All checked. No outstanding connections.":"No matching blocks.",16));
            return;
        }
        if(matches.Length>Count){
            var nav=new WrapPanel();
            var back=Choice("Previous",()=>{offset-=Count;ListRows();});back.IsEnabled=offset>0;
            var next=Choice("Next",()=>{offset+=Count;ListRows();});next.IsEnabled=offset+Count<matches.Length;
            nav.Children.Add(back);nav.Children.Add(next);
            nav.Children.Add(Label($"  {offset+1}–{Math.Min(offset+Count,matches.Length)} of {matches.Length}",15));
            table.Children.Add(nav);
        }
        void Row(Control name,Control status,Control buttons,IBrush background){
            var row=new Grid{ColumnDefinitions=new("*,145,255"),Background=background};
            SetColumn(status,1);SetColumn(buttons,2);
            row.Children.Add(name);row.Children.Add(status);row.Children.Add(buttons);
            table.Children.Add(row);
        }
        Row(Label("  Block  /  grid cell",15),Label("Route",15),Label("Actions",15),header);
        int index=0;
        foreach(var row in matches.Skip(offset).Take(Count)){
            bool isolated=row.Fault!="" && row.Status is Connection.Separate or Connection.Unchecked;
            string reason=isolated?"\n"+row.Fault:"";
            var text=Label((row.Here?"Here · ":"")+row.Name+"   ["+row.Cell+"]"+reason,16);
            text.Margin=new Thickness(9,7);
            string state=row.Allowed?"Allowed":row.Status switch {
                Connection.Anchor=>"Anchor",Connection.Connected=>"Connected",Connection.Separate=>"Disconnected",
                Connection.Unavailable=>row.Fault,_=>isolated?"Check ports":"Ready"};
            var status=Label(state,16);
            status.Foreground=!selected?Brushes.LightBlue:row.Color switch {
                NetworkLights.Red=>Brushes.LightCoral,NetworkLights.Green=>Brushes.LightGreen,_=>Brushes.LightBlue};
            var actions=new WrapPanel();
            foreach(int port in row.Options){
                bool active=row.Status==Connection.Anchor && (row.Options.Length==1 || port==report.Port);
                string name=row.Options.Length>1?$"Anchor {port+1}":"Set anchor";
                if(!active)actions.Children.Add(Choice(name,()=>Send(new(Order.Anchor,Block:row.Id,Port:port))));
            }
            if(row.Status==Connection.Connected)
                actions.Children.Add(Choice("Show path",()=>Send(new(Order.Path,Block:row.Id)),report.Path?.Target==row.Id));
            if(selected && (row.NeedsWork || row.Allowed))
                actions.Children.Add(Choice(row.Allowed?"Undo":"Allow",()=>Send(new(Order.Allow,Block:row.Id,Allow:!row.Allowed))));
            Row(text,status,actions,index++%2==0?plain:stripe);
        }
    }
}
