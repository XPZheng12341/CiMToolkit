using UnityEngine;

public class PlayVoiceOnEnter : StateMachineBehaviour
{
    // 在 Inspector 中为每个状态分配对应的语音
    public AudioClip voiceClip;

    private AudioSource audioSource;
    private ModeSwitcher modeSwitcher;
    private bool triedFindModeSwitcher = false;

    // 只在第一次需要时查找一次 ModeSwitcher，并缓存起来
    private void EnsureRefs(Animator animator)
    {
        if (!triedFindModeSwitcher)
        {
            // 在整个场景中查找唯一的 ModeSwitcher
            modeSwitcher = Object.FindObjectOfType<ModeSwitcher>();
            triedFindModeSwitcher = true;

            if (modeSwitcher == null)
            {
                Debug.LogWarning("PlayVoiceOnEnter: 场景中没有找到 ModeSwitcher。");
            }
        }

        if (audioSource == null)
        {
            // 假设 AudioSource 挂载在 Animator 的同一 GameObject 上
            audioSource = animator.GetComponent<AudioSource>();
        }
    }

    // 状态进入时调用
    public override void OnStateEnter(Animator animator, AnimatorStateInfo stateInfo, int layerIndex)
    {
        EnsureRefs(animator);

        //  这里改成看 timeUp，而不是 mode == 1 ☆
        if (modeSwitcher != null && modeSwitcher.timeUp)
        {
            Debug.Log("计时结束（timeUp = true），跳过语音：" + (voiceClip != null ? voiceClip.name : "null"));
            return;
        }

        if (audioSource != null && voiceClip != null)
        {
            audioSource.PlayOneShot(voiceClip);
            Debug.Log("播放语音：" + voiceClip.name);
        }
    }
}
