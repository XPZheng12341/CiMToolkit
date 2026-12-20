using UnityEngine;
using Mine;

public class GuideLineActivator : MonoBehaviour
{
    // 请在 Inspector 中将对应的 SimpleGuideLine 和 DynamicMultiCurveAnimator 拖拽到这里
    public SimpleGuideLine simpleGuideLineScript;
    public DynamicMultiCurveAnimator dynamicMultiCurveAnimator;

    void Update()
    {
        // 当检测到 begingame 为 1 且动画脚本还未启用时，就启用它
        if (simpleGuideLineScript != null && simpleGuideLineScript.begingame == 1)
        {
            if (!dynamicMultiCurveAnimator.enabled)
            {
                dynamicMultiCurveAnimator.enabled = true;

            }
        }
    }
}
