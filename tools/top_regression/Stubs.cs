// Only the game/config/rendering host is stubbed; the test runner extracts production methods.
using System.Runtime.InteropServices;
namespace BossMod
{
    public class ConfigNode { public virtual bool IsFieldEnabled(string fieldName) => true; }
    public sealed class ArcList(WPos center, float radius)
    {
        public WPos Center = center;
        public ArcList Forbidden => throw new NotSupportedException("NAUR arc calculations require the game host");
        public List<(float min,float max)> Segments => throw new NotSupportedException();
        public void Clear() => throw new NotSupportedException();
        public void ForbidArc(Angle left, Angle right) => throw new NotSupportedException();
    }
    public static class ArrayListWrapper<T> { public static T[] Wrap(T[] values) => values; }
    public class Actor(ulong id = 0, WPos position = default)
    {
        public ulong InstanceID = id;
        public uint OID;
        public ModelStateInfo ModelState;
        public List<ActorStatus> Statuses = [];
        public ActorStatus? FindStatus<T>(T status) where T:Enum
        {
            uint id=Convert.ToUInt32(status);
            foreach(var s in Statuses) if(s.ID==id)return s;
            return null;
        }
        public WPos Position = position;
        public WDir DirectionTo(WPos p) => (p - Position).Normalized();
        public Angle AngleTo(Actor a) => Angle.FromDirection(a.Position - Position);
        public Angle Rotation;
        public string Name = "Test player";
    }
    public struct ModelStateInfo { public byte ModelState; }
    public struct ActorStatus { public uint ID; public ushort Extra; public DateTime ExpireAt; }
    public struct ActionID { public uint ID; }
    public class ActorCastInfo { public ActionID Action; public float RemainingTime=10; public Angle Rotation; }
    public class ActorCastEvent { public ActionID Action; public ulong MainTargetID; }
    public struct ActorTetherInfo { public uint ID; public ulong Target; }
    public class ActorCollection(PartyState party) { public Actor? Find(ulong id) => party.Actors.FirstOrDefault(a=>a.InstanceID==id); }
    public class Event<T> { public void Fire(T value) {} }
    public class ReplayRecorder
    {
        public class Output
        {
            public Output EmitFourCC(ReadOnlySpan<byte> code) => this;
            public Output Emit(byte value) => this;
            public Output Emit(System.Numerics.Vector3 value) => this;
            public Output EmitActor(ulong value) => this;
        }
    }
    public class WorldState(PartyState party)
    {
        public ActorCollection Actors = new(party);
        public WaymarkState Waymarks = new();
        public DateTime CurrentTime = new(2026,12,6);
        public DateTime FutureTime(double seconds) => CurrentTime.AddSeconds(seconds);
        public abstract class Operation
        {
            protected abstract void Exec(WorldState world);
            public abstract void Write(ReplayRecorder.Output output);
            public void Execute(WorldState world) => Exec(world);
        }
        public void Execute(Operation operation) => operation.Execute(this);
    }
    public class PartyState
    {
        public const int MaxPartySize = 8;
        public class Member { public ulong ContentId; }
        public Member[] Members = Enumerable.Range(0,8).Select(i => new Member { ContentId = (ulong)i }).ToArray();
        public int FindSlot(ulong id) => Array.FindIndex(Actors, actor => actor.InstanceID == id);
        public readonly Actor[] Actors = Enumerable.Range(0,8).Select(i=>new Actor((ulong)i)).ToArray();
        public Actor? this[int slot] => slot is >=0 and <8 ? Actors[slot] : null;
        public Actor[] WithoutSlot(bool a,bool b,bool c) => Actors;
        public List<(int,Actor)> WithSlot(bool a,bool b,bool c) => Actors.Select((actor,slot)=>(slot,actor)).ToList();
    }
    public class PartyRolesConfig
    {
        public enum Assignment { MT, OT, H1, H2, M1, M2, R1, R2, Unassigned }
        public int[] Slots = [5,2,7,1,6,0,4,3];
        public int[] SlotsPerAssignment(PartyState party) => Slots;
        public Assignment[] AssignmentsPerSlot(PartyState party)
        {
            if (Slots.Length != 8) return [];
            var result = new Assignment[8];
            for (int role=0; role<8; ++role) result[Slots[role]] = (Assignment)role;
            return result;
        }
    }
    public static class Service { public static Configuration Config = new(); }
    public class Configuration
    {
        private readonly Dictionary<Type,object> _values = [];
        public T Get<T>() where T:new()
        {
            if (!_values.TryGetValue(typeof(T), out var value)) _values[typeof(T)] = value = new T();
            return (T)value;
        }
    }
    public static class Utils
    {
        public static T[] GenArray<T>(int count,Func<T> gen) => Enumerable.Range(0,count).Select(_ => gen()).ToArray();
        public static Actor[] ClockOrder(this Actor[] actors, Actor actor, WPos center, bool cw) => throw new NotSupportedException();
        public static void Swap<T>(ref T a,ref T b) => (a,b)=(b,a);
        public static T[] MakeArray<T>(int count, T initial) => Enumerable.Repeat(initial,count).ToArray();
    }
    public static class Extensions
    {
        public static IEnumerable<Actor> InShape(this Actor[] actors,AOEShape shape,WPos origin,Angle rotation) => actors.Where(a=>shape.Check(a.Position,origin,rotation));
        public static (int,Actor?) Closest(this List<(int slot,Actor actor)> party,WPos position)
        {
            var p=party.MinBy(p=>(p.actor.Position-position).LengthSq());
            return (p.slot,p.actor);
        }
        public static Span<T> AsSpan<T>(this List<T> list) => CollectionsMarshal.AsSpan(list);
        public static ref T Ref<T>(this List<T> list,int index) => ref CollectionsMarshal.AsSpan(list)[index];
        public static BitMask Mask(this List<(int slot,Actor actor)> party)
        {
            BitMask result=default;foreach(var p in party)result.Set(p.slot);return result;
        }
    }
    public static class Colors { public const uint Safe=1,SafeFromAOE=2; }
    public abstract class AOEShape
    {
        public abstract bool Check(WPos position,WPos origin,Angle rotation);
        public void Draw(Arena arena,WPos origin,Angle rotation) {}
    }
    public class AOEShapeRect(float front,float halfWidth,float back=0) : AOEShape
    {
        public override bool Check(WPos position,WPos origin,Angle rotation) => position.InRect(origin,rotation,front,back,halfWidth);
    }
    public class AOEShapeCross(float length,float halfWidth) : AOEShape
    {
        public override bool Check(WPos position,WPos origin,Angle rotation) => position.InCross(origin,rotation,length,halfWidth);
    }
    public struct AOEInstance
    {
        public AOEShape Shape;
        public WPos Origin;
        public Angle Rotation;
        public DateTime Activation;
        public AOEInstance(AOEShape shape,WPos origin,Angle rotation,DateTime activation) { Shape=shape;Origin=origin;Rotation=rotation;Activation=activation; }
        public readonly bool Check(WPos position) => Shape.Check(position,Origin,Rotation);
    }
    public class Arena
    {
        public WPos Center = new(100,100);
        public List<WPos> Drawn = [];
        public void AddLine(WPos a,WPos b,uint color=0) {}
        public void ZoneCircleOutline(WPos position,float radius,uint color) => Drawn.Add(position);
    }
    public class BossModule
    {
        public List<BossComponent> Components = [];
        public T? FindComponent<T>() where T:BossComponent => Components.OfType<T>().FirstOrDefault();
        public Arena Arena = new();
        public PartyState Raid = new();
        private WorldState? _worldState;
        public WorldState WorldState => _worldState ??= new(Raid);
        public Actor PrimaryActor = new(99,new(100,100));
        public DateTime CastFinishAt(ActorCastInfo spell,double delay=0) => new DateTime(2026,12,1).AddSeconds(spell.RemainingTime+delay);
    }
    public class GlobalHints { public void Add(string text) {} }
    public class TextHints
    {
        public List<(string Text,bool Warning)> Entries=[];
        public void Add(string text,bool warning=true) => Entries.Add((text,warning));
    }
    public class MovementHints { public void Add(WPos from,WPos to,uint color) {} }
    public class AIHints
    {
        public enum PredictedDamageType { Raidwide }
        public record Damage(BitMask Targets,DateTime Time,PredictedDamageType Type);
        public List<Damage> PredictedDamage=[];
        public List<(Angle center,Angle halfWidth,DateTime activation)> ForbiddenDirections=[];
    }
    public class AOEShapeCone(float radius,Angle halfAngle)
    {
        public bool Check(WPos position,WPos origin,Angle rotation)
        {
            var delta=position-origin;
            return delta.LengthSq()<=radius*radius && delta.Normalized().Dot(rotation.ToDirection())>=MathF.Cos(halfAngle.Rad)-0.00001f;
        }
        public void Draw(Arena arena,WPos position,Angle rotation,uint color) {}
        public void Outline(Arena arena,WPos position,Angle rotation) {}
    }
    public class BossComponent(BossModule module)
    {
        protected BossModule Module = module;
        protected Arena Arena => Module.Arena;
        protected PartyState Raid => Module.Raid;
        protected WorldState WorldState => Module.WorldState;
        protected void ReportError(string error) => throw new Exception(error);
        public enum PlayerPriority { Irrelevant, Danger, Normal, Interesting }
        public virtual void Update() {}
        public virtual void OnActorCreated(Actor actor) {}
        public virtual void OnTethered(Actor actor,in ActorTetherInfo tether) {}
        public virtual void OnUntethered(Actor actor,in ActorTetherInfo tether) {}
        public virtual void OnEventCast(Actor actor,ActorCastEvent spell) {}
        public virtual void OnActorPlayActionTimelineEvent(Actor actor,ushort id) {}
        public virtual void AddGlobalHints(Actor actor,GlobalHints hints) {}
        public virtual void AddHints(int slot,Actor actor,TextHints hints) {}
        public virtual PlayerPriority CalcPriority(int slot,Actor pc,int playerSlot,Actor player,ref uint customColor) => PlayerPriority.Normal;
        public virtual void OnStatusGain(Actor actor,ref ActorStatus status) {}
        public virtual void OnEventIcon(Actor actor,uint iconID,ulong targetID) {}
        public virtual void DrawArenaForeground(int slot,Actor actor) {}
        public virtual void DrawArenaBackground(int slot,Actor actor) {}
        public virtual void OnCastStarted(Actor actor,ActorCastInfo spell) {}
        public virtual void AddMovementHints(int slot,Actor actor,MovementHints hints) {}
        public virtual void AddAIHints(int slot,Actor actor,PartyRolesConfig.Assignment role,AIHints hints) {}
    }
}

