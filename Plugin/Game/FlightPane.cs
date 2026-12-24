using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using System.Globalization;
using HaxBuildHelper.Core;

namespace HaxBuildHelper.Game;

internal sealed partial class ShipInfo
{
    static TextBox Field(string value)=>new(){Text=value,Width=138,MaxLength=13,
        Foreground=Brushes.White,Background=Brush.Parse("#102535"),VerticalContentAlignment=VerticalAlignment.Center};
    readonly TextBox gravityG=Field("1"),start=Field(""),targetAltitude=Field("");
    readonly StackPanel planner=new(){Spacing=8},results=new(){Spacing=8};
    readonly WrapPanel engines=new(),loads=new();
    readonly HashSet<string> disabled=new();
    string load="Now",buttonsKey="",lastRows="";
    static bool Number(TextBox box,out double n)=>double.TryParse((box.Text??"").Trim().Replace(',','.'),
        NumberStyles.AllowDecimalPoint|NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out n)&&double.IsFinite(n);
    void ShowFlight(Report r)
    {
        if(r.Snapshot is not {} s||r.Options is not {} settings||Planner.Types(s).Length==0){
            Show(r.Pages.First(p=>p.Key=="Thrust"));return;
        }
        shown=null;
        if(planner.Children.Count==0){
            var fields=new WrapPanel();
            void Input(string name,TextBox entry){
                fields.Children.Add(new StackPanel{Margin=new Thickness(0,0,14,0),Children={Label(name,15),entry}});
                entry.TextChanged+=(_,_)=>Recalculate();
            }
            Input("Gravity (g)",gravityG);Input("Start (m)",start);Input("Target (m)",targetAltitude);
            fields.Children.Add(Choice("Use current",()=>{start.Text="";Recalculate();}));
            fields.Children.Add(Choice("Reset",()=>{
                disabled.Clear();load="Now";gravityG.Text="1";start.Text=targetAltitude.Text="";Recalculate();
            }));
            planner.Children.Add(Label("Flight planner",21));
            planner.Children.Add(engines);
            planner.Children.Add(fields);
            planner.Children.Add(loads);
            planner.Children.Add(results);
        }
        if(!body.Children.Contains(planner)){body.Children.Clear();body.Children.Add(planner);}
        start.Watermark=s.Column.Here is double h?$"{h:0} · live":"0 · reference";
        targetAltitude.Watermark=$"{s.Column.DefaultTarget:0}";
        Recalculate();
    }
    void Recalculate()
    {
        if(!body.Children.Contains(planner)||previous is not {Snapshot:{} s,Options:{} settings}||link==null)return;
        try{
            var types=Planner.Types(s);
            var names=Flight.Loads(s,settings).Select(l=>l.Name).ToArray();
            if(!names.Contains(load))load="Now";
            string buttons=string.Join("/",types)+"|"+string.Join("/",disabled)+"|"+load+string.Join("/",names);
            if(buttons!=buttonsKey){
                buttonsKey=buttons;
                engines.Children.Clear();loads.Children.Clear();
                engines.Children.Add(Choice("All engines",()=>{disabled.Clear();Recalculate();},disabled.Count==0));
                foreach(var name in types){
                    bool on=!disabled.Contains(name);
                    engines.Children.Add(Choice((on?"On · ":"Off · ")+name,()=>{
                        if(!disabled.Add(name))disabled.Remove(name);Recalculate();
                    },on));
                }
                if(names.Length>1){
                    loads.Children.Add(Label("Cargo    ",16));
                    foreach(var key in names)loads.Children.Add(Choice(key,()=>{load=key;Recalculate();},load==key));
                }
            }
            double? Optional(TextBox field){
                if(string.IsNullOrWhiteSpace(field.Text))return null;
                if(!Number(field,out double n))throw new ArgumentException("Enter altitudes in metres or clear a field to use its default.");
                return n;
            }
            if(!Number(gravityG,out double g))throw new ArgumentException("Enter gravity in g, for example 1 or 0.5.");
            var plan=new Scenario(g,Optional(start),Optional(targetAltitude),load,disabled.ToArray());
            var tables=Readout.FlightTables(s,settings,plan);
            link.Plan=plan;
            string signature=string.Join("\n",tables.SelectMany(t=>t.Rows.Prepend(t.Title)));
            if(lastRows==signature)return;
            lastRows=signature;results.Children.Clear();
            foreach(var t in tables)Append(results,t);
        }catch(ArgumentException ex){
            lastRows="";results.Children.Clear();results.Children.Add(Label(ex.Message));
        }
    }
}
