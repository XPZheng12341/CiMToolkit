using System;
using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
#endif

/// <summary>
/// Extracts left- and right-hand trajectories from the Tai Chi animation clips.
/// The stored points are relative to <see cref="trajectoryAnchor"/>, so they can be
/// previewed or reused in another scene without depending on this extractor's world position.
/// </summary>
[ExecuteAlways]
public sealed class TaiChiHandTrajectoryExtractor : MonoBehaviour
{
    [Serializable]
    public sealed class HandTrajectory
    {
        public string clipName;
        public float duration;
        public Vector3[] leftHandLocalPoints;
        public Vector3[] rightHandLocalPoints;
    }

    [Header("Sampling Source")]
    [Tooltip("A Humanoid character that uses the same Avatar as the Tai Chi clips.")]
    [SerializeField] private Animator sourceAnimator;
    [Tooltip("Asset folder scanned by the Extract context-menu command.")]
    [SerializeField] private string animationFolder = "Assets/Animo/AA_taichi/Animations";
    [Tooltip("The InPlace folder contains duplicate versions of the root-motion clips. Enable only when those variants are required.")]
    [SerializeField] private bool includeInPlaceClips;
    [Tooltip("Coordinate origin for saved trajectory points. Defaults to Source Animator when omitted.")]
    [SerializeField] private Transform trajectoryAnchor;
    [Tooltip("Used only for non-Humanoid fallback rigs.")]
    [SerializeField] private string leftHandFallbackName = "LeftHand";
    [Tooltip("Used only for non-Humanoid fallback rigs.")]
    [SerializeField] private string rightHandFallbackName = "RightHand";

    [Header("Sampling Quality")]
    [Tooltip("Samples per second taken from each animation clip.")]
    [SerializeField, Min(1f)] private float samplesPerSecond = 30f;
    [Tooltip("Consecutive samples closer than this distance are discarded, except for each clip's final point.")]
    [SerializeField, Min(0f)] private float minimumPointSpacing = 0.01f;
    [Tooltip("Prevents an unexpectedly long source clip from creating an excessive number of serialized points.")]
    [SerializeField, Min(2)] private int maximumSamplesPerClip = 4000;

    [Header("Preview")]
    [Tooltip("Name of the stored clip sent to the optional preview LineRenderers.")]
    [SerializeField] private string previewClipName;
    [SerializeField] private LineRenderer leftHandPreview;
    [SerializeField] private LineRenderer rightHandPreview;

    [Header("Extracted Data (read only)")]
    [SerializeField, HideInInspector] private HandTrajectory[] trajectories = Array.Empty<HandTrajectory>();

    public IReadOnlyList<HandTrajectory> Trajectories => trajectories;
    public Transform TrajectoryAnchor => trajectoryAnchor != null
        ? trajectoryAnchor
        : sourceAnimator != null ? sourceAnimator.transform : transform;

    private void OnValidate()
    {
        samplesPerSecond = Mathf.Max(1f, samplesPerSecond);
        minimumPointSpacing = Mathf.Max(0f, minimumPointSpacing);
        maximumSamplesPerClip = Mathf.Max(2, maximumSamplesPerClip);
    }

    /// <summary>Gets the extracted local-space data for a clip name.</summary>
    public bool TryGetTrajectory(string clipName, out HandTrajectory trajectory)
    {
        if (!string.IsNullOrWhiteSpace(clipName))
        {
            for (int i = 0; i < trajectories.Length; i++)
            {
                HandTrajectory candidate = trajectories[i];
                if (candidate != null && string.Equals(candidate.clipName, clipName, StringComparison.Ordinal))
                {
                    trajectory = candidate;
                    return true;
                }
            }
        }

        trajectory = null;
        return false;
    }

    /// <summary>
    /// Copies one extracted hand path into world-space. This is used by the scorer when no live guide LineRenderer is available.
    /// </summary>
    public bool TryGetWorldPoints(string clipName, bool leftHand, List<Vector3> destination)
    {
        if (destination == null)
        {
            throw new ArgumentNullException(nameof(destination));
        }

        destination.Clear();
        if (!TryGetTrajectory(clipName, out HandTrajectory trajectory))
        {
            return false;
        }

        Vector3[] localPoints = leftHand ? trajectory.leftHandLocalPoints : trajectory.rightHandLocalPoints;
        if (localPoints == null || localPoints.Length < 2)
        {
            return false;
        }

        Transform anchor = TrajectoryAnchor;
        for (int i = 0; i < localPoints.Length; i++)
        {
            destination.Add(anchor.TransformPoint(localPoints[i]));
        }

        return true;
    }

