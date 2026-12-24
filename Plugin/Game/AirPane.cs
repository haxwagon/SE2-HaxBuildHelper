using Avalonia.Controls;
using Avalonia.Media;
using HaxBuildHelper.Core;

namespace HaxBuildHelper.Game;

internal sealed partial class ShipInfo
{
    AirReport? displayedAir;

    void ShowAir(AirReport scan)
    {
        if(ReferenceEquals(scan,displayedAir))return;
        shown=null;displayedNetwork=null;displayedAir=scan;body.Children.Clear();
        var title=Label(scan.Title,21);
        title.Foreground=scan.Status==AirStatus.Enclosed?Brushes.LightGreen:
            scan.Status==AirStatus.Escape?Brushes.Orange:Brushes.LightBlue;
        body.Children.Add(title);
        if(scan.Detail!="")body.Children.Add(Label(scan.Detail));
        var actions=new WrapPanel();
        if(scan.Status==AirStatus.Running)
            actions.Children.Add(Choice("Cancel",()=>Send(new(Order.ClearAir))));
        else{
            actions.Children.Add(Choice(scan.Status==null?"Find leak":"Scan again",()=>Send(new(Order.ScanAir)),true));
            if(scan.Showing)actions.Children.Add(Choice("Clear trace",()=>Send(new(Order.ClearAir))));
        }
        body.Children.Add(actions);
        if(scan.Showing)
            body.Children.Add(Label("Follow the white particles on the cyan line. The orange diamond marks the suspected leak. Red leads outside. Muted gray sections are behind walls. Visible for 90 seconds.",16));
        else if(scan.Status==AirStatus.Escape)body.Children.Add(Label("Scan again to show the route.",16));
        body.Children.Add(Label("This checks one route at a time. Repair or close the opening and scan again. Results are snapshots. Slopes, decorations and moving seals can differ from the occupied cells. Custom Hax passage seals count as unverified.",15));
    }
}
