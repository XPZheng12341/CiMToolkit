using System;
using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;
using System.Collections.Generic;

public class ControllerDrawLine2 : MonoBehaviour
{
    public LineRenderer trailLineRenderer; // 用于绘制轨迹的 LineRenderer
    public InputActionReference triggerActionReference; // 扳机键动作引用 (XRI LeftHand Interaction/Activate)
    public InputActionReference positionActionReference; // 控制器位置动作引用 (XRI LeftHand/Position)

    public GameObject largeCirclePrefab; // 大圆的预制件
    public GameObject largeCircleInstance; // 实例化的大圆对象
    public GameObject largeCircleStartInstance;
    private Vector3 lcpScale;

    // 引用 DynamicMultiCurveAnimator2 脚本，其中 redMarkerInstance 已设为 public
    public DynamicMultiCurveAnimator2 dynamicMultiCurveAnimator2;
    public SimpleGuideLineLeft simpleGuideLineLeft;
    public SimpleGuideLine simpleGuideLine;

    // 添加 ModeSwitcher 引用
    public ModeSwitcher modeSwitcher;

    private bool isDrawing = false; // 是否正在画线

    // 轨迹点（采样后的位置）
    private readonly List<Vector3> trailPoints = new List<Vector3>();
    // 每个点生成的时间（秒）
    private readonly List<float> trailPointTimes = new List<float>();

    public float scaleFactor = 0.01f;      // 保留，暂未使用
    private float minDistanceThreshold = 0.001f; // 控制采样精度：越小越密

    private int maxTrailLength = 500;        // 保险上限
    private float maxLineWidth = 0.1f;       // 线段最粗
    private float minLineWidth = 0.01f;      // 线段最细

    // 最近一次用于“是否加点”的采样位置（未平滑）
    private Vector3 lastSampleBasePosition;
    private bool hasLastSample = false;

    // 重用的坐标缓存数组
    private Vector3[] trailPointBuffer;

    [Header("按时间消散设置")]
    [Tooltip("每个轨迹点的生存时间（秒），超过后自动消失并变细")]
    public float pointLifetime = 2.0f;

    [Header("抗抖动平滑设置（Binomial 滤波）")]
    public bool enableAntiJitter = true;
    [Range(1, 4)]
    public int antiJitterOrder = 2;     // 对应 order
    [Range(1, 4)]
    public int antiJitterPasses = 1;    // 对应 passes
    public bool antiJitterPreserveEnds = true;

    [Header("大圆重定位设置")]
    [Tooltip("是否启用大圆重定位覆盖：初始时大圆出现在指定位置，后续移动时基于控制器偏移更新")]
    public bool overrideCirclePosition = false;
    [Tooltip("指定大圆显示的目标世界坐标")]
    public Vector3 specifiedCirclePosition = new Vector3(0, 1.5f, 0);
    [Tooltip("指定大圆显示的目标方向（目标旋转）")]
    public Quaternion specifiedCircleRotation = Quaternion.identity;

    // 重定位基准
    private Vector3 initialControllerTrackingPosition = Vector3.zero;
    private Quaternion initialControllerTrackingRotation = Quaternion.identity;
    private Vector3 repositionTargetPosition;
    private bool hasRelocated = false;

    // 缩放动画协程
    private Coroutine scaleRoutine;

    void Start()
    {
        if (trailLineRenderer != null)
        {
            trailLineRenderer.positionCount = 0;
            trailLineRenderer.startColor = Color.black;
            trailLineRenderer.endColor = Color.black;
        }

        if (largeCirclePrefab != null)
        {
            lcpScale = largeCirclePrefab.transform.localScale;
        }
    }

