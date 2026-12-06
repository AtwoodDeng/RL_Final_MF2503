// ============================================================================
// 空命名空间垫片（Core 程序集侧）
// Core 源码中残留的 using 指令（无实际类型引用），用空命名空间闭合编译。
// 注意：空命名空间不产生元数据，必须在使用方所在程序集内声明，
// 故与 UnityEngineShim.cs 中 framework 侧的同名声明并存（合法，命名空间跨程序集合并）。
// ============================================================================

namespace Spine { }
namespace DG.Tweening.Plugins.Options { }
namespace Battle { }
namespace UnityEngine.EventSystems { }
