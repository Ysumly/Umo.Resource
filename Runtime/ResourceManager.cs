// Author: Umo <3356455519@qq.com>
// 生产级资源管理器 — 同步/异步加载、引用计数缓存、自动释放

using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Umo.Core.Singlenton;
using Umo.Core.Managers;
using Umo.Core.Events;
using UnityEngine;
using Umo.Core.Log;

namespace Umo.resource
{
    /// <summary>
    /// 资源管理器。Priority=25，在 SceneManager(20) 之后、SaveManager(30) 之前初始化。
    /// 提供同步/异步加载、引用计数缓存和自动释放。
    ///
    /// 使用方式：
    /// <code>
    ///   var prefab = ResourceManager.Instance.Load&lt;GameObject&gt;("Prefabs/Player");
    ///   var sprite = await ResourceManager.Instance.LoadAsync&lt;Sprite&gt;("Sprites/Icon");
    ///   ResourceManager.Instance.Release("Prefabs/Player");
    /// </code>
    /// </summary>
    [Manager(Priority = 25, Tag = "Core")]
    public class ResourceManager : PersistentMonoSingleton<ResourceManager>, IManager
    {
        // ===== IManager 实现 =====
        public ManagerState State { get; private set; } = ManagerState.Uninitialized;
        public int Priority => 25;
        public IReadOnlyList<Type> Dependencies => new[] { typeof(ManagerEventBus) };

        public void Initialize()
        {
            State = ManagerState.Initializing;
            _eventBus = ManagerHub.Instance.Get<ManagerEventBus>();
            LogUtil.Info("[ResourceManager] 资源管理器初始化完成");
            State = ManagerState.Initialized;
        }

        public void PostInitialize()
        {
            State = ManagerState.PostInitializing;
            LogUtil.Info("[ResourceManager] 后初始化完成");
            State = ManagerState.Ready;
        }

        public void OnReady()
        {
            LogUtil.Info($"[ResourceManager] 就绪 ✓ — 缓存条目: {_store.Count}");
        }

        public void Shutdown()
        {
            State = ManagerState.Disposing;
            _store.Clear();
            LogUtil.Info("[ResourceManager] 资源管理器关闭 — 全部缓存已清理");
            State = ManagerState.Disposed;
        }

        // ===== 私有字段 =====
        private readonly CacheStore _store = new();
        private ManagerEventBus _eventBus;

        [Header("缓存设置"), SerializeField, Tooltip("空闲资源保留时间（秒）")]
        private float _cacheIdleRetention = 120f;

        [SerializeField, Tooltip("缓存最大条目数（0=无限制）")]
        private int _maxCacheEntries;

        // ===== 同步加载 =====

        /// <summary>
        /// 同步加载资源（带缓存）。适用小资源或已预加载的场景。
        /// </summary>
        public T Load<T>(string path) where T : UnityEngine.Object
        {
            var entry = _store.Get(path);
            if (entry != null)
            {
                entry.RefCount++;
                entry.LastAccessTime = Time.time;
                LogUtil.Debug($"[ResourceManager] 缓存命中: {path} (RefCount={entry.RefCount})");
                return entry.Asset as T;
            }

            var sw = System.Diagnostics.Stopwatch.StartNew();
            var asset = Resources.Load<T>(path);
            sw.Stop();

            if (asset == null)
            {
                LogUtil.Error($"[ResourceManager] 加载失败: {path}");
                return null;
            }

            _store.Add(path, new ResourceCache(path, asset));
            _eventBus?.Publish(new ResourceLoadedEvent { Path = path, LoadTime = sw.ElapsedMilliseconds / 1000f });

            LogUtil.Info($"[ResourceManager] 加载: {path} ({sw.ElapsedMilliseconds}ms)");
            return asset;
        }

        // ===== 异步加载 =====

        /// <summary>
        /// 异步加载资源（协程 + Task）。大资源推荐。
        /// </summary>
        public Task<T> LoadAsync<T>(string path) where T : UnityEngine.Object
        {
            var tcs = new TaskCompletionSource<T>();
            StartCoroutine(LoadAsyncRoutine(path, tcs));
            return tcs.Task;
        }

        private IEnumerator LoadAsyncRoutine<T>(string path, TaskCompletionSource<T> tcs) where T : UnityEngine.Object
        {
            // 先查缓存
            var entry = _store.Get(path);
            if (entry != null)
            {
                entry.RefCount++;
                entry.LastAccessTime = Time.time;
                // 注意：异步加载时也可能命中缓存（如果之前已同步加载过），此时直接返回缓存结果。
                tcs.SetResult(entry.Asset as T);
                yield break;
            }

            var sw = System.Diagnostics.Stopwatch.StartNew();
            var request = Resources.LoadAsync<T>(path);
            // 等待加载完成
            yield return request;

            sw.Stop();
            var asset = request.asset as T;
            // 注意：异步加载失败时 request.asset 可能为 null。
            if (asset == null)
            {
                LogUtil.Error($"[ResourceManager] 异步加载失败: {path}");
                tcs.SetResult(null);
                yield break;
            }
            // 加载成功，加入缓存
            _store.Add(path, new ResourceCache(path, asset));
            _eventBus?.Publish(new ResourceLoadedEvent { Path = path, LoadTime = sw.ElapsedMilliseconds / 1000f });

            LogUtil.Info($"[ResourceManager] 异步加载: {path} ({sw.ElapsedMilliseconds}ms)");
            tcs.SetResult(asset);
        }

        // ===== 引用计数 =====

        /// <summary>
        /// 增加资源引用计数（Retain）。与 Release 配对使用。
        /// </summary>
        public void Retain(string path)
        {
            var entry = _store.Get(path);
            if (entry != null)
            {
                entry.RefCount++;
                entry.LastAccessTime = Time.time;
            }
        }

        /// <summary>
        /// 减少资源引用计数。RefCount≤0 时标记为可释放。
        /// </summary>
        public void Release(string path)
        {
            var entry = _store.Get(path);
            if (entry != null)
            {
                entry.RefCount = Math.Max(0, entry.RefCount - 1);
                entry.LastAccessTime = Time.time;

                if (entry.RefCount <= 0)
                    LogUtil.Debug($"[ResourceManager] {path} RefCount=0 — 等待自动清理");
            }
        }

        /// <summary>
        /// 强制卸载指定资源（忽略引用计数）。
        /// </summary>
        public void Unload(string path)
        {
            if (_store.Remove(path))
            {
                _eventBus?.Publish(new ResourceUnloadedEvent { Path = path });
                LogUtil.Info($"[ResourceManager] 卸载: {path}");
            }
        }

        /// <summary>
        /// 清理 RefCount=0 且超时的缓存条目。
        /// </summary>
        public int TrimCache()
        {
            var freed = _store.TrimUnused(_cacheIdleRetention);
            if (freed > 0)
            {
                _eventBus?.Publish(new CacheTrimmedEvent { FreedCount = freed });
                LogUtil.Info($"[ResourceManager] 缓存清理: {freed} 条目");
            }
            return freed;
        }

        /// <summary>
        /// 调用 Resources.UnloadUnusedAssets（异步，耗时操作）。
        /// </summary>
        public void UnloadUnused()
        {
            StartCoroutine(UnloadUnusedRoutine());
        }

        private IEnumerator UnloadUnusedRoutine()
        {
            var op = Resources.UnloadUnusedAssets();
            yield return op;
            LogUtil.Info("[ResourceManager] UnloadUnusedAssets 完成");
        }

        /// <summary> 缓存条目数 </summary>
        public int CacheCount => _store.Count;
    }
}
