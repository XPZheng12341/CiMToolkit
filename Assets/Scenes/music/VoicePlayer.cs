using System.Collections;
using UnityEngine;

public class VoicePlayer : MonoBehaviour
{
    public AudioClip[] voiceClips;          // 必须包含7段语音
    public AudioSource audioSource;
    public ModeSwitcher modeSwitcher;
    public SimpleGuideLine simpleGuideLine;

    // 每段音频前的等待时间（注意顺序对应 voiceClips）
    private float[] waitTimes = new float[] { 30f, 26f, 21f, 46f, 38f, 39f, 25f };

    private Coroutine voiceRoutine;

    void Start()
    {
        audioSource.volume = 1.5f;
        voiceRoutine = StartCoroutine(PlayVoiceRoutine());
    }

    IEnumerator PlayVoiceRoutine()
    {
        // 等待开始
        while (simpleGuideLine.begingame != 1 && modeSwitcher.mode != 1)
        {
            yield return null;
        }

        // 确保语音数量足够
        if (voiceClips.Length < 7)
        {
            Debug.LogError("voiceClips 长度不足，必须包含 7 段语音！");
            yield break;
        }

        // 按顺序播放 7 段语音
        for (int i = 0; i < 7; i++)
        {
            // 如果 modeSwitcher.mode 在播放过程中变成 1 则直接停止
            if (modeSwitcher.mode == 1)
                yield break;

            // 播放前等待指定时间
            yield return new WaitForSeconds(waitTimes[i]);

            // 播放第 i 段语音
            AudioClip clip = voiceClips[i];
            audioSource.PlayOneShot(clip);

            // 等待语音播放完毕（如果播放时间内 mode==1 则提前退出）
            float playTime = clip.length;
            float timer = 0;

            while (timer < playTime)
            {
                if (modeSwitcher.mode == 1)
                    yield break;

                timer += Time.deltaTime;
                yield return null;
            }
        }
    }
}

