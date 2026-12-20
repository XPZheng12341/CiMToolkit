using System;
using System.Collections.Generic;
using UnityEngine;

public class BezierPath : MonoBehaviour
{
    [Serializable]
    public class BezierSegment
    {
        [Header("拖入包含4个控制点的父物体")]
        public Transform segmentRoot;

        public Transform p0 => GetChildSafe(0);
        public Transform p1 => GetChildSafe(1);
        public Transform p2 => GetChildSafe(2);
        public Transform p3 => GetChildSafe(3);

        Transform GetChildSafe(int index)
        {
            if (segmentRoot == null) return null;
            if (segmentRoot.childCount <= index) return null;
            return segmentRoot.GetChild(index);
        }

        public bool IsValid =>
            segmentRoot != null &&
            segmentRoot.childCount >= 4 &&
            p0 != null && p1 != null && p2 != null && p3 != null;
    }

    [Header("Bezier Segments (each has 4 control points)")]
    public List<BezierSegment> segments = new();

    [Header("Arc-length table")]
    [Range(50, 5000)]
    public int arcTableResolution = 600;
    public bool rebuildEveryFrame = false;

    private Sample[] _samples;   // polyline samples along the whole path
    private float _totalLen;

    struct Sample
    {
        public Vector3 pos;
        public float s;          // normalized arc length [0,1]
        public float u;          // global param [0, segCount) => segIndex + localT
    }

    public float TotalLength => _totalLen;
    public int SampleCount => _samples?.Length ?? 0;

    public int SegmentCount => segments?.Count ?? 0;

    // 给定 segmentIndex，返回它在全局弧长参数 s01 中的范围 [sStart, sEnd]
    public void GetSegmentArcRange(int segmentIndex, out float sStart, out float sEnd)
    {
        sStart = 0f; sEnd = 1f;
        if (_samples == null || _samples.Length < 2) return;

        int segCount = SegmentCount;
        if (segCount <= 0) return;

        segmentIndex = Mathf.Clamp(segmentIndex, 0, segCount - 1);
        float u0 = segmentIndex;
        float u1 = segmentIndex + 1f;

        sStart = Arc01FromU(u0);
        sEnd = Arc01FromU(u1);

        // 极端情况下保障单调
        if (sEnd <= sStart + 1e-6f)
            sEnd = Mathf.Min(1f, sStart + 1e-3f);
    }

    // u -> s01 (与 UFromArc01 相反方向的查表)
    float Arc01FromU(float u)
    {
        // u 单调递增，所以可以二分
        u = Mathf.Clamp(u, 0f, SegmentCount);
        int lo = 0, hi = _samples.Length - 1;
        while (lo < hi)
        {
            int mid = (lo + hi) >> 1;
            if (_samples[mid].u < u) lo = mid + 1;
            else hi = mid;
        }

        int i = Mathf.Clamp(lo, 1, _samples.Length - 1);
        float u0 = _samples[i - 1].u;
        float u1 = _samples[i].u;
        float a = Mathf.InverseLerp(u0, u1, u);
        return Mathf.Lerp(_samples[i - 1].s, _samples[i].s, a);
    }

    void Awake() => Rebuild();

    void Update()
    {
        if (rebuildEveryFrame) Rebuild();
    }

    public void Rebuild()
    {
        int segCount = segments?.Count ?? 0;
        if (segCount <= 0)
        {
            _samples = Array.Empty<Sample>();
            _totalLen = 0;
            return;
        }

        _samples = new Sample[arcTableResolution];
        _totalLen = 0f;

        Vector3 prev = EvalByU(0f);
        _samples[0] = new Sample { pos = prev, s = 0f, u = 0f };

        float accum = 0f;
        for (int i = 1; i < arcTableResolution; i++)
        {
            float u = (i / (arcTableResolution - 1f)) * segCount; // [0, segCount]
            Vector3 p = EvalByU(u);
            accum += Vector3.Distance(prev, p);
            _samples[i] = new Sample { pos = p, s = 0f, u = u };
            prev = p;
        }

        _totalLen = Mathf.Max(accum, 1e-6f);

        // normalize s
        float running = 0f;
        prev = _samples[0].pos;
        _samples[0] = new Sample { pos = _samples[0].pos, s = 0f, u = _samples[0].u };

        for (int i = 1; i < arcTableResolution; i++)
        {
            running += Vector3.Distance(prev, _samples[i].pos);
            float s01 = running / _totalLen;
            _samples[i] = new Sample { pos = _samples[i].pos, s = s01, u = _samples[i].u };
            prev = _samples[i].pos;
        }
    }

