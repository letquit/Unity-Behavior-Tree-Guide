using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace Pathfinding.BehaviourTrees
{
    /// <summary>
    /// 重复执行子节点直到返回 Success
    /// 与 UntilFail 对称，常用于"重试直到成功"场景
    /// </summary>
    public class UntilSuccess : Node
    {
        public UntilSuccess(string name) : base(name) { }

        public override Status Process()
        {
            if (children[0].Process() == Status.Success)
            {
                Reset();
                return Status.Success;
            }
            return Status.Running;
        }
    }

    /// <summary>
    /// 重复执行子节点指定次数或无限次
    /// </summary>
    public class Repeat : Node
    {
        private readonly int maxCount; // -1 表示无限
        private int currentCount;

        public Repeat(string name, int count = -1) : base(name)
        {
            maxCount = count;
        }

        public override Status Process()
        {
            var status = children[0].Process();
        
            if (status == Status.Running) return Status.Running;
        
            // 子节点完成后计数
            currentCount++;
            children[0].Reset();
        
            if (maxCount > 0 && currentCount >= maxCount)
            {
                currentCount = 0;
                return status; // 返回最后一次执行的结果
            }
        
            return Status.Running; // 继续重复
        }

        public override void Reset()
        {
            base.Reset();
            currentCount = 0;
        }
    }
    
    /// <summary>
    /// 【装饰节点】UntilFail：持续执行子节点，直到子节点返回 Failure
    /// 用途：常用于"保持某种状态"，例如"持续治疗直到血量满（失败条件）"或"持续追击直到丢失目标"
    /// ⚠️ 注意：如果子节点永远不返回 Failure，此节点将永远返回 Running
    /// </summary>
    public class UntilFail : Node
    {
        public UntilFail(string name) : base(name) { }

        public override Status Process()
        {
            // 只处理第一个子节点（装饰节点的标准行为）
            if (children[0].Process() == Status.Failure)
            {
                Reset();          // 重置子节点状态，为下一轮循环做准备
                return Status.Failure; // 向父级报告"条件已满足（失败）"
            }
            // 子节点返回 Success 或 Running 时，继续循环
            return Status.Running;
        }
    }

    /// <summary>
    /// 【装饰节点】Inverter：反转子节点的 Success/Failure 状态
    /// Running 状态透传不变
    /// 用途：逻辑取反，如将"发现敌人(Success)"变为"未发现敌人(Success)"
    /// </summary>
    public class Inverter : Node
    {
        public Inverter(string name) : base(name) { }

        public override Status Process()
        {
            switch (children[0].Process())
            {
                case Status.Running: return Status.Running;
                case Status.Failure: return Status.Success; // 失败 → 成功
                default:             return Status.Failure; // 成功 → 失败
            }
        }
    }

    /// <summary>
    /// 【组合节点】RandomSelector：随机顺序的选择器
    /// 继承 PrioritySelector，仅重写排序逻辑为随机打乱
    /// 用途：避免多个 AI 行为完全同步导致的"机器人感"，增加行为多样性
    /// </summary>
    public class RandomSelector : PrioritySelector
    {
        // Shuffle() 应为 List<T> 的扩展方法（Fisher-Yates 洗牌算法）
        protected override List<Node> SortChildren() => children.Shuffle().ToList();

        public RandomSelector(string name, int priority = 0) : base(name, priority) { }
    }

    /// <summary>
    /// 【组合节点】PrioritySelector：按优先级排序的选择器
    /// 每次 Tick 都从最高优先级的子节点开始评估（Reactive 特性）
    /// 与普通 Selector 的关键区别：不记忆 currentChild，每帧重新评估优先级
    /// 用途：中断低优先级行为以响应高优先级事件（如"被攻击"打断"巡逻"）
    /// </summary>
    public class PrioritySelector : Selector
    {
        private List<Node> sortedChildren;
        // 惰性初始化 + 缓存：仅在首次访问或 Reset 后重新排序
        private List<Node> SortedChildren => sortedChildren ??= SortChildren();

        // 虚方法允许子类（如 RandomSelector）自定义排序策略
        protected virtual List<Node> SortChildren() 
            => children.OrderByDescending(child => child.priority).ToList();

        public PrioritySelector(string name, int priority = 0) : base(name, priority) { }

        // Reset 时清除缓存，确保下次 Tick 重新排序（应对运行时优先级动态变化）
        public override void Reset()
        {
            base.Reset();
            sortedChildren = null;
        }

        public override Status Process()
        {
            // 始终从排序后的第一个（最高优先级）开始遍历
            foreach (var child in SortedChildren)
            {
                switch (child.Process())
                {
                    case Status.Running: return Status.Running;
                    case Status.Success:
                        Reset();         // 成功后重置所有子节点
                        return Status.Success;
                    default: continue;   // Failure → 尝试下一个更低优先级的子节点
                }
            }
            Reset();
            return Status.Failure;       // 所有子节点都失败
        }
    }

    /// <summary>
    /// 【组合节点】Selector（选择器 / OR 节点）
    /// 依次执行子节点，任一 Success 即返回 Success；全部 Failure 才返回 Failure
    /// ⚠️ 非 Reactive：记住 currentChild，不会每帧从头评估
    /// 用途：尝试多种达成目标的方式（如"开门 → 撬锁 → 砸门"）
    /// </summary>
    public class Selector : Node
    {
        public Selector(string name, int priority = 0) : base(name, priority) { }

        public override Status Process()
        {
            if (currentChild < children.Count)
            {
                switch (children[currentChild].Process())
                {
                    case Status.Running: return Status.Running;
                    case Status.Success:
                        Reset();
                        return Status.Success;
                    default:
                        currentChild++;  // 当前子节点失败 → 移到下一个
                        return Status.Running; // ⚠️ 关键：返回 Running 而非立即继续
                                               // 这确保每帧只 Tick 一个子节点，避免单帧过载
                }
            }
            Reset();
            return Status.Failure;
        }
    }

    /// <summary>
    /// 【组合节点】Sequence（序列 / AND 节点）
    /// 依次执行子节点，任一 Failure 即返回 Failure；全部 Success 才返回 Success
    /// 用途：按步骤完成任务（如"移动到门 → 开门 → 穿过门 → 关门"）
    /// </summary>
    public class Sequence : Node
    {
        public Sequence(string name, int priority = 0) : base(name, priority) { }

        public override Status Process()
        {
            if (currentChild < children.Count)
            {
                switch (children[currentChild].Process())
                {
                    case Status.Running: return Status.Running;
                    case Status.Failure:
                        currentChild = 0; // 失败 → 立即重置到开头
                        return Status.Failure;
                    default:
                        currentChild++;
                        // 最后一个子节点成功 → 整体成功；否则继续 Running
                        return currentChild == children.Count ? Status.Success : Status.Running;
                }
            }
            Reset();
            return Status.Success;
        }
    }

    /// <summary>
    /// 【叶节点】行为树的执行终端
    /// 通过 IStrategy 接口将具体逻辑注入，实现节点结构与业务逻辑的彻底解耦
    /// 这是整个框架最优秀的设计之一：Node 只管流转，Strategy 只管做事
    /// </summary>
    public class Leaf : Node
    {
        private readonly IStrategy strategy;

        public Leaf(string name, IStrategy strategy, int priority = 0) : base(name, priority)
        {
            Preconditions.CheckNotNull(strategy); // 防御性编程：策略不可为空
            this.strategy = strategy;
        }

        public override Status Process() => strategy.Process();
        public override void Reset() => strategy.Reset();
    }

    /// <summary>
    /// 【基类】行为树节点
    /// 定义了统一的三态返回值、子节点管理和递归重置机制
    /// </summary>
    public class Node
    {
        /// <summary>
        /// 行为树标准三态枚举
        /// Success: 任务完成 / Failure: 任务不可行 / Running: 任务进行中
        /// </summary>
        public enum Status { Success, Failure, Running }

        public readonly string name;      // 调试标识
        public readonly int priority;     // 供 PrioritySelector 排序使用

        public readonly List<Node> children = new();
        protected int currentChild;       // 当前正在执行的子节点索引

        public Node(string name = "Node", int priority = 0)
        {
            this.name = name;
            this.priority = priority;
        }

        public void AddChild(Node child) => children.Add(child);

        // 默认行为：委托给当前子节点（方便装饰节点直接继承）
        public virtual Status Process() => children[currentChild].Process();

        /// <summary>
        /// 递归重置：将自身和所有后代节点恢复到初始状态
        /// 在 Success/Failure 后调用，确保下次进入时从头开始
        /// </summary>
        public virtual void Reset()
        {
            currentChild = 0;
            foreach (var child in children) child.Reset();
        }
    }

    // ==================== 根节点策略模式 ====================

    /// <summary>
    /// 行为树根节点的终止策略接口
    /// 决定 BehaviourTree 在子节点返回特定状态时是否停止 Tick
    /// </summary>
    public interface IPolicy
    {
        bool ShouldReturn(Node.Status status);
    }

    /// <summary>
    /// 预定义策略集合（静态单例，零 GC）
    /// </summary>
    public static class Policies
    {
        public static readonly IPolicy RunForever = new RunForeverPolicy();
        public static readonly IPolicy RunUntilSuccess = new RunUntilSuccessPolicy();
        public static readonly IPolicy RunUntilFailure = new RunUntilFailurePolicy();

        class RunForeverPolicy : IPolicy
        {
            // 永不主动返回，BehaviourTree 始终返回 Running
            public bool ShouldReturn(Node.Status status) => false;
        }
        class RunUntilSuccessPolicy : IPolicy
        {
            public bool ShouldReturn(Node.Status status) => status == Node.Status.Success;
        }
        class RunUntilFailurePolicy : IPolicy
        {
            public bool ShouldReturn(Node.Status status) => status == Node.Status.Failure;
        }
    }

    /// <summary>
    /// 【根节点】行为树入口
    /// 特殊之处：子节点执行完毕后自动循环到下一个（环形调度）
    /// 配合 IPolicy 控制何时退出循环
    /// </summary>
    public class BehaviourTree : Node
    {
        private readonly IPolicy policy;

        public BehaviourTree(string name, IPolicy policy = null) : base(name)
        {
            this.policy = policy ?? Policies.RunForever;
        }

        public override Status Process()
        {
            Status status = children[currentChild].Process();
            
            // 检查策略：是否需要提前终止
            if (policy.ShouldReturn(status)) return status;

            // 环形调度：当前子节点完成后，自动切换到下一个
            // % children.Count 实现循环，使行为树可以持续运行
            currentChild = (currentChild + 1) % children.Count;
            return Status.Running;
        }

        /// <summary>
        /// 调试工具：以缩进文本形式打印整棵行为树结构
        /// 在编辑器或运行时快速验证树的构建是否正确
        /// </summary>
        public void PrintTree()
        {
            StringBuilder sb = new StringBuilder();
            PrintNode(this, 0, sb);
            Debug.Log(sb.ToString());
        }

        private static void PrintNode(Node node, int indentLevel, StringBuilder sb)
        {
            sb.Append(' ', indentLevel * 2).AppendLine(node.name);
            foreach (Node child in node.children)
                PrintNode(child, indentLevel + 1, sb);
        }
    }
}