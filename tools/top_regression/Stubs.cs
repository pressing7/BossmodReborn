// Only the game/config/rendering host is stubbed; the test runner extracts production methods.
using System.Runtime.InteropServices;
namespace BossMod
{
    public class Actor(ulong id = 0, WPos position = default)
    {
        public ulong InstanceID = id;
        public WPos Position = position;
        public Angle Rotation;
        public string Name = "Test player";
    }
    public struct ActorStatus { public uint ID; }
    public class PartyState
    {
        public const int MaxPartySize = 8;
        public class Member { public ulong ContentId; }
        public Member[] Members = Enumerable.Range(0,8).Select(i => new Member { ContentId = (ulong)i }).ToArray();
        public int FindSlot(ulong id) => (int)id;
        public Actor? this[int slot] => slot is >=0 and <8 ? new Actor((ulong)slot) : null;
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
        public static T[] MakeArray<T>(int count, T initial) => Enumerable.Repeat(initial,count).ToArray();
    }
    public static class Extensions
    {
        public static ref T Ref<T>(this List<T> list,int index) => ref CollectionsMarshal.AsSpan(list)[index];
    }
    public static class Colors { public const uint Safe=1; }
    public struct AOEInstance { public Angle Rotation; }
    public class Arena
    {
        public WPos Center = new(100,100);
        public List<WPos> Drawn = [];
        public void ZoneCircleOutline(WPos position,float radius,uint color) => Drawn.Add(position);
    }
    public class BossModule
    {
        public Arena Arena = new();
        public PartyState Raid = new();
        public Actor PrimaryActor = new(99,new(100,100));
    }
    public class TextHints { public void Add(string text,bool warning=true) {} }
    public class BossComponent(BossModule module)
    {
        protected BossModule Module = module;
        protected Arena Arena => Module.Arena;
        protected PartyState Raid => Module.Raid;
        public enum PlayerPriority { Irrelevant, Danger, Normal }
        public virtual void AddHints(int slot,Actor actor,TextHints hints) {}
        public virtual PlayerPriority CalcPriority(int slot,Actor pc,int playerSlot,Actor player,ref uint customColor) => PlayerPriority.Normal;
        public virtual void OnStatusGain(Actor actor,ref ActorStatus status) {}
        public virtual void OnEventIcon(Actor actor,uint iconID,ulong targetID) {}
        public virtual void DrawArenaForeground(int slot,Actor actor) {}
    }
}
