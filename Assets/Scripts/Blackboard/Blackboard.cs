using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlackboardSystem
{
    /// <summary>
    /// 黑板键：不可变值类型
    /// 使用 readonly struct 避免作为字典 Key 时产生堆分配
    /// 内部缓存 FNV-1a 哈希值，所有比较操作均基于 int 而非字符串
    /// </summary>
    [Serializable]
    public readonly struct BlackboardKey : IEquatable<BlackboardKey>
    {
        // 原始键名，仅用于调试输出和序列化显示
        private readonly string name;
        
        // 预计算的哈希值，构造时计算一次，后续所有 Equals/GetHashCode 均使用此值
        private readonly int hashedKey;

        public BlackboardKey(string name)
        {
            this.name = name;
            // FNV-1a 是非加密哈希算法，碰撞率极低且计算速度快
            // 适合用作字典键的整数映射
            hashedKey = name.ComputeFNV1aHash();
        }
        
        // 基于哈希值的相等比较，O(1) 复杂度
        public bool Equals(BlackboardKey other) => hashedKey == other.hashedKey;

        // 重写 object.Equals 以支持非泛型集合和反射场景
        public override bool Equals(object obj) => obj is BlackboardKey other && Equals(other);
        
        // 返回预计算哈希，使 BlackboardKey 可作为 Dictionary 的高效键
        public override int GetHashCode() => hashedKey;
        
        // 调试时显示可读的原始名称而非数字哈希
        public override string ToString() => name;
        
        // 运算符重载，支持 == / != 语法
        public static bool operator ==(BlackboardKey lhs, BlackboardKey rhs) => lhs.hashedKey == rhs.hashedKey;
        public static bool operator !=(BlackboardKey lhs, BlackboardKey rhs) => !(lhs == rhs);
    }

    /// <summary>
    /// 黑板条目：泛型包装器
    /// 将任意类型的值与对应的键绑定，同时保留运行时类型信息
    /// </summary>
    [Serializable]
    public class BlackboardEntry<T>
    {
        public BlackboardKey Key { get; }
        public T Value { get; }
        
        // 存储具体泛型类型的 Type 对象
        // 用于调试反射和跨类型校验
        public Type ValueType { get; }
        
        public BlackboardEntry(BlackboardKey key, T value)
        {
            Key = key;
            Value = value;
            ValueType = typeof(T);
        }

        // 条目相等性仅由键决定，与值无关
        // 同一键的新条目会覆盖旧条目
        public override bool Equals(object obj) => obj is BlackboardEntry<T> other && other.Key == Key;
        public override int GetHashCode() => Key.GetHashCode();
    }
    
    /// <summary>
    /// 黑板：AI 系统的共享数据存储
    /// 提供类型安全的读写接口、键注册管理和动作队列
    /// </summary>
    [Serializable]
    public class Blackboard
    {
        // 键注册表：string → BlackboardKey 的映射
        // 确保相同名称始终返回同一个 BlackboardKey 实例
        // 防止因重复构造导致的哈希不一致问题
        private Dictionary<string, BlackboardKey> keyRegistry = new();
        
        // 数据仓库：BlackboardKey → object 的映射
        // 值为 object 是因为黑板需要存储任意类型
        // 实际存储的是 BlackboardEntry<T> 泛型包装器
        private Dictionary<BlackboardKey, object> entries = new();
        
        // 待执行动作队列
        // 允许 AI 节点在决策过程中"登记"动作，由外部系统统一执行
        // 实现了决策与执行的分离
        public List<Action> PassedActions { get; } = new();

        /// <summary>
        /// 向动作队列追加一个待执行委托
        /// </summary>
        public void AddAction(Action action)
        {
            Preconditions.CheckNotNull(action);
            PassedActions.Add(action);
        }
        
        /// <summary>
        /// 清空动作队列，通常在每帧或每个决策周期开始时调用
        /// </summary>
        public void ClearActions() => PassedActions.Clear();

        /// <summary>
        /// 调试方法：遍历所有条目并通过反射提取泛型值进行日志输出
        /// 仅在开发阶段使用，反射开销不影响运行时性能
        /// </summary>
        public void Debug()
        {
            foreach (var entry in entries)
            {
                var entryType = entry.Value.GetType();

                // 检查是否为 BlackboardEntry<> 泛型类型
                if (entryType.IsGenericType && entryType.GetGenericTypeDefinition() == typeof(BlackboardEntry<>))
                {
                    // 通过反射获取 Value 属性（因为 T 在编译期未知）
                    var valueProperty = entryType.GetProperty("Value");
                    if (valueProperty == null) continue;
                    var value = valueProperty.GetValue(entry.Value);
                    UnityEngine.Debug.Log($"Key: {entry.Key}, Value: {value}");
                }
            }
        }
        
        /// <summary>
        /// 类型安全地读取黑板值
        /// 只有当条目存在且泛型类型完全匹配时才返回 true
        /// </summary>
        public bool TryGetValue<T>(BlackboardKey key, out T value)
        {
            // 先按键查找，再检查类型是否匹配
            // is BlackboardEntry<T> 同时完成空检查和类型转换
            if (entries.TryGetValue(key, out var entry) && entry is BlackboardEntry<T> castedEntry)
            {
                value = castedEntry.Value;
                return true;
            }
            
            value = default;
            return false;
        }

        /// <summary>
        /// 写入或覆盖黑板值
        /// 每次写入都创建新的 BlackboardEntry<T> 包装器
        /// </summary>
        public void SetValue<T>(BlackboardKey key, T value)
        {
            entries[key] = new BlackboardEntry<T>(key, value);
        }
        
        /// <summary>
        /// 获取或注册键
        /// 保证同名键全局唯一，避免重复哈希计算
        /// </summary>
        public BlackboardKey GetOrRegisterKey(string keyName)
        {
            Preconditions.CheckNotNull(keyName);

            if (!keyRegistry.TryGetValue(keyName, out BlackboardKey key))
            {
                key = new BlackboardKey(keyName);
                keyRegistry[keyName] = key;
            }
            
            return key;
        }
        
        /// <summary>
        /// 检查某个键是否存在于数据仓库中
        /// </summary>
        public bool ContainsKey(BlackboardKey key) => entries.ContainsKey(key);
        
        /// <summary>
        /// 移除指定键的数据
        /// </summary>
        public void Remove(BlackboardKey key) => entries.Remove(key);
    }
}