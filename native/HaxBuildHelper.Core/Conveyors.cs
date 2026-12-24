namespace HaxBuildHelper.Core;

// Label a whole connected component once per survey. Node numbers are local to a
// grid, so the game adapter supplies both the system and the node as the key.
public sealed class ConveyorRoutes<T> where T:notnull
{
    readonly Dictionary<T,int> labels=new();
    readonly Stack<T> todo=new();
    int next;
    public void Reset(){labels.Clear();todo.Clear();next=0;}
    public int Network(T start,Func<T,IEnumerable<T>> adjacent)
    {
        if(labels.TryGetValue(start,out int known))return known;
        int label=++next;
        labels.Add(start,label);
        todo.Push(start);
        while(todo.TryPop(out var node)){
            foreach(var other in adjacent(node))
                if(labels.TryAdd(other,label))todo.Push(other);
        }
        return label;
    }
}

[Flags]
public enum NetworkLights { Off=0, Red=1, Green=2, Both=Red|Green }
public enum Connection { Unchecked, Anchor, Connected, Separate, Unavailable }
public readonly record struct Port(int Local,int Group);
public static class PortFit
{
    // SE2 compares both in-plane dimensions. The depth of the port is irrelevant.
    public static bool Matches(float x,float y,float a,float b)=>
        Math.Abs(x-a)<=.0001f && Math.Abs(y-b)<=.0001f;
    public static string Mismatch(float x,float y,float a,float b)
    {
        if(Matches(x,y,a,b))return "";
        static string Size(float w,float h)=>w==h?$"{w:0.####}":$"{w:0.####}×{h:0.####}";
        return $"Port mismatch · {Size(x,y)} m vs {Size(a,b)} m";
    }
    public static string IsolatedPort(string port,float x,float y,float a,float b)
    {
        string reason=Mismatch(x,y,a,b);
        if(port=="SmallConveyor_Bottom_01" && Matches(x,y,.4f,.4f) && Matches(a,b,.5f,.5f))
            return "Bottom port 0.4 m · facing port 0.5 m. Use the 1.5 m rear port with a large conveyor or adapter.";
        return reason;
    }
}
public sealed record ConveyorBlock(long Id,string Name,string Cell,Port[] Ports,string Fault="",bool Here=false);
public sealed record NetworkRow(long Id,string Name,string Cell,int[] Options,string Fault,Connection Status,bool Allowed,bool Here)
{
    public bool NeedsWork => !Allowed && Status is Connection.Separate or Connection.Unavailable;
    public NetworkLights Color => NeedsWork ? NetworkLights.Red :
        Status is Connection.Anchor or Connection.Connected ? NetworkLights.Green : NetworkLights.Off;
}
public sealed record Checklist(NetworkRow[] Rows,NetworkLights Lights,int Port,string Notice)
{
    public ConveyorPath? Path {get;init;}
    public NetworkRow? Anchor => Rows.FirstOrDefault(r=>r.Status==Connection.Anchor);
    // Leave controls intact across identical polls, including a mouse-down in progress.
    public bool Matches(Checklist? other)
    {
        if(other==null || Path?.Target!=other.Path?.Target || Path?.Text!=other.Path?.Text ||
            Path!=null && !Path.Blocks.AsSpan().SequenceEqual(other.Path!.Blocks) ||
            Lights!=other.Lights || Port!=other.Port || Notice!=other.Notice ||
            Rows.Length!=other.Rows.Length)return false;
        for(int i=0;i<Rows.Length;i++){
            var a=Rows[i];var b=other.Rows[i];
            if(a.Id!=b.Id || a.Name!=b.Name || a.Cell!=b.Cell || a.Status!=b.Status ||
                a.Fault!=b.Fault || a.Allowed!=b.Allowed || a.Here!=b.Here ||
                !a.Options.AsSpan().SequenceEqual(b.Options))return false;
        }
        return true;
    }
}

// Block IDs last for the session. Group IDs are only comparable within one complete scan.
public sealed class ConveyorCheck
{
    readonly HashSet<long> allowed=new();
    long anchor;
    int port;
    string notice="";
    public NetworkLights Lights {get;private set;}
    public bool Active => anchor!=0 && Lights!=NetworkLights.Off;

    public void Select(long id,int local)
    {
        if(anchor!=id || port!=local)allowed.Clear();
        anchor=id;
        port=local;
        notice="";
        if(id==0)Lights=NetworkLights.Off;
    }

    public void Illuminate(NetworkLights lights)
    {
        if(anchor!=0)Lights=lights & NetworkLights.Both;
    }

    public void Allow(long id,bool allow)
    {
        if(anchor==0 || anchor==id)return;
        if(allow)allowed.Add(id);
        else allowed.Remove(id);
    }

    public Checklist Evaluate(IReadOnlyList<ConveyorBlock> blocks)
    {
        var source=blocks.FirstOrDefault(b=>b.Id==anchor);
        int group=source?.Ports.FirstOrDefault(p=>p.Local==port).Group??0;
        if(anchor!=0 && group<=0){
            Select(0,0);
            notice="Anchor removed or unavailable. Choose a new anchor.";
        }
        if(allowed.Count>0)allowed.IntersectWith(blocks.Select(b=>b.Id));
        var rows=new NetworkRow[blocks.Count];
        for(int i=0;i<blocks.Count;i++){
            var b=blocks[i];
            var options=b.Ports.Where(p=>p.Group>0).OrderBy(p=>p.Local)
                .DistinctBy(p=>p.Group).Select(p=>p.Local).ToArray();
            var status=options.Length==0?Connection.Unavailable:
                anchor==0?Connection.Unchecked:
                b.Id==anchor?Connection.Anchor:
                b.Ports.Any(p=>p.Group==group)?Connection.Connected:Connection.Separate;
            // Once repaired, a future break should appear on the checklist again.
            if(status==Connection.Connected)allowed.Remove(b.Id);
            rows[i]=new(b.Id,b.Name,b.Cell,options,b.Fault,status,allowed.Contains(b.Id),b.Here);
        }
        return new(rows,Lights,port,notice);
    }
}
