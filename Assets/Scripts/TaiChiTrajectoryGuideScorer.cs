using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// Records both controller paths independently of the legacy ControllerDrawLine scripts,
/// snapshots the corresponding DynamicLineRenderer guide segments, and produces a 0-100 score.
/// </summary>
public sealed class TaiChiTrajectoryGuideScorer : MonoBehaviour
{
    [Serializable]
    private sealed class HandBinding
    {
        [SerializeField] internal bool enabled = true;
        [SerializeField] internal string displayName = "Hand";
        [Tooltip("The controller transform or a child Transform positioned at the drawing tip.")]
        [SerializeField] internal Transform drawingTip;
        [Tooltip("Assign the same action used by the corresponding ControllerDrawLine script.")]
        [SerializeField] internal InputActionReference drawAction;
        [Tooltip("The guide LineRenderer driven by DynamicLineRenderer or DynamicLineRenderer2.")]
        [SerializeField] internal LineRenderer guideLineRenderer;
        [Tooltip("Optional separate LineRenderer used to display the preserved recording. Do not assign the legacy trail renderer while its script is enabled.")]
        [SerializeField] internal LineRenderer recordedLineRenderer;
        [Tooltip("Matches the legacy controller drawing offset by default. Leave at zero when Drawing Tip already represents the brush point.")]
        [SerializeField] internal Vector3 tipOffset = new Vector3(0f, 0f, 0.4f);
        [SerializeField] internal bool offsetIsInLocalSpace;
        [SerializeField, Min(0.001f)] internal float minimumPointSpacing = 0.01f;

        [SerializeField, HideInInspector] internal float lastScore = -1f;
        [SerializeField, HideInInspector] internal float lastMeanError;
        [SerializeField, HideInInspector] internal float lastCoverage;
        [SerializeField, HideInInspector] internal float lastDirectionAgreement;

        [NonSerialized] public bool isDrawing;
        [NonSerialized] public bool hasCompletedStroke;
        [NonSerialized] public readonly List<Vector3> guidePoints = new List<Vector3>();
        [NonSerialized] public readonly List<Vector3> recordedPoints = new List<Vector3>();
        [NonSerialized] public Vector3[] lineBuffer;

        public bool IsConfigured => enabled && drawingTip != null && drawAction != null && drawAction.action != null;
    }

    [Header("Hand Bindings")]
    [SerializeField] private HandBinding rightHand = new HandBinding { displayName = "Right Hand" };
    [SerializeField] private HandBinding leftHand = new HandBinding { displayName = "Left Hand" };

    [Header("Extracted-Trajectory Fallback")]
    [Tooltip("Optional. Used only when a live guide LineRenderer contains fewer than two points.")]
    [SerializeField] private TaiChiHandTrajectoryExtractor extractedTrajectorySource;
    [Tooltip("Clip name stored by TaiChiHandTrajectoryExtractor. Leave blank when only live guide LineRenderers are used.")]
    [SerializeField] private string extractedClipName;

    [Header("Scoring")]
    [Tooltip("Controller value at or above this threshold begins a stroke.")]
    [SerializeField, Range(0.01f, 1f)] private float triggerThreshold = 0.5f;
    [Tooltip("Number of equal-arc-length samples used to compare the guide and user path.")]
    [SerializeField, Range(8, 256)] private int evaluationSampleCount = 64;
    [Tooltip("Mean point error at this distance produces zero position-accuracy points.")]
    [SerializeField, Min(0.001f)] private float positionTolerance = 0.15f;
    [Tooltip("Weight of mean positional accuracy in the final score.")]
    [SerializeField, Range(0f, 1f)] private float positionWeight = 0.7f;
    [Tooltip("Weight of path-length coverage in the final score.")]
    [SerializeField, Range(0f, 1f)] private float coverageWeight = 0.2f;
    [Tooltip("Weight of travel-direction agreement in the final score.")]
    [SerializeField, Range(0f, 1f)] private float directionWeight = 0.1f;

    [Header("Results")]
    [SerializeField, HideInInspector] private float lastCombinedScore = -1f;
    [SerializeField, HideInInspector] private string lastScoreSummary;
    [SerializeField] private bool logScores = true;
    [SerializeField] private UnityEvent<float> onRightHandScored;
    [SerializeField] private UnityEvent<float> onLeftHandScored;
    [SerializeField] private UnityEvent<float> onCombinedScoreCalculated;

