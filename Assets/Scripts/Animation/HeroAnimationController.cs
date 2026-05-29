using UnityEngine;

// HeroAnimationController：主角（Hero）的专属动画控制器
// 继承自你之前封装的 AnimationController 抽象基类，自动继承了高性能的动画切换、定时器驱动以及缓存优化能力
public class HeroAnimationController : AnimationController
{
    // 重写基类的抽象方法：设定主角的移动/待机动画哈希值
    protected override void SetLocomotionClip()
    {
        // 将 Animator 控制器中名为 "Locomotion" 的状态或动画剪辑名称转化为高效的 int 哈希值
        // 并赋值给基类受保护的 locomotionClip 字段，作为动作结束后的默认回归状态
        locomotionClip = Animator.StringToHash("Locomotion");
    }

    // 重写基类的抽象方法：设定主角的攻击动画哈希值
    protected override void SetAttackClip()
    {
        // 绑定主角专属的攻击动画 "Attack01_MagicWand"（魔杖攻击）
        // 当外界调用 Attack() 时，基类就会自动播放这个动画，并在定时器结束后切回 Locomotion
        attackClip = Animator.StringToHash("Attack01_MagicWand");
    }

    // 重写基类的抽象方法：设定控制移动速度的 Animator 参数哈希值
    protected override void SetSpeedHash()
    {
        // 绑定 Animator 中用于驱动 Blend Tree（混合树）的 "Speed" 浮点参数
        speedHash = Animator.StringToHash("Speed");
    }
}