using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Evergreen.Systems
{
    /// <summary>
    /// Drains the world's colour when eco is low and brings it back as eco rises.
    /// Negative eco = black and white, 0 = mostly grey with a hint of colour,
    /// final audit target (50) = almost full colour.
    /// Makes its own global Volume at runtime that only overrides Color Adjustments > Saturation,
    /// so the scene's other post-processing (bloom, white balance, etc.) still applies.
    /// Screen Space Overlay UI isn't post-processed, so the HUD keeps its colour.
    /// </summary>
    public class EcoSaturation : MonoBehaviour
    {
        [SerializeField] ResourceManager resources;

        [Tooltip("X = eco score, Y = how colourful (0 = black and white, 1 = full colour).")]
        [SerializeField] AnimationCurve colorByEco = new AnimationCurve(
            new Keyframe(-20f, 0f, 0f, 0f),
            new Keyframe(0f, 0.12f, 0.00875f, 0.00875f),
            new Keyframe(15f, 0.35f, 0.01767f, 0.01767f),
            new Keyframe(30f, 0.65f, 0.01667f, 0.01667f),
            new Keyframe(50f, 0.93f, 0.01f, 0.01f),
            new Keyframe(65f, 1f, 0f, 0f));

        [Tooltip("Saturation at 0 on the curve. -100 is fully black and white.")]
        [SerializeField, Range(-100f, 0f)] float noColorSaturation = -100f;

        [Tooltip("Saturation at 1 on the curve. Match the scene volume's own saturation (PlaytestVolume uses 15).")]
        [SerializeField, Range(-100f, 100f)] float fullColorSaturation = 15f;

        [Tooltip("How fast the colour catches up to eco changes, in curve units per second.")]
        [SerializeField, Min(0.01f)] float fadeSpeed = 0.5f;

        [Tooltip("Above the scene's own volume so this saturation wins.")]
        [SerializeField] float volumePriority = 100f;

        Volume volume;
        VolumeProfile profile;
        ColorAdjustments colorAdjustments;
        float current = -1f;

        /// <summary>0 = black and white, 1 = full colour, as currently shown.</summary>
        public float CurrentColor => Mathf.Max(0f, current);

        void Awake()
        {
            if (resources == null) resources = GetComponent<ResourceManager>();

            var go = new GameObject("Eco Saturation Volume");
            go.transform.SetParent(transform, false);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = volumePriority;

            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Eco Saturation (runtime)";
            colorAdjustments = profile.Add<ColorAdjustments>();
            colorAdjustments.saturation.overrideState = true; // only saturation, nothing else
            volume.sharedProfile = profile;
        }

        void OnDestroy()
        {
            if (profile != null) Destroy(profile);
        }

        void Update()
        {
            if (resources == null) resources = ResourceManager.Instance;
            if (resources == null) return;

            float target = Mathf.Clamp01(colorByEco.Evaluate(resources.Eco));
            current = current < 0f ? target : Mathf.MoveTowards(current, target, fadeSpeed * Time.unscaledDeltaTime);
            colorAdjustments.saturation.value = Mathf.Lerp(noColorSaturation, fullColorSaturation, current);
        }
    }
}