    void Update()
    {
        // 当 ModeSwitcher 的 mode 为 1 时，清除所有画线内容并禁用功能
        if (modeSwitcher != null && modeSwitcher.mode == 1)
        {
            trailPoints.Clear();
            trailPointTimes.Clear();
            hasLastSample = false;

            if (trailLineRenderer != null)
                trailLineRenderer.positionCount = 0;

            // 清理起始圆（否则会残留）
            if (largeCircleStartInstance != null)
            {
                if (scaleRoutine != null) { StopCoroutine(scaleRoutine); scaleRoutine = null; }
                Destroy(largeCircleStartInstance);
                largeCircleStartInstance = null;
            }

            if (largeCircleInstance != null)
            {
                if (scaleRoutine != null) { StopCoroutine(scaleRoutine); scaleRoutine = null; }
                Destroy(largeCircleInstance);
                largeCircleInstance = null;
            }

            isDrawing = false;
            return;
        }

        HandleTriggerInput();

        // 每帧：画线时采样 + 按时间消散 + 抗抖动 + 宽度更新
        UpdateTrail();
    }

    // 处理扳机键输入，开始和结束画线，同时判断是否进行重定位
    void HandleTriggerInput()
    {
        bool triggerPressed = triggerActionReference.action.ReadValue<float>() > 0.5f;

        // 当扣动扳机且当前未处于画线状态时，表示开始新一次画线
        if (triggerPressed && !isDrawing)
        {
            isDrawing = true;
            trailPoints.Clear();
            trailPointTimes.Clear();
            hasLastSample = false;
            if (trailLineRenderer != null)
                trailLineRenderer.positionCount = 0;
            SetParticleVisible(largeCircleInstance, true);

            Vector3 rawPosition = transform.position;
            Vector3 position = rawPosition + new Vector3(0f, 0f, 0.4f);

            if (overrideCirclePosition)
            {
                // 初次重定位：第一次扣动扳机时，使用指定位置
                if (!hasRelocated)
                {
                    initialControllerTrackingPosition = rawPosition;
                    initialControllerTrackingRotation = transform.rotation;
                    repositionTargetPosition = specifiedCirclePosition;
                    hasRelocated = true;
                    position = specifiedCirclePosition;
                }
                else
                {
                    // 后续重定位：根据 redMarker 位置
                    if (simpleGuideLineLeft != null && simpleGuideLine != null &&
                        simpleGuideLine.begingame == 0 && simpleGuideLineLeft.redMarkerInstance != null)
                    {
                        initialControllerTrackingPosition = rawPosition;
                        initialControllerTrackingRotation = transform.rotation;
                        repositionTargetPosition = simpleGuideLineLeft.redMarkerInstance.transform.position;
                        position = repositionTargetPosition;
                    }
                    if (dynamicMultiCurveAnimator2 != null && simpleGuideLine != null &&
                        simpleGuideLine.begingame == 1 && dynamicMultiCurveAnimator2.redMarkerInstance != null)
                    {
                        initialControllerTrackingPosition = rawPosition;
                        initialControllerTrackingRotation = transform.rotation;
                        repositionTargetPosition = dynamicMultiCurveAnimator2.redMarkerInstance.transform.position;
                        position = repositionTargetPosition;
                    }
                }
            }

            //if (largeCirclePrefab != null && largeCircleInstance == null)
            //{
            //    largeCircleInstance = Instantiate(largeCirclePrefab, position, specifiedCircleRotation);
            //    // TODO
            //    // 关掉了粒子动画
            //    AddSpecialEffects(largeCircleInstance);
            //}

            // 1) largeCircleInstance：仍然实例化（供其他脚本引用手柄位置），但隐藏可视化
            if (largeCirclePrefab != null && largeCircleInstance == null)
            {
                largeCircleInstance = Instantiate(largeCirclePrefab, position, specifiedCircleRotation);
                SetCircleVisualVisible(largeCircleInstance, false); //不显示“跟手柄走的圆”
                AddSpecialEffects(largeCircleInstance);
            }

            // 2) largeCircleStartInstance：按下瞬间在起点生成一个可见圆（复用同一个 prefab 图案）
            if (largeCirclePrefab != null)
            {
                if (largeCircleStartInstance != null)
                {
                    if (scaleRoutine != null) { StopCoroutine(scaleRoutine); scaleRoutine = null; }
                    Destroy(largeCircleStartInstance);
                    largeCircleStartInstance = null;
                }

                largeCircleStartInstance = Instantiate(largeCirclePrefab, position, specifiedCircleRotation);
                largeCircleStartInstance.transform.localScale *= 0.2f;
                //起始圆需要显示并保留特效（如果你不想要特效，把下一行删掉即可）
                //AddSpecialEffects(largeCircleStartInstance);
            }
        }

        // 当扳机释放时，结束当前画线，并销毁大圆实例
        //if (!triggerPressed && isDrawing)
        //{
        //    isDrawing = false;
        //    if (largeCircleInstance != null)
        //    {
        //        if (scaleRoutine != null) { StopCoroutine(scaleRoutine); scaleRoutine = null; }
        //        Destroy(largeCircleInstance);
        //        largeCircleInstance = null;
        //    }
        //}
        if (!triggerPressed && isDrawing)
        {
            isDrawing = false;

            // 松开扳机：线立刻消失
            trailPoints.Clear();
            trailPointTimes.Clear();
            hasLastSample = false;
            trailLineRenderer.positionCount = 0;
            SetParticleVisible(largeCircleInstance, false);

            // 松开扳机：起始圆立刻消失
            if (largeCircleStartInstance != null)
            {
                if (scaleRoutine != null) { StopCoroutine(scaleRoutine); scaleRoutine = null; }
                Destroy(largeCircleStartInstance);
                largeCircleStartInstance = null;
            }

            // largeCircleInstance 保留（给其他脚本引用），但继续保持不可见
            if (largeCircleInstance != null)
            {
                SetCircleVisualVisible(largeCircleInstance, false);
            }
        }
    }

