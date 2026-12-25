// Minimal event host; production geometry, assignments and component bodies are compiled unchanged.
namespace BossMod
{
    public enum Role { None, Tank, Healer, Melee, Ranged }
    public class ConfigNode { public virtual bool IsFieldEnabled(string name) => true; }
    public class GroupAssignmentUnique { public int[] Assignments = []; }
    public enum Waymark { A, B, C, D, N1 }
    public class WaymarkState { public System.Numerics.Vector3? GetFieldMark(int mark) => null; }
    public class TextHints { public void Add(string message,bool warning=true) {} }
    public class Actor(ulong id = 0, uint oid = 0, WPos position = default)
    {
        public ulong InstanceID = id;
        public uint OID = oid;
        public WPos Position = position;
        public HashSet<uint> Statuses = [];
        public object? FindStatus(uint id) => Statuses.Contains(id) ? new object() : null;
    }
    public struct ActorStatus { public uint ID; }
    public struct ActionID { public uint ID; }
    public class ActorCastInfo { public ActionID Action; public float RemainingTime; }
    public class ActorCastEvent { public ActionID Action; }
    public class PartyState
    {
        public const int MaxPartySize = 8;
        public class Member { public ulong ContentId; }
        public Member[] Members = Enumerable.Range(0,8).Select(i=>new Member {ContentId=(ulong)i}).ToArray();
        public int FindSlot(ulong id) => (int)id;
    }
    public class PartyRolesConfig
    {
        public enum Assignment { MT, OT, H1, H2, M1, M2, R1, R2, Unassigned }
        public Assignment this[ulong id] => (Assignment)id;
        public int[] SlotsPerAssignment(PartyState raid) => [0,1,2,3,4,5,6,7];
    }
    public static class Service { public static Configuration Config = new(); }
    public class Configuration
    {
        private static class Entry<T> where T:new() { internal static readonly T Value = new(); }
        public T Get<T>() where T:new() => Entry<T>.Value;
    }
    public static class Utils
    {
        public static T[] GenArray<T>(int n,Func<T> generate) => Enumerable.Range(0,n).Select(_ => generate()).ToArray();
        public static T[] MakeArray<T>(int n, T initial) => Enumerable.Repeat(initial,n).ToArray();
    }
    public static class Colors { public const uint Safe=1,Danger=2; }
    public class Arena
    {
        public WPos Center = new(100,100);
        public List<(WPos Position,float Radius,uint Color)> Drawn = [];
        public void ZoneCircleOutline(WPos p,float r,uint color,float thickness=1)=>Drawn.Add((p,r,color));
    }
    public class BossModule
    {
        public Arena Arena = new();
        public WPos Center => Arena.Center;
        public PartyState Raid = new();
        public readonly WaymarkState Waymarks = new();
        public DateTime FutureTime(double seconds) => Now.AddSeconds(seconds);
        public DateTime Now = new(2026,12,1);
        public T? FindComponent<T>() where T:class => null;
        public DateTime CastFinishAt(ActorCastInfo spell)=>Now.AddSeconds(spell.RemainingTime);
    }
    public class BossComponent(BossModule module)
    {
        protected BossModule Module = module;
        protected BossModule WorldState => Module;
        public virtual void AddHints(int slot,Actor actor,TextHints hints){}
        protected Arena Arena => Module.Arena;
        protected PartyState Raid => Module.Raid;
        public virtual void OnActorCreated(Actor actor){}
        public virtual void OnActorEAnim(Actor actor,uint state){}
        public virtual void OnStatusGain(Actor actor,ref ActorStatus status){}
        public virtual void OnCastStarted(Actor actor,ActorCastInfo spell){}
        public virtual void OnEventCast(Actor actor,ActorCastEvent spell){}
        public virtual void OnMapEffect(byte index,uint state){}
        public virtual void Update(){}
        public virtual void DrawArenaForeground(int slot,Actor actor){}
    }
    public class AOEShapeCircle(float radius) { public bool Check(WPos p,WPos center) => p.InCircle(center,radius); }
}
namespace BossMod.Components
{
    public class GenericAOEs(BossModule module,uint aid=0):BossComponent(module)
    {
        public int NumCasts;
        public struct AOEInstance(AOEShapeCircle shape,WPos origin,Angle rotation=default,DateTime activation=default,ulong actorID=0)
        {
            public DateTime Activation=activation; public AOEShapeCircle Shape=shape; public WPos Origin=origin; public uint Color; public bool Risky; public ulong ActorID=actorID;
            public bool Check(WPos position)=>Shape.Check(position,Origin);
        }
        public virtual ReadOnlySpan<AOEInstance> ActiveAOEs(int slot,Actor actor)=>[];
    }
    public class GenericTowers(BossModule module):BossComponent(module)
    {
        public int NumCasts;
        public struct Tower(WPos position,float radius,int min,int max,BitMask forbiddenSoakers=default,DateTime activation=default,ulong actorID=0)
        {public DateTime Activation=activation;public WPos Position=position;public BitMask ForbiddenSoakers=forbiddenSoakers;public ulong ActorID=actorID;}
        public List<Tower> Towers=[];
    }
}
namespace BossMod.Dawntrail.Ultimate.DMU
{
    public class DMU:BossModule { public Actor BossP2() => new(); }
    class P5ForsakenGround(BossModule module): Components.GenericAOEs(module) {}
    class FellForces {public bool active;public int NumCasts; public int expectedCasts=9;}
    static class DMUShapes { public static AOEShapeCircle Circle8=new(8); }
}
