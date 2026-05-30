namespace BlackboardSystem
{
    /// <summary>
    /// 专家接口：仲裁系统中的决策参与者契约
    /// 
    /// 每个实现者代表一个独立的决策维度（如感知、效用AI、行为树子模块等），
    /// Arbiter 每帧收集所有专家的投票，选出最高坚持度者执行其提案。
    /// 
    /// 设计原则：
    /// - 评估与执行分离：GetInsistence 只读不写，Execute 才产生副作用
    /// - 无状态协议：所有上下文通过 blackboard 参数传入，接口本身不持有状态
    /// - 单向数据流：专家只提议，最终是否执行由 Arbiter 裁决
    /// </summary>
    public interface IExpert
    {
        /// <summary>
        /// 获取当前专家的坚持度（优先级投票值）
        /// 
        /// 调用时机：每帧仲裁循环的评估阶段，在所有 Execute 之前
        /// 约束：必须是纯查询操作，禁止修改黑板或产生任何副作用
        /// 
        /// 返回值语义：
        /// - 0：放弃本轮投票，不参与竞争
        /// - 正整数：参与竞争，数值越高优先级越高
        /// - 相同值时的平局处理由 Arbiter 内部策略决定
        /// </summary>
        int GetInsistence(Blackboard blackboard);

        /// <summary>
        /// 执行该专家的提案动作
        /// 
        /// 调用时机：仅当本专家在本轮仲裁中获胜时被调用
        /// 约束：应通过 blackboard.AddAction() 延迟执行，而非直接修改状态
        /// 
        /// 注意：此方法被调用即表示已赢得仲裁，无需再次检查条件
        /// </summary>
        void Execute(Blackboard blackboard);
    }
}