    // 更新轨迹 + 消散 + 抗抖动
    void UpdateTrail()
    {
        float now = Time.time;

        // 1. 正在画线时：采样新点
        if (isDrawing)
        {
            Vector3 rawPosition = transform.position;

            // “基准位置”：应用重定位
            Vector3 basePosition = rawPosition + new Vector3(0f, 0f, 0.4f);

            if (overrideCirclePosition)
            {
                Vector3 rawOffset = rawPosition - initialControllerTrackingPosition;
                Quaternion correctionRotation = specifiedCircleRotation * Quaternion.Inverse(initialControllerTrackingRotation);
                Vector3 correctedOffset = correctionRotation * rawOffset;
                basePosition = repositionTargetPosition + correctedOffset;
            }

            // 更新大圆位置（用未平滑位置，避免滞后感）
            if (largeCircleInstance != null)
            {
                largeCircleInstance.transform.position = basePosition;
                largeCircleInstance.transform.rotation =
                    specifiedCircleRotation * Quaternion.Inverse(initialControllerTrackingRotation) * transform.rotation;
            }

            // 是否采样新点：基于 basePosition 的位移
            bool shouldAddPoint = false;
            if (!hasLastSample)
            {
                shouldAddPoint = true;
            }
            else
            {
                float distance = Vector3.Distance(lastSampleBasePosition, basePosition);
                if (distance >= minDistanceThreshold)
                    shouldAddPoint = true;
            }

            if (shouldAddPoint)
            {
                trailPoints.Add(basePosition);
                trailPointTimes.Add(now);
                lastSampleBasePosition = basePosition;
                hasLastSample = true;
            }
        }

        // 2. 按时间消散：移除超龄点
        if (!isDrawing && trailPoints.Count > 0)
        {
            float cutoff = now - pointLifetime;
            int removeCount = 0;

            for (int i = 0; i < trailPointTimes.Count; i++)
            {
                if (trailPointTimes[i] < cutoff)
                {
                    removeCount++;
                }
                else
                {
                    break;
                }
            }

            if (removeCount > 0)
            {
                trailPoints.RemoveRange(0, removeCount);
                trailPointTimes.RemoveRange(0, removeCount);
            }
        }

        // 3. 保险：数量过大时按长度裁剪
        if (trailPoints.Count > maxTrailLength)
        {
            int overflow = trailPoints.Count - maxTrailLength;
            trailPoints.RemoveRange(0, overflow);
            trailPointTimes.RemoveRange(0, overflow);
        }

        // 4. 生成“渲染用”的平滑点
        int count = trailPoints.Count;
        if (count == 0 || trailLineRenderer == null)
        {
            if (trailLineRenderer != null)
                trailLineRenderer.positionCount = 0;
            return;
        }

        List<Vector3> renderPoints = trailPoints;
        if (enableAntiJitter && count >= 2)
        {
            renderPoints = AntiJitterLerp(trailPoints, antiJitterOrder, antiJitterPasses, antiJitterPreserveEnds);
        }

        int renderCount = renderPoints.Count;

        if (trailPointBuffer == null || trailPointBuffer.Length < renderCount)
        {
            int size = Math.Max(renderCount, maxTrailLength);
            trailPointBuffer = new Vector3[size];
        }

        renderPoints.CopyTo(trailPointBuffer);
        trailLineRenderer.positionCount = renderCount;
        trailLineRenderer.SetPositions(trailPointBuffer);

        // 5. 按时间更新宽度（越老越细）
        UpdateLineWidthCurve(now, count);
    }

