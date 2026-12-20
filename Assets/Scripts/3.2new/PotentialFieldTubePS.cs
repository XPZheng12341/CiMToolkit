using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PotentialFieldTubePS_Bezier : MonoBehaviour
{
    [Header("Refs")]
    public BezierPath path;
    public ParticleSystem fogPS;
    public ParticleSystem corePS;

    [Header("Head pulse indicator (optional)")]
    public ParticleSystem headPulsePS;     // 拖你的HeadPulsePS进来
    public Camera xrCamera;               // 拖XR Rig里的Camera；不拖就用Camera.main
    public InputActionReference leftXButtonAction; // 绑定到 LeftHand 的 X (Primary Button)

    [Tooltip("Place pulse slightly behind the very front of the band.")]
    [Range(0f, 0.2f)] public float pulseBackOffset01 = 0.03f;
    public float pulseBackOffsetMeters = 0f;   // >0 优先用米

    [Tooltip("Push pulse slightly towards camera to avoid being buried in fog.")]
    public float pulseCameraNudge = 0.02f;

    [Tooltip("Smooth following to remove arc-table quantization jitter.")]
    public float pulseSmoothTime = 0.06f;
    public float pulseRateOverTime = 120f;

    private Vector3 _pulseVel;
    private bool _pulseInit;

    [Header("Progress")]
    [Range(0.05f, 0.8f)]
    public float windowLength01 = 0.3f;
    public float flowSpeed = 0.6f;   // m/s
    public bool autoRestart = true;  // 到尾部后是否重置再演示
    public float restartDelay = 0.5f;

    private float _pulseRatio01 = 0.30f;

    [System.Serializable] //new!!!
    public class SegmentFlowSetting
    {
        public float totalDuration = 5f; // 该段完整流动时间（秒）
        public AnimationCurve progressCurve = AnimationCurve.Linear(0, 0, 1, 1); // t->progress

        [Range(0.05f, 0.8f)]
        public float windowLength01 = 0.18f; // 每段可选覆盖带宽
    }

    [Header("Per-segment (e.g., 15 segments)")]
    public List<SegmentFlowSetting> segmentSettings = new();

    public bool loopSegments = false;
    public bool useSpaceToAdvance = true;

    [Header("Tube width (meters)")]
    public float sigma = 0.12f;
    public float fogRadiusMul = 2.3f;
    public float coreRadiusMul = 0.40f;

    [Header("Emission (particles/sec)")]
    public float fogRate = 180f;
    public float coreRate = 520f;

    [Header("Alpha")]
    public float fogAlpha = 0.05f;
    public float coreAlpha = 0.75f;

    [Header("Spawn jitter")]
    public float spawnJitter01 = 0.01f;

    float _progress01;
    public float Progress01 => _progress01;
    float _fogRem, _coreRem;
    float _doneTime = -1f;

    int _segIndex = 0; //new!!!
    float _segS0 = 0f, _segS1 = 1f;   // 当前段在全局s01里的范围
    float _elapsed = 0f;              // 当前段播放时间
    float _prevHeadS01 = 0f;          // 上一帧全局head s01
    bool _finished = false;

    ParticleSystem.Particle[] _fogParts;
    ParticleSystem.Particle[] _coreParts;
    readonly List<Vector4> _fogC1 = new();
    readonly List<Vector4> _coreC1 = new();

    [Header("Speed guidance (hand vs headpulse)")]
    public Transform leftController;          // 拖左手柄
    public float pulseAssistMaxShift01 = 0.06f; // 最大前后挪动（占路径弧长比例），要小于 windowLength01
    public float pulseAssistGain = 0.6f;        // 响应强度（越大越敏感）
    public float pulseAssistDeadZone01 = 0.002f; // 死区：太小的领先/落后不调整
    public float pulseAssistSmoothTime = 0.05f;  // Δs 平滑，避免抖动
    public float pulseAssistSlewRate01 = 0.35f;     // shift追随速度
    public float pulseAssistWiggleHz = 2.0f;

    float _pulseAssistShift01;                  // 当前Δs（平滑后的）
    float _pulseAssistVel;

    [Header("Debug HeadPulse")]
    public bool debugHeadPulse = true;
    public float debugPrintHz = 10f; // 每秒打印10次
    private float _dbgNextT = 0f;

    [Header("HeadPulse Window & Hand Projection")]
    public float minWindowMeters = 0.25f;   // 窗口最小长度（米），保证提示足够显眼
    public int handProjectSamples = 80;     // 最近点采样数（40~120均可）
    public float handProjectSmooth = 0.06f; // 手投影s平滑时间（秒）

    private bool _handInit;
    private float _sHandPrev;

    [Header("Auto schedule (start + first segments)")]
    public bool useAutoSchedule = true;

    // 进入场景后 12s 才开始跑第1段
    public float delayBeforeFirstSegment = 12f;

    // 第1段结束后等5s进第2段；第2段后等2s进第3段；第3段后等2s进第4段
    public float[] autoGapsAfterSegment = new float[] { 5f, 2f, 2f };

    private bool _firstStarted = false;
    private float _firstStartTime = -1f;

    private bool _autoWaiting = false;
    private float _autoNextTime = -1f;


    void Start()
    {
        _segIndex = 0;
        ForceStopAndClear(headPulsePS);
        ForceStopAndClear(corePS);
        ForceStopAndClear(fogPS);
        Restart();
        if (useAutoSchedule)
        {
            _firstStarted = false;
            _firstStartTime = Time.time + delayBeforeFirstSegment;
        }
    }

    void ForceStopAndClear(ParticleSystem ps)
    {
        if (!ps) return;
        var em = ps.emission;
        em.enabled = false;
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ps.Clear(true);
        ps.Simulate(0f, true, true, true); // 关键：把内部 time 归零，防“起跑就有粒子”
    }

    bool AdvancePressedThisFrame()
    {
        bool space = Input.GetKeyDown(KeyCode.Space);

        bool x = false;
        if (leftXButtonAction != null)
            x = leftXButtonAction.action.WasPressedThisFrame();

        return space || x;
    }

    void LateUpdate()
    {
        if (!path || path.TotalLength <= 1e-4f) return;

        // ===== 0) 12s 后自动开始第1段：未开始前什么都不跑 =====
        if (useAutoSchedule && !_firstStarted)
        {
            if (Time.time >= _firstStartTime)
            {
                _firstStarted = true;

                _finished = false;
                _autoWaiting = false;
                _autoNextTime = -1f;

                // 关键：开始第1段时，重置时间与head缓存
                _elapsed = 0f;
                _prevHeadS01 = _segS0;
                _progress01 = _segS0;

                if (fogPS) { fogPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); fogPS.Clear(true); fogPS.Play(true); var em = fogPS.emission; em.enabled = true; }
                if (corePS) { corePS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); corePS.Clear(true); corePS.Play(true); var em = corePS.emission; em.enabled = true; }
                if (headPulsePS) { headPulsePS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); headPulsePS.Clear(true); headPulsePS.Play(true); var em = headPulsePS.emission; em.enabled = true; }

                _pulseInit = false;
                _handInit = false;
            }
            else
            {
                ForceStopAndClear(headPulsePS);
                return;
            }
        }

        // ===== 1) 正常推进本段进度 =====
        _elapsed += Time.deltaTime;
        float t01 = Mathf.Clamp01(_elapsed / Mathf.Max(1e-3f, _segTotalDuration));
        float pLocal = Mathf.Clamp01(_segCurve != null ? _segCurve.Evaluate(t01) : t01);

        float headS01 = Mathf.Lerp(_segS0, _segS1, pLocal);

        float ds01 = headS01 - _prevHeadS01;
        if (ds01 < 0f) ds01 = 0f;
        _prevHeadS01 = headS01;

        _progress01 = headS01;

        // ===== 2) 段结束判断：结束后才 stop/clear + 等待推进（自动/手动）=====
        if (_progress01 >= _segS1 - 1e-6f)
        {
            if (!_finished)
            {
                _finished = true;

                if (fogPS) fogPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (corePS) corePS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                if (headPulsePS)
                {
                    var em = headPulsePS.emission;
                    em.enabled = false;
                    headPulsePS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                }

                _pulseInit = false;
            }

            // ===== 2.1 前4段自动调度：只在“已结束”状态下计时 =====
            if (useAutoSchedule && _segIndex < 3)
            {
                if (!_autoWaiting)
                {
                    _autoWaiting = true;
                    float gap = autoGapsAfterSegment[_segIndex];
                    _autoNextTime = Time.time + gap;
                    Debug.Log($"[AutoSchedule] seg {_segIndex} finished, auto advance in {gap:F1}s");
                }

                if (Time.time >= _autoNextTime)
                {
                    _autoWaiting = false;
                    _autoNextTime = -1f;

                    AdvanceSegment();
                }
                return;
            }

            // ===== 2.2 第4段结束后：恢复手动按键推进 =====
            if (useSpaceToAdvance && Input.GetKeyDown(KeyCode.Space)) // 或 AdvancePressedThisFrame()
            {
                AdvanceSegment();
            }
            return;
        }

        // ===== 3) 本段未结束：正常更新提示粒子与层发射 =====
        UpdateHeadPulse();
        StepLayer(corePS, coreRate, coreAlpha, sigma * coreRadiusMul, ref _coreRem, ref _coreParts, _coreC1, ds01, isFog: false);
        StepLayer(fogPS, fogRate, fogAlpha, sigma * fogRadiusMul, ref _fogRem, ref _fogParts, _fogC1, ds01, isFog: true);
    }

    void Restart()
    {
        _fogRem = _coreRem = 0f;
        _doneTime = -1f;

        _elapsed = 0f;
        _finished = false;

        ApplySegmentSetting();
        RefreshSegmentRange();

        _progress01 = _segS0;     // 从该段起点开始
        _prevHeadS01 = _progress01;

        if (fogPS) fogPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (corePS) corePS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (headPulsePS) headPulsePS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (fogPS) fogPS.Play(true);
        if (corePS) corePS.Play(true);
        if (headPulsePS)
        {
            var em = headPulsePS.emission;
            em.enabled = true;
            em.rateOverTime = pulseRateOverTime;
            headPulsePS.Play(true);
        }

        _pulseInit = false;
    }

    void AdvanceSegment()
    {
        int maxSeg = path ? path.SegmentCount : 0;
        if (maxSeg <= 0) return;

        _segIndex++;

        // 你说“以此类推”：最后一段后可以选择停住或loop
        if (_segIndex >= maxSeg)
        {
            if (loopSegments) _segIndex = 0;
            else { _segIndex = maxSeg - 1; return; }
        }

        Restart();
        _elapsed = 0f;
        _prevHeadS01 = _segS0;
        _progress01 = _segS0;
        _finished = false;

        _autoWaiting = false;
        _autoNextTime = -1f;

        _pulseInit = false;
        _handInit = false;
    }

    void RefreshSegmentRange()
    {
        if (!path) return;
        path.Rebuild(); // 确保_samples有效（你原本已有）
        path.GetSegmentArcRange(_segIndex, out _segS0, out _segS1);
    }

    void ApplySegmentSetting()
    {
        if (segmentSettings == null || segmentSettings.Count == 0) return;
        int idx = Mathf.Clamp(_segIndex, 0, segmentSettings.Count - 1);
        var s = segmentSettings[idx];

        windowLength01 = s.windowLength01;

        // 这里不直接存到成员变量也行，但建议你新增两个字段方便读：
        _segTotalDuration = Mathf.Max(1e-3f, s.totalDuration);
        _segCurve = s.progressCurve != null ? s.progressCurve : AnimationCurve.Linear(0, 0, 1, 1);
    }

    // 新增两个字段（放成员变量区）
    float _segTotalDuration = 5f;
    AnimationCurve _segCurve = AnimationCurve.Linear(0, 0, 1, 1);

    void StepExistingOnly(ParticleSystem ps, ref ParticleSystem.Particle[] parts, List<Vector4> c1)
    {
        if (!ps) return;
        int alive = ps.particleCount;
        if (alive <= 0) return;

        if (parts == null || parts.Length < alive) parts = new ParticleSystem.Particle[Mathf.NextPowerOfTwo(alive)];
        int n = ps.GetParticles(parts);

        c1.Clear();
        ps.GetCustomParticleData(c1, ParticleSystemCustomData.Custom1);
        while (c1.Count < n) c1.Add(Vector4.zero);

        // 只写回 alpha，位置不再推进（也可以继续推进，但不发射新粒子）
        if (c1.Count > n) c1.RemoveRange(n, c1.Count - n);
        ps.SetCustomParticleData(c1, ParticleSystemCustomData.Custom1);
        ps.SetParticles(parts, n);
    }

    void StepLayer(
        ParticleSystem ps,
        float rate,
        float alpha,
        float radiusSigma,
        ref float remainder,
        ref ParticleSystem.Particle[] parts,
        List<Vector4> c1,
        float ds01,
        bool isFog
    )
    {
        if (!ps) return;

        // emission：只在 [max(0, head-win), head] 内出生，不 wrap
        float want = rate * Time.deltaTime + remainder;
        int emitCount = Mathf.FloorToInt(want);
        remainder = want - emitCount;

        if (emitCount > 0)
            EmitInWindow_NoWrap(ps, emitCount, alpha, radiusSigma, c1);

        // update existing
        int alive = ps.particleCount;
        if (alive <= 0) return;

        if (parts == null || parts.Length < alive) parts = new ParticleSystem.Particle[Mathf.NextPowerOfTwo(alive)];
        int n = ps.GetParticles(parts);

        c1.Clear();
        ps.GetCustomParticleData(c1, ParticleSystemCustomData.Custom1);
        while (c1.Count < n) c1.Add(Vector4.zero);

        for (int i = 0; i < n; i++)
        {
            Vector4 data = c1[i];
            float s01 = data.x;
            Vector3 offset = new Vector3(data.y, data.z, data.w);

            // ---- FIX: kill invalid custom particle stuck at start ----
            if (data == Vector4.zero || (data.x <= 0f && Mathf.Abs(data.y) < 1e-6f && Mathf.Abs(data.z) < 1e-6f && Mathf.Abs(data.w) < 1e-6f))
            {
                parts[i].remainingLifetime = 0f;
                continue;
            }

            s01 += ds01;
            if (s01 >= 1f)
            {
                // 到尾部就消亡（结尾渐隐）
                parts[i].remainingLifetime = 0f;
                continue;
            }

            float u = path.UFromArc01(s01);
            Vector3 center = path.EvalByU(u);

            parts[i].position = center + offset;

            Color col = parts[i].startColor;
            col.a = alpha;
            parts[i].startColor = col;

            data.x = s01;
            c1[i] = data;
        }

        ps.SetParticles(parts, n);
        ps.SetCustomParticleData(c1, ParticleSystemCustomData.Custom1);
    }

    void EmitInWindow_NoWrap(ParticleSystem ps, int count, float alpha, float radiusSigma, List<Vector4> c1)
    {
        var emission = ps.emission;
        emission.rateOverTime = 0f;

        float head = _progress01;
        float segLen01 = Mathf.Max(1e-5f, _segS1 - _segS0);

        // windowLength01 解释为“段内比例”，再换算成全局s01长度
        float winGlobal = windowLength01 * segLen01;

        float startS = Mathf.Max(_segS0, head - winGlobal);
        float endS = Mathf.Min(head, _segS1);

        // 如果窗口太短（刚开始 head 很小），会自然“渐显”
        float span = Mathf.Max(1e-5f, endS - startS);

        int before = ps.particleCount;

        for (int k = 0; k < count; k++)
        {
            float s01 = startS + Random.value * span + Random.Range(-spawnJitter01, spawnJitter01);
            s01 = Mathf.Clamp01(s01);

            float u = path.UFromArc01(s01);
            Vector3 center = path.EvalByU(u);

            Vector3 offset = SampleGaussianOffset(radiusSigma);

            var ep = new ParticleSystem.EmitParams
            {
                position = center + offset,
                velocity = Vector3.zero,
                startColor = new Color(1, 1, 1, alpha)
            };
            ps.Emit(ep, 1);
        }

        // 写 custom1
        int alive = ps.particleCount;
        c1.Clear();
        ps.GetCustomParticleData(c1, ParticleSystemCustomData.Custom1);
        while (c1.Count < alive) c1.Add(Vector4.zero);

        int newCount = alive - before;
        int start = Mathf.Max(0, alive - newCount);
        for (int i = start; i < alive; i++)
        {
            float s01 = startS + Random.value * span;
            Vector3 offset = SampleGaussianOffset(radiusSigma);
            c1[i] = new Vector4(s01, offset.x, offset.y, offset.z);
        }
        ps.SetCustomParticleData(c1, ParticleSystemCustomData.Custom1);
    }

    static Vector3 SampleGaussianOffset(float sigma)
    {
        Vector3 dir = Random.onUnitSphere;
        float u = Mathf.Max(1e-6f, Random.value);
        float r = sigma * Mathf.Sqrt(-2f * Mathf.Log(u));
        r = Mathf.Min(r, 3f * sigma);
        return dir * r;
    }

    void UpdateHeadPulse()
    {
        if (!headPulsePS || !path) return;
        if (path.TotalLength <= 1e-4f) return;

        Camera cam = xrCamera ? xrCamera : Camera.main;

        // ---- 1) base pulse position: at the front band but not the very tip ----
        float back01 = (pulseBackOffsetMeters > 0f) ? (pulseBackOffsetMeters / path.TotalLength) : pulseBackOffset01;
        float sBase = Mathf.Clamp(_progress01 - back01, _segS0, _segS1);

        // ---- 2) project controller to curve by view ray (camera -> controller) ----
        //float sHand = sBase;
        //if (cam && leftController)
        //{
        //    Vector3 dir = leftController.position - cam.transform.position;
        //    if (dir.sqrMagnitude > 1e-6f)
        //    {
        //        Ray ray = new Ray(cam.transform.position, dir.normalized);
        //        sHand = ProjectHandToCurveS01_ByViewRay(ray); // 需要你把该函数贴到类里
        //    }
        //}

        // ---- 3) compute shift based on relative order ----
        // ====== Anchor pulse inside the FRONT part of the big window ======
        float segLen01 = Mathf.Max(1e-5f, _segS1 - _segS0);
        float winGlobal = windowLength01 * segLen01;

        // Big-particle head (front tip)
        float sHead = _progress01;

        // Window range in the same "global s" scale as emission
        float sMinWin = Mathf.Max(_segS0, sHead - winGlobal);
        float sMaxWin = Mathf.Min(sHead, _segS1);

        // ---- 2) project controller to curve by NEAREST point inside window ----
        float sHand = sBase;
        if (leftController)
        {
            // 最近点投影（只在窗口内找，避免跳到前方曲线段）
            float sHandRaw = ProjectControllerToCurveS01_ByNearestInWindow(
                leftController.position, sMinWin, sMaxWin, handProjectSamples);

            // 连续性平滑，减少跳动
            if (!_handInit) { _sHandPrev = sHandRaw; _handInit = true; }
            float a = 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(1e-4f, handProjectSmooth));
            sHand = Mathf.Lerp(_sHandPrev, sHandRaw, a);
            _sHandPrev = sHand;
        }

        // Clamp hand projection into the same window
        //sHand = Mathf.Clamp(sHand, sMinWin, sMaxWin);

        // Error should be measured relative to HEAD (because we want pulse in head's front-part window)
        float e = sHand - sHead;

        // -------- ratio settings (your requirement) --------
        const float rAnchor = 0.30f; // default at 30% behind head
        const float rMin = 0f;    // allow forward to 10%
        const float rMax = 0.60f;    // allow backward to 50%

        // Normalize error by window length -> ratio-space
        float eNorm = (winGlobal > 1e-5f) ? (e / winGlobal) : 0f;

        // Tunable: bigger = more obvious motion
        float ratioGain = 3f;

        // Deadzone in ratio space (reuse your s-deadzone)
        float dzRatio = (winGlobal > 1e-5f) ? (pulseAssistDeadZone01 / winGlobal) : 0f;

        float rTarget = rAnchor;
        if (Mathf.Abs(eNorm) > dzRatio)
        {
            // e>0: hand ahead -> push pulse backward (increase r)
            // e<0: hand behind -> pull pulse forward (decrease r)
            float gamma = 0.5f;         // 0.5=开方，放大小误差（非常显眼）

            float mag = Mathf.Pow(Mathf.Abs(eNorm), gamma);   // 放大
            float dr = (Mathf.Sign(eNorm)) * mag * ratioGain;
            rTarget = Mathf.Clamp(rAnchor + dr, rMin, rMax);
        }

        // Smooth in ratio space
        // 建议新增一个字段：private float _pulseRatio01 = 0.30f;
        float ratioSlewPerSec = 5f;
        _pulseRatio01 = Mathf.MoveTowards(_pulseRatio01, rTarget, ratioSlewPerSec * Time.deltaTime);

        // ratio -> s position
        float sPulseTarget = sHead - _pulseRatio01 * winGlobal;

        // safety clamp
        float sPulse = Mathf.Clamp(sPulseTarget, sMinWin, sMaxWin);


        if (debugHeadPulse && Time.time >= _dbgNextT)
        {
            _dbgNextT = Time.time + 1f / Mathf.Max(1f, debugPrintHz);

            // 1) window 内的位置百分比：0=head(最前端), 1=window最末端(最靠后)
            float winLen = Mathf.Max(1e-6f, winGlobal);
            float pulseBehindHead = (sHead - sPulse) / winLen;     // 你的“0.1~0.5”应该体现在这里
            float handBehindHead = (sHead - sHand) / winLen;      // >0 表示手在 head 后面（落后），<0 表示手在 head 前面（超前）

            // 2) 判断是否被 clamp（若你已经改成 sHandRaw，就用 raw；否则用当前 sHand）
            bool handClampedToMin = Mathf.Abs(sHand - sMinWin) < 1e-4f;
            bool handClampedToMax = Mathf.Abs(sHand - sMaxWin) < 1e-4f;
            bool pulseClampedMin = Mathf.Abs(sPulse - sMinWin) < 1e-4f;
            bool pulseClampedMax = Mathf.Abs(sPulse - sMaxWin) < 1e-4f;

            // 3) 方向标签
            string leadLag =
                (eNorm > 0.02f) ? "HAND_AHEAD" :
                (eNorm < -0.02f) ? "HAND_BEHIND" : "HAND_NEAR";

            Debug.Log(
                $"[HeadPulse] {leadLag} " +
                $"seg=[{_segS0:F3},{_segS1:F3}] head={sHead:F3} win={winGlobal:F3} " +
                $"sMin={sMinWin:F3} sMax={sMaxWin:F3} " +
                $"sHand={sHand:F3} e={e:F3} eNorm={eNorm:F3} " +
                $"rT={rTarget:F3} r={_pulseRatio01:F3} " +
                $"sPulse={sPulse:F3} pulse%={pulseBehindHead * 100f:F1}% hand%={handBehindHead * 100f:F1}% " +
                $"CLAMP hand(min:{handClampedToMin},max:{handClampedToMax}) pulse(min:{pulseClampedMin},max:{pulseClampedMax})"
            );
        }
        // --- Visual debug: controller / projected-hand / head / pulse ---
        if (debugHeadPulse && path != null && cam && leftController)
        {
            Debug.LogWarning($"[HeadPulse] UpdateHeadPulse ENTER t={Time.time:F2}");
            Vector3 pCtrl = leftController.position;

            Vector3 pHead = path.EvalByU(path.UFromArc01(sHead));
            Vector3 pHand = path.EvalByU(path.UFromArc01(Mathf.Clamp(sHand, _segS0, _segS1)));
            Vector3 pPulse = path.EvalByU(path.UFromArc01(sPulse));

            // 控制器 -> 投影点（如果这条线很长/方向怪，说明投影不可信）
            Debug.DrawLine(pCtrl, pHand, Color.magenta);

            // head -> pulse
            Debug.DrawLine(pHead, pPulse, Color.cyan);

            // 控制器 -> camera ray（看看射线到底打到哪）
            Debug.DrawRay(cam.transform.position, (pCtrl - cam.transform.position).normalized * 3f, Color.yellow);

            Debug.DrawRay(pHead, Vector3.up * 0.08f, Color.white);
            Debug.DrawRay(pHand, Vector3.up * 0.08f, Color.magenta);
            Debug.DrawRay(pPulse, Vector3.up * 0.08f, Color.cyan);
        }



        // ---- 5) convert to world position & move emitter smoothly ----
        float u = path.UFromArc01(sPulse);
        Vector3 targetPos = path.EvalByU(u);

        if (cam) targetPos += cam.transform.forward * pulseCameraNudge;

        if (!_pulseInit)
        {
            headPulsePS.transform.position = targetPos;
            _pulseInit = true;
        }
        else
        {
            headPulsePS.transform.position = Vector3.SmoothDamp(
                headPulsePS.transform.position, targetPos, ref _pulseVel, pulseSmoothTime);
        }

        // ---- 6) continuous emission ----
        var em = headPulsePS.emission;
        em.enabled = true;
        em.rateOverTime = pulseRateOverTime;

        //Debug.Log($"e={e:F4}, assist={_pulseAssistShift01:F4}");
    }

    float ProjectControllerToCurveS01_ByNearestInWindow(Vector3 ctrlPos, float sMin, float sMax, int samples)
    {
        float bestS = sMin;
        float bestD2 = float.PositiveInfinity;

        for (int i = 0; i <= samples; i++)
        {
            float s = Mathf.Lerp(sMin, sMax, i / (float)samples);
            float u = path.UFromArc01(s);
            Vector3 p = path.EvalByU(u);
            float d2 = (p - ctrlPos).sqrMagnitude;

            if (d2 < bestD2)
            {
                bestD2 = d2;
                bestS = s;
            }
        }
        return bestS;
    }

    static float DistPointToRay(Vector3 p, Ray ray)
    {
        Vector3 v = p - ray.origin;
        float t = Vector3.Dot(v, ray.direction);  // ray.direction 应该是 normalized
        if (t < 0f) t = 0f;
        Vector3 proj = ray.origin + ray.direction * t;
        return (p - proj).sqrMagnitude;
    }

    // 粗搜 + 局部细化：返回 sHand in [0,1]
    float ProjectHandToCurveS01_ByViewRay(Ray viewRay, int coarseSteps = 220, int refineSteps = 40)
    {
        // coarse search on s
        float bestS = 0f;
        float bestD2 = float.PositiveInfinity;

        for (int i = 0; i <= coarseSteps; i++)
        {
            float s = i / (float)coarseSteps;
            float u = path.UFromArc01(s);
            Vector3 p = path.EvalByU(u);
            float d2 = DistPointToRay(p, viewRay);
            if (d2 < bestD2) { bestD2 = d2; bestS = s; }
        }

        // local refine around bestS
        float span = 1f / coarseSteps * 2.5f;
        float lo = Mathf.Clamp01(bestS - span);
        float hi = Mathf.Clamp01(bestS + span);

        for (int k = 0; k < refineSteps; k++)
        {
            float s1 = Mathf.Lerp(lo, hi, 1f / 3f);
            float s2 = Mathf.Lerp(lo, hi, 2f / 3f);

            float d1 = DistPointToRay(path.EvalByU(path.UFromArc01(s1)), viewRay);
            float d2 = DistPointToRay(path.EvalByU(path.UFromArc01(s2)), viewRay);

            if (d1 < d2) hi = s2;
            else lo = s1;
        }

        return 0.5f * (lo + hi);
    }
}