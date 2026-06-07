# Umo Resource Manager (com.umo.resource)

## 概述

资源管理器，提供同步/异步加载、引用计数缓存和自动释放。与 ManagerHub 集成，作为 Pri=25 的管理器自动注册。

## 核心类

| 类 | 说明 |
|---|---|
| `ResourceManager` | 资源管理器 — PersistentMonoSingleton + IManager |
| `ResourceCache` | 缓存条目 — 资源引用 + RefCount + 最后访问时间 |

## 使用方式

```csharp
using Umo.resource;

// 同步加载（带缓存，命中缓存 RefCount+1）
var prefab = ResourceManager.Instance.Load<GameObject>("Prefabs/Player");

// 异步加载
var sprite = await ResourceManager.Instance.LoadAsync<Sprite>("Sprites/Icon");

// 引用计数
ResourceManager.Instance.Retain("Prefabs/Player");  // RefCount+1
ResourceManager.Instance.Release("Prefabs/Player"); // RefCount-1，0 后自动清理

// 强制卸载
ResourceManager.Instance.Unload("Prefabs/Player");

// 清理超时缓存
int freed = ResourceManager.Instance.TrimCache();

// 全局卸载未使用资源
ResourceManager.Instance.UnloadUnused();
```

## 事件

- `ResourceLoadedEvent` — `string Path, float LoadTime`
- `ResourceUnloadedEvent` — `string Path`
- `CacheTrimmedEvent` — `int FreedCount`

## 依赖

- `com.umo.core` >= 0.3.0
