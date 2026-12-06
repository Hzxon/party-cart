using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Drives UI Toolkit VisualElement transitions using the iTween library (iTween.ValueTo)
/// with ignoretimescale=true so Pause, Settings, Confirm, Menu, and Finish popups animate smoothly
/// even when Time.timeScale is 0.
/// </summary>
public sealed class PartyCartUIiTweenAnimator : MonoBehaviour
{
    public static PartyCartUIiTweenAnimator Instance { get; private set; }

    private sealed class TweenTargetRelay : MonoBehaviour
    {
        public VisualElement target;
        public float slideY;
        public float startScale;
        public bool animateScale;
        public bool animateFade;
        public bool isPunch;

        public void OnTweenStep(float t)
        {
            if (target == null || target.panel == null) return;
            if (isPunch)
            {
                float bump = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
                float s = Mathf.Lerp(1f, startScale, bump);
                target.style.scale = new Scale(new Vector3(s, s, 1f));
                return;
            }

            if (animateFade)
            {
                target.style.opacity = Mathf.Clamp01(t);
            }
            if (!Mathf.Approximately(slideY, 0f))
            {
                target.style.translate = new Translate(new Length(0f), new Length((1f - t) * slideY), 0f);
            }
            if (animateScale)
            {
                float s = Mathf.LerpUnclamped(startScale, 1f, t);
                target.style.scale = new Scale(new Vector3(s, s, 1f));
            }
        }

        public void OnTweenComplete()
        {
            if (target == null || target.panel == null) return;
            if (animateFade && !isPunch) target.style.opacity = 1f;
            if (animateScale || isPunch) target.style.scale = new Scale(Vector3.one);
            if (!Mathf.Approximately(slideY, 0f) && !isPunch)
                target.style.translate = new Translate(new Length(0f), new Length(0f), 0f);
        }
    }

    private readonly Dictionary<string, TweenTargetRelay> relays = new Dictionary<string, TweenTargetRelay>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
    }

    public static PartyCartUIiTweenAnimator EnsureInstance()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("Party Cart UI iTween Animator");
        if (Application.isPlaying) DontDestroyOnLoad(go);
        Instance = go.AddComponent<PartyCartUIiTweenAnimator>();
        return Instance;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        if (Application.isPlaying) DontDestroyOnLoad(gameObject);
    }

    public static void AnimatePopupIn(VisualElement target, float duration = 0.28f, float slideY = 28f)
    {
        if (target == null) return;
        EnsureInstance().StartTween(target, duration, slideY, 0.90f, true, true, false, iTween.EaseType.easeOutBack);
    }

    public static void AnimateSlideFadeIn(VisualElement target, float duration = 0.34f, float slideY = 36f)
    {
        if (target == null) return;
        EnsureInstance().StartTween(target, duration, slideY, 1f, false, true, false, iTween.EaseType.easeOutCubic);
    }

    public static void AnimatePunchScale(VisualElement target, float peakScale = 1.06f, float duration = 0.22f)
    {
        if (target == null) return;
        EnsureInstance().StartTween(target, duration, 0f, peakScale, true, false, true, iTween.EaseType.easeOutQuad);
    }

    public static void AnimateFadeIn(VisualElement target, float duration = 0.45f)
    {
        if (target == null) return;
        EnsureInstance().StartTween(target, duration, 0f, 1f, false, true, false, iTween.EaseType.easeOutCubic);
    }

    private void StartTween(
        VisualElement target,
        float duration,
        float slideY,
        float startScale,
        bool animateScale,
        bool animateFade,
        bool isPunch,
        iTween.EaseType easeType)
    {
        string elementKey = ResolveElementKey(target);
        if (!relays.TryGetValue(elementKey, out var relay) || relay == null)
        {
            var child = new GameObject(elementKey);
            child.transform.SetParent(transform, false);
            relay = child.AddComponent<TweenTargetRelay>();
            relays[elementKey] = relay;
        }

        iTween.Stop(relay.gameObject);

        relay.target = target;
        relay.slideY = slideY;
        relay.startScale = startScale;
        relay.animateScale = animateScale;
        relay.animateFade = animateFade;
        relay.isPunch = isPunch;

        relay.OnTweenStep(0f);

        iTween.ValueTo(relay.gameObject, iTween.Hash(
            "name", elementKey,
            "from", 0f,
            "to", 1f,
            "time", Mathf.Max(0.05f, duration),
            "easetype", easeType,
            "ignoretimescale", true,
            "onupdate", nameof(TweenTargetRelay.OnTweenStep),
            "onupdatetarget", relay.gameObject,
            "oncomplete", nameof(TweenTargetRelay.OnTweenComplete),
            "oncompletetarget", relay.gameObject));
    }

    private static string ResolveElementKey(VisualElement target)
    {
        return !string.IsNullOrEmpty(target.name) ? "UI_" + target.name : "UI_" + target.GetHashCode();
    }
}
