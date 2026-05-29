using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Pathfinding.BehaviourTrees
{
    /// <summary>
    /// 行为树叶节点策略接口
    /// 使用 C# 8.0+ 接口默认方法提供 Reset 的空实现
    /// 优势：无状态的 Condition/Action 无需强制实现空 Reset，减少样板代码
    /// </summary>
    public interface IStrategy
    {
        Node.Status Process();

        // 默认空实现：仅对有内部状态的策略（如 Patrol）有意义
        void Reset() { /* Noop */ }
    }

    /// <summary>
    /// 【瞬时动作策略】封装无返回值的 Action 委托
    /// 执行后立即返回 Success，适用于"播放音效""设置变量""触发事件"等原子操作
    /// ⚠️ 注意：不支持 Running 状态，不适合耗时操作
    /// </summary>
    public class ActionStrategy : IStrategy
    {
        private readonly Action doSomething;

        public ActionStrategy(Action doSomething) => this.doSomething = doSomething;
        
        public Node.Status Process()
        {
            doSomething();
            return Node.Status.Success; // 瞬时完成
        }
    }

    /// <summary>
    /// 【条件策略】封装布尔谓词
    /// 将 Func&lt;bool&gt; 映射为行为树的 Success/Failure 二值语义
    /// 用途：作为 Selector/Sequence 的前置守卫条件
    /// </summary>
    public class Condition : IStrategy
    {
        private readonly Func<bool> predicate;

        public Condition(Func<bool> predicate) => this.predicate = predicate;
        
        // true → Success（条件满足）, false → Failure（条件不满足）
        public Node.Status Process() => predicate() ? Node.Status.Success : Node.Status.Failure;
    }

    /// <summary>
    /// 【持续状态策略】多点巡逻
    /// 按顺序访问巡逻点列表，到达后自动切换下一个，全部完成后返回 Success
    /// 包含 NavMeshAgent 路径缓存优化，避免每帧重复 SetDestination
    /// </summary>
    public class PatrolStrategy : IStrategy
    {
        private readonly Transform entity;
        private readonly NavMeshAgent agent;
        private readonly List<Transform> patrolPoints;
        private readonly float patrolSpeed;
        
        private int currentIndex;           // 当前目标巡逻点索引
        private Vector3 currentDestination; // 缓存当前导航目标，用于变更检测

        public PatrolStrategy(Transform entity, NavMeshAgent agent, 
            List<Transform> patrolPoints, float patrolSpeed = 2f)
        {
            this.entity = entity;
            this.agent = agent;
            this.patrolPoints = patrolPoints;
            this.patrolSpeed = patrolSpeed;
        }

        public Node.Status Process()
        {
            // ✅ 终止条件：所有巡逻点已完成
            if (currentIndex >= patrolPoints.Count) return Node.Status.Success;

            var target = patrolPoints[currentIndex].position;

            // ✅ 路径缓存优化：仅在目标点真正变化时才调用 SetDestination
            // 避免每帧重算路径导致的性能浪费和 NavMeshAgent 抖动
            if (currentDestination != target)
            {
                currentDestination = target;
                agent.SetDestination(target);
            }

            // 朝向目标（锁定 Y 轴防止倾斜）
            entity.LookAt(new Vector3(target.x, entity.position.y, target.z));

            // ✅ 到达检测三重保险：
            // 1. !pathPending: 路径已计算完毕（非异步等待中）
            // 2. hasPath: 存在有效路径（非不可达）
            // 3. remainingDistance < 0.5f: 距离足够近
            if (!agent.pathPending && agent.hasPath && agent.remainingDistance < 0.5f)
            {
                currentIndex++;
            }

            return Node.Status.Running; // 巡逻是持续行为
        }

        public void Reset()
        {
            currentIndex = 0;
            currentDestination = Vector3.zero; // 重置缓存，确保下次进入时重新 SetDestination
        }
    }
    
    /// <summary>
    /// 【持续状态策略】移动到动态目标
    /// 持续追踪目标位置，到达后返回 Success
    /// ⚠️ 存在若干潜在问题（见下方风险分析）
    /// </summary>
    public class MoveToTarget : IStrategy 
    {
        readonly Transform entity;
        readonly NavMeshAgent agent;
        readonly Transform target;
        bool isPathCalculated; // ⚠️ 此字段当前未被有效使用

        public MoveToTarget(Transform entity, NavMeshAgent agent, Transform target) 
        {
            this.entity = entity;
            this.agent = agent;
            this.target = target;
        }

        public Node.Status Process() 
        {
            // 直线距离到达检测
            if (Vector3.Distance(entity.position, target.position) < 1f) 
                return Node.Status.Success;
            
            // ⚠️ 每帧调用 SetDestination —— 对动态目标是必要的，但有性能代价
            agent.SetDestination(target.position);
            
            // With(y:) 应为 Vector3 扩展方法，等价于 new Vector3(pos.x, y, pos.z)
            entity.LookAt(target.position.With(y: entity.position.y));

            // ⚠️ 逻辑缺陷：pathPending 为 true 时设置标记，但从未读取该标记
            if (agent.pathPending) 
                isPathCalculated = true;
                
            return Node.Status.Running;
        }

        public void Reset() => isPathCalculated = false;
    }    
}