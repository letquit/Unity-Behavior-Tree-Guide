using System;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityServiceLocator;

namespace BlackboardSystem
{
    /// <summary>
    /// 黑板控制器：AI 共享数据的运行时管理者
    /// 负责初始化黑板、注册全局服务、驱动仲裁循环
    /// </summary>
    public class BlackboardController : MonoBehaviour
    {
        // Odin Inspector 的 InlineEditor 特性
        // 允许在 Inspector 中直接展开编辑 ScriptableObject，无需跳转资产窗口
        // 实现了配置数据与运行时容器的可视化绑定
        [InlineEditor, SerializeField] private BlackboardData blackboardData;
        
        // 运行时黑板实例
        // 使用 readonly 确保引用不可变，但内部数据仍可读写
        // 每次 Awake 创建新实例，避免跨场景/重加载时的脏数据残留
        private readonly Blackboard blackboard = new Blackboard();
        
        // 仲裁者：多专家协商引擎
        // 负责收集各 IExpert 的意见，解决冲突后产出最终可执行的动作列表
        private readonly Arbiter arbiter = new Arbiter();

        /// <summary>
        /// 初始化阶段：注册服务 → 填充数据 → 调试输出
        /// 执行顺序严格保证后续系统能获取到已就绪的黑板
        /// </summary>
        private void Awake()
        {
            // 将自身注册为全局单例服务
            // 其他系统可通过 ServiceLocator.Global.Get<BlackboardController>() 无耦合访问
            ServiceLocator.Global.Register(this);
            
            // 将 ScriptableObject 中的静态配置批量写入运行时黑板
            // 实现了"数据定义"与"运行时状态"的关注点分离
            blackboardData.SetValuesOnBlackboard(blackboard);
            
            // 启动时打印所有初始键值对，便于验证配置是否正确加载
            blackboard.Debug();
        }

        /// <summary>
        /// 获取运行时黑板实例
        /// 外部系统通过此方法读写 AI 共享数据
        /// </summary>
        public Blackboard GetBlackboard() => blackboard;
        
        public void DeregisterExpert(IExpert expert) => arbiter.DeregisterExpert(expert);
        
        /// <summary>
        /// 向仲裁者注册一个专家
        /// 专家可以是行为树、效用AI、GOAP等任意决策系统
        /// </summary>
        public void RegisterExpert(IExpert expert) => arbiter.RegisterExpert(expert);
        
        // TODO: Add DeregisterExpert method
        // 缺少注销方法意味着专家一旦注册便终身有效
        // 在对象池复用或动态加载/卸载场景中可能导致已销毁对象的幽灵引用
        
        /// <summary>
        /// 每帧驱动仲裁循环并执行协商结果
        /// </summary>
        private void Update()
        {
            // BlackboardIteration 完成一轮完整的仲裁流程：
            // 1. 将当前黑板状态分发给所有已注册专家
            // 2. 收集各专家的提案/投票/优先级评分
            // 3. 根据仲裁策略（最高票/加权/否决权等）选出获胜动作
            // 4. 返回本轮达成共识的动作集合
            foreach (var action in arbiter.BlackboardIteration(blackboard))
            {
                // 统一执行本轮仲裁产出的所有动作
                // 执行时机在仲裁之后，保证了同一帧内多个专家的决策不会互相干扰
                action();
            }
        }
    }
}