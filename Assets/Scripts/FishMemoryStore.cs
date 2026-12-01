using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Bounded storage with deterministic eviction; callers receive detached copies.
public sealed class FishMemoryStore
{
    readonly List<FishMemory> items = new List<FishMemory>();
    public int Capacity { get; private set; }
    public int Count => items.Count;

    public FishMemoryStore(int capacity = FishMemoryRules.DefaultCapacity) { SetCapacity(capacity); }
    public void SetCapacity(int capacity)
    {
        Capacity = Mathf.Clamp(capacity, 1, FishMemoryRules.HardCapacity);
        Trim();
    }

    public void Add(FishMemory memory)
    {
        if (memory == null || !FishMemoryRules.HasId(memory.memoryId) || !FishMemoryRules.HasId(memory.subjectFishId) ||
            !Enum.IsDefined(typeof(FishMemoryType), memory.type) || items.Any(x => x.memoryId == memory.memoryId)) return;
        var copy = memory.Copy();
        copy.importance = Mathf.Clamp(copy.importance, 0, 10);
        copy.timestampUnixMs = Math.Max(0, copy.timestampUnixMs);
        copy.recallCount = Math.Max(0, copy.recallCount);
        copy.lastRecalledUnixMs = Math.Max(0, copy.lastRecalledUnixMs);
        copy.detail = FishMemoryRules.Small(copy.detail);
        if (float.IsNaN(copy.value) || float.IsInfinity(copy.value)) { copy.value = 0; copy.hasValue = false; }
        items.Add(copy);
        Trim();
    }

    void Trim()
    {
        while (items.Count > Capacity)
        {
            // Protect birth; then prefer low importance, redundant categories, oldest, stable ID.
            var victim = items.OrderBy(x => x.type == FishMemoryType.Born ? 1 : 0)
                .ThenBy(x => x.importance)
                .ThenByDescending(x => items.Count(y => y.type == x.type && y.relatedFishId == x.relatedFishId))
                .ThenBy(x => x.timestampUnixMs).ThenBy(x => x.memoryId, StringComparer.Ordinal).First();
            items.Remove(victim);
        }
    }

    public IReadOnlyList<FishMemory> GetRecentMemories(int count) => Take(Recent(items), count);
    public IReadOnlyList<FishMemory> GetImportantMemories(int count) => Take(items.OrderByDescending(x => x.importance).ThenByDescending(x => x.timestampUnixMs).ThenBy(x => x.memoryId, StringComparer.Ordinal), count);
    public IReadOnlyList<FishMemory> GetMemoriesOfType(FishMemoryType type, int count) => Take(Recent(items.Where(x => x.type == type)), count);
    public IReadOnlyList<FishMemory> GetMemoriesRelatedToFish(string fishId, int count) =>
        Take(Recent(items.Where(x => FishMemoryRules.HasId(fishId) && (x.relatedFishId == fishId || x.secondRelatedFishId == fishId))), count);

    static IOrderedEnumerable<FishMemory> Recent(IEnumerable<FishMemory> source) => source.OrderByDescending(x => x.timestampUnixMs).ThenBy(x => x.memoryId, StringComparer.Ordinal);
    IReadOnlyList<FishMemory> Take(IEnumerable<FishMemory> source, int count) => source.Take(Mathf.Clamp(count, 0, Capacity)).Select(x => x.Copy()).ToList().AsReadOnly();

    // Inspection/retrieval above does not count as recall. Future brains explicitly recall.
    public bool TryRecall(string memoryId, out FishMemory memory)
    {
        var item = items.Find(x => x.memoryId == memoryId);
        memory = null;
        if (item == null) return false;
        if (item.recallCount < int.MaxValue) item.recallCount++;
        item.lastRecalledUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        memory = item.Copy();
        return true;
    }

    public List<FishMemory> Export() => items.Select(x => x.Copy()).ToList();
}