    // 宽度只根据“时间”变细
    void UpdateLineWidthCurve(float now, int count)
    {
        if (isDrawing)
        {
            float w = maxLineWidth * 0.2f; // 或者你想用别的固定宽度
            AnimationCurve constantCurve = new AnimationCurve();
            constantCurve.AddKey(0f, w);
            constantCurve.AddKey(1f, w);
            trailLineRenderer.widthCurve = constantCurve;
            trailLineRenderer.widthMultiplier = 1.0f;
            trailLineRenderer.numCornerVertices = 10;
            trailLineRenderer.numCapVertices = 10;
            return;
        }
        if (count <= 0 || trailPoints.Count != trailPointTimes.Count || trailLineRenderer == null)
            return;

        AnimationCurve widthCurve = new AnimationCurve();

        if (count == 1)
        {
            float age = now - trailPointTimes[0];
            float life01 = Mathf.Clamp01(age / pointLifetime);
            float lifeFactor = 1f - life01;

            float width = Mathf.Lerp(minLineWidth, maxLineWidth, lifeFactor);
            widthCurve.AddKey(0f, width);
            widthCurve.AddKey(1f, width);
        }
        else
        {
            for (int i = 0; i < count; i++)
            {
                float tPos = i / (float)(count - 1); // 0~1，只做横坐标

                float age = now - trailPointTimes[i];
                float life01 = Mathf.Clamp01(age / pointLifetime);
                float lifeFactor = 1f - life01; // 新点 1，老点 0

                float width = Mathf.Lerp(minLineWidth, maxLineWidth, lifeFactor);
                widthCurve.AddKey(tPos, width);
            }
        }

        trailLineRenderer.widthCurve = widthCurve;
        trailLineRenderer.widthMultiplier = 1.0f;
        trailLineRenderer.numCornerVertices = 10;
        trailLineRenderer.numCapVertices = 10;
    }

    // 抗抖动平滑：Binomial 核 + 多次 passes
    private static List<Vector3> AntiJitterLerp(IReadOnlyList<Vector3> line, int order = 2, int passes = 1, bool preserveEnds = true)
    {
        if (line == null || line.Count < 2)
            return line != null ? new List<Vector3>(line) : new List<Vector3>();

        order = Mathf.Max(1, order);
        passes = Mathf.Max(1, passes);

        float[] kernel = MakeBinomialKernel(order);
        int windowSize = kernel.Length;

        List<Vector3> cur = new List<Vector3>(line);

        for (int p = 0; p < passes; p++)
        {
            List<Vector3> nxt = new List<Vector3>(cur.Count);
            int half = windowSize / 2;

            for (int i = 0; i < cur.Count; i++)
            {
                if (preserveEnds && (i == 0 || i == cur.Count - 1))
                {
                    nxt.Add(cur[i]);
                    continue;
                }

                Vector3 acc = Vector3.zero;
                for (int k = -half; k <= half; k++)
                {
                    int idx = Mathf.Clamp(i + k, 0, cur.Count - 1);
                    float w = kernel[k + half];
                    acc += w * cur[idx];
                }

                nxt.Add(acc); // 核已归一化
            }

            cur = nxt;
        }

        return cur;
    }

