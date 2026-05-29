using System.Collections.Generic;
using UnityEngine;

// AnimationController：抽象的动画控制器基类
// 使用模板方法模式，将通用的动画播放逻辑封装好，强制子类去实现具体的动画哈希值设定
public abstract class AnimationController : MonoBehaviour
{
    // 定义动画交叉淡入淡出（Crossfade）的过渡时长，0.1秒能让动作切换更丝滑
    private const float k_crossfadeDuration = 0.1f;

    private Animator animator; // 负责驱动动画的核心组件
    private CountdownTimer timer; // 自定义的倒计时器，用于精准控制攻击等动作的持续时间
    // 动画长度缓存字典：用动画的哈希值(int)作为键，动画时长(float)作为值，避免重复查找
    private readonly Dictionary<int, float> _animationLengthCache = new Dictionary<int, float>();

    // [HideInInspector] 特性：在 Inspector 面板中隐藏这些公共字段，因为它们仅供内部逻辑使用
    [HideInInspector] public int locomotionClip; // 移动/待机状态的动画哈希值
    [HideInInspector] public int speedHash;      // 控制移动速度的 Animator 参数哈希值
    [HideInInspector] public int attackClip;     // 攻击动作的动画哈希值

    private void Awake()
    {
        // 获取物体自身或子物体身上的 Animator 组件
        animator = GetComponentInChildren<Animator>();

        // 调用抽象方法，让具体的子类去设定各自的动画哈希值
        SetLocomotionClip();
        SetAttackClip();
        SetSpeedHash();
    }

    // 对外接口：设置移动速度，驱动 Animator 中的 Blend Tree（混合树）
    public void SetSpeed(float speed) => animator.SetFloat(speedHash, speed);

    // 对外接口：触发攻击动画
    public void Attack() => PlayAnimationUsingTimer(attackClip);

    private void Update() => timer?.Tick(Time.deltaTime); // 每帧驱动倒计时器走字（?. 确保 timer 不为空）

    // 核心逻辑：使用定时器来自动播放并切回动画
    private void PlayAnimationUsingTimer(int clipHash)
    {
        // 1. 获取当前要播放动画的总时长，初始化倒计时器
        timer = new CountdownTimer(GetAnimationLength(clipHash));
        
        // 2. 订阅定时器开始事件：动画开始时，使用 CrossFade 丝滑过渡到攻击动画
        timer.OnTimerStart += () => animator.CrossFade(clipHash, k_crossfadeDuration);
        
        // 3. 订阅定时器结束事件：攻击动作播放完毕后，自动切回移动/待机动画
        timer.OnTimerStop += () => animator.CrossFade(locomotionClip, k_crossfadeDuration);
        
        // 4. 启动定时器
        timer.Start();
    }

    // 性能优化：获取动画剪辑的原始时长
    public float GetAnimationLength(int hash)
    {
        // 1. 先查缓存字典，如果之前获取过，直接返回，极大提升性能
        if (_animationLengthCache.TryGetValue(hash, out float cachedLength))
        {
            return cachedLength;
        }

        // 2. 如果缓存中没有，则遍历 Animator 控制器中的所有动画剪辑进行查找
        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
        {
            if (Animator.StringToHash(clip.name) == hash)
            {
                // 3. 找到后存入缓存字典，方便下次直接读取
                _animationLengthCache[hash] = clip.length;
                return clip.length;
            }
        }

        // 如果找不到对应的动画，返回 -1 作为异常标识
        return -1f;
    }

    // 抽象方法：强制子类（如 PlayerAnimationController, EnemyAnimationController）实现具体的哈希值设定
    protected abstract void SetLocomotionClip();
    protected abstract void SetAttackClip();
    protected abstract void SetSpeedHash();
}