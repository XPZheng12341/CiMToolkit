using UnityEngine;
using System.Collections;

public class LightIntensityController : MonoBehaviour
{
    [Tooltip("引用 ModeSwitcher 脚本，当 mode 为1时触发光强变化")]
    public ModeSwitcher modeSwitcher;

    // TODO
    [Tooltip("初始光强（建议为20）")]
    float startIntensity = 61;
    [Tooltip("目标光强（建议为5）")]
    public float targetIntensity = 5f;
    [Tooltip("光强渐变过渡时间（秒）")]
    public float transitionDuration = 2f;

    private Light pointLight;
    private bool isTransitioning = false;
    private bool hasTransitioned = false;

    void Start()
    {
        pointLight = GetComponent<Light>();
        if (pointLight == null)
        {
            Debug.LogError("未找到 Light 组件，请确保挂载了 LightIntensityController 的物体上有 Light 组件！");
            return;
        }
        // 设置初始光强
        pointLight.intensity = startIntensity;
    }

    void Update()
    {
        // 检测 mode 是否为 1，且没有正在进行过渡并且未完成过过渡
        if (!isTransitioning && modeSwitcher != null && modeSwitcher.mode == 1 && !hasTransitioned)
        {
            StartCoroutine(ChangeIntensity());
        }
    }

    IEnumerator ChangeIntensity()
    {
        isTransitioning = true;
        float elapsedTime = 0f;
        float initialIntensity = pointLight.intensity;

        while (elapsedTime < transitionDuration)
        {
            elapsedTime += Time.deltaTime;
            float t = Mathf.Clamp01(elapsedTime / transitionDuration);
            // 使用插值计算当前光强
            pointLight.intensity = Mathf.Lerp(initialIntensity, targetIntensity, t);
            yield return null;
        }
        pointLight.intensity = targetIntensity;
        isTransitioning = false;
        hasTransitioned = true;
    }
}
