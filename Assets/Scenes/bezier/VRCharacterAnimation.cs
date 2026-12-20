using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using System.Collections;

public class VRCharacterAnimation : MonoBehaviour
{
    [Header("Character Animator")]
    public Animator characterAnimator; // 绑定人物动画
    public Animator characterAnimator2; // 绑定人物动画2

    [Header("Mode Switcher Reference")]
    public ModeSwitcher modeSwitcher; // 绑定ModeSwitcher脚本

    private bool act1Started = false;   // 用于标记 act1 动作是否已开始
    private bool sitTriggered = false;  // 用于标记 Sit 动作是否已执行

    void Start()
    {
        StartCoroutine(DelayedStartAnimation());
    }

    IEnumerator DelayedStartAnimation()
    {
        yield return new WaitForSeconds(18f); // 延迟18秒后开始act1动画
        StartAnimation();
    }

    void Update()
    { // 当mode为1且Sit动画未触发时，立即执行Sit动作
      if (modeSwitcher != null && modeSwitcher.mode == 1 && !sitTriggered)
        {
            SitAnimation();
        }
    }

        void StartAnimation()
    {
        if (characterAnimator != null && !act1Started)
        {
            characterAnimator.Play("act0"); // 播放act0动画
            characterAnimator2.Play("act0");
            act1Started = true;
        }
    }

    void SitAnimation()
    {
        if (characterAnimator != null)
        {
            characterAnimator.Play("Sit"); // 播放Sit动画
            characterAnimator2.Play("Sit");
            sitTriggered = true; // 标记Sit动作已经执行
        }
    }
}
