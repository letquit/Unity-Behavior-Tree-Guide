using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlackboardSystem
{
    /// <summary>
    /// 黑板数据资产：AI 配置的持久化载体
    /// 作为 ScriptableObject，可在多个 NPC 间共享，支持热重载和版本控制
    /// </summary>
    [CreateAssetMenu(fileName = "New BlackboardData", menuName = "Blackboard/Blackboard Data")]
    public class BlackboardData : ScriptableObject
    {
        // 所有键值对的配置列表
        // 由自定义 Editor (BlackboardDataEditor) 渲染为表格视图
        public List<BlackboardEntryData> entries = new();
        
        /// <summary>
        /// 将静态配置批量注入到运行时黑板中
        /// 通常在 NPC 初始化时调用一次，完成配置的实例化
        /// </summary>
        public void SetValuesOnBlackboard(Blackboard blackboard)
        {
            foreach (var entry in entries)
            {
                entry.SetValueOnBlackboard(blackboard);
            }
        }
    }

    /// <summary>
    /// 单条黑板条目：封装了键名、类型标记和异构值
    /// 实现 ISerializationCallbackReceiver 以修复 Unity 序列化的类型丢失问题
    /// </summary>
    [Serializable]
    public class BlackboardEntryData : ISerializationCallbackReceiver
    {
        public string keyName;
        
        // 显式的类型枚举标记
        // Unity 无法序列化 C# Type，必须用枚举替代以支持编辑器下拉选择
        public AnyValue.ValueType valueType;
        
        // 实际存储的值（联合体结构）
        public AnyValue value;

        /// <summary>
        /// 将本条目的值写入运行时黑板
        /// 使用静态分发表替代 switch/if-else，O(1) 查找且无 GC 分配
        /// </summary>
        public void SetValueOnBlackboard(Blackboard blackboard)
        {
            var key = blackboard.GetOrRegisterKey(keyName);
            // ⚠️ 注意：此处读取的是 value.type 而非 valueType
            // 依赖 OnAfterDeserialize 保证两者同步
            setValueDispatchTable[value.type](blackboard, key, value);
        }
        
        /// <summary>
        /// 类型分发调度表（静态只读）
        /// 将枚举映射到具体的泛型 SetValue<T> 调用
        /// 避免了运行时的反射或装箱拆箱开销
        /// </summary>
        private static Dictionary<AnyValue.ValueType, Action<Blackboard, BlackboardKey, AnyValue>>
            setValueDispatchTable = new()
            {
                { AnyValue.ValueType.Int,    (bb, k, v) => bb.SetValue<int>(k, v) },
                { AnyValue.ValueType.Float,  (bb, k, v) => bb.SetValue<float>(k, v) },
                { AnyValue.ValueType.Bool,   (bb, k, v) => bb.SetValue<bool>(k, v) },
                { AnyValue.ValueType.String, (bb, k, v) => bb.SetValue<string>(k, v) },
                { AnyValue.ValueType.Vector3,(bb, k, v) => bb.SetValue<Vector3>(k, v) },
            };
        
        // 序列化前无需额外处理
        public void OnBeforeSerialize() { }
        
        /// <summary>
        /// 反序列化后修复类型标记
        /// 
        /// 🔑 关键机制：Unity 序列化 AnyValue struct 时只保存各字段原始值，
        ///    不会自动恢复 type 枚举。此回调确保从磁盘加载后 type 与 valueType 一致。
        ///    若缺少此步，SetValueOnBlackboard 中的分发表查找将使用默认值(Int=0)，
        ///    导致所有非 Int 类型的配置被错误地当作 int 写入黑板。
        /// </summary>
        public void OnAfterDeserialize() => value.type = valueType;
    }

    /// <summary>
    /// 异构值容器：模拟 C/C++ union 的行为
    /// 
    /// 设计动机：Unity 的序列化系统不支持接口、抽象类或 object 类型，
    /// 也无法直接序列化泛型字段。此结构体将所有可能的类型平铺为独立字段，
    /// 配合 type 标记实现"同一字段存储不同类型"的效果。
    /// 
    /// ⚠️ 内存代价：每个实例占用所有字段之和（约 4+4+1+~24+12 ≈ 45 bytes），
    ///    而非仅占用当前类型的大小。这是为兼容 Unity 序列化付出的空间换时间成本。
    /// </summary>
    [Serializable]
    public struct AnyValue
    {
        public enum ValueType { Int, Float, Bool, String, Vector3 }
        
        // 类型标记，决定下方哪个字段是"有效值"
        public ValueType type;
        
        // ─── 联合存储区 ───
        // 所有字段同时存在，但只有 type 指向的那个字段包含有意义的值
        public int intValue;
        public float floatValue;
        public bool boolValue;
        public string stringValue;   // 引用类型，未使用时为 null，不占额外堆内存
        public Vector3 vector3Value;
        
        // 扩展新类型时需同步修改三处：
        // 1. 此处添加字段
        // 2. setValueDispatchTable 添加分发条目
        // 3. BlackboardDataEditor 的 switch 添加绘制分支

        // ─── 隐式转换运算符 ───
        // 允许写 `int x = anyValue;` 而非 `anyValue.ConvertValue<int>()`
        // 提升运行时读取黑板值的代码可读性
        public static implicit operator int(AnyValue value) => value.ConvertValue<int>();
        public static implicit operator float(AnyValue value) => value.ConvertValue<float>();
        public static implicit operator bool(AnyValue value) => value.ConvertValue<bool>();
        public static implicit operator string(AnyValue value) => value.ConvertValue<string>();
        public static implicit operator Vector3(AnyValue value) => value.ConvertValue<Vector3>();

        /// <summary>
        /// 通用类型转换核心
        /// 根据运行时 type 标记选择正确的源字段，再转换为泛型 T
        /// </summary>
        private T ConvertValue<T>()
        {
            return type switch
            {
                ValueType.Int    => AsInt<T>(intValue),
                ValueType.Float  => AsFloat<T>(floatValue),
                ValueType.Bool   => AsBool<T>(boolValue),
                // String 和 Vector3 无法用 AsXxx 模式优化（非基元类型），
                // 只能通过双重转型绕过泛型约束
                ValueType.String => (T)(object)stringValue,
                ValueType.Vector3=> (T)(object)vector3Value,
                
                _ => throw new NotSupportedException($"Not supported value type: {typeof(T)}")
            };
        }
        
        // ─── 零装箱泛型转换辅助方法 ───
        // 
        // 问题背景：在泛型方法中直接 `(T)(object)intValue` 会对值类型产生装箱+拆箱
        // 解决方案：利用模式匹配 `value is T correctType`，JIT 会在特化时消除装箱
        //          当 T=int 时，编译器生成等效于 `return value;` 的代码，零开销
        //          当 T≠int 时，返回 default(T) 而非抛异常，提供安全的降级行为
        
        T AsBool<T>(bool value) => typeof(T) == typeof(bool) && value is T correctType ? correctType : default;
        T AsInt<T>(int value)   => typeof(T) == typeof(int)   && value is T correctType ? correctType : default;
        T AsFloat<T>(float value)=> typeof(T)== typeof(float) && value is T correctType ? correctType : default;
    }
}