using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SimpleGuideLine : MonoBehaviour
{
    [Header("必备组件")]
    public LineRenderer guideLineRenderer;   // 引导线的 LineRenderer
    public Camera vrCamera;                  // VR 摄像机
    public GameObject redMarkerPrefab;       // 引导线末端的小红标记
    [Tooltip("保存所有曲线控制点的父对象，每个子物体包含一条曲线的 4 个控制点")]
    public Transform allCurvesParent;
    [Tooltip("用于获取右手控制器位置的 ControllerDrawLine 脚本（其 largeCircleInstance 为控制器物体）")]
    public ControllerDrawLine controllerDrawLineScript;
    public EncouragementDisplay encouragementDisplay;
    public Animator characterAnimator;
    public Animator characterAnimator2;
    public SimpleGuideLineLeft simpleGuideLineLeft;  // 保持不变

    [Header("引导线控制设置")]
    public float collinearityTolerance = 0.3f;   // 共线判断的容许误差
    public float guideSegmentLength = 0.3f;        // 每次延伸的段长
    public int maxVisibleSegments = 10;            // 最大可见段数

    [Header("引导线美化配置")]
    public Color guideHighlightColor = new Color(235 / 256f, 199 / 256f, 69 / 256f); // 高亮颜色
    public Color guideBackgroundColor = Color.white; // 背景颜色
    [Range(0, 1)]
    public float guideTransparency = 0.7f;         // 透明度
    public float guideColorsGap = 0.1f;            // 颜色间隔
    public float guideFreshTime = 0.3f;            // 颜色流动周期
    public float guideFreshSleep = 0.5f;           // 流动暂停时间

    [Header("状态控制")]
    [Tooltip("引导线全部延伸完成后，将此变量置为1，表示游戏开始")]
    public int begingame = 0;
    private bool isFinished = false; // 当前曲线段是否完成

    // 所有曲线的控制点集合（每条曲线包含 4 个控制点）
    private List<Transform[]> curveControlPoints = new List<Transform[]>();
    private int currentCurveIndex = 0; // 当前曲线索引

    // 曲线采样与延伸内部变量
    private Vector3[] curvePoints;           // 当前曲线的采样点数组
    private int resolution = 100;            // 曲线分辨率
    private int currentStartIndex = 0;       // 当前显示的曲线起始点索引
    private int currentEndIndex = 0;         // 当前显示的曲线终点索引
    private bool isExtending = false;        // 是否正在延伸中
    public GameObject redMarkerInstance;     // 引导线末端红标记实例
    private bool isGuideRefresh = true;      // 是否允许颜色流动
    private bool isGuideRefreshing = false;  // 是否正在进行颜色流动

    // 延迟启动标记
    private bool ready = false;
    // 当前曲线编号：1 表示第一条曲线，2 表示第二条曲线，…；处理完所有曲线后结束
    private int currentCurveNumber = 1;

    void Start()
    {
        // 初始时禁用 LineRenderer 避免显示默认白色三角形
        if (guideLineRenderer != null)
        {
            guideLineRenderer.enabled = false;
            guideLineRenderer.positionCount = 0;
        }
        StartCoroutine(DelayedStart());
    }

    IEnumerator DelayedStart()
    {
        yield return new WaitForSeconds(24f); // 延迟启动（可根据需要调整时间）

        if (guideLineRenderer == null || vrCamera == null || allCurvesParent == null || controllerDrawLineScript == null)
        {
            Debug.LogError("请检查必备组件是否正确赋值！");
            yield break;
        }
        // 读取所有曲线
        LoadAllCurves();
        // 启用 LineRenderer 并初始化当前曲线
        guideLineRenderer.enabled = true;
        InitializeCurrentCurve();
        ready = true;
    }

    void Update()
    {
        if (!ready) return;
        if (begingame == 1) return;

        CheckCollinearityAndExtendGuide();
        ChangeGuideColor();
    }

    // 遍历 allCurvesParent，将每个子物体的 4 个控制点保存到 curveControlPoints 列表中
    void LoadAllCurves()
    {
        curveControlPoints.Clear();
        foreach (Transform curve in allCurvesParent)
        {
            List<Transform> points = new List<Transform>();
            foreach (Transform pt in curve)
            {
                points.Add(pt);
            }
            if (points.Count == 4)
            {
                curveControlPoints.Add(points.ToArray());
            }
            else
            {
                Debug.LogWarning("曲线控制点数量不等于4！");
            }
        }
        if (curveControlPoints.Count == 0)
        {
            Debug.LogError("未加载到任何曲线！");
        }
    }

    // 初始化当前曲线：重置状态，并根据当前曲线控制点生成采样点与初始显示
    void InitializeCurrentCurve()
    {
        Debug.Log($"Initializing curve {currentCurveIndex}.");
        isExtending = false;
        currentStartIndex = 0;
        currentEndIndex = 0;
        guideLineRenderer.positionCount = 0;
        if (redMarkerInstance != null)
        {
            Destroy(redMarkerInstance);
        }
        Transform[] cp = curveControlPoints[currentCurveIndex];
        GenerateCurve(cp);
        InitializeGuideLine();
    }

    // 采用 Catmull-Rom 插值根据传入的控制点数组生成当前曲线的采样点
    void GenerateCurve(Transform[] cp)
    {
        curvePoints = new Vector3[resolution];
        for (int i = 0; i < resolution; i++)
        {
            float t = i / (float)(resolution - 1);
            curvePoints[i] = GetCatmullRomPosition(t, cp);
        }
    }

    // 初始化引导线显示：读取采样点中前段，并实例化红标记
    void InitializeGuideLine()
    {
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
        guideLineRenderer.positionCount = initialPoints.Count;
        guideLineRenderer.SetPositions(initialPoints.ToArray());
        if (redMarkerPrefab != null)
        {
            redMarkerInstance = Instantiate(redMarkerPrefab, curvePoints[currentStartIndex], Quaternion.identity);
        }
    }

    // 共线检测：判断控制器、相机与引导线末端是否共线，满足条件则延伸引导线
    void CheckCollinearityAndExtendGuide()
    {
        if (redMarkerInstance == null || curvePoints == null || curvePoints.Length == 0 || isExtending)
            return;

        // 对于当前曲线如果还未开始延伸，则强制启动（确保切换后不因重合而停止延伸）
        if (currentCurveNumber >= 2 && currentStartIndex == 0)
        {
            StartCoroutine(ExtendGuideLine());
            return;
        }

        Vector3 cameraPos = vrCamera.transform.position;
        Vector3 markerPos = redMarkerInstance.transform.position;
        Vector3 controllerPos = GetControllerPosition();

        Vector3 v1 = markerPos - cameraPos;
        Vector3 v2 = controllerPos - cameraPos;
        float crossMagnitude = Vector3.Cross(v1.normalized, v2.normalized).magnitude;
        if (crossMagnitude < collinearityTolerance && currentStartIndex < curvePoints.Length - 1)
        {
            StartCoroutine(ExtendGuideLine());
        }
    }

    // 延伸引导线：每次增加一小段采样点，当当前曲线采样全部延伸完毕时，延迟2秒后切换到下一条曲线
    IEnumerator ExtendGuideLine()
    {
        isExtending = true;
        currentStartIndex++;
        currentEndIndex = Mathf.Min(currentEndIndex + 1, curvePoints.Length - 1);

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

        if (currentStartIndex >= curvePoints.Length - 1)
        {
            if (redMarkerInstance != null)
            {
                Destroy(redMarkerInstance);
            }
            // 标记当前曲线段已完成
            isFinished = true;
            // 检查另一侧是否也完成
            if (simpleGuideLineLeft != null)
            {
                while (!simpleGuideLineLeft.IsFinished())
                {
                    yield return null; // 每帧检查一次
                }
                // 两侧均完成后，统一切换到下一条曲线
                StartCoroutine(SwitchToNextCurveWithDelay());
            }
            //StartCoroutine(SwitchToNextCurveWithDelay());
            yield break;

        }

        yield return new WaitForSeconds(0.02f);
        isExtending = false;
    }

    // 公共方法供外部查询当前曲线段是否完成
    public bool IsFinished()
    {
        return isFinished;
    }

    // 延迟切换到下一条曲线：等待2秒后调用 SwitchToNextCurve()，并额外等待0.5秒
    IEnumerator SwitchToNextCurveWithDelay()
    {
        if (currentCurveIndex == 1)
        {
            encouragementDisplay.ShowMessageBegin();
            yield return new WaitForSeconds(2.5f);
            characterAnimator.Play("act0", 0);
            characterAnimator2.Play("act0", 0);
            yield return new WaitForSeconds(1.5f);
            begingame = 1;
        }
        yield return new WaitForSeconds(2f);
        SwitchToNextCurve();
        yield return new WaitForSeconds(0.5f);
        // 标记当前曲线段未完成
        isFinished = false;
    }

    // 切换到下一条曲线：如果已处理完所有曲线，则将 begingame 置为1，否则初始化当前曲线
    public void SwitchToNextCurve()
    {
        currentCurveIndex++;

        InitializeCurrentCurve();
    }

    // 使用 ControllerDrawLine 脚本中的 largeCircleInstance 获取右手控制器的位置
    Vector3 GetControllerPosition()
    {
        if (controllerDrawLineScript != null && controllerDrawLineScript.largeCircleInstance != null)
        {
            return controllerDrawLineScript.largeCircleInstance.transform.position;
        }
        return transform.position;
    }

    // Catmull-Rom 曲线插值计算
    Vector3 GetCatmullRomPosition(float t, Transform[] cps)
    {
        int numPoints = cps.Length;
        int p1 = Mathf.FloorToInt(t * (numPoints - 1));
        int p0 = Mathf.Clamp(p1 - 1, 0, numPoints - 1);
        int p2 = Mathf.Clamp(p1 + 1, 0, numPoints - 1);
        int p3 = Mathf.Clamp(p1 + 2, 0, numPoints - 1);
        t = (t * (numPoints - 1)) - p1;
        Vector3 a = 2f * cps[p1].position;
        Vector3 b = cps[p2].position - cps[p0].position;
        Vector3 c = 2f * cps[p0].position - 5f * cps[p1].position + 4f * cps[p2].position - cps[p3].position;
        Vector3 d = -cps[p0].position + 3f * cps[p1].position - 3f * cps[p2].position + cps[p3].position;
        return 0.5f * (a + b * t + c * t * t + d * t * t * t);
    }

    // 改变引导线颜色（美化效果）
    void ChangeGuideColor()
    {
        Gradient gradient = new Gradient();
        if (!isGuideRefresh && !isGuideRefreshing)
        {
            gradient.SetKeys(
                new GradientColorKey[] { new GradientColorKey(guideBackgroundColor, 0f) },
                new GradientAlphaKey[] { new GradientAlphaKey(guideTransparency, 0f) }
            );
        }
        else
        {
            if (isGuideRefresh && !isGuideRefreshing)
            {
                isGuideRefreshing = true;
                StartCoroutine(GuideFlowCycle());
            }
            float highlightPosition = Mathf.Repeat(Time.time / guideFreshTime, 1f + (guideFreshSleep / guideFreshTime));
            gradient.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(guideBackgroundColor, Mathf.Max(0f, highlightPosition - guideColorsGap)),
                    new GradientColorKey(guideHighlightColor, highlightPosition),
                    new GradientColorKey(guideBackgroundColor, Mathf.Min(1f, highlightPosition + guideColorsGap))
                },
                new GradientAlphaKey[] { new GradientAlphaKey(guideTransparency, 0f) }
            );
        }
        guideLineRenderer.colorGradient = gradient;
    }

    IEnumerator GuideFlowCycle()
    {
        isGuideRefreshing = true;
        float startTime = Time.time;
        while (Time.time - startTime < guideFreshTime)
        {
            yield return null;
        }
        isGuideRefreshing = false;
    }

    public void SetGuideRefresh(bool b)
    {
        isGuideRefresh = b;
    }
}
