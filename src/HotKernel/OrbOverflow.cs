using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CombatSolver.HotKernel;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Orbs;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Orbs;

namespace HextechSolverCompat;

internal static partial class HotKernelBridge
{
    // These counters are unused by the pinned Workshop build and travel with every state copy.
    private const int OrbScopeCounter = 59;
    private const int OrbCountCounter = 60;
    private const int OrbCapacityCounter = 61;
    private const int OrbKeyLowCounter = 62;
    private const int OrbKeyHighCounter = 63;
    private const ulong DraftBit = 1UL << 63;

    private static readonly ConditionalWeakTable<CombatState, OrbSnapshots> CombatOrbSnapshots = new();
    private static readonly ConditionalWeakTable<HotCombatRulesSnapshot, OrbSnapshots> RuleOrbSnapshots = new();
    private static readonly ConcurrentDictionary<int, WeakReference<OrbSnapshots>> OrbSnapshotsById = new();
    private static int _nextOrbScope;

    private sealed class OrbSnapshots(int id)
    {
        public int Id { get; } = id;
        public readonly ConcurrentDictionary<ulong, HotOrb[]> Stored = new();
        public long NextDraft;

        public ulong Store(HotOrb[] value)
        {
            if (value.Length == 0)
                return 0;
            ulong hash = 14695981039346656037UL;
            foreach (HotOrb orb in value)
            {
                ulong packed = orb.OrbTypeId | ((ulong)orb.Flags << 8)
                    | ((ulong)(ushort)orb.PassiveVal << 16) | ((ulong)(uint)orb.EvokeVal << 32);
                hash = unchecked((hash ^ packed) * 1099511628211UL);
            }
            hash &= ~DraftBit;
            if (hash == 0)
                hash = 1;
            if (!MemoryMarshal.AsBytes(Stored.GetOrAdd(hash, value).AsSpan()).SequenceEqual(MemoryMarshal.AsBytes(value.AsSpan())))
                throw new InvalidOperationException("Orb overflow snapshot hash collision.");
            return hash;
        }
    }

    private static OrbSnapshots GetOrbSnapshots(in CombatHotState s)
    {
        if (OrbSnapshotsById.TryGetValue(s.Counters[OrbScopeCounter], out var weak)
            && weak.TryGetTarget(out OrbSnapshots? snapshots))
            return snapshots;
        throw new InvalidOperationException("The captured orb queue is unavailable.");
    }

    private static bool UsesOrbOverflow(PowerEffects powers)
        => powers.MadScientist != null || powers.AutomatonContractEntry != null
            || powers.KingForgers?.Effects.Values.Any(forge => forge.Action == ForgeAction.OrbSlot) == true;

    private static IReadOnlyList<OrbModel> GetInlineLiveOrbs(OrbQueue queue)
        => queue.Orbs.Count > HotLimits.MaxOrbs && _capture is { } capture && UsesOrbOverflow(capture.Effects.Powers)
            ? queue.Orbs.Take(HotLimits.MaxOrbs).ToArray()
            : queue.Orbs;

    private static void CaptureOrbOverflow(HotRootBuilder.BuilderContext ctx, ref CombatHotState hot)
    {
        CombatState state = _capture!.State;
        if (state.Players[0].PlayerCombatState?.OrbQueue is not { } queue)
            return;

        OrbSnapshots snapshots = CombatOrbSnapshots.GetValue(state, combat =>
        {
            foreach (var (id, weak) in OrbSnapshotsById)
                if (!weak.TryGetTarget(out _))
                    OrbSnapshotsById.TryRemove(id, out _);
            var created = new OrbSnapshots(Interlocked.Increment(ref _nextOrbScope));
            OrbSnapshotsById[created.Id] = new WeakReference<OrbSnapshots>(created);
            return created;
        });
        hot.Counters[OrbScopeCounter] = snapshots.Id;
        WriteOrbCapacity(ref hot, queue.Capacity);
        WriteOrbCount(ref hot, queue.Orbs.Count);
        if (queue.Orbs.Count <= HotLimits.MaxOrbs)
            return;

        var overflow = new HotOrb[queue.Orbs.Count - HotLimits.MaxOrbs];
        for (int i = 0; i < overflow.Length; i++)
        {
            OrbModel orb = queue.Orbs[i + HotLimits.MaxOrbs];
            overflow[i] = new HotOrb
            {
                OrbTypeId = ctx.EnsureOrbDef(orb),
                PassiveVal = orb is GlassOrb glass ? (short)Math.Clamp((int)glass._passiveVal, 0, short.MaxValue)
                    : (short)orb.PassiveVal,
                EvokeVal = (int)orb.EvokeVal,
            };
        }
        SetOrbKey(ref hot, snapshots.Store(overflow));
    }

    private static void RetainOrbSnapshots(HotRootBundle root)
    {
        if (root.RootState.Counters[OrbScopeCounter] != 0)
            RuleOrbSnapshots.GetValue(root.Rules.RulesSnapshot, _ => GetOrbSnapshots(root.RootState));
    }

    private static int ReadOrbCount(in CombatHotState s)
        => s.Counters[OrbScopeCounter] == 0 ? s.OrbCount : s.Counters[OrbCountCounter];

