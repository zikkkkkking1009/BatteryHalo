using System;
using System.Collections.Generic;

namespace MyFinderBattery
{
    // 稳定合并器：单次扫描漏读时不立刻移除设备，避免卡片闪烁
    // 空结果也走相同的 miss 规则，防止偶发整体超时导致全部设备瞬时消失
    public class StableMerger
    {
        private class Entry
        {
            public DeviceInfo Device;
            public int Miss;
        }

        private readonly object sync = new object();
        private readonly Dictionary<string, Entry> cache =
            new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);

        public List<DeviceInfo> Merge(List<DeviceInfo> fresh)
        {
            lock (sync)
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (fresh != null)
                {
                    foreach (var d in fresh)
                    {
                        if (d == null || string.IsNullOrEmpty(d.Id)) continue;
                        var copy = d.Clone();
                        copy.IsStale = false;
                        cache[copy.Id] = new Entry { Device = copy, Miss = 0 };
                        seen.Add(copy.Id);
                    }
                }

                var drop = new List<string>();
                foreach (var kv in cache)
                {
                    if (seen.Contains(kv.Key)) continue;

                    kv.Value.Miss++;
                    if (kv.Value.Miss >= 2)
                    {
                        drop.Add(kv.Key);
                    }
                    else
                    {
                        kv.Value.Device.IsStale = true;
                    }
                }

                foreach (var key in drop) cache.Remove(key);

                var result = new List<DeviceInfo>(cache.Count);
                foreach (var kv in cache)
                {
                    result.Add(kv.Value.Device.Clone());
                }

                result.Sort(delegate(DeviceInfo a, DeviceInfo b)
                {
                    if (a.Priority != b.Priority) return a.Priority.CompareTo(b.Priority);
                    return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
                });

                return result;
            }
        }
    }
}
