using Evergreen.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace Evergreen.UI
{
    /// <summary>
    /// Top-bar card that shows the next audit: a countdown, and a row each for money and eco
    /// (value / target plus a progress bar).
    /// Built into the HUD prefab by Tools > Evergreen > Build Audit Tracker.
    /// </summary>
    public class AuditTracker : MonoBehaviour
    {
        const float RefreshInterval = 0.25f;

        [SerializeField] AuditScreen audits;
        [SerializeField] ResourceManager resources;
        [SerializeField] SimulationClock clock;

        [Header("Header")]
        [Tooltip("e.g. \"NEXT AUDIT  YR 5\"")]
        [SerializeField] Text headerText;
        [Tooltip("e.g. \"3 YRS\"")]
        [SerializeField] Text countdownText;

        [Header("Rows")]
        [SerializeField] Text moneyText;
        [SerializeField] RectTransform moneyFill;
        [SerializeField] Text ecoText;
        [SerializeField] RectTransform ecoFill;

        float secondsUntilRefresh;

        void Awake()
        {
            if (audits == null) audits = FindFirstObjectByType<AuditScreen>(FindObjectsInactive.Include);
            if (resources == null) resources = FindFirstObjectByType<ResourceManager>();
            if (clock == null) clock = FindFirstObjectByType<SimulationClock>();
        }

        void Start() => Refresh();

        void Update()
        {
            secondsUntilRefresh -= Time.unscaledDeltaTime;
            if (secondsUntilRefresh > 0f) return;
            secondsUntilRefresh = RefreshInterval;
            Refresh();
        }

        public void Refresh()
        {
            if (audits == null || resources == null || clock == null) return;

            int auditYear = audits.NextAuditYear;
            if (auditYear < 0)
            {
                SetText(headerText, "ALL AUDITS PASSED", ArcadePalette.Lime);
                SetText(countdownText, "", Color.white);
                SetRow(moneyText, moneyFill, AuditScreen.Income(resources), 0f, true);
                SetRow(ecoText, ecoFill, resources.Eco, 0f, false);
                return;
            }

            SetText(headerText, $"AUDIT {audits.AuditsDone + 1}/{audits.TotalAudits}  -  YEAR {auditYear}", ArcadePalette.TextMuted);

            int yearsAway = Mathf.Max(0, auditYear - clock.CurrentYear);
            string when = yearsAway == 0 ? "NOW" : yearsAway == 1 ? "1 YR" : $"{yearsAway} YRS";
            Color whenColor = yearsAway <= 1 ? ArcadePalette.Coral : yearsAway <= 2 ? ArcadePalette.Amber : ArcadePalette.Lime;
            SetText(countdownText, when, whenColor);

            SetRow(moneyText, moneyFill, AuditScreen.Income(resources), audits.MinMoney, true);
            SetRow(ecoText, ecoFill, resources.Eco, audits.MinEco, false);
        }

        static void SetRow(Text text, RectTransform fill, float value, float target, bool isMoney)
        {
            bool met = value >= target;
            string v = Mathf.FloorToInt(value).ToString("N0");
            string t = target.ToString("N0");
            string line = target <= 0f
                ? (isMoney ? $"${v}/yr" : v)
                : (isMoney ? $"${v} / ${t}/yr" : $"{v} / {t}");
            SetText(text, line, met ? Color.white : ArcadePalette.Coral);

            if (fill != null)
            {
                float amount = target <= 0f ? 1f : Mathf.Clamp01(value / target);
                fill.anchorMin = Vector2.zero;
                fill.anchorMax = new Vector2(amount, 1f);
                if (fill.TryGetComponent(out Image image))
                    image.color = met ? ArcadePalette.Lime : (isMoney ? ArcadePalette.Amber : ArcadePalette.Coral);
            }
        }

        static void SetText(Text text, string value, Color color)
        {
            if (text == null) return;
            text.text = value;
            text.color = color;
        }
    }
}