    // global u in [0, segCount], u = segIndex + localT
    public Vector3 EvalByU(float u)
    {
        int segCount = segments.Count;
        u = Mathf.Clamp(u, 0f, segCount);

        int seg = Mathf.Min(Mathf.FloorToInt(u), segCount - 1);
        float t = Mathf.Clamp01(u - seg);

        var s = segments[seg];
        return Bezier3(s.p0.position, s.p1.position, s.p2.position, s.p3.position, t);
    }

    public Vector3 TangentByU(float u)
    {
        int segCount = segments.Count;
        u = Mathf.Clamp(u, 0f, segCount);

        int seg = Mathf.Min(Mathf.FloorToInt(u), segCount - 1);
        float t = Mathf.Clamp01(u - seg);

        var s = segments[seg];
        Vector3 d = Bezier3Derivative(s.p0.position, s.p1.position, s.p2.position, s.p3.position, t);
        return d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.forward;
    }

    // s01 -> u via sample table (binary search)
    public float UFromArc01(float s01)
    {
        if (_samples == null || _samples.Length < 2) return 0f;
        s01 = Mathf.Clamp01(s01);

        int lo = 0, hi = _samples.Length - 1;
        while (lo < hi)
        {
            int mid = (lo + hi) >> 1;
            if (_samples[mid].s < s01) lo = mid + 1;
            else hi = mid;
        }

        int i = Mathf.Clamp(lo, 1, _samples.Length - 1);
        float s0 = _samples[i - 1].s;
        float s1 = _samples[i].s;
        float a = Mathf.InverseLerp(s0, s1, s01);
        return Mathf.Lerp(_samples[i - 1].u, _samples[i].u, a);
    }

    // query -> closest point on sampled polyline (coarse) + segment projection refine
    public void ClosestPoint(Vector3 query, out Vector3 pClosest, out float s01, out Vector3 tangent)
    {
        if (_samples == null || _samples.Length < 2)
        {
            pClosest = query; s01 = 0; tangent = Vector3.forward;
            return;
        }

        int best = 0;
        float bestD2 = float.PositiveInfinity;
        for (int i = 0; i < _samples.Length; i++)
        {
            float d2 = (query - _samples[i].pos).sqrMagnitude;
            if (d2 < bestD2) { bestD2 = d2; best = i; }
        }

        // refine on neighbor polyline segments
        int i0 = Mathf.Max(0, best - 2);
        int i1 = Mathf.Min(_samples.Length - 2, best + 2);

        Vector3 bestP = _samples[best].pos;
        float bestS = _samples[best].s;
        float bestU = _samples[best].u;

        for (int i = i0; i <= i1; i++)
        {
            Vector3 a = _samples[i].pos;
            Vector3 b = _samples[i + 1].pos;
            Vector3 ab = b - a;

            float t = Vector3.Dot(query - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-8f);
            t = Mathf.Clamp01(t);
            Vector3 p = a + t * ab;

            float d2 = (query - p).sqrMagnitude;
            if (d2 < bestD2)
            {
                bestD2 = d2;
                bestP = p;
                bestS = Mathf.Lerp(_samples[i].s, _samples[i + 1].s, t);
                bestU = Mathf.Lerp(_samples[i].u, _samples[i + 1].u, t);
            }
        }

        pClosest = bestP;
        s01 = bestS;
        tangent = TangentByU(bestU);
    }

    static Vector3 Bezier3(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        float u = 1f - t;
        float tt = t * t;
        float uu = u * u;
        float uuu = uu * u;
        float ttt = tt * t;
        return uuu * p0 + 3f * uu * t * p1 + 3f * u * tt * p2 + ttt * p3;
    }

    static Vector3 Bezier3Derivative(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
    {
        // d/dt cubic bezier
        float u = 1f - t;
        return 3f * u * u * (p1 - p0) + 6f * u * t * (p2 - p1) + 3f * t * t * (p3 - p2);
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying || _samples == null || _samples.Length < 2) return;
        Gizmos.color = Color.cyan;
        for (int i = 0; i < _samples.Length - 1; i++)
            Gizmos.DrawLine(_samples[i].pos, _samples[i + 1].pos);
    }
#endif
}