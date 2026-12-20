using UnityEngine;
using System.Collections;

public class BackgroundMusicController : MonoBehaviour
{
    [Header("音频设置")]
    // 第一段音频
    public AudioClip audioClip1;
    // 第二段音频
    public AudioClip audioClip2;
    // 第三段音频
    public AudioClip audioClip3;
    // 第三段音频
    public AudioClip audioClip4;
    // mode变为1后等待的初始延迟时间（秒），这里固定为2秒
    public float initialDelay = 2f;
    // 第一段音频播放完后等待多少秒再播放第二段音频
    public float delayAfterClip1 = 8f;
    // 第二段音频播放完后等待多少秒再播放第三段音频
    public float delayAfterClip2 = 60f;
    // 第三段音频播放完后等待多少秒再播放第四段音频
    public float delayAfterClip3 = 3f;

    [Header("模式开关")]
    [Tooltip("引用 ModeSwitcher 脚本，当 mode 变为 1 时触发音乐播放")]
    public ModeSwitcher modeSwitcher;

    // AudioSource 组件引用
    private AudioSource audioSource;
    // 防止重复触发播放序列
    private bool isSequencePlaying = false;
    // 确保播放序列只触发一次
    private bool hasSequencePlayed = false;

    void Start()
    {
        // 获取 AudioSource 组件
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            Debug.LogError("当前物体没有 AudioSource 组件，请添加一个！");
        }
        // 确保开始时停止播放
        audioSource.Stop();
    }

    void Update()
    {
        // 当 modeSwitcher.mode 变为 1 且当前没有正在播放序列且序列未播放过时，启动播放序列
        if (!isSequencePlaying && modeSwitcher != null && modeSwitcher.mode == 1 && !hasSequencePlayed)
        {
            StartCoroutine(PlaySequence());
        }
    }

    IEnumerator PlaySequence()
    {
        isSequencePlaying = true;

        // 等待初始延迟时间（2秒）
        yield return new WaitForSeconds(initialDelay);

        // 播放第一段音频
        if (audioClip1 != null)
        {
            audioSource.clip = audioClip1;
            audioSource.Play();
            // 等待第一段音频播放完毕
            yield return new WaitForSeconds(audioClip1.length);
        }
        else
        {
            Debug.LogWarning("未设置第一段音频 (AudioClip1)！");
        }

        // 等待第一段音频播放完后的额外延迟时间
        yield return new WaitForSeconds(delayAfterClip1);

        // 播放第二段音频
        if (audioClip2 != null)
        {
            audioSource.clip = audioClip2;
            audioSource.Play();
            // 等待第二段音频播放完毕
            yield return new WaitForSeconds(audioClip2.length);
        }
        else
        {
            Debug.LogWarning("未设置第二段音频 (AudioClip2)！");
        }

        // 等待第二段音频播放完后的额外延迟时间
        yield return new WaitForSeconds(delayAfterClip2);

        // 播放第三段音频
        if (audioClip3 != null)
        {
            audioSource.clip = audioClip3;
            audioSource.Play();
            // 等待第三段音频播放完毕
            yield return new WaitForSeconds(audioClip3.length);
        }
        else
        {
            Debug.LogWarning("未设置第三段音频 (AudioClip3)！");
        }

        // 等待第三段音频播放完后的额外延迟时间
        yield return new WaitForSeconds(delayAfterClip3);

        // 播放第四段音频
        if (audioClip4 != null)
        {
            audioSource.clip = audioClip4;
            audioSource.Play();
            // 等待第四段音频播放完毕
            yield return new WaitForSeconds(audioClip4.length);
        }
        else
        {
            Debug.LogWarning("未设置第四段音频 (AudioClip3)！");
        }

        // 播放序列结束后允许再次触发（这里设置为只触发一次）
        isSequencePlaying = false;
        hasSequencePlayed = true;
    }
}