    public float LastCombinedScore => lastCombinedScore;
    public string LastScoreSummary => lastScoreSummary;

    private void OnValidate()
    {
        evaluationSampleCount = Mathf.Clamp(evaluationSampleCount, 8, 256);
        triggerThreshold = Mathf.Clamp01(triggerThreshold);
        positionTolerance = Mathf.Max(0.001f, positionTolerance);
        NormalizeWeights();
    }

    private void Update()
    {
        UpdateHand(rightHand, false);
        UpdateHand(leftHand, true);
    }

    /// <summary>
    /// Suitable for an end-of-exercise UI button. It completes any active strokes and publishes the current combined 0-100 score.
    /// </summary>
    public void FinishSessionAndScore()
    {
        FinishHandIfDrawing(rightHand, false);
        FinishHandIfDrawing(leftHand, true);
        CalculateCombinedScore();
    }

    /// <summary>Clears the captured paths, score state, and optional recorded LineRenderers for a new exercise.</summary>
    public void ResetSession()
    {
        ResetHand(rightHand);
        ResetHand(leftHand);
        lastCombinedScore = -1f;
        lastScoreSummary = string.Empty;
    }

    private void UpdateHand(HandBinding hand, bool isLeftHand)
    {
        if (hand == null || !hand.enabled)
        {
            return;
        }

        if (!hand.IsConfigured)
        {
            return;
        }

        bool isPressed = hand.drawAction.action.ReadValue<float>() >= triggerThreshold;
        if (isPressed && !hand.isDrawing)
        {
            BeginStroke(hand, isLeftHand);
        }
        else if (isPressed)
        {
            RecordPoint(hand);
        }
        else if (hand.isDrawing)
        {
            FinishHandIfDrawing(hand, isLeftHand);
            CalculateCombinedScore();
        }
    }

    private void BeginStroke(HandBinding hand, bool isLeftHand)
    {
        hand.isDrawing = true;
        hand.hasCompletedStroke = false;
        hand.recordedPoints.Clear();
        hand.guidePoints.Clear();
        hand.lastScore = -1f;
        CaptureGuidePath(hand, isLeftHand);
        RecordPoint(hand, true);
        WriteRecordedLine(hand);
    }

    private void FinishHandIfDrawing(HandBinding hand, bool isLeftHand)
    {
        if (hand == null || !hand.isDrawing)
        {
            return;
        }

        hand.isDrawing = false;
        RecordPoint(hand, true);
        hand.hasCompletedStroke = true;
        hand.lastScore = CalculateHandScore(hand, out hand.lastMeanError, out hand.lastCoverage, out hand.lastDirectionAgreement);
        WriteRecordedLine(hand);

        if (isLeftHand)
        {
            onLeftHandScored?.Invoke(hand.lastScore);
        }
        else
        {
            onRightHandScored?.Invoke(hand.lastScore);
        }

        if (logScores)
        {
            Debug.Log($"{hand.displayName} trajectory score: {hand.lastScore:F0}/100 " +
                      $"(mean error {hand.lastMeanError:F3} m, coverage {hand.lastCoverage:P0}, direction {hand.lastDirectionAgreement:P0}).", this);
        }
    }

    private void CaptureGuidePath(HandBinding hand, bool isLeftHand)
    {
        hand.guidePoints.Clear();
        if (hand.guideLineRenderer != null && hand.guideLineRenderer.positionCount >= 2)
        {
            int pointCount = hand.guideLineRenderer.positionCount;
            EnsureLineBuffer(hand, pointCount);
            hand.guideLineRenderer.GetPositions(hand.lineBuffer);
            for (int i = 0; i < pointCount; i++)
            {
                Vector3 point = hand.guideLineRenderer.useWorldSpace
                    ? hand.lineBuffer[i]
                    : hand.guideLineRenderer.transform.TransformPoint(hand.lineBuffer[i]);
                AddDistinctPoint(hand.guidePoints, point, 0.0001f, false);
            }
        }

        if (hand.guidePoints.Count < 2 && extractedTrajectorySource != null && !string.IsNullOrWhiteSpace(extractedClipName))
        {
            extractedTrajectorySource.TryGetWorldPoints(extractedClipName, isLeftHand, hand.guidePoints);
        }

        if (hand.guidePoints.Count < 2)
        {
            Debug.LogWarning($"{hand.displayName} started drawing without a usable guide path. The resulting score will be 0.", this);
        }
    }

