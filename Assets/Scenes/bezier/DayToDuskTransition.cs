using UnityEngine;
using System.Collections;

public class DayToDuskTransition : MonoBehaviour
{
    [Header("灯光过渡设置")]
    public Light directionalLight;
    public Color targetColor = new Color(1f, 0.95f, 0.8f); // 灯光渐变目标颜色
    public float targetIntensity = 0.5f;                   // 灯光渐变目标强度
    public float transitionDuration = 5f;                  // 灯光渐变时间

    private Color initialColor;
    private float initialIntensity;
    private bool isTransitioning = false;
    private float initialAngle = 60f;
    private float targetAngle = 20f;

    [Header("环境光过渡设置")]
    [Tooltip("延迟多少秒后开始环境光强度渐变")]
    public float ambientTransitionDelay = 2f;
    [Tooltip("环境光强度渐变所需时间")]
    public float ambientTransitionDuration = 5f;
    [Tooltip("环境光强度目标值（0表示完全黑）")]
    public float endAmbientIntensity = 0f;

    // 用于记录场景初始的环境光强度
    private float initialAmbientIntensity;

    [Header("模式切换设置")]
    [Tooltip("引用 ModeSwitcher 脚本，当 mode 变为 1 时触发光照过渡")]
    public ModeSwitcher modeSwitcher;
    private bool triggered = false;

    void Start()
    {
        // 如果没有指定灯光，则尝试从自身获取
        if (directionalLight == null)
        {
            directionalLight = GetComponent<Light>();
        }
        // 记录初始灯光信息
        initialColor = directionalLight.color;
        initialIntensity = directionalLight.intensity;

        // 记录初始环境光强度（对应Lighting面板中的Intensity Multiplier）
        initialAmbientIntensity = RenderSettings.ambientIntensity;
    }

    void Update()
    {
        // 当mode变为1且没有正在过渡时，触发渐变
        if (!triggered && modeSwitcher != null && modeSwitcher.mode == 1 && !isTransitioning)
        {
            // 启动灯光渐变协程
            StartCoroutine(TransitionToDusk());
            // 启动环境光强度渐变协程
            StartCoroutine(TransitionAmbientIntensity());
            triggered = true;
        }
    }

    // -----------------------
    // 1. 灯光渐变协程
    // -----------------------
    IEnumerator TransitionToDusk()
    {
        isTransitioning = true;
        float timer = 0f;
        float initialRotationX = directionalLight.transform.rotation.eulerAngles.x;

        while (timer < transitionDuration)
        {
            float t = timer / transitionDuration;
            // 灯光颜色插值
            directionalLight.color = Color.Lerp(initialColor, targetColor, t);
            // 灯光强度插值
            directionalLight.intensity = Mathf.Lerp(initialIntensity, targetIntensity, t);
            // 灯光角度插值
            float currentRotationX = Mathf.Lerp(initialAngle, targetAngle, t);
            directionalLight.transform.rotation = Quaternion.Euler(currentRotationX,
                directionalLight.transform.rotation.eulerAngles.y,
                directionalLight.transform.rotation.eulerAngles.z);

            timer += Time.deltaTime;
            yield return null;
        }

        // 确保最终数值
        directionalLight.color = targetColor;
        directionalLight.intensity = targetIntensity;
        directionalLight.transform.rotation = Quaternion.Euler(targetAngle,
            directionalLight.transform.rotation.eulerAngles.y,
            directionalLight.transform.rotation.eulerAngles.z);

        isTransitioning = false;
    }

    // -----------------------
    // 2. 环境光强度渐变协程
    // -----------------------
    IEnumerator TransitionAmbientIntensity()
    {
        // 等待一段延迟后再开始渐变
        yield return new WaitForSeconds(ambientTransitionDelay);

        float timer = 0f;
        // 以当前场景的环境光强度作为插值起点
        float startIntensity = RenderSettings.ambientIntensity;

        while (timer < ambientTransitionDuration)
        {
            float t = timer / ambientTransitionDuration;
            // 通过Lerp将ambientIntensity从当前值插值到目标值
            RenderSettings.ambientIntensity = Mathf.Lerp(startIntensity, endAmbientIntensity, t);

            timer += Time.deltaTime;
            yield return null;
        }

        // 确保最终数值
        RenderSettings.ambientIntensity = endAmbientIntensity;
    }

    // -----------------------
    // 退出运行时恢复初始环境光强度
    // -----------------------
    private void OnApplicationQuit()
    {
        // 恢复初始环境光强度
        RenderSettings.ambientIntensity = initialAmbientIntensity;
    }
}
