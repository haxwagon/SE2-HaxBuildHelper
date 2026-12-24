namespace HaxBuildHelper.Core;

public readonly record struct AirCell(int X,int Y,int Z)
{
    public static AirCell operator +(AirCell a,AirCell b)=>new(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
    public static AirCell operator -(AirCell a,AirCell b)=>new(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
    public override string ToString()=>$"({X}, {Y}, {Z})";
}
public enum Seal { Empty, Solid, OpenDoor, Porous, Incomplete, Unverified }
// Dimensions are inclusive 25 cm cell counts. X spans the doorway, Y points
// out through the leaves, Z follows the long rails. The back belongs to the builder.
public readonly record struct BaySection(int Width,int Height,int Length)
{
    public bool Known=>Width switch{
        10=>Height is 2 or 12 && Length is 20 or 30,
        14=>Height is 2 or 14 && Length is 26 or 40,
        _=>false
    };
    public Seal Sample(int x,int y,int z,float fraction)
    {
        if(x<0||y<0||z<0||x>=Width||y>=Height||z>=Length)return Seal.Empty;
        if(!Known)return Seal.Unverified;
        int side=Math.Min(x,Width-1-x);
        bool end=z<2 || z>=Length-2;
        // One cell for each full-length side skin. The end returns and
        // crossbeams are two cells wide, with a ten-cell-high clear window.
        if(side==0 || end && (side<2 || y>=Height-2 || y<Height-12))return Seal.Solid;
        if(y!=Height-1)return Seal.Empty;
        if(!(fraction>=0 && fraction<=1))return Seal.Unverified;
        if(fraction==0)return Seal.Solid;
        // Resolve a hairline opening to at least the centre pair of cells.
        int half=Width/2-1;
        // Swing doors project a shrinking cosine onto the rim. Fabrication
        // slats travel linearly along their tracks into the side pockets.
        double edge=Width==10?6.5/6:1.5;
        double clear=Height==2?1-Math.Cos(fraction*Math.PI/2):Math.Min(1,(edge+.713)*fraction/edge);
        int opening=Math.Clamp((int)Math.Ceiling(half*clear),1,half);
        return side>=Width/2-opening?Seal.OpenDoor:Seal.Solid;
    }
}

public enum AirStatus { Running, Enclosed, Escape, Limit, Blocked, Outside }
public sealed class AirCurve(Vec[] points,int gap)
{
    public Vec[] Points {get;}=points;
    public int Gap {get;}=gap;
    // Cumulative metres keep particles at constant speed through densely sampled bends.
    readonly double[] distance=Distances(points);
    static double[] Distances(Vec[] points){
        var d=new double[points.Length];
        for(int i=1;i<points.Length;i++)d[i]=d[i-1]+(points[i]+points[i-1]*(-1)).Length;
        return d;
    }
    public double Length=>distance.Length==0?0:distance[^1];
    public double GapMetres=>Gap>=0 && Gap<distance.Length?distance[Gap]:0;
    public Vec At(double metres){
        if(distance.Length==0)return default;
        if(metres<=0)return Points[0];
        if(metres>=Length)return Points[^1];
        int i=Array.BinarySearch(distance,metres);
        if(i>=0)return Points[i];
        i=~i;
        double t=(metres-distance[i-1])/(distance[i]-distance[i-1]);
        return Points[i-1]*(1-t)+Points[i]*t;
    }
}

// One grid, six face neighbours. The caller owns the cell lookup and the per-tick budget.
public sealed class AirSearch
{
    static readonly AirCell[] Steps=[new(1,0,0),new(-1,0,0),new(0,1,0),new(0,-1,0),new(0,0,1),new(0,0,-1)];
    public static ReadOnlySpan<AirCell> Directions=>Steps;
    readonly AirCell min,max;
    readonly Func<AirCell,Seal> sample;
    readonly int limit;
    readonly Dictionary<AirCell,int> seen=new();
    readonly List<(AirCell Cell,int Parent,Seal Kind)> cells=new();
    int cursor;
    public AirStatus Status { get; private set; }
    public AirCell Start { get; }
    public int Visited=>cursor;
    public int VolumeCells { get; private set; }
    public AirCell[] Route {get;private set;}=[];
    public int GapIndex {get;private set;}
    public Seal GapKind {get;private set;}
    public bool Unverified {get;private set;}

    // Only step out of the occupied seat itself. Never skip over a neighbouring
    // wall or start in the exterior layer just because the cockpit borders space.
    public static AirCell? BesideSeat(AirCell p,AirCell lo,AirCell hi,AirCell min,AirCell max,Func<AirCell,Seal> sample)
    {
        if(p.X<lo.X||p.Y<lo.Y||p.Z<lo.Z||p.X>hi.X||p.Y>hi.Y||p.Z>hi.Z)return null;
        AirCell? best=null;
        int closest=int.MaxValue;
        foreach(var d in Steps){
            int Next(int v,int step,int a,int b)=>step<0?a-1:step>0?b+1:v;
            AirCell q=new(Next(p.X,d.X,lo.X,hi.X),Next(p.Y,d.Y,lo.Y,hi.Y),Next(p.Z,d.Z,lo.Z,hi.Z));
            if(q.X<=min.X||q.Y<=min.Y||q.Z<=min.Z||q.X>=max.X||q.Y>=max.Y||q.Z>=max.Z)continue;
            int n=Math.Abs(q.X-p.X)+Math.Abs(q.Y-p.Y)+Math.Abs(q.Z-p.Z);
            if(n<closest && sample(q)==Seal.Empty){best=q;closest=n;}
        }
        return best;
    }

    public AirSearch(AirCell start,AirCell min,AirCell max,Func<AirCell,Seal> sample,int limit=240000)
    {
        this.min=min;this.max=max;this.sample=sample;this.limit=limit;Start=start;
        if(!Inside(start)){Status=AirStatus.Outside;return;}
        var kind=sample(start);
        if(kind is not (Seal.Empty or Seal.OpenDoor)){Status=AirStatus.Blocked;return;}
        seen.Add(start,0);cells.Add((start,-1,kind));VolumeCells=1;
    }

    bool Inside(AirCell p)=>p.X>=min.X&&p.X<=max.X&&p.Y>=min.Y&&p.Y<=max.Y&&p.Z>=min.Z&&p.Z<=max.Z;
    public void Advance(int count)
    {
        if(Status!=AirStatus.Running)return;
        while(count-->0&&cursor<cells.Count){
            var parent=cursor++;
            foreach(var step in Steps){
                var p=cells[parent].Cell+step;
                if(!Inside(p)){Finish(parent,p);return;}
                if(seen.ContainsKey(p))continue;
                if(seen.Count>=limit){Status=AirStatus.Limit;return;}
                var kind=sample(p);
                if(kind==Seal.Solid){seen.Add(p,-1);continue;}
                if(kind==Seal.Empty)VolumeCells++;
                seen.Add(p,cells.Count);
                cells.Add((p,parent,kind));
            }
        }
        if(cursor==cells.Count)Status=AirStatus.Enclosed;
    }

    void Finish(int index,AirCell outside)
    {
        var path=new List<AirCell>{outside};
        for(int i=index;i>=0;i=cells[i].Parent){
            if(path.Count>4096){Status=AirStatus.Limit;return;}
            if(cells[i].Kind==Seal.Unverified)Unverified=true;
            path.Add(cells[i].Cell);
        }
        path.Reverse();
        Route=path.ToArray();
        // The grid bounds can extend far beyond the hull. Mark a constriction on
        // the route instead of a point in space at the end of a long antenna.
        if(cells[0].Kind==Seal.OpenDoor){GapIndex=0;GapKind=Seal.OpenDoor;Status=AirStatus.Escape;return;}
        GapIndex=Route.Length-2;
        int best=0;
        for(int i=1;i<Route.Length-1;i++){
            var p=Route[i];
            var kind=cells[seen[p]].Kind;
            if(kind!=Seal.Empty){GapIndex=i;GapKind=kind;break;}
            int score=0;
            foreach(var dir in Steps)
                if(seen.TryGetValue(p+dir,out int n)&&n<0)score++;
            if(score>0&&score>=best){best=score;GapIndex=i;}
        }
        Status=AirStatus.Escape;
    }

    // Preserve the suspected breach even on a straight run.
    public AirCell[] Waypoints()
    {
        if(Route.Length==0)return [];
        var points=new List<AirCell>{Start};
        for(int i=1;i<Route.Length-1;i++)
            if(i==GapIndex||Route[i]-Route[i-1]!=Route[i+1]-Route[i])points.Add(Route[i]);
        points.Add(Route[^1]);
        return points.ToArray();
    }

    // Metres relative to the first cell centre. Keep all bends inside the scanned
    // cell, even when a passage is only one cell wide or turns twice in a row.
    public AirCurve Smooth(Vec offset)
    {
        if(Route.Length==0)return new([],-1);
        static Vec Metres(AirCell d)=>new(.25*d.X,.25*d.Y,.25*d.Z);
        var path=new List<Vec>{offset};
        void Add(Vec p){
            if((path[^1]+p*(-1)).Length>1e-5)path.Add(p);
        }
        void Bend(Vec a,Vec b,Vec c){
            Add(a);
            for(int j=1;j<=6;j++){
                double t=j/6d,u=1-t;
                Add(a*(u*u)+b*(2*u*t)+c*(t*t));
            }
        }
        // Join the first face on its centreline, without doubling back to the
        // starting cell centre when the pilot is already near the exit face.
        var first=Metres(Route[1]-Start);
        if(offset.Length>1e-5)Bend(offset,first*.5,first*.55);
        int gap=0;
        for(int i=1;i<Route.Length-1;i++){
            var p=Metres(Route[i]-Start);
            var incoming=Route[i]-Route[i-1];
            var outgoing=Route[i+1]-Route[i];
            if(incoming!=outgoing){
                Bend(p+Metres(incoming)*(-.42),p,p+Metres(outgoing)*.42);
                if(i==GapIndex)gap=path.Count-4;
            }else if(i==GapIndex){
                Add(p);
                gap=path.Count-1;
            }
        }
        var exit=Metres(Route[^1]-Start);
        Add(exit);
        Add(exit+Metres(Route[^1]-Route[^2])*3);
        return new(path.ToArray(),gap);
    }
}
