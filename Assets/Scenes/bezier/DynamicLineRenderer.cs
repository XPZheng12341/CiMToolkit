using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DynamicMultiCurveAnimator : MonoBehaviour
{
    public LineRenderer guideLineRenderer; // 引导线的 LineRenderer
    public Camera vrCamera; // VR 摄像机
    public GameObject redMarkerPrefab; // 引导线末端的小红圆
    public ControllerDrawLine controllerDrawLineScript; // 引用控制器画线脚本
    public Animator characterAnimator; // 控制人物模型的 Animator
    public Animator characterAnimator2;
    public float collinearityTolerance = 0.3f; // 容许误差
    public float guideSegmentLength = 0.3f; // 每次延伸的长度
    public int maxVisibleSegments = 10; // 引导线最大可见段数
    public Transform allCurvesParent; // 父对象，包含所有曲线

    // 新增颜色流动配置
    public Color guideHighlightColor = new Color(235 / 256f, 199 / 256f, 69 / 256f); // 引导线高亮颜色
    public Color guideBackgroundColor = Color.white; // 引导线背景色
    [Range(0, 1)] public float guideTransparency = 0.7f; // 引导线透明度
    public float guideColorsGap = 0.1f; // 颜色间隔
    public float guideFreshTime = 0.3f; // 引导线流动周期
    public float guideFreshSleep = 0.5f; // 下一次开始的时间

    [Header("模式切换设置")]
    [Tooltip("引用 ModeSwitcher 脚本，当 mode 变为 1 时引导线全部消失")]
    public ModeSwitcher modeSwitcher;

    public EncouragementDisplay encouragementDisplay;
    public DynamicMultiCurveAnimator2 leftHandGuideScript;
    private bool isSegmentFinished = false; // 当前曲线段是否完成
    public SimpleGuideLine simpleGuideLineScript;
    private bool gameStarted = false; // 标记是否已检测到 begingame 为 1，开始初始化


    // 私有变量
    private List<Transform[]> curveControlPoints = new List<Transform[]>(); // 所有曲线的控制点
    private Vector3[] curvePoints; // 当前曲线的点
    private int resolution = 100; // 曲线分辨率
    private int currentStartIndex = 0; // 当前显示的曲线起点索引
    private int currentEndIndex = 0; // 当前显示的曲线终点索引
    private int currentCurveIndex = 0; // 当前曲线索引
    public GameObject redMarkerInstance; // 红色小红圆
    private bool isExtending = false; // 标记是否正在延伸
    private bool isGuideRefresh = true; // 线段是否应该流动
    private bool isGuideRefreshing = false; // 线段正在流动
    private bool sitPlayed = false;
    private float segmentStartTime = 0f; //计时


    void Start()
    {
        // 禁用 LineRenderer，清空默认数据，避免显示白色三角形
        if (guideLineRenderer != null)
        {
            guideLineRenderer.enabled = false;
            guideLineRenderer.positionCount = 0;
        }
        if (allCurvesParent == null || guideLineRenderer == null || vrCamera == null || controllerDrawLineScript == null || characterAnimator == null)
        {
            Debug.LogError("Required components are not assigned!");
            return;
        }

        LoadAllCurves(); // 动态加载所有曲线
        //InitializeCurrentCurve();
    }

    void Update()
    {
        // 如果游戏还没开始，则只检测 simpleGuideLine 的状态，不清空已有的引导线
        if (!gameStarted)
        {
            if (simpleGuideLineScript != null && simpleGuideLineScript.begingame == 1)
            {
                // 当检测到 simpleGuideLine 的引导线延伸完成后，启动 DynamicMultiCurveAnimator 的逻辑
                // 启用 LineRenderer 并初始化当前曲线
                guideLineRenderer.enabled = true;
                InitializeCurrentCurve();
                gameStarted = true;
            }
            // 没达到开始条件时，不做额外操作，保留 SimpleGuideLine 的效果
            return;
        }

        // 当检测到 modeSwitcher.mode 变为 1 时，让引导线全部消失并停止后续更新
        if (modeSwitcher != null && modeSwitcher.mode == 1)
        {
            guideLineRenderer.positionCount = 0;
            if (redMarkerInstance != null)
            {
                Destroy(redMarkerInstance);
            }

            // 如果还没播放动画且角色动画组件存在，则播放 "Sit" 动画，只播放一次
            //if (!sitPlayed && characterAnimator != null)
            //{
            //    characterAnimator.Play("Sit", 0);
            //    characterAnimator2.Play("Sit", 0);
            //    sitPlayed = true;
            //}
            return;
        }

        CheckCollinearityAndExtendGuide();
        ChangeGuideColor();
    }

    void LoadAllCurves()
    {
        foreach (Transform curve in allCurvesParent)
        {
            List<Transform> controlPoints = new List<Transform>();
            foreach (Transform point in curve)
            {
                controlPoints.Add(point); // 添加每个控制点
            }
            curveControlPoints.Add(controlPoints.ToArray());
        }

    }


    // 初始化当前曲线
    void InitializeCurrentCurve()
    {

        Debug.Log($"Initializing curve {currentCurveIndex}.");

        // 重置所有状态
        isExtending = false;
        currentStartIndex = 0;
        currentEndIndex = 0;
        guideLineRenderer.positionCount = 0;

        if (redMarkerInstance != null)
        {
            Destroy(redMarkerInstance);
        }

        Transform[] controlPoints = curveControlPoints[currentCurveIndex];
        GenerateCurve(controlPoints);
        InitializeGuideLine();
        //开始计时
        segmentStartTime = Time.time;

    }

    void GenerateCurve(Transform[] controlPoints)
    {
        curvePoints = new Vector3[resolution];
        for (int i = 0; i < resolution; i++)
        {
            float t = i / (float)(resolution - 1);
            curvePoints[i] = GetCatmullRomPosition(t, controlPoints);
        }
        Debug.Log($"Generated {curvePoints.Length} points for curve {currentCurveIndex}.");
    }

    void InitializeGuideLine()
    {
        if (curvePoints == null || curvePoints.Length == 0)
        {
            Debug.LogError("Curve points are not initialized!");
            return;
        }

        List<Vector3> initialPoints = new List<Vector3>();
        float accumulatedDistance = 0f;

        for (int i = 0; i < curvePoints.Length - 1; i++)
        {
            initialPoints.Add(curvePoints[i]);
            accumulatedDistance += Vector3.Distance(curvePoints[i], curvePoints[i + 1]);

            if (accumulatedDistance >= guideSegmentLength * maxVisibleSegments)
            {
                currentEndIndex = i;
                break;
            }
        }

        // 如果循环中没有触发if条件，则确保currentEndIndex正确设置
        if (currentEndIndex == 0)
        {
            currentEndIndex = initialPoints.Count - 1;
        }

        guideLineRenderer.positionCount = initialPoints.Count;
        guideLineRenderer.SetPositions(initialPoints.ToArray());

        if (redMarkerPrefab != null)
        {
            redMarkerInstance = Instantiate(redMarkerPrefab, curvePoints[currentStartIndex], Quaternion.identity);
            Debug.Log($"Red marker created at: {curvePoints[currentStartIndex]}");
        }
    }

    void CheckCollinearityAndExtendGuide()
    {
        if (redMarkerInstance == null || curvePoints == null || curvePoints.Length == 0 || isExtending)
            return;

        Vector3 cameraPos = vrCamera.transform.position;
        Vector3 curveWorldPos = curvePoints[currentStartIndex];
        Vector3 handWorldPos = GetControllerPosition();

        Vector3 v1 = curveWorldPos - cameraPos;
        Vector3 v2 = handWorldPos - cameraPos;

        float crossMagnitude = Vector3.Cross(v1.normalized, v2.normalized).magnitude;

        if (crossMagnitude < collinearityTolerance && currentStartIndex < curvePoints.Length - 1)
        {
            StartCoroutine(ExtendGuideLine());
        }
    }

    IEnumerator ExtendGuideLine()
    {
        isExtending = true;

        int nextStartIndex = currentStartIndex + 1;
        int nextEndIndex = Mathf.Min(currentEndIndex + 1, curvePoints.Length - 1);

        currentStartIndex = nextStartIndex;
        currentEndIndex = nextEndIndex;

        List<Vector3> visiblePoints = new List<Vector3>();
        for (int i = currentStartIndex; i <= currentEndIndex; i++)
        {
            visiblePoints.Add(curvePoints[i]);
        }

        guideLineRenderer.positionCount = visiblePoints.Count;
        guideLineRenderer.SetPositions(visiblePoints.ToArray());

        if (redMarkerInstance != null)
        {
            redMarkerInstance.transform.position = curvePoints[currentStartIndex];
        }

        // 当当前曲线段结束时，立即销毁红色小红球
        if (currentStartIndex >= curvePoints.Length - 1)
        {
            if (redMarkerInstance != null)
            {
                Destroy(redMarkerInstance);
                redMarkerInstance = null;
            }
            // 标记当前曲线段已完成
            isSegmentFinished = true;

            // 检查另一侧是否也完成
            if (leftHandGuideScript != null)
            {
                while (!leftHandGuideScript.IsSegmentFinished())
                {
                    yield return null; // 每帧检查一次
                }
                // 两侧均完成后，统一切换到下一条曲线
                StartCoroutine(SwitchToNextCurveWithDelay());
            }

            yield break;
        }

        isExtending = false;

        yield return new WaitForSeconds(0.05f);
    }

    // 公共方法供外部查询当前曲线段是否完成
    public bool IsSegmentFinished()
    {
        return isSegmentFinished;
    }

    IEnumerator SwitchToNextCurveWithDelay()
    {
        //结束计时
        float segmentDuration = Time.time - segmentStartTime;
        Debug.Log("当前引导线段存在时间：" + segmentDuration + "秒");

        // 出现弹窗
        if (encouragementDisplay != null)
        {
            if (segmentDuration <= 4)
            {
                encouragementDisplay.ShowMessageTypeB();
            }
            if (segmentDuration >= 10)
            {
                encouragementDisplay.ShowMessageTypeA();
            }
            if (segmentDuration > 4 && segmentDuration < 10)
            {
                encouragementDisplay.ShowRandomMessage();
            }
        }
        // 根据指定数组决定是否播放动画
        //int animIndex = System.Array.IndexOf(animationCurveIndices, currentCurveIndex);
        //if (characterAnimator != null && animIndex >= 0)
        //{
        //    string animName = "act" + (animIndex + 1);
        //    characterAnimator.Play(animName, 0);
        //    Debug.Log($"Playing animation: {animName}");
        //}
        // 使用元组数组存储动画名称和等待时间
        var animData = new (string animName, float waitTime)[]
        {
            ("act1_1", 6.5f),
            ("act1_2", 1f),
            ("act1_3", 1f),
            ("act2_1", 6.5f),
            ("act2_2", 1f),
            //("act3_1", 2.5f),
            //("act3_2", 1f),
            //("act3_3", 1f),
            //("act3_4", 1f),
            ("act4_1", 6.5f),
            ("act4_2", 1f),
            ("act5_1", 2.5f),
            ("act5_2", 1f),
            ("act5_3", 1f),
            ("act5_4", 1f),
            ("act5_5", 1f),
            ("act5_6", 1f),
            ("act5_7", 1f),
            ("act5_8", 1f),
            ("act6_1", 2.5f),
            ("act6_2", 1f),
            ("act6_3", 1f),
            ("act6_4", 1f),
            ("act6_5", 1f),
            ("act6_6", 1f),
            ("act7_1", 2.5f),
            ("act7_2", 1f),
            ("act7_3", 1f),
            ("act7_4", 1f),
            ("act7_5", 1f),
            ("act7_6", 1f),
            ("act8_1", 2.5f),
            ("act8_2", 1f),
            ("act8_3", 1f),
            ("act9_1", 2.5f),
            ("act9_2", 1f),
            ("act9_3", 1f),
            ("act9_4", 1f),
            ("act9_5", 1f),
            ("act9_6", 1f),
            ("act9_7", 1f),
            ("act11_1", 2.5f),
            ("act11_2", 1f),
            ("act0", 2.5f),
        };
        //if (currentCurveIndex >= 0 && currentCurveIndex < animData.Length)
        //{
        //    characterAnimator.Play(animData[currentCurveIndex].animName, 0);
        //    characterAnimator2.Play(animData[currentCurveIndex].animName, 0);
        //    yield return new WaitForSeconds(animData[currentCurveIndex].waitTime);
        //}
        if (currentCurveIndex >= 0 && currentCurveIndex < animData.Length)
        {
            yield return new WaitForSeconds(animData[currentCurveIndex].waitTime);
        }

        // 等待 3 秒后切换下一条曲线
        yield return new WaitForSeconds(0.5f);
        SwitchToNextCurve();

        // 切换后重置标志，确保下一段曲线正常开始
        isSegmentFinished = false;

    }



    void SwitchToNextCurve()
    {
        currentCurveIndex++;
        if (currentCurveIndex >= curveControlPoints.Count)
        {
            currentCurveIndex = 0; // 循环回到第一段曲线
        }
        InitializeCurrentCurve();
    }

    Vector3 GetControllerPosition()
    {
        if (controllerDrawLineScript.largeCircleInstance != null)
        {
            return controllerDrawLineScript.largeCircleInstance.transform.position;
        }
        Debug.LogWarning("Large Circle Instance is not available, using default controller position.");
        return Vector3.zero;
    }

    Vector3 GetCatmullRomPosition(float t, Transform[] controlPoints)
    {
        int p1 = Mathf.FloorToInt(t * (controlPoints.Length - 1));
        int p0 = Mathf.Clamp(p1 - 1, 0, controlPoints.Length - 1);
        int p2 = Mathf.Clamp(p1 + 1, 0, controlPoints.Length - 1);
        int p3 = Mathf.Clamp(p1 + 2, 0, controlPoints.Length - 1);

        t = (t * (controlPoints.Length - 1)) - p1;

        Vector3 a = 2f * controlPoints[p1].position;
        Vector3 b = controlPoints[p2].position - controlPoints[p0].position;
        Vector3 c = 2f * controlPoints[p0].position - 5f * controlPoints[p1].position + 4f * controlPoints[p2].position - controlPoints[p3].position;
        Vector3 d = -controlPoints[p0].position + 3f * controlPoints[p1].position - 3f * controlPoints[p2].position + controlPoints[p3].position;

        return 0.5f * (a + (b * t) + (c * t * t) + (d * t * t * t));
    }

    // 改变引导线颜色
    void ChangeGuideColor()
    {
        Gradient gradient = new Gradient();

        if (!isGuideRefresh && !isGuideRefreshing)
        {
            gradient.SetKeys(
                new GradientColorKey[] { new GradientColorKey(guideBackgroundColor, 0f) },
                new GradientAlphaKey[] { new GradientAlphaKey(guideTransparency, 0.0f) }
            );
        }
        else
        {
            if (isGuideRefresh && !isGuideRefreshing)
            {
                isGuideRefreshing = true; // 开始新一轮流动
                StartCoroutine(GuideFlowCycle());
            }

            float highlightPosition = Mathf.Repeat(Time.time / guideFreshTime, 1f + (guideFreshSleep / guideFreshTime));

            gradient.SetKeys(
                new GradientColorKey[] {
                    new GradientColorKey(guideBackgroundColor, Mathf.Max(0f, highlightPosition - guideColorsGap)),
                    new GradientColorKey(guideHighlightColor, highlightPosition),
                    new GradientColorKey(guideBackgroundColor, Mathf.Min(1f, highlightPosition + guideColorsGap))
                },
                new GradientAlphaKey[] { new GradientAlphaKey(guideTransparency, 0.0f) }
            );
        }

        guideLineRenderer.colorGradient = gradient;
    }

    // 引导线流动周期
    IEnumerator GuideFlowCycle()
    {
        isGuideRefreshing = true;
        float startTime = Time.time;

        while (Time.time - startTime < guideFreshTime)
        {
            yield return null; // 等待一帧，继续流动
        }

        isGuideRefreshing = false; // 流动完成后更新状态
    }

    public void SetGuideRefresh(bool b)
    {
        isGuideRefresh = b;
    }
}
