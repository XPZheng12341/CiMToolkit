using UnityEngine;

public class PathHeadIndicator : MonoBehaviour
{
    public BezierPath path;
    public ParticleSystem headPulsePS;
    public PotentialFieldTubePS_Bezier flow;   // 你的进度脚本

    [Header("Placement")]
    [Range(0f, 0.2f)] public float backOffset01 = 0.03f;
    public float backOffsetMeters = 0.0f;      // >0 优先用米
    public float forwardBias01 = 0.0f;

    [Header("Motion smoothing")]
    public float followSmoothTime = 0.06f;     // 0.03~0.10
    private Vector3 _vel;
    private bool _init;

    [Header("Visibility")]
    public Camera mainCam;
    public float cameraNudge = 0.02f;          // 往相机方向推2cm

    [Header("Pulse")]
    public float burstInterval = 0.45f;
    public int burstCount = 16;
    private float _t;

    void LateUpdate()
    {
        if (!path || !headPulsePS || !flow) return;
        if (path.TotalLength <= 1e-4f) return;

        float p = Mathf.Clamp01(flow.Progress01);

        float offset01 = (backOffsetMeters > 0f) ? (backOffsetMeters / path.TotalLength) : backOffset01;
        float sPulse = Mathf.Clamp01(p - offset01 + forwardBias01);

        float u = path.UFromArc01(sPulse);
        Vector3 targetPos = path.EvalByU(u);

        if (!mainCam) mainCam = Camera.main;
        if (mainCam) targetPos += mainCam.transform.forward * cameraNudge;

        if (!_init)
        {
            headPulsePS.transform.position = targetPos;
            _init = true;
        }
        else
        {
            headPulsePS.transform.position = Vector3.SmoothDamp(
                headPulsePS.transform.position, targetPos, ref _vel, followSmoothTime);
        }

        _t += Time.deltaTime;
        if (_t >= burstInterval)
        {
            _t = 0f;
            headPulsePS.Emit(burstCount);
        }
    }
}