    private static int ReadOrbCapacity(in CombatHotState s)
        => s.Counters[OrbScopeCounter] == 0 ? s.OrbCapacity : s.Counters[OrbCapacityCounter];

    private static int GetChannelStorageLimit(in CombatHotState s)
        => s.Counters[OrbScopeCounter] == 0 ? HotLimits.MaxOrbs : int.MaxValue;

    private static int IncrementOrbCount(ref CombatHotState s)
    {
        int index = ReadOrbCount(in s);
        WriteOrbCount(ref s, checked(index + 1));
        return index;
    }

    private static void WriteOrbCount(ref CombatHotState s, int count)
    {
        if (s.Counters[OrbScopeCounter] == 0)
        {
            s.OrbCount = (byte)count;
            return;
        }

        int oldCount = s.Counters[OrbCountCounter];
        s.Counters[OrbCountCounter] = count;
        s.OrbCount = (byte)Math.Min(count, HotLimits.MaxOrbs);
        if (count >= oldCount || oldCount <= HotLimits.MaxOrbs)
            return;
        if (count <= HotLimits.MaxOrbs)
        {
            SetOrbKey(ref s, 0);
            return;
        }
        OrbSnapshots snapshots = GetOrbSnapshots(in s);
        HotOrb[] previous = snapshots.Stored[GetOrbKey(in s)];
        SetOrbKey(ref s, snapshots.Store(previous.AsSpan(0, count - HotLimits.MaxOrbs).ToArray()));
    }

    private static void WriteOrbCapacity(ref CombatHotState s, int capacity)
    {
        if (s.Counters[OrbScopeCounter] != 0)
            s.Counters[OrbCapacityCounter] = capacity;
        s.OrbCapacity = (byte)Math.Min(capacity, byte.MaxValue);
    }

    private static ulong GetOrbKey(in CombatHotState s)
        => (uint)s.Counters[OrbKeyLowCounter] | ((ulong)(uint)s.Counters[OrbKeyHighCounter] << 32);

    private static void SetOrbKey(ref CombatHotState s, ulong key)
    {
        s.Counters[OrbKeyLowCounter] = unchecked((int)key);
        s.Counters[OrbKeyHighCounter] = unchecked((int)(key >> 32));
    }

    private static ref readonly HotOrb ReadOrb(in CombatHotState s, int index)
    {
        if (index < HotLimits.MaxOrbs)
            return ref s.Orbs[index];
        return ref GetOrbSnapshots(in s).Stored[GetOrbKey(in s)][index - HotLimits.MaxOrbs];
    }

    private static ref HotOrb ReadMutableOrb(ref CombatHotState s, int index)
        => ref Unsafe.AsRef(in ReadOrb(in s, index));

    private static ref HotOrb WriteOrb(ref CombatHotState s, int index)
    {
        if (index < HotLimits.MaxOrbs)
            return ref s.Orbs[index];

        OrbSnapshots snapshots = GetOrbSnapshots(in s);
        ulong previousKey = GetOrbKey(in s);
        if ((previousKey & DraftBit) != 0)
            throw new InvalidOperationException("Nested writes to the same overflow orb queue.");
        var next = new HotOrb[ReadOrbCount(in s) - HotLimits.MaxOrbs];
        if (previousKey != 0)
            Array.Copy(snapshots.Stored[previousKey], next, Math.Min(snapshots.Stored[previousKey].Length, next.Length));
        ulong draft = DraftBit | (ulong)Interlocked.Increment(ref snapshots.NextDraft);
        snapshots.Stored[draft] = next;
        SetOrbKey(ref s, draft);
        return ref next[index - HotLimits.MaxOrbs];
    }

    private static void SealOrbWrite(ref CombatHotState s)
    {
        ulong key = GetOrbKey(in s);
        if ((key & DraftBit) == 0)
            return;
        OrbSnapshots snapshots = GetOrbSnapshots(in s);
        HotOrb[] draft = snapshots.Stored[key];
        SetOrbKey(ref s, snapshots.Store(draft));
        snapshots.Stored.TryRemove(key, out _);
    }

    private static void AddOrbSlotsWithOverflow(ref CombatHotState s, int amount)
    {
        if (s.Counters[OrbScopeCounter] == 0)
        {
            HotCombatEngine.AddOrbSlots(ref s, amount);
            return;
        }

        if (amount > 0 && !HotCombatEngine.IsOverOrEnding(in s))
            WriteOrbCapacity(ref s, checked(ReadOrbCapacity(in s) + amount));
    }

    private static void RemoveOrbSlotsWithOverflow(ref CombatHotState s, int amount)
    {
        if (s.Counters[OrbScopeCounter] == 0)
        {
            HotCombatEngine.RemoveOrbSlots(ref s, amount);
            return;
        }

        if (amount <= 0)
            return;
        int capacity = Math.Max(0, ReadOrbCapacity(in s) - amount);
        WriteOrbCapacity(ref s, capacity);
        WriteOrbCount(ref s, Math.Min(ReadOrbCount(in s), capacity));
    }
}
