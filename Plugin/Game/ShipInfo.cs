using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Keen.Game2.Client.UI.TerminalScreen;
using SE2Core;
using HaxBuildHelper.Core;

namespace HaxBuildHelper.Game;

internal sealed class ShipInfo : Grid
{
    readonly TextBlock title=new(){FontSize=26,Foreground=Brushes.White};
    readonly StackPanel body=new(){Spacing=10};
    readonly IBrush header=Brush.Parse("#20465B"),stripe=Brush.Parse("#192E40"),plain=Brush.Parse("#102535");
    static TextBlock Label(string text,double size=17)=>new(){Text=text,FontSize=size,Foreground=Brushes.White,
        VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
    Page? shown;
    void Show(Page page)
    {
        if(shown?.Key==page.Key && shown.Title==page.Title && shown.Rows.SequenceEqual(page.Rows))return;
        shown=page;
        body.Children.Clear();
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
    string pageList="";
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
        var scroll=new ScrollViewer{Content=pane};
        SetColumn(scroll,1);Children.Add(scroll);
        timer.Tick+=(_,_)=>Refresh();
        AttachedToVisualTree+=(_,_)=>{selected=false;timer.Start();Refresh();};
        DetachedFromVisualTree+=(_,_)=>timer.Stop();
    }
    void Send(Request request)
    {
        if(request.Order==Order.Select){selected=false;Refresh();return;}
        if(selected && link!=null && link.Error==null && previous!=null && ReferenceEquals(link.Result,previous))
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
                previous=null;pageList="";choices.Children.Clear();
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
            string list=string.Join("/",r.Pages.Select(p=>p.Key))+"-"+r.Key;
            if(pageList!=list){
                pageList=list;choices.Children.Clear();
                foreach(var item in r.Pages){
                    var button=new Button{Content=(item.Key==r.Key?"›   ":"    ")+item.Key,HorizontalAlignment=HorizontalAlignment.Stretch};
                    button.Click+=(_,_)=>Send(new(Order.Page,Page:item.Key));choices.Children.Add(button);
                }
            }
            var page=r.Pages.First(p=>p.Key==r.Key);
            Show(page);
        }catch(Exception ex){timer.Stop();title.Text="Ship info unavailable";Log.Write(ex.ToString());}
    }
}
