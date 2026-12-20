using UnityEngine;
using System.Collections;

public class BubblePulse : MonoBehaviour
{
    [Header("气泡参数")]
    [Tooltip("气泡显示的总时长（秒）")]
    public float bubbleDuration = 10.0f;
    [Tooltip("气泡脉动时的最小缩放倍数")]
    public float bubbleMinScale = 0.5f;
    [Tooltip("气泡脉动时的最大缩放倍数")]
    public float bubbleMaxScale = 1.0f;
    [Tooltip("脉动大小变化曲线，可在 Inspector 中编辑")]
    public AnimationCurve pulseCurve = AnimationCurve.EaseInOut(0, 0, 1, 1);
    [Tooltip("物体渐渐出现的时间（秒）")]
    public float fadeInDuration = 1.0f;
    [Tooltip("渐变出现后保持静止状态的时长（秒）")]
    public float pulseDelay = 1.0f;

    [Header("脉动周期设置")]
    [Tooltip("脉动循环总时长（秒），例如设置为 8 秒")]
    public float pulseCycleDuration = 8.0f;  // 固定 8 秒一个周期

    // 控制气泡显示状态
    private bool isActive = false;
    // 记录气泡激活时的时间
    private float spawnTime;
    // 记录初始缩放（方便恢复）
    private Vector3 initialScale;
    // 渐变显示进度（0~1），用于处理渐变阶段的缩放和透明度
    private float fadeInProgress = 0f;
    // 激活延迟（秒）
    public float activationDelay = 3.0f;
    private Coroutine activationCoroutine;
    // 当前物体的 Renderer
    private Renderer objectRenderer;

    [Header("模式切换设置")]
    [Tooltip("引用 ModeSwitcher 脚本，当 mode 变为 1 时激活气泡")]
    public ModeSwitcher modeSwitcher;
    // 避免重复触发
    private bool triggered = false;

    [Header("音频参数")]
    [Tooltip("气泡开始放大时播放的音频")]
    public AudioClip expansionAudioClip;
    [Tooltip("气泡开始缩小时播放的音频")]
    public AudioClip contractionAudioClip;
    private AudioSource audioSource;

    // 定义脉动阶段枚举
    private enum PulsePhase
    {
        Expanding,    // 放大阶段
        MaxPause,     // 达到最大后停顿阶段
        Contracting,  // 缩小阶段
        MinPause      // 达到最小后停顿阶段
    }
    private PulsePhase lastPhase = PulsePhase.MinPause;
    private int cycleCounter = 0; // 记录已经完成的完整周期数

    void Start()
    {
        // 获取当前物体的 Renderer 组件
        objectRenderer = GetComponent<Renderer>();
        if (objectRenderer == null)
        {
            Debug.LogError("当前物体没有 Renderer 组件，请检查！");
        }

        // 记录初始缩放
        initialScale = transform.localScale;

        // 初始时隐藏物体
        if (objectRenderer != null)
            objectRenderer.enabled = false;

        // 获取或添加 AudioSource 组件
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
        {
            audioSource = gameObject.AddComponent<AudioSource>();
        }
    }