namespace BossMod.Components
{
    public class UniformStackSpread(BossModule module,float stackRadius,float spreadRadius) : BossComponent(module)
    {
        public List<Actor> Spreads=[];
        public void AddSpreads(IEnumerable<Actor> targets,DateTime activation=default) => Spreads.AddRange(targets);
    }
    public class BaitAwayTethers(BossModule module,float radius,uint tetherID,uint aid,double activationDelay=0) : BossComponent(module)
    {
        public record Bait(Actor Source,Actor Target);
        public List<Bait> CurrentBaits=[];
        public BitMask ForbiddenPlayers;
        public int NumCasts;
        public bool IsBaitTarget(Actor actor) => CurrentBaits.Any(b=>b.Target==actor);
    }

    public class GenericAOEs(BossModule module) : BossComponent(module)
    {
        public int NumCasts;
        public virtual ReadOnlySpan<AOEInstance> ActiveAOEs(int slot,Actor actor) => [];
    }
    public class GenericRotatingAOE(BossModule module) : GenericAOEs(module)
    {
        public record Sequence(AOEShape Shape,WPos Origin,Angle Direction,Angle Increment,DateTime Activation,double Interval,int Count,int Preview);
        public List<Sequence> Sequences=[];
        protected void AdvanceSequence(int index,DateTime time) => ++NumCasts;
    }
    public class GenericTowers(BossModule module) : BossComponent(module)
    {
        public struct Tower(WPos position,float radius,int min,int max,DateTime activation=default)
        {
            public WPos Position=position;
            public float Radius=radius;
            public int MinSoakers=min,MaxSoakers=max;
            public DateTime Activation=activation;
            public BitMask ForbiddenSoakers;
        }
        public List<Tower> Towers=[];
        public int NumCasts;
    }
}
