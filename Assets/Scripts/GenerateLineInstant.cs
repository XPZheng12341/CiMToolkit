using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

[ExecuteAlways]
public class CurvePreviewWithDirection : MonoBehaviour
{
    [Header("曲线设置")]
    [Range(4, 100)]
    public int resolution = 20;              // 曲线的分辨率
    public Color curveColor = Color.green;   // 曲线颜色
    public bool showControlPoints = true;    // 是否显示控制点
    public Color controlPointColor = Color.red; // 控制点颜色
    public float controlPointSize = 0.1f;      // 控制点显示尺寸

    [Header("方向指示")]
    public bool showDirection = false;        // 是否显示方向箭头
    public Color directionColor = Color.blue; // 箭头颜色
    public float arrowLength = 0.2f;           // 箭头的线段长度
    public float arrowHeadSize = 0.05f;        // 箭头头部大小
    public int arrowSpacing = 3;             // 每隔多少个采样点绘制一次箭头

    [Header("高亮设置")]
    [Tooltip("指定哪一段曲线高亮显示（以采样点段计，如0表示第一段）")]
    public int highlightSegmentIndex = 0;
    public Color highlightColor = Color.white;

    [Header("粗细控制")]
    [Tooltip("线条粗细")]
    public float lineThickness = 10.0f;

    // 如果未手动指定，则自动从子物体中获取（不包含自身）
    public Transform[] controlPoints;

    private void OnDrawGizmos()
    {
        // 若未指定控制点，自动获取当前物体下所有子物体（排除自身）
        if (controlPoints == null || controlPoints.Length < 4)
        {
            Transform[] allChildren = GetComponentsInChildren<Transform>();
            System.Collections.Generic.List<Transform> list = new System.Collections.Generic.List<Transform>(allChildren);
            list.Remove(this.transform); // 排除自身
            controlPoints = list.ToArray();
        }

        // 至少需要 4 个控制点来生成 Catmull-Rom 曲线
        if (controlPoints.Length < 4)
        {
            Debug.LogWarning("需要至少 4 个控制点来绘制 Catmull-Rom 曲线");
            return;
        }

        // 计算曲线上各个点
        Vector3[] curvePoints = new Vector3[resolution];
        for (int i = 0; i < resolution; i++)
        {
            float t = i / (float)(resolution - 1);
            curvePoints[i] = GetCatmullRomPosition(t, controlPoints);
        }

#if UNITY_EDITOR
        // 使用 Handles 绘制曲线（可设置粗细）
        for (int i = 0; i < resolution - 1; i++)
        {
            // 如果是指定的高亮段，则使用高亮颜色绘制
            if (i == highlightSegmentIndex)
            {
                Handles.color = highlightColor;
                Handles.DrawAAPolyLine(lineThickness, curvePoints[i], curvePoints[i + 1]);
            }
            else
            {
                Handles.color = curveColor;
                Handles.DrawAAPolyLine(lineThickness, curvePoints[i], curvePoints[i + 1]);
            }
        }
#else
        // 运行时使用 Gizmos 绘制（无法控制线条粗细）
        Gizmos.color = curveColor;
        for (int i = 0; i < resolution - 1; i++)
        {
            Gizmos.DrawLine(curvePoints[i], curvePoints[i + 1]);
        }
#endif

#if UNITY_EDITOR
        // 绘制方向箭头
        if (showDirection)
        {
            Handles.color = directionColor;
            // 每隔 arrowSpacing 个采样点绘制一次箭头
            for (int i = 0; i < resolution - 1; i += arrowSpacing)
            {
                Vector3 pos = curvePoints[i];
                Vector3 nextPos = curvePoints[i + 1];
                Vector3 direction = (nextPos - pos).normalized;
                Vector3 arrowEnd = pos + direction * arrowLength;

                // 绘制箭头主线
                Handles.DrawAAPolyLine(lineThickness, pos, arrowEnd);

                // 计算箭头头部两侧，分别旋转 150 度
                Vector3 right = Quaternion.LookRotation(direction) * Quaternion.Euler(0, 150, 0) * Vector3.forward;
                Vector3 left = Quaternion.LookRotation(direction) * Quaternion.Euler(0, -150, 0) * Vector3.forward;
                Handles.DrawAAPolyLine(lineThickness, arrowEnd, arrowEnd + right * arrowHeadSize);
                Handles.DrawAAPolyLine(lineThickness, arrowEnd, arrowEnd + left * arrowHeadSize);
            }
        }
#else
        // 运行时简单使用 Gizmos 绘制方向箭头
        if (showDirection)
        {
            Gizmos.color = directionColor;
            for (int i = 0; i < resolution - 1; i += arrowSpacing)
            {
                Vector3 pos = curvePoints[i];
                Vector3 nextPos = curvePoints[i + 1];
                Vector3 direction = (nextPos - pos).normalized;
                Vector3 arrowEnd = pos + direction * arrowLength;
                Gizmos.DrawLine(pos, arrowEnd);
            }
        }
#endif

        // 绘制控制点（可选）
        if (showControlPoints)
        {
            Gizmos.color = controlPointColor;
            foreach (Transform point in controlPoints)
            {
                Gizmos.DrawSphere(point.position, controlPointSize);
            }
        }
    }

    // Catmull-Rom 插值函数，t 范围为 [0, 1]
    Vector3 GetCatmullRomPosition(float t, Transform[] controlPoints)
    {
        int numPoints = controlPoints.Length;
        int p1 = Mathf.FloorToInt(t * (numPoints - 1));
        int p0 = Mathf.Clamp(p1 - 1, 0, numPoints - 1);
        int p2 = Mathf.Clamp(p1 + 1, 0, numPoints - 1);
        int p3 = Mathf.Clamp(p1 + 2, 0, numPoints - 1);

        float tLocal = t * (numPoints - 1) - p1;
        Vector3 a = 2f * controlPoints[p1].position;
        Vector3 b = controlPoints[p2].position - controlPoints[p0].position;
        Vector3 c = 2f * controlPoints[p0].position - 5f * controlPoints[p1].position + 4f * controlPoints[p2].position - controlPoints[p3].position;
        Vector3 d = -controlPoints[p0].position + 3f * controlPoints[p1].position - 3f * controlPoints[p2].position + controlPoints[p3].position;

        return 0.5f * (a + (b * tLocal) + (c * tLocal * tLocal) + (d * tLocal * tLocal * tLocal));
    }
}
