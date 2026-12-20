using UnityEngine;
public class XiangTimeController : MonoBehaviour
{
    public GameObject objectXiang;
    public GameObject objectXiang2;
    public SimpleGuideLine simpleGuideLineScript;  // 增加对 SimpleGuideLine 脚本的引用
    public ModeSwitcher modeSwitcher;

    private IXiang xiang;
    private IXiang xiang2;

    // 用于记录时间，初始时不赋值
    private float startTime;
    private bool timerStarted = false;  // 标记是否已经开始计时

    public float duration = 180f;  // 从100到0的持续时间（单位秒）
    public float duration2 = 20f;  // 从100到0的持续时间（单位秒）

    void Start()
    {
        xiang = objectXiang.GetComponent<IXiang>();
        xiang2 = objectXiang2.GetComponent<IXiang>();

        if (modeSwitcher != null)
        {
            duration2 = modeSwitcher.switchDelay;
        }
    }

    void Update()
    {
        // 如果还未开始计时，则检测 simpleGuideLine 的 begingame 状态
        if (!timerStarted)
        {
            if (simpleGuideLineScript != null && simpleGuideLineScript.begingame == 1)
            {
                timerStarted = true;
                startTime = Time.time;  // 在第一次检测到 begingame 为 1 时记录开始时间
            }
            else
            {
                return; // 尚未满足条件，直接返回，不进行后续更新
            }
        }

        // 计时后执行后续逻辑
        float elapsedTime = Time.time - startTime;

        // 只有在经过1秒后，才开始变化
        if (elapsedTime >= 1f)
        {
            float t = Mathf.Clamp01((elapsedTime - 1f) / duration);
            float t2 = Mathf.Clamp01((elapsedTime - 1f) / duration2);
            float value = Mathf.Lerp(100f, 0f, t);
            float value2 = Mathf.Lerp(100f, 0f, t2);

            xiang.SetLength(value);
            xiang2.SetLength(value2);
        }
    }
}
