using System.Collections.Generic;
using BlackboardSystem;
using Pathfinding.BehaviourTrees;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

// 确保挂载该脚本的 GameObject 上必然存在 NavMeshAgent 和 HeroAnimationController
// 缺失时 Unity 会自动添加，避免运行时 NullReferenceException
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(HeroAnimationController))]
public class Hero : MonoBehaviour
{
    // ===== Inspector 配置区 =====
    [SerializeField] private InputReader input;           // 输入读取器（ScriptableObject 事件通道）
    [SerializeField] private List<Transform> waypoints = new(); // 巡逻路径点列表
    [SerializeField] private GameObject treasure;          // 宝藏1 引用
    [SerializeField] private GameObject treasure2;         // 宝藏2 引用
    [SerializeField] private GameObject safeSpot;          // 安全点引用
    
    [SerializeField] private BlackboardData blackboardData;

    // ===== 运行时私有字段 =====
    private NavMeshAgent agent;               // 导航代理
    private AnimationController animations;   // 动画控制器（使用基类类型，解耦具体角色实现）
    private BehaviourTree tree;               // 行为树实例
    private readonly Blackboard blackboard = new Blackboard();
    private BlackboardKey isSafeKey;
    
    // 手动点击移动的目标位置
    // 使用 Nullable<Vector3>：HasValue == true 表示有手动指令，null 表示无指令
    // 比单独用 bool flag + Vector3 更安全，避免忘记同步两个字段
    private Vector3? manualDestination; 

    /// <summary>
    /// 初始化所有组件并构建行为树
    /// 行为树结构在此处以纯代码方式声明式组装
    /// </summary>
    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        animations = GetComponent<AnimationController>();
        
        blackboardData.SetValuesOnBlackboard(blackboard);
        isSafeKey = blackboard.GetOrRegisterKey("IsSafe");
        // blackboard.SetValue(isSafeKey, false);

        // 创建根行为树，"Hero" 为调试标签
        tree = new BehaviourTree("Hero");
        
        // ===== 根节点：优先级选择器 =====
        // 子节点按添加顺序从高到低评估，第一个返回 Success/Running 的分支胜出
        PrioritySelector actions = new PrioritySelector("Agent Logic");

        // ----- 优先级 200（最高）：手动点击覆盖 -----
        Sequence manualOverrideSeq = new Sequence("ManualOverride", 200);
        
        // 条件叶节点：检查是否存在手动目标
        manualOverrideSeq.AddChild(new Leaf("HasManualTarget?", 
            new Condition(() => manualDestination.HasValue)));
            
        // 移动叶节点：移动到手动目标
        // getTargetPosition 使用 ?? 运算符提供空值安全兜底
        // onReached 回调在到达后将 manualDestination 置 null，自动退出该分支
        manualOverrideSeq.AddChild(new Leaf("MoveToManualTarget", 
            new MoveToPosition(transform, agent, 
                () => manualDestination ?? Vector3.zero, 
                onReached: () => manualDestination = null)));
                
        actions.AddChild(manualOverrideSeq);


        // ----- 优先级 100：危险时逃往安全点 -----
        Sequence runToSafetySeq = new Sequence("RunToSafety", 100);

        // // 将字段访问封装为局部函数，使 Condition 委托语义更清晰
        // bool IsInDanger() => inDanger; 
        //
        // runToSafetySeq.AddChild(new Leaf("IsInDanger?", new Condition(IsInDanger)));

        bool IsSafe()
        {
            if (blackboard.TryGetValue(isSafeKey, out bool isSafe))
            {
                if (!isSafe)
                {
                    runToSafetySeq.Reset();
                    return true;
                }
            }
            
            return false;
        }
        runToSafetySeq.AddChild(new Leaf("IsSafe?", new Condition(IsSafe)));
        runToSafetySeq.AddChild(new Leaf("Go To Safety", 
            new MoveToTarget(transform, agent, safeSpot.transform)));
        actions.AddChild(runToSafetySeq);

        // ----- 优先级 50：随机选取一个可用宝藏 -----
        // RandomSelector：从所有成功条件的子节点中随机选一个执行
        // 避免每次都以固定顺序优先收集同一个宝藏
        Selector goToTreasure = new RandomSelector("GoToTreasure", 50);
        
        // 宝藏1 收集序列
        Sequence getTreasure1 = new Sequence("GetTreasure1");
        getTreasure1.AddChild(new Leaf("isTreasure1?", new Condition(() => treasure.activeSelf)));
        getTreasure1.AddChild(new Leaf("GoToTreasure1", 
            new MoveToTarget(transform, agent, treasure.transform)));
        // 到达后禁用宝藏对象，下次评估时 isTreasure1? 将返回 Failure
        getTreasure1.AddChild(new Leaf("PickUpTreasure1", 
            new ActionStrategy(() => treasure.SetActive(false))));
        goToTreasure.AddChild(getTreasure1);
        
        // 宝藏2 收集序列（结构与宝藏1 对称）
        Sequence getTreasure2 = new Sequence("GetTreasure2");
        getTreasure2.AddChild(new Leaf("isTreasure2?", new Condition(() => treasure2.activeSelf)));
        getTreasure2.AddChild(new Leaf("GoToTreasure2", 
            new MoveToTarget(transform, agent, treasure2.transform)));
        getTreasure2.AddChild(new Leaf("PickUpTreasure2", 
            new ActionStrategy(() => treasure2.SetActive(false))));
        goToTreasure.AddChild(getTreasure2);
        
        actions.AddChild(goToTreasure);
        
        // ----- 默认优先级（最低）：巡逻 -----
        // 当以上所有高优先级分支都不满足时，执行巡逻作为兜底行为
        Leaf patrol = new Leaf("Patrol", new PatrolStrategy(transform, agent, waypoints));
        actions.AddChild(patrol);
        
        // 将根选择器挂载到行为树
        tree.AddChild(actions);
    }

    /// <summary>
    /// 启用时订阅输入事件
    /// 与 OnDisable 配对，防止对象禁用后仍响应输入
    /// </summary>
    private void OnEnable()
    {
        input.EnablePlayerActions();
        input.Click += OnClick;
    }
    
    /// <summary>
    /// 禁用时取消订阅，防止内存泄漏和空引用
    /// </summary>
    private void OnDisable()
    {
        input.Click -= OnClick;
    }

    /// <summary>
    /// 每帧驱动行为树并同步动画
    /// </summary>
    private void Update()
    {
        // 将导航代理的实际速度传递给动画控制器
        // 驱动 Blend Tree 在 Idle/Walk/Run 之间平滑混合
        animations.SetSpeed(agent.velocity.magnitude);
        
        // Tick 行为树，执行一帧的决策与动作
        tree.Process();

        if (Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            if (blackboard.TryGetValue(isSafeKey, out bool isSafe))
            {
                blackboard.SetValue(isSafeKey, !isSafe);
                Debug.Log($"IsSafe: {isSafe}");
            }
        }
    }

    /// <summary>
    /// 处理鼠标/触摸点击输入
    /// 将屏幕射线检测结果转换为 NavMesh 上的有效导航点
    /// </summary>
    private void OnClick(RaycastHit hit)
    {
        // SamplePosition 将任意世界坐标吸附到最近的 NavMesh 表面上
        // 1.0f 为最大吸附半径，超出此范围的无效点击会被静默忽略
        if (NavMesh.SamplePosition(hit.point, out NavMeshHit navHit, 1.0f, NavMesh.AllAreas))
        {
            manualDestination = navHit.position;
        }
    }
}