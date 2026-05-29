using UnityEngine;

// CactusAnimationController：仙人掌角色的专属动画控制器
// 继承自你之前封装的 AnimationController 抽象基类，自动获得了高性能的动画切换与定时器驱动能力
public class CactusAnimationController : AnimationController
{
    // 重写基类的抽象方法：设定仙人掌的移动/待机动画哈希值
    protected override void SetLocomotionClip()
    {
        // 将 Animator 控制器中名为 "Locomotion" 的状态或动画剪辑名称转化为高效的 int 哈希值
        // 并赋值给基类受保护的 locomotionClip 字段
        locomotionClip = Animator.StringToHash("Locomotion");
    }

    // 重写基类的抽象方法：设定仙人掌的攻击动画哈希值
    protected override void SetAttackClip()
    {
        // 绑定仙人掌专属的攻击动画 "Cactus_Attack01"
        // 当 GOAP 系统或外界调用 Attack() 时，基类就会自动播放这个动画
        attackClip = Animator.StringToHash("Cactus_Attack01");
    }

    // 重写基类的抽象方法：设定控制移动速度的 Animator 参数哈希值
    protected override void SetSpeedHash()
    {
        // 绑定 Animator 中用于驱动 Blend Tree（混合树）的 "Speed" 浮点参数
        speedHash = Animator.StringToHash("Speed");
    }
}