    [ContextMenu("Extract All Hand Trajectories From Animation Folder")]
    public void ExtractAllHandTrajectories()
    {
#if UNITY_EDITOR
        if (sourceAnimator == null)
        {
            Debug.LogError("Tai Chi trajectory extraction requires a Source Animator.", this);
            return;
        }

        if (!AssetDatabase.IsValidFolder(animationFolder))
        {
            Debug.LogError($"Animation folder does not exist: {animationFolder}", this);
            return;
        }

        List<AnimationClip> clips = FindAnimationClips();
        if (clips.Count == 0)
        {
            Debug.LogWarning($"No AnimationClip assets were found in {animationFolder}.", this);
            return;
        }

        List<HandTrajectory> extracted = new List<HandTrajectory>(clips.Count);
        for (int i = 0; i < clips.Count; i++)
        {
            AnimationClip clip = clips[i];
            if (TryExtractClip(clip, out HandTrajectory trajectory))
            {
                extracted.Add(trajectory);
            }
        }

        trajectories = extracted.ToArray();
        if (string.IsNullOrWhiteSpace(previewClipName) && trajectories.Length > 0)
        {
            previewClipName = trajectories[0].clipName;
        }

        EditorUtility.SetDirty(this);
        if (gameObject.scene.IsValid())
        {
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
        }

        RefreshPreview();
        Debug.Log($"Extracted {trajectories.Length} Tai Chi hand trajectories from {animationFolder}.", this);
#else
        Debug.LogWarning("Animation-folder extraction is an editor command. Extract the data before making a player build.", this);
#endif
    }

    [ContextMenu("Refresh Selected Trajectory Preview")]
    public void RefreshPreview()
    {
        if (!TryGetTrajectory(previewClipName, out HandTrajectory trajectory))
        {
            ClearPreview(leftHandPreview);
            ClearPreview(rightHandPreview);
            return;
        }

        WritePreview(leftHandPreview, trajectory.leftHandLocalPoints);
        WritePreview(rightHandPreview, trajectory.rightHandLocalPoints);
    }

#if UNITY_EDITOR
    private List<AnimationClip> FindAnimationClips()
    {
        string[] assetGuids = AssetDatabase.FindAssets("t:AnimationClip", new[] { animationFolder });
        HashSet<int> seenInstanceIds = new HashSet<int>();
        List<AnimationClip> clips = new List<AnimationClip>();

        for (int i = 0; i < assetGuids.Length; i++)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(assetGuids[i]);
            if (!includeInPlaceClips && assetPath.IndexOf("/InPlace/", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                continue;
            }

            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int assetIndex = 0; assetIndex < assets.Length; assetIndex++)
            {
                AnimationClip clip = assets[assetIndex] as AnimationClip;
                if (clip == null || clip.name.StartsWith("__preview__", StringComparison.Ordinal))
                {
                    continue;
                }

                if (seenInstanceIds.Add(clip.GetInstanceID()))
                {
                    clips.Add(clip);
                }
            }
        }

