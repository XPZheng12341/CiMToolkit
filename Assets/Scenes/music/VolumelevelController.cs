using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class VolumelevelController : MonoBehaviour
{
    [Header("音频设置")]
    [Tooltip("背景白噪音 AudioSource 1")]
    public AudioSource audioSource1;
    [Tooltip("背景白噪音 AudioSource 2")]
    public AudioSource audioSource2;
    [Tooltip("初始时的默认音量")]
    public float defaultVolume = 1.0f;
    [Tooltip("当 mode 为 1 时的目标音量")]
    public float lowVolume = 0.2f;
    [Tooltip("音量过渡的速度（值越大过渡越快）")]
    public float volumeTransitionSpeed = 1.0f;

    [Header("模式切换设置")]
    [Tooltip("引用 ModeSwitcher 脚本，当 mode 变为 1 时降低音量")]
    public ModeSwitcher modeSwitcher;

    void Start()
    {
        // 确保两个音频源均设置为循环播放，并设置初始音量
        if (audioSource1 != null)
        {
            audioSource1.loop = true;
            audioSource1.volume = defaultVolume;
            audioSource1.Play();
        }
        if (audioSource2 != null)
        {
            audioSource2.loop = true;
            audioSource2.volume = defaultVolume;
            audioSource2.Play();
        }
    }

    void Update()
    {
        if (modeSwitcher != null)
        {
            // 当 mode 为 1 时目标音量为 lowVolume，否则为 defaultVolume
            float targetVolume = (modeSwitcher.mode == 1) ? lowVolume : defaultVolume;

            if (audioSource1 != null)
            {
                // 平滑过渡当前音量到目标音量
                audioSource1.volume = Mathf.Lerp(audioSource1.volume, targetVolume, Time.deltaTime * volumeTransitionSpeed);
            }
            if (audioSource2 != null)
            {
                audioSource2.volume = Mathf.Lerp(audioSource2.volume, targetVolume, Time.deltaTime * volumeTransitionSpeed);
            }
        }
    }
}
