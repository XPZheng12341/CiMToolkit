using UnityEngine;
using System.Collections;

public class ModeSwitcher : MonoBehaviour
{
    [Header("模式切换设置")]
    [Tooltip("经过多少秒后切换模式（单位：秒）")]
    public float switchDelay = 30f;

    [Tooltip("模式变量（例如，0 表示初始模式，1 表示切换后的模式）")]
    public int mode = 0;

    [Header("与 SimpleGuideLine 的引用")]
    public SimpleGuideLine simpleGuideLineScript;

    [Header("人物动画（Taichi Animator）")]
    public Animator characterAnimator;   // 在 Inspector 里把人物的 Animator 拖进来

    [Header("状态标记")]
    [Tooltip("计时是否结束：一旦为 true，后续动作不再播放语音")]
    public bool timeUp = false;          //  新增：计时结束标记

    private bool timerStarted = false;

    void Update()
    {
        // 没有绑定就直接返回，避免空引用
        if (simpleGuideLineScript == null)
            return;

        // 你原来就是在这里把 begingame 设为 1
        simpleGuideLineScript.begingame = 1;

        // begingame 变为 1 后只启动一次计时
        if (!timerStarted && simpleGuideLineScript.begingame == 1)
        {
            timerStarted = true;
            StartCoroutine(SwitchModeAfterDelay());
        }
    }

    private IEnumerator SwitchModeAfterDelay()
    {
        // 1. 先等待指定时间
        yield return new WaitForSeconds(switchDelay);

        // 1.1 时间一到立刻标记：从现在开始不允许新的动作语音播放
        timeUp = true;
        Debug.Log("ModeSwitcher: 计时结束，禁止后续动作语音（timeUp = true）");

        // 2. 如果有绑定 Animator，就等待“当前动作”播放完成
        if (characterAnimator != null)
        {
            int layerIndex = 0;

            // 记录“计时结束这一刻”正在播放的状态
            AnimatorStateInfo stateInfo = characterAnimator.GetCurrentAnimatorStateInfo(layerIndex);
            int targetStateHash = stateInfo.fullPathHash;

            // 如果这个状态还没播完，就一直等到它播完或离开这个状态
            while (true)
            {
                stateInfo = characterAnimator.GetCurrentAnimatorStateInfo(layerIndex);

                // 不在当时那个状态了（说明这个动作已经结束并离开）
                if (stateInfo.fullPathHash != targetStateHash)
                    break;

                // normalizedTime >= 0.99 且不在过渡中，认为这个动作完整播放结束
                if (stateInfo.normalizedTime >= 0.99f && !characterAnimator.IsInTransition(layerIndex))
                    break;

                yield return null; // 等一帧
            }
        }

        // 3. 动作播完后再切换模式
        mode = 1;
        Debug.Log("模式已切换为 " + mode + "（计时结束并且当前动作完成之后）。");
    }
}