        clips.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.Ordinal));
        return clips;
    }

    private bool TryExtractClip(AnimationClip clip, out HandTrajectory trajectory)
    {
        trajectory = null;
        if (clip == null)
        {
            return false;
        }

        GameObject sampledAvatar = Instantiate(sourceAnimator.gameObject);
        sampledAvatar.name = $"__TrajectorySample_{clip.name}";
        sampledAvatar.hideFlags = HideFlags.HideAndDontSave;

        try
        {
            Animator sampledAnimator = sampledAvatar.GetComponent<Animator>();
            if (sampledAnimator == null)
            {
                Debug.LogWarning($"{clip.name} was skipped because the sampling object has no Animator.", this);
                return false;
            }

            sampledAnimator.enabled = false;
            Transform leftHand = ResolveHandTransform(sampledAnimator, HumanBodyBones.LeftHand, leftHandFallbackName);
            Transform rightHand = ResolveHandTransform(sampledAnimator, HumanBodyBones.RightHand, rightHandFallbackName);
            if (leftHand == null || rightHand == null)
            {
                Debug.LogWarning($"{clip.name} was skipped because left or right hand bones could not be resolved.", this);
                return false;
            }

            Matrix4x4 initialRootWorldToLocal = sampledAvatar.transform.worldToLocalMatrix;
            int sampleCount = Mathf.Clamp(
                Mathf.CeilToInt(Mathf.Max(clip.length, 0f) * samplesPerSecond) + 1,
                2,
                maximumSamplesPerClip);

            List<Vector3> leftPoints = new List<Vector3>(sampleCount);
            List<Vector3> rightPoints = new List<Vector3>(sampleCount);
            AnimationMode.StartAnimationMode();
            try
            {
                for (int sampleIndex = 0; sampleIndex < sampleCount; sampleIndex++)
                {
                    float normalizedTime = sampleIndex / (float)(sampleCount - 1);
                    AnimationMode.SampleAnimationClip(sampledAvatar, clip, normalizedTime * clip.length);
                    bool isFinalSample = sampleIndex == sampleCount - 1;

                    AddPoint(leftPoints, initialRootWorldToLocal.MultiplyPoint3x4(leftHand.position), isFinalSample);
                    AddPoint(rightPoints, initialRootWorldToLocal.MultiplyPoint3x4(rightHand.position), isFinalSample);
                }
            }
            finally
            {
                AnimationMode.StopAnimationMode();
            }

            if (leftPoints.Count < 2 || rightPoints.Count < 2)
            {
                Debug.LogWarning($"{clip.name} was skipped because it did not produce a usable two-hand path.", this);
                return false;
            }

            trajectory = new HandTrajectory
            {
                clipName = clip.name,
                duration = clip.length,
                leftHandLocalPoints = leftPoints.ToArray(),
                rightHandLocalPoints = rightPoints.ToArray()
            };
            return true;
        }
        finally
        {
            DestroyImmediate(sampledAvatar);
        }
    }
#endif

    private static Transform ResolveHandTransform(Animator animator, HumanBodyBones humanBone, string fallbackName)
    {
        if (animator.isHuman)
        {
            Transform humanHand = animator.GetBoneTransform(humanBone);
            if (humanHand != null)
            {
                return humanHand;
            }
        }

        if (string.IsNullOrWhiteSpace(fallbackName))
        {
            return null;
        }

        Transform[] allTransforms = animator.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < allTransforms.Length; i++)
        {
            if (string.Equals(allTransforms[i].name, fallbackName, StringComparison.OrdinalIgnoreCase))
            {
                return allTransforms[i];
            }
        }

        return null;
    }

    private void AddPoint(List<Vector3> points, Vector3 point, bool isFinalSample)
    {
        if (points.Count == 0)
        {
            points.Add(point);
            return;
        }

        float distance = Vector3.Distance(points[points.Count - 1], point);
        if (isFinalSample && distance <= Mathf.Epsilon)
        {
            return;
        }

        if (isFinalSample || distance >= minimumPointSpacing)
        {
            points.Add(point);
        }
    }

    private void WritePreview(LineRenderer lineRenderer, Vector3[] localPoints)
    {
        if (lineRenderer == null)
        {
            return;
        }

        if (localPoints == null || localPoints.Length == 0)
        {
            ClearPreview(lineRenderer);
            return;
        }

        Transform anchor = TrajectoryAnchor;
        Vector3[] worldPoints = new Vector3[localPoints.Length];
        for (int i = 0; i < localPoints.Length; i++)
        {
            worldPoints[i] = anchor.TransformPoint(localPoints[i]);
        }

        lineRenderer.useWorldSpace = true;
        lineRenderer.positionCount = worldPoints.Length;
        lineRenderer.SetPositions(worldPoints);
    }

    private static void ClearPreview(LineRenderer lineRenderer)
    {
        if (lineRenderer != null)
        {
            lineRenderer.positionCount = 0;
        }
    }
}
