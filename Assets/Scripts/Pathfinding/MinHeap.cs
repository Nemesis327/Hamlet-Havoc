using System.Collections.Generic;

/// <summary>
/// File de priorité minimale (tas binaire) utilisée par FlowField et AStar.
/// À priorité égale, l'élément inséré en premier sort en premier :
/// le résultat est donc toujours le même pour une même carte (déterministe).
/// </summary>
public class MinHeap
{
    private struct Entry
    {
        public int Priority;
        public long Order;
        public int Value;
    }

    private readonly List<Entry> items = new List<Entry>();
    private long insertCounter;

    public int Count => items.Count;

    public void Clear()
    {
        items.Clear();
        insertCounter = 0;
    }

    public void Push(int value, int priority)
    {
        items.Add(new Entry { Priority = priority, Order = insertCounter++, Value = value });
        int i = items.Count - 1;
        while (i > 0)
        {
            int parent = (i - 1) / 2;
            if (!Less(items[i], items[parent])) break;
            Swap(i, parent);
            i = parent;
        }
    }

    /// <summary>Retire l'élément de plus petite priorité.</summary>
    public int Pop(out int priority)
    {
        Entry top = items[0];
        int last = items.Count - 1;
        items[0] = items[last];
        items.RemoveAt(last);

        int i = 0;
        while (true)
        {
            int left = 2 * i + 1;
            int right = left + 1;
            int smallest = i;
            if (left < items.Count && Less(items[left], items[smallest])) smallest = left;
            if (right < items.Count && Less(items[right], items[smallest])) smallest = right;
            if (smallest == i) break;
            Swap(i, smallest);
            i = smallest;
        }

        priority = top.Priority;
        return top.Value;
    }

    private static bool Less(Entry a, Entry b)
    {
        return a.Priority < b.Priority || (a.Priority == b.Priority && a.Order < b.Order);
    }

    private void Swap(int a, int b)
    {
        Entry tmp = items[a];
        items[a] = items[b];
        items[b] = tmp;
    }
}
