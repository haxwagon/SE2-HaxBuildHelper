namespace HaxBuildHelper.Core;

// Membership in a construct and the ability to transfer through a particular joint
// are separate. Never use a grid pair as permission to cross every link between them.
public sealed class MechanicalScope<TGrid,TBlock> where TGrid:notnull where TBlock:notnull
{
    readonly HashSet<TGrid> grids=new();
    readonly HashSet<(TBlock,TBlock)> bridges=new();
    readonly Queue<TGrid> pending=new();
    public int Count=>grids.Count;
    public void Start(TGrid root)
    {
        pending.Clear();grids.Clear();bridges.Clear();
        grids.Add(root);pending.Enqueue(root);
    }
    public bool Next(out TGrid grid)=>pending.TryDequeue(out grid!);
    public bool Contains(TGrid grid)=>grids.Contains(grid);
    public void Joint(TBlock a,TBlock b,TGrid other,bool connector,bool owned,bool carriesConveyors)
    {
        if(connector || !owned)return;
        if(grids.Add(other))pending.Enqueue(other);
        if(!carriesConveyors)return;
        bridges.Add((a,b));bridges.Add((b,a));
    }
    public bool Allows(TBlock a,TBlock b)=>bridges.Contains((a,b));
}