    private static float[] MakeBinomialKernel(int order)
    {
        int n = 2 * order;
        float[] coeff = new float[n + 1];

        // 计算 C(n, i)
        for (int i = 0; i <= n; i++)
        {
            coeff[i] = Binomial(n, i);
        }

        // 归一化
        float sum = 0f;
        for (int i = 0; i < coeff.Length; i++)
            sum += coeff[i];

        if (sum > 0f)
        {
            for (int i = 0; i < coeff.Length; i++)
                coeff[i] /= sum;
        }

        return coeff;
    }

    private static float Binomial(int n, int k)
    {
        if (k < 0 || k > n) return 0f;
        if (k == 0 || k == n) return 1f;

        if (k > n - k) k = n - k;

        double c = 1.0;
        for (int i = 1; i <= k; i++)
        {
            c = c * (n - (k - i)) / i;
        }

        return (float)c;
    }

    // 添加特效和动画
    void AddSpecialEffects(GameObject circle)
    {
        Renderer renderer = circle.GetComponent<Renderer>();
        if (renderer != null)
        {
            Material material = new Material(Shader.Find("Unlit/Color"));
            material.color = Color.black; // 左手保持黑色
            renderer.material = material;
        }

        if (scaleRoutine != null) { StopCoroutine(scaleRoutine); scaleRoutine = null; }
        scaleRoutine = StartCoroutine(ScaleOverTime(circle, 0.5f));

        ParticleSystem particleSystem = circle.AddComponent<ParticleSystem>();
        var mainModule = particleSystem.main;
        mainModule.startColor = Color.black;
        mainModule.startSize = 0.15f;
        mainModule.startLifetime = 0.8f;
        mainModule.simulationSpeed = 2.0f;

        var emission = particleSystem.emission;
        emission.rateOverTime = 15;

        ParticleSystemRenderer particleRenderer = particleSystem.GetComponent<ParticleSystemRenderer>();
        Material pointLightMaterial = new Material(Shader.Find("Particles/Standard Unlit"));
        pointLightMaterial.SetColor("_Color", Color.black);
        particleRenderer.material = pointLightMaterial;

        particleSystem.Play();
    }

    private static void SetParticleVisible(GameObject go, bool visible)
    {
        if (go == null) return;
        var ps = go.GetComponent<ParticleSystem>();
        if (ps == null) return;

        if (visible)
        {
            if (!ps.isPlaying) ps.Play();
        }
        else
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private static void SetCircleVisualVisible(GameObject circle, bool visible)
    {
        if (circle == null) return;

        var r = circle.GetComponent<Renderer>();
        if (r != null) r.enabled = visible;

        //var ps = circle.GetComponent<ParticleSystem>();
        //if (ps != null)
        //{
        //    if (visible)
        //    {
        //        if (!ps.isPlaying) ps.Play();
        //    }
        //    else
        //    {
        //        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        //    }
        //}
    }

    // 动态缩放动画
    private IEnumerator ScaleOverTime(GameObject obj, float duration)
    {
        if (obj == null) yield break;

        Vector3 initialScale = Vector3.zero;
        Vector3 targetScale = lcpScale * 0.2f;
        float time = 0f;

        while (time < duration)
        {
            if (obj == null) yield break;

            Transform tr = obj.transform;
            if (tr == null) yield break;

            tr.localScale = Vector3.Lerp(initialScale, targetScale, time / duration);
            time += Time.deltaTime;
            yield return null;
        }

        if (obj != null)
        {
            Transform tr = obj.transform;
            if (tr != null) tr.localScale = targetScale;
        }
    }
}
