// Author: Umo <3356455519@qq.com>

using System.Collections.Generic;
using UnityEngine;

namespace Umo.resource
{
    /// <summary>
    /// 资源缓存条目 — 持有资源引用、引用计数和最后访问时间。
    /// </summary>
    public class ResourceCache
    {
        public UnityEngine.Object Asset;
        public int RefCount;
        public float LastAccessTime;
        public readonly string Path;

        public ResourceCache(string path, Object asset)
        {
            Path = path;
            Asset = asset;
            RefCount = 1;
            LastAccessTime = Time.time;
        }
    }

    /// <summary>
    /// 内部缓存字典管理。
    /// </summary>
    internal class CacheStore
    {
        private readonly Dictionary<string, ResourceCache> _cache = new();

        public ResourceCache Get(string path) => _cache.TryGetValue(path, out var e) ? e : null;

        public void Add(string path, ResourceCache entry) => _cache[path] = entry;

        public bool Remove(string path)
        {
            if (_cache.TryGetValue(path, out var entry))
            {
                if (entry.Asset != null && !(entry.Asset is GameObject))
                    Resources.UnloadAsset(entry.Asset);
                return _cache.Remove(path);
            }
            return false;
        }

        /// <summary> 清理 RefCount=0 且超过 idleSeconds 未访问的条目 </summary>
        public int TrimUnused(float idleSeconds = 60f)
        {
            var toRemove = new List<string>();
            foreach (var kv in _cache)
            {
                if (kv.Value.RefCount <= 0 && Time.time - kv.Value.LastAccessTime > idleSeconds)
                    toRemove.Add(kv.Key);
            }

            foreach (var key in toRemove)
                Remove(key);

            return toRemove.Count;
        }

        public int Count => _cache.Count;

        public void Clear()
        {
            foreach (var kv in _cache)
            {
                if (kv.Value.Asset != null && !(kv.Value.Asset is GameObject))
                    Resources.UnloadAsset(kv.Value.Asset);
            }
            _cache.Clear();
        }
    }
}
