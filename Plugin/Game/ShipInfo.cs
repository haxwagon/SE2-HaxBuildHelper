using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Keen.Game2.Client.UI.TerminalScreen;
using SE2Core;
using HaxBuildHelper.Core;

namespace HaxBuildHelper.Game;

internal sealed partial class ShipInfo : Grid
{
    readonly TextBlock title=new(){FontSize=26,Foreground=Brushes.White};
    readonly StackPanel body=new(){Spacing=10};
    static readonly IBrush header=Brush.Parse("#20465B"),stripe=Brush.Parse("#192E40"),plain=Brush.Parse("#102535");
    static TextBlock Label(string text,double size=17)=>new(){Text=text,FontSize=size,Foreground=Brushes.White,
        VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
    Page? shown;
    void Show(Page page)
    {
        if(shown?.Key==page.Key && shown.Title==page.Title && shown.Rows.SequenceEqual(page.Rows))return;
        shown=page;
        body.Children.Clear();
        Append(body,page);
    }
    static void Append(StackPanel body,Page page)
    {
        body.Children.Add(Label(page.Title,21));
        if(page.Columns.Length>0){
            var table=new Grid{ColumnDefinitions=new(string.Join(",",page.Columns.Select((_,i)=>
                i==0 && page.Columns.Length<4?"1.25*":"*")))};
            int row=0;
            foreach(var cells in page.Data.Prepend(page.Columns)){
                table.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                for(int i=0;i<cells.Length;i++){
                    var text=Label(cells[i],row==0?15:17);
                    text.TextAlignment=i==0?TextAlignment.Left:TextAlignment.Right;
                    if(i==0 || row==0)text.Foreground=Brushes.LightBlue;
                    var cell=new Border{Child=text,Padding=new Thickness(10,7),Margin=new Thickness(0,0,1,1),
                        Background=row==0?header:row%2==1?plain:stripe};
                    SetRow(cell,row);SetColumn(cell,i);table.Children.Add(cell);
                }
                row++;
            }
            body.Children.Add(table);
        }
        foreach(var line in page.Notes)body.Children.Add(Label(line,16));
    }
    readonly TextBlock hint=new(){FontSize=15,Foreground=Brushes.LightBlue,TextWrapping=TextWrapping.Wrap};
    readonly StackPanel choices=new(){Spacing=5};
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(300)};
    readonly TerminalScreenViewModel owner;
    readonly Button gravity=new(),lcd=new();
    string pageList="",groupSignature="";
    Report? previous;
    Channel? link;
    bool selected;
    internal ShipInfo(TerminalScreenViewModel vm)
    {
        owner=vm;
        Margin=new Thickness(26);
        ColumnDefinitions=new("260,*");
        Children.Add(new ScrollViewer{Content=choices});
        var pane=new StackPanel{Spacing=18,Margin=new Thickness(26,0,0,0)};
        var actions=new StackPanel{Orientation=Orientation.Horizontal,Spacing=12};
        void Action(Button button,string label,Order order)
        {
            button.Content=label;
            button.Click+=(_,_)=>Send(new(order));
            actions.Children.Add(button);
        }
        Action(gravity,"Use 1g",Order.Gravity);
        Action(lcd,"Start LCD",Order.Publish);
        Action(new(),"Refresh ship",Order.Select);
        pane.Children.Add(title);pane.Children.Add(actions);pane.Children.Add(hint);pane.Children.Add(body);
        scroll=new ScrollViewer{Content=pane};
        SetColumn(scroll,1);Children.Add(scroll);
        timer.Tick+=(_,_)=>Refresh();
        AttachedToVisualTree+=(_,_)=>{selected=false;timer.Start();Refresh();};
        DetachedFromVisualTree+=(_,_)=>timer.Stop();
    }
    void Send(Request request)
    {
        if(request.Order==Order.Select){selected=false;Refresh();return;}
        if(selected && link!=null && link.Error==null && previous!=null && link.Result is {} active &&
            active.Ship==previous.Ship && active.Inspecting==previous.Inspecting && (active.Air==null)==(previous.Air==null))
            Interlocked.Exchange(ref link.Pending,request);
    }
    void Refresh()
    {
        try {
            if(!IsVisible)return;
            if(Hooks.Link!=link){link=Hooks.Link;selected=false;}
            if(link==null || link.Closed){title.Text="Waiting for the local session";return;}
            Interlocked.Exchange(ref link.LastDisplay,Environment.TickCount64);
            if(!selected){
                previous=null;displayedAir=null;pageList="";choices.Children.Clear();
                link.Error=null;link.Result=null;
                Interlocked.Exchange(ref link.Lookup,owner);
                selected=true;title.Text="Reading ship…";shown=null;body.Children.Clear();hint.Text="";return;
            }
            if(link.Error is {} error){title.Text="Ship unavailable";shown=null;body.Children.Clear();body.Children.Add(Label(error));return;}
            if(link.Result is not {} r || ReferenceEquals(previous,r))return;
            previous=r;
            title.Text=r.Ship;
            gravity.Content=r.Design?"Use local gravity":"Test at 1g";
            lcd.Content=r.Publishing?"Stop LCD":"Start LCD";
            hint.Text=r.Publishing?$"{r.Panels} LCDs active   •   Use [HaxBuild] on a Text and Image screen.":"LCD updates off";
            gravity.IsVisible=lcd.IsVisible=!r.Inspecting && r.Air==null;
            if(r.Inspecting)hint.Text="Includes mechanical subgrids   •   Stops at connectors   •   Ignores sorter rules";
            if(r.Air!=null)hint.Text="Geometry preview   •   25 cm cells   •   Current grid only   •   No pressure simulation";
            if(r.Key=="Thrust"&&!r.Inspecting&&r.Air==null){
                gravity.IsVisible=false;
                hint.Text="Simulation only   �   Toggle engines to compare designs   �   Blank start follows current altitude";
            }
            var active=r.Air!=null?"Airtightness":r.Inspecting?"Conveyors":r.Key;
            var sections=new List<(string Key,string Label)>{("Summary","Summary")};
            void Section(string name,params string[] keys){
                var key=keys.FirstOrDefault(k=>r.Pages.Any(p=>p.Key==k));
                if(key!=null)sections.Add((key,name));
            }
            Section("Flight","Thrust");
            Section("Handling","Turn","Gyros","Brake");
            Section("Reserves","Battery","Fuel");
            sections.Add(("Conveyors","Conveyors"));sections.Add(("Airtightness","Airtightness"));
            string list=string.Join("/",sections.Select(p=>p.Key))+"-"+active;
            if(pageList!=list){
                pageList=list;choices.Children.Clear();
                scroll.Offset=default;
                foreach(var item in sections){
                    var button=new Button{Content=(item.Key==active?"�   ":"    ")+item.Label,HorizontalAlignment=HorizontalAlignment.Stretch};
                    button.Click+=(_,_)=>Send(new(Order.Page,Page:item.Key));choices.Children.Add(button);
                }
            }
            if(r.Air is {} air){ShowAir(air);return;}
            displayedAir=null;
            if(r.Inspecting){ShowNetwork(r.Network);return;}
            displayedNetwork=null;
            var page=r.Pages.First(p=>p.Key==r.Key);
            if(r.Key=="Thrust"){ShowFlight(r);return;}
            string[] keys=r.Key switch{
                "Turn" or "Gyros" or "Brake"=>["Turn","Gyros","Brake"],
                "Fuel" or "Battery"=>["Battery","Endurance","Fuel"],
                _=>[]
            };
            if(keys.Length==0){Show(page);return;}
            var group=keys.Select(k=>r.Pages.FirstOrDefault(p=>p.Key==k)).OfType<Page>().ToArray();
            var signature=string.Join("\n",group.SelectMany(t=>t.Rows.Prepend(t.Title)));
            if(shown?.Key==page.Key&&groupSignature==signature)return;
            shown=page;groupSignature=signature;body.Children.Clear();
            foreach(var part in group)Append(body,part);
        }catch(Exception ex){timer.Stop();title.Text="Ship info unavailable";Log.Write(ex.ToString());}
    }
}
