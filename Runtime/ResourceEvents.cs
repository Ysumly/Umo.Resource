// Author: Umo <3356455519@qq.com>

namespace Umo.resource
{
    /// <summary> 资源加载完成事件 </summary>
    public struct ResourceLoadedEvent
    {
        public string Path;
        public float LoadTime;
    }

    /// <summary> 资源卸载事件 </summary>
    public struct ResourceUnloadedEvent
    {
        public string Path;
    }

    /// <summary> 缓存清理事件 </summary>
    public struct CacheTrimmedEvent
    {
        public int FreedCount;
    }
}