    private void RecordPoint(HandBinding hand, bool force = false)
    {
        Vector3 point = hand.offsetIsInLocalSpace
            ? hand.drawingTip.TransformPoint(hand.tipOffset)
            : hand.drawingTip.position + hand.tipOffset;
        AddDistinctPoint(hand.recordedPoints, point, hand.minimumPointSpacing, force);
        WriteRecordedLine(hand);
    }

    private static void AddDistinctPoint(List<Vector3> points, Vector3 point, float minimumDistance, bool force)
    {
        if (points.Count == 0)
        {
            points.Add(point);
            return;
        }

        float distance = Vector3.Distance(points[points.Count - 1], point);
        if (force && distance <= Mathf.Epsilon)
        {
            return;
        }

        if (force || distance >= minimumDistance)
        {
            points.Add(point);
        }
    }

    private void WriteRecordedLine(HandBinding hand)
    {
        if (hand.recordedLineRenderer == null)
        {
            return;
        }

        EnsureLineBuffer(hand, hand.recordedPoints.Count);
        for (int i = 0; i < hand.recordedPoints.Count; i++)
        {
            hand.lineBuffer[i] = hand.recordedPoints[i];
        }

        hand.recordedLineRenderer.useWorldSpace = true;
        hand.recordedLineRenderer.positionCount = hand.recordedPoints.Count;
        if (hand.recordedPoints.Count > 0)
        {
            hand.recordedLineRenderer.SetPositions(hand.lineBuffer);
        }
    }

    private static void EnsureLineBuffer(HandBinding hand, int requiredCount)
    {
        if (hand.lineBuffer == null || hand.lineBuffer.Length < requiredCount)
        {
            hand.lineBuffer = new Vector3[Mathf.Max(requiredCount, 8)];
        }
    }

    private float CalculateHandScore(HandBinding hand, out float meanError, out float coverage, out float directionAgreement)
    {
        meanError = 0f;
        coverage = 0f;
        directionAgreement = 0f;

        if (hand.guidePoints.Count < 2 || hand.recordedPoints.Count < 2)
        {
            return 0f;
        }

        Vector3[] guideSamples = ResampleByArcLength(hand.guidePoints, evaluationSampleCount);
        Vector3[] userSamples = ResampleByArcLength(hand.recordedPoints, evaluationSampleCount);
        float guideLength = GetPathLength(hand.guidePoints);
        float userLength = GetPathLength(hand.recordedPoints);
        if (guideLength <= Mathf.Epsilon || userLength <= Mathf.Epsilon)
        {
            return 0f;
        }

        float totalDistance = 0f;
        float totalDirection = 0f;
        int directionCount = 0;
        for (int i = 0; i < evaluationSampleCount; i++)
        {
            totalDistance += Vector3.Distance(guideSamples[i], userSamples[i]);
            if (i == 0)
            {
                continue;
            }

            Vector3 guideDirection = guideSamples[i] - guideSamples[i - 1];
            Vector3 userDirection = userSamples[i] - userSamples[i - 1];
            if (guideDirection.sqrMagnitude > 0.000001f && userDirection.sqrMagnitude > 0.000001f)
            {
                totalDirection += Mathf.Clamp01((Vector3.Dot(guideDirection.normalized, userDirection.normalized) + 1f) * 0.5f);
                directionCount++;
            }
        }

        meanError = totalDistance / evaluationSampleCount;
        coverage = Mathf.Min(guideLength, userLength) / Mathf.Max(guideLength, userLength);
        directionAgreement = directionCount > 0 ? totalDirection / directionCount : 0f;

        float positionAccuracy = 1f - Mathf.Clamp01(meanError / positionTolerance);
        float weightedScore = positionAccuracy * positionWeight +
                              coverage * coverageWeight +
                              directionAgreement * directionWeight;
        float totalWeight = positionWeight + coverageWeight + directionWeight;
        return totalWeight > Mathf.Epsilon ? Mathf.Clamp01(weightedScore / totalWeight) * 100f : 0f;
    }

