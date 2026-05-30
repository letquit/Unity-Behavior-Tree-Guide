using BlackboardSystem;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityServiceLocator;

/// <summary>
/// 侦察兵专家：基于物理感知的威胁检测器
/// 实现 IExpert 接口，作为 Arbiter 仲裁系统的一个投票参与者
/// </summary>
public class Scout : MonoBehaviour, IExpert
{
    // 运行时黑板引用，Start 时从服务定位器获取
    private Blackboard blackboard;
    
    // "IsSafe" 键的缓存引用
    // 避免每帧字符串查找和重复哈希计算
    private BlackboardKey isSafeKey;

    // 本地危险传感器状态
    // 由物理触发器驱动，是 GetInsistence 的唯一数据源
    // 使用 bool 而非直接读黑板，保证感知逻辑与共享状态解耦
    private bool dangerSensor;

    /// <summary>
    /// 初始化：获取黑板 → 注册键 → 注册为专家
    /// 放在 Start 而非 Awake，确保 BlackboardController 已完成全局注册
    /// </summary>
    private void Start()
    {
        // 通过作用域感知的服务定位器获取控制器
        // For(this) 支持层级化服务容器，便于多 AI 实例隔离
        blackboard = ServiceLocator.For(this).Get<BlackboardController>().GetBlackboard();
        
        // 获取或注册键，保证同名键全局唯一
        isSafeKey = blackboard.GetOrRegisterKey("IsSafe");
        
        // 将自身注册到仲裁者，开始参与每帧的决策协商
        ServiceLocator.For(this).Get<BlackboardController>().RegisterExpert(this);
    }

    /// <summary>
    /// 返回当前专家的坚持度（优先级投票）
    /// Arbiter 根据此值决定哪个专家的提案获胜
    /// </summary>
    /// <returns>
    /// 检测到敌人时返回 100（高优先级），否则返回 0（放弃本轮投票）
    /// 这种二元投票模式使 Scout 成为纯反应式专家，不参与常态决策竞争
    /// </returns>
    public int GetInsistence(Blackboard blackboard)
    {
        return dangerSensor ? 100 : 0;
    }
    
    private void OnDestroy() {
        ServiceLocator.For(this).Get<BlackboardController>()?.DeregisterExpert(this);
    }
    
    /// <summary>
    /// 进入触发器：标记危险
    /// 仅响应 Enemy 标签，过滤无关碰撞体
    /// </summary>
    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Enemy")) 
        {
            dangerSensor = true;
        }
    }

    /// <summary>
    /// 离开触发器：清除危险标记
    /// 注意：若多个敌人重叠，首个离开即清除标记
    /// 这是已知简化设计，生产环境应改用计数器或 HashSet 追踪
    /// </summary>
    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Enemy")) 
        {
            dangerSensor = false;
        }
    }

    /// <summary>
    /// 执行被仲裁选中的提案
    /// 不直接修改状态，而是向黑板动作队列追加延迟操作
    /// </summary>
    public void Execute(Blackboard blackboard)
    {
        blackboard.AddAction(() =>
        {
            // 翻转 IsSafe 状态
            // 读取-取反-写入 三步操作封装在同一个 Action 中
            // 保证了原子性：即使多个专家同帧修改，也按队列顺序依次执行
            if (blackboard.TryGetValue(isSafeKey, out bool isSafe))
            {
                blackboard.SetValue(isSafeKey, !isSafe);
            }
        });
    }
    
    /// <summary>
    /// 手动调试入口：空格键切换安全状态
    /// 与 Execute 逻辑完全相同，但不经过仲裁流程
    /// 用于在不布置敌人的情况下验证下游 AI 对 IsSafe 变化的响应
    /// </summary>
    private void Update()
    {
        if (Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            if (blackboard.TryGetValue(isSafeKey, out bool isSafe))
            {
                blackboard.SetValue(isSafeKey, !isSafe);
                Debug.Log($"IsSafe: {isSafe}");
            }
        }
    }
}