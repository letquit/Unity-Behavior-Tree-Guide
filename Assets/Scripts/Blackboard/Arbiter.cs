using System;
using System.Collections.Generic;

namespace BlackboardSystem
{
    /// <summary>
    /// 仲裁者：多专家协商引擎
    /// 
    /// 采用 Winner-Takes-All 策略：每帧评估所有专家，
    /// 仅坚持度最高者获得执行权，其余专家的提案被静默丢弃。
    /// </summary>
    public class Arbiter
    {
        // 已注册专家列表
        // 使用 List 而非 HashSet，因为遍历顺序可能影响平局时的胜出者
        // 注意：当前未提供 DeregisterExpert，存在生命周期管理缺陷
        private readonly List<IExpert> experts = new();

        /// <summary>
        /// 注册一个决策专家
        /// </summary>
        public void RegisterExpert(IExpert expert)
        {
            Preconditions.CheckNotNull(expert);
            experts.Add(expert);
        }
        
        public void DeregisterExpert(IExpert expert) => experts.Remove(expert);

        /// <summary>
        /// 执行一轮完整的仲裁迭代
        /// 
        /// 流程：评估所有专家 → 选出最高坚持度者 → 执行其提案 → 提取并清空动作队列
        /// 
        /// ⚠️ 返回值是黑板内部列表的直接引用，调用方必须在下一帧之前消费完毕，
        ///    否则 ClearActions 会破坏尚未执行的委托
        /// </summary>
        public List<Action> BlackboardIteration(Blackboard blackboard)
        {
            IExpert bestExpert = null;
            // 初始值为 0，意味着坚持度 ≤ 0 的专家永远不会胜出
            // 这实现了"无有效提案时本轮空转"的安全默认行为
            int highestInsistence = 0;

            // 第一阶段：纯读取评估，不产生任何副作用
            foreach (IExpert expert in experts)
            {
                int insistence = expert.GetInsistence(blackboard);
                
                // 严格大于（>）而非大于等于（>=）
                // 平局时先注册的专家胜出，注册顺序成为隐式优先级
                if (insistence > highestInsistence)
                {
                    highestInsistence = insistence;
                    bestExpert = expert;
                }
            }
            
            // 第二阶段：仅对获胜者调用 Execute
            // ?. 安全调用处理了"无人胜出"的情况（所有专家坚持度均为 0）
            bestExpert?.Execute(blackboard);

            // 第三阶段：提取动作队列并立即清空
            // ⚠️ 危险操作：返回的是内部列表引用，非副本
            var actions = blackboard.PassedActions;
            blackboard.ClearActions();
            
            return actions;
        }
    }
}