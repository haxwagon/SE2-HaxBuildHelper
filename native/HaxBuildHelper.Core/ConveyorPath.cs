namespace HaxBuildHelper.Core;

public sealed record PathBlock(long Id,string Label,bool Tube);
public sealed record ConveyorPath(long Target,string Text,long[] Blocks)
{
    // Entering a new physical block costs one. Internal changes of port cost zero.
    public static ConveyorPath Find<T>(T start,long target,Func<T,PathBlock> describe,
        Func<T,IEnumerable<T>> adjacent) where T:notnull
    {
        var distance=new Dictionary<T,int>{{start,0}};
        var previous=new Dictionary<T,T>();
        var work=new PriorityQueue<T,int>();
        work.Enqueue(start,0);
        while(work.TryDequeue(out var at,out int hops)){
            if(distance[at]!=hops)continue;
            var block=describe(at);
            if(block.Id==target){
                var path=new List<PathBlock>();
                do{
                    var step=describe(at);
                    if(path.Count==0 || path[^1].Id!=step.Id)path.Add(step);
                }while(previous.TryGetValue(at,out at!));
                path.Reverse();
                var labels=new List<string>();
                int tube=0;
                for(int i=0;i<path.Count;i++){
                    var part=path[i];
                    if(i>0 && i<path.Count-1 && part.Tube){tube++;continue;}
                    if(tube>0)labels.Add(tube==1?"1 conveyor":$"{tube} conveyors");
                    tube=0;
                    labels.Add(part.Label);
                }
                return new(target,string.Join("  →  ",labels),path.Select(b=>b.Id).ToArray());
            }
            foreach(var next in adjacent(at)){
                int d=hops+(describe(next).Id==block.Id?0:1);
                if(distance.TryGetValue(next,out int old) && old<=d)continue;
                distance[next]=d;
                previous[next]=at;
                work.Enqueue(next,d);
            }
        }
        return new(target,"No complete physical path found.",[]);
    }
}