    void Update()
    {
        // 当检测到 modeSwitcher.mode 变为 1 且尚未激活时触发
        if (!triggered && modeSwitcher != null && modeSwitcher.mode == 1 && !isActive)
        {
            if (activationCoroutine != null)
                StopCoroutine(activationCoroutine);
            activationCoroutine = StartCoroutine(ActivateAfterDelay(activationDelay));
            triggered = true;
        }

        if (isActive)
        {
            float elapsed = Time.time - spawnTime;

            // 超过设定存在时长后隐藏气泡
            if (elapsed > bubbleDuration)
            {
                DeactivateBubble();
                return;
            }

            // 阶段1：渐变出现阶段
            if (elapsed < fadeInDuration)
            {
                transform.localScale = initialScale * fadeInProgress;
            }
            // 阶段2：静止阶段（不脉动）
            else if (elapsed < fadeInDuration + pulseDelay)
            {
                transform.localScale = initialScale;
            }
            // 阶段3：脉动阶段：包含放大、最大停顿、缩小、最小停顿
            else
            {
                // 计算脉动开始后的时间
                float pulseTime = elapsed - fadeInDuration - pulseDelay;
                // 固定停顿时长为 0.5 秒
                float pauseDuration = 0.5f;
                // 根据总周期计算放大和缩小的过渡时长
                float transitionDuration = (pulseCycleDuration - 2 * pauseDuration) / 2.0f;
                // 总周期 = pulseCycleDuration
                float cycleTime = pulseCycleDuration;
                // 当前周期内的时间
                float currentCycleTime = pulseTime % cycleTime;

                PulsePhase currentPhase;

                // 如果上一阶段为缩小，并且当前周期时间处于新周期早期（小于停顿时长），则强制为 MinPause
                if (lastPhase == PulsePhase.Contracting && currentCycleTime < pauseDuration)
                {
                    currentPhase = PulsePhase.MinPause;
                }
                else if (currentCycleTime < transitionDuration)
                {
                    currentPhase = PulsePhase.Expanding;
                }
                else if (currentCycleTime < transitionDuration + pauseDuration)
                {
                    currentPhase = PulsePhase.MaxPause;
                }
                else if (currentCycleTime < transitionDuration + pauseDuration + transitionDuration)
                {
                    currentPhase = PulsePhase.Contracting;
                }
                else
                {
                    currentPhase = PulsePhase.MinPause;
                }

                // 检测阶段切换并播放音频（仅在前 8 个完整周期内播放）
                if (lastPhase != PulsePhase.Expanding && currentPhase == PulsePhase.Expanding)
                {
                    cycleCounter++; // 新周期开始计数
                    if (cycleCounter <= 8 && expansionAudioClip != null && audioSource != null)
                    {
                        audioSource.PlayOneShot(expansionAudioClip);
                    }
                }
                if (lastPhase != PulsePhase.Contracting && currentPhase == PulsePhase.Contracting)
                {
                    if (cycleCounter <= 8 && contractionAudioClip != null && audioSource != null)
                    {
                        audioSource.PlayOneShot(contractionAudioClip);
                    }
                }

                // 根据当前阶段计算缩放值
                float currentScale = bubbleMinScale;
                if (currentPhase == PulsePhase.Expanding)
                {
                    float normalized = currentCycleTime / transitionDuration;
                    currentScale = Mathf.Lerp(bubbleMinScale, bubbleMaxScale, normalized);
                }
                else if (currentPhase == PulsePhase.MaxPause)
                {
                    currentScale = bubbleMaxScale;
                }
                else if (currentPhase == PulsePhase.Contracting)
                {
                    float normalized = (currentCycleTime - transitionDuration - pauseDuration) / transitionDuration;
                    currentScale = Mathf.Lerp(bubbleMaxScale, bubbleMinScale, normalized);
                }
                else // 当前为 MinPause 阶段
                {
                    currentScale = bubbleMinScale;
                }

                transform.localScale = initialScale * currentScale;
                lastPhase = currentPhase;
            }
        }
    }

    IEnumerator ActivateAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        ActivateBubble();
    }

    // 激活气泡：显示物体、记录激活时间，并启动渐变显示协程（处理透明度渐变）
    void ActivateBubble()
    {
        isActive = true;
        spawnTime = Time.time;
        fadeInProgress = 0f;
        if (objectRenderer != null)
        {
            objectRenderer.enabled = true;
            Material mat = objectRenderer.material;
            Color color = mat.color;
            color.a = 0f;
            mat.color = color;
            StartCoroutine(FadeIn());
        }
    }

    // 渐变显示协程：在 fadeInDuration 内将材质的 Alpha 从 0 增加到 1，同时更新 fadeInProgress
    IEnumerator FadeIn()
    {
        float elapsed = 0f;
        Material mat = objectRenderer.material;
        Color color = mat.color;
        while (elapsed < fadeInDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / fadeInDuration);
            color.a = Mathf.Lerp(0f, 1f, t);
            mat.color = color;
            fadeInProgress = t;
            yield return null;
        }
        color.a = 1f;
        mat.color = color;
        fadeInProgress = 1f;
    }

    // 渐变隐藏协程：在 fadeInDuration 内将材质的 Alpha 从 1 减少到 0，同时更新 fadeInProgress
    IEnumerator FadeOut()
    {
        float elapsed = 0f;
        Material mat = objectRenderer.material;
        Color color = mat.color;
        Vector3 currentScale = transform.localScale; // 获取当前缩放值
        while (elapsed < fadeInDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / fadeInDuration);
            color.a = Mathf.Lerp(1f, 0f, t);  // 透明度逐渐减小
            transform.localScale = Vector3.Lerp(currentScale, Vector3.zero, t); // 缩放逐渐减小
            mat.color = color;
            fadeInProgress = 1 - t;  // 控制透明度逐渐减小
            yield return null;
        }
        color.a = 0f;
        mat.color = color;
        fadeInProgress = 0f;
        transform.localScale = Vector3.zero; // 最终缩放到零
    }

    // 隐藏气泡，并恢复初始状态
    void DeactivateBubble()
    {
        isActive = false;
        if (objectRenderer != null)
        {
            StartCoroutine(FadeOut()); // 渐变消失
        }
        // 不恢复初始缩放，保持当前缩放直到渐变结束
    }
}