    private void CalculateCombinedScore()
    {
        float totalWeight = 0f;
        float weightedScore = 0f;
        AddHandToCombinedScore(rightHand, ref weightedScore, ref totalWeight);
        AddHandToCombinedScore(leftHand, ref weightedScore, ref totalWeight);

        if (totalWeight <= Mathf.Epsilon)
        {
            return;
        }

        lastCombinedScore = Mathf.Round((weightedScore / totalWeight) * 100f) / 100f;
        lastScoreSummary = $"Right: {FormatScore(rightHand)} | Left: {FormatScore(leftHand)} | Total: {lastCombinedScore:F0}/100";
        onCombinedScoreCalculated?.Invoke(lastCombinedScore);

        if (logScores)
        {
            Debug.Log($"Tai Chi trajectory score — {lastScoreSummary}", this);
        }
    }

    private static void AddHandToCombinedScore(HandBinding hand, ref float weightedScore, ref float totalWeight)
    {
        if (hand == null || !hand.enabled || !hand.hasCompletedStroke || hand.lastScore < 0f)
        {
            return;
        }

        float referenceLength = GetPathLength(hand.guidePoints);
        float weight = referenceLength > Mathf.Epsilon ? referenceLength : 1f;
        weightedScore += hand.lastScore * weight;
        totalWeight += weight;
    }

    private static string FormatScore(HandBinding hand)
    {
        return hand != null && hand.hasCompletedStroke && hand.lastScore >= 0f
            ? $"{hand.lastScore:F0}/100"
            : "not scored";
    }

    private static float GetPathLength(IReadOnlyList<Vector3> points)
    {
        float length = 0f;
        for (int i = 1; i < points.Count; i++)
        {
            length += Vector3.Distance(points[i - 1], points[i]);
        }

        return length;
    }

    private static Vector3[] ResampleByArcLength(IReadOnlyList<Vector3> points, int sampleCount)
    {
        Vector3[] samples = new Vector3[sampleCount];
        float totalLength = GetPathLength(points);
        if (totalLength <= Mathf.Epsilon)
        {
            for (int i = 0; i < sampleCount; i++)
            {
                samples[i] = points[0];
            }

            return samples;
        }

        int segmentIndex = 1;
        float accumulatedLength = 0f;
        float currentSegmentLength = Vector3.Distance(points[0], points[1]);
        for (int sampleIndex = 0; sampleIndex < sampleCount; sampleIndex++)
        {
            float targetLength = totalLength * sampleIndex / (sampleCount - 1f);
            while (segmentIndex < points.Count - 1 && accumulatedLength + currentSegmentLength < targetLength)
            {
                accumulatedLength += currentSegmentLength;
                segmentIndex++;
                currentSegmentLength = Vector3.Distance(points[segmentIndex - 1], points[segmentIndex]);
            }

            float segmentT = currentSegmentLength <= Mathf.Epsilon
                ? 0f
                : Mathf.Clamp01((targetLength - accumulatedLength) / currentSegmentLength);
            samples[sampleIndex] = Vector3.Lerp(points[segmentIndex - 1], points[segmentIndex], segmentT);
        }

        return samples;
    }

    private void ResetHand(HandBinding hand)
    {
        if (hand == null)
        {
            return;
        }

        hand.isDrawing = false;
        hand.hasCompletedStroke = false;
        hand.guidePoints.Clear();
        hand.recordedPoints.Clear();
        hand.lastScore = -1f;
        hand.lastMeanError = 0f;
        hand.lastCoverage = 0f;
        hand.lastDirectionAgreement = 0f;
        if (hand.recordedLineRenderer != null)
        {
            hand.recordedLineRenderer.positionCount = 0;
        }
    }

    private void NormalizeWeights()
    {
        positionWeight = Mathf.Max(0f, positionWeight);
        coverageWeight = Mathf.Max(0f, coverageWeight);
        directionWeight = Mathf.Max(0f, directionWeight);
        if (positionWeight + coverageWeight + directionWeight <= Mathf.Epsilon)
        {
            positionWeight = 0.7f;
            coverageWeight = 0.2f;
            directionWeight = 0.1f;
        }
    }
}
