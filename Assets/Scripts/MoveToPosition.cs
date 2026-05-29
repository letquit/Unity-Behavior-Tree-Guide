using System;
using UnityEngine;
using UnityEngine.AI;

namespace Pathfinding.BehaviourTrees
{
    /// <summary>
    /// 移动到指定位置的策略节点
    /// 实现了 IStrategy 接口，作为行为树叶节点的具体执行逻辑
    /// 支持动态目标位置获取和到达回调
    /// </summary>
    public class MoveToPosition : IStrategy 
    {
        // 当前执行移动的游戏对象 Transform
        readonly Transform entity;
        
        // Unity 导航网格代理组件，负责实际的路径计算与移动
        readonly NavMeshAgent agent;
        
        // 目标位置获取委托
        // 使用 Func<Vector3> 而非固定 Vector3，使每帧都能获取最新的目标坐标
        // 适用于追踪移动目标或动态计算目的地的场景
        readonly Func<Vector3> getTargetPosition;
        
        // 到达目标时触发的回调委托
        // 可选参数，默认为 null；在判定到达后、返回 Success 前调用
        readonly Action onReached;
        
        // 上一次设置给 NavMeshAgent 的目标位置缓存
        // 用于检测目标是否发生变化，避免每帧重复调用 SetDestination
        Vector3 lastDestination;

        /// <summary>
        /// 构造函数
        /// </summary>
        /// <param name="entity">执行移动的物体 Transform</param>
        /// <param name="agent">该物体上的 NavMeshAgent 组件</param>
        /// <param name="getTargetPosition">每帧调用的目标位置获取函数</param>
        /// <param name="onReached">到达目标时的可选回调</param>
        public MoveToPosition(Transform entity, NavMeshAgent agent, Func<Vector3> getTargetPosition, Action onReached = null) 
        {
            this.entity = entity;
            this.agent = agent;
            this.getTargetPosition = getTargetPosition;
            this.onReached = onReached;
        }

        /// <summary>
        /// 每帧由行为树框架调用的处理逻辑
        /// </summary>
        /// <returns>
        /// Running: 正在移动中
        /// Success: 已到达目标位置
        /// </returns>
        public Node.Status Process() 
        {
            // 通过委托获取当前帧的目标位置
            var targetPos = getTargetPosition();
            
            // 到达判定：当实体与目标的直线距离小于 0.5 单位时视为到达
            if (Vector3.Distance(entity.position, targetPos) < 0.5f) 
            {
                // 触发到达回调（如果已注册）
                onReached?.Invoke();
                return Node.Status.Success;
            }
            
            // 路径更新节流：仅当目标位置相对于上次设置的位置发生变化时
            // 才重新调用 SetDestination，避免每帧重算路径造成的性能开销
            if (lastDestination != targetPos)
            {
                lastDestination = targetPos;
                agent.SetDestination(targetPos);
            }

            // 朝向控制：当距离大于 0.1 单位时让实体面向目标
            // 距离过近时跳过 LookAt，防止因浮点精度问题导致旋转抖动或万向锁异常
            // Y 轴锁定为实体自身高度，确保只在水平面上旋转，不会产生俯仰倾斜
            if (Vector3.Distance(entity.position, targetPos) > 0.1f)
            {
                entity.LookAt(new Vector3(targetPos.x, entity.position.y, targetPos.z));
            }

            // 未到达目标，持续返回 Running 状态
            return Node.Status.Running;
        }

        /// <summary>
        /// 重置策略内部状态
        /// 由行为树框架在节点退出或重新进入时调用
        /// </summary>
        public void Reset() 
        {
            // 清除缓存的目标位置
            // 确保下次进入该节点时，即使目标坐标与上次离开时相同
            // 也会重新触发一次 SetDestination，保证 NavMeshAgent 路径有效
            lastDestination = Vector3.zero;
        }
    }
}