using System.Collections.Generic;
using Evergreen.Systems;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Evergreen.UI
{
    /// <summary>
    /// The Wild Card pop-up. When the player closes an audit card, this draws a Wild Card from the
    /// WildCardManager, pauses the game and shows it:
    ///   - Cards with a plain effect show the card and its result straight away.
    ///   - Storm / flood / accident cards ask the player to click a building (or "Pick for me"),
    ///     then show what happened to it.
    /// Also fills the "Wild Card effects" list while discounts, Public Pressure or yearly changes run.
    ///
    /// Lives on the "Wild Card" object in the HUD prefab; the card, banner and effects list are its
    /// children and can be restyled in the editor. Keep this component on an always-active object.
    /// Right-click the component > Draw Wild Card Now to test.
    /// </summary>
    public class WildCardScreen : MonoBehaviour
    {
        enum State { Hidden, Card, PickingTarget, Result }

        [Header("References (found automatically if left empty)")]
        [SerializeField] WildCardManager manager;
        [SerializeField] AuditScreen auditScreen;
        [SerializeField] SimulationClock clock;
        [SerializeField] ResourceManager resources;
        [SerializeField] Camera worldCamera;

        [Header("Drawing")]
        [Tooltip("Draw a card every time the player closes an audit card.")]
        [SerializeField] bool drawAfterAudits = true;

        [Header("Card")]
        [Tooltip("Full-screen dimmer holding the card. Shown while a card is up.")]
        [SerializeField] GameObject overlay;
        [SerializeField] Text kickerText;
        [SerializeField] Image iconImage;
        [SerializeField] Text titleText;
        [SerializeField] Text descriptionText;
        [SerializeField] Text effectText;

        [Header("Result box")]
        [SerializeField] GameObject resultRoot;
        [SerializeField] Image resultBox;
        [SerializeField] Text resultHeader;
        [SerializeField] Text resultText;
        [SerializeField] Color goodResultColor = new Color(0.14f, 0.2f, 0.118f, 1f);
        [SerializeField] Color badResultColor = new Color(0.227f, 0.157f, 0.149f, 1f);

        [Header("Buttons")]
        [SerializeField] Button primaryButton;
        [SerializeField] Text primaryLabel;
        [SerializeField] Button secondaryButton;
        [SerializeField] Text secondaryLabel;

        [Header("Pick-a-building banner")]
        [SerializeField] GameObject banner;
        [SerializeField] Text bannerText;
        [SerializeField] Text bannerHoverText;
        [SerializeField] Button pickForMeButton;

        [Header("Active effects list")]
        [SerializeField] GameObject effectsPanel;
        [Tooltip("One row; copied for each running effect. Kept hidden itself.")]
        [SerializeField] Text effectRowTemplate;

        [Tooltip("Only colliders on these layers count as buildings when picking a target.")]
        [SerializeField] LayerMask buildingLayers = ~0;

        State state = State.Hidden;
        WildCard currentCard;
        WildCardOutcome? lastOutcome;
        float effectsRefreshIn;

        readonly List<Text> effectRows = new List<Text>();

        public bool IsOpen => state != State.Hidden;

        // ---------- Unity lifecycle ----------

        void Awake()
        {
            if (manager == null) manager = WildCardManager.Instance != null ? WildCardManager.Instance : FindFirstObjectByType<WildCardManager>();
            if (auditScreen == null) auditScreen = FindFirstObjectByType<AuditScreen>(FindObjectsInactive.Include);
            if (clock == null) clock = FindFirstObjectByType<SimulationClock>();
            if (resources == null) resources = FindFirstObjectByType<ResourceManager>();
            if (worldCamera == null) worldCamera = Camera.main;

            if (pickForMeButton != null) pickForMeButton.onClick.AddListener(PickRandom);
            if (effectRowTemplate != null) effectRowTemplate.gameObject.SetActive(false);
            if (effectsPanel != null) effectsPanel.SetActive(false);
            HideAll();
        }

        void OnEnable()
        {
            if (auditScreen != null) auditScreen.Closed += OnAuditClosed;
            if (manager != null)
            {
                manager.CardResolved += OnCardResolved;
                manager.ModifiersChanged += OnModifiersChanged;
            }
        }

        void OnDisable()
        {
            if (auditScreen != null) auditScreen.Closed -= OnAuditClosed;
            if (manager != null)
            {
                manager.CardResolved -= OnCardResolved;
                manager.ModifiersChanged -= OnModifiersChanged;
            }
            BuildingClickSelector.InputBlocked = false;
        }

        void Update()
        {
            // Keep the game paused while a card is up, even if the player hits the pause hotkey.
            if (IsOpen && clock != null && !clock.IsPaused && !clock.IsHalted)
                clock.Pause();

            // The game ended under us (e.g. Drought with no money): get out of the game-over screen's way.
            if (IsOpen && resources != null && resources.IsGameOver)
                HideAll();

            if (state == State.PickingTarget) UpdatePicking();

            effectsRefreshIn -= Time.unscaledDeltaTime;
            if (effectsRefreshIn <= 0f) RefreshEffects();
        }

        // ---------- Flow ----------

        void OnAuditClosed(AuditResult _)
        {
            if (drawAfterAudits) DrawAndShow();
        }

        /// <summary>Draws a card and shows it. Does nothing if a card is already up or the game is over.</summary>
        public void DrawAndShow()
        {
            if (manager == null || IsOpen) return;
            if (resources != null && resources.IsGameOver) return;

            lastOutcome = null;
            WildCard card = manager.Draw();
            if (card == null) return;
            currentCard = card;

            if (resources != null && resources.IsGameOver) return; // The card itself ended the game.

            if (manager.Pending == card) ShowCard(card);
            else ShowResult(card);
        }

        void OnCardResolved(WildCardOutcome outcome)
        {
            lastOutcome = outcome;
            if (state == State.PickingTarget || state == State.Card) ShowResult(outcome.card);
        }

        void OnModifiersChanged(WildCardManager _) => RefreshEffects();

        // ---------- States ----------

        /// <summary>A card that needs a building: show it with "Choose a building" / "Pick for me".</summary>
        void ShowCard(WildCard card)
        {
            state = State.Card;
            FillCard(card);
            if (resultRoot != null) resultRoot.SetActive(false);
            SetButtons("Choose a building", BeginPicking, "Pick for me", PickRandom);
            ShowOverlay();
        }

        void ShowResult(WildCard card)
        {
            if (resources != null && resources.IsGameOver) { HideAll(); return; }

            state = State.Result;
            EndPickingInput();
            FillCard(card);

            WildCardOutcome outcome = lastOutcome ?? new WildCardOutcome(card, null, false, "Nothing happens.");
            bool good = IsGoodNews(card, outcome);
            if (resultRoot != null) resultRoot.SetActive(true);
            if (resultBox != null) resultBox.color = good ? goodResultColor : badResultColor;
            if (resultHeader != null)
            {
                resultHeader.color = good ? ArcadePalette.Lime : ArcadePalette.Coral;
                resultHeader.text = outcome.hadEffect ? "WHAT HAPPENED" : "NO EFFECT";
            }
            if (resultText != null) resultText.text = outcome.summary;

            SetButtons("Continue", Close, null, null);
            ShowOverlay();
        }

        void BeginPicking()
        {
            if (manager == null || manager.Pending == null) { Close(); return; }
            state = State.PickingTarget;
            if (overlay != null) overlay.SetActive(false);
            if (banner != null) banner.SetActive(true);
            if (bannerText != null) bannerText.text = $"{currentCard.displayName.ToUpper()}: click a building to hit";
            if (bannerHoverText != null) bannerHoverText.text = "";
            BuildingClickSelector.InputBlocked = true;
        }

        void PickRandom()
        {
            if (manager == null) return;
            manager.ResolvePendingRandom(); // Raises CardResolved -> ShowResult.
        }

        void UpdatePicking()
        {
            if (manager == null || manager.Pending == null) return;

            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            BuildingYield hovered = overUi ? null : BuildingUnderMouse(mouse);
            bool valid = hovered != null && hovered.isActiveAndEnabled && !hovered.IsExpired;
            if (bannerHoverText != null) bannerHoverText.text = valid ? $"Target: {hovered.DisplayName}" : "Hover over a building";

            if (valid && mouse.leftButton.wasPressedThisFrame)
                manager.ResolvePending(hovered); // Raises CardResolved -> ShowResult.
        }

        public void Close()
        {
            if (!IsOpen) return;
            HideAll();
            if (clock != null && (resources == null || !resources.IsGameOver)) clock.Resume();
        }

        void ShowOverlay()
        {
            if (banner != null) banner.SetActive(false);
            if (overlay != null) overlay.SetActive(true);
            if (clock != null) clock.Pause();
        }

        void HideAll()
        {
            state = State.Hidden;
            EndPickingInput();
            if (overlay != null) overlay.SetActive(false);
            if (banner != null) banner.SetActive(false);
        }

        void EndPickingInput() => BuildingClickSelector.InputBlocked = false;

        // ---------- Filling the card ----------

        void FillCard(WildCard card)
        {
            Color accent = CategoryColor(card.category);
            if (kickerText != null)
            {
                kickerText.color = accent;
                kickerText.text = $"WILD CARD  ·  {card.category.ToString().ToUpper()}";
            }
            if (titleText != null) titleText.text = card.displayName;

            if (iconImage != null)
            {
                iconImage.sprite = card.icon;
                iconImage.gameObject.SetActive(card.icon != null);
            }

            if (descriptionText != null)
            {
                descriptionText.text = card.description;
                descriptionText.gameObject.SetActive(!string.IsNullOrEmpty(card.description));
            }
            if (effectText != null) effectText.text = string.IsNullOrEmpty(card.effectText) ? "-" : card.effectText;
        }

        static Color CategoryColor(WildCardCategory category)
        {
            switch (category)
            {
                case WildCardCategory.Natural: return ArcadePalette.Sky;
                case WildCardCategory.Political: return ArcadePalette.Pink;
                case WildCardCategory.Commercial: return ArcadePalette.Amber;
                default: return ArcadePalette.Lime;
            }
        }

        /// <summary>Green result box for helpful cards, red for harmful ones.</summary>
        static bool IsGoodNews(WildCard card, WildCardOutcome outcome)
        {
            switch (card.special)
            {
                case WildCardSpecial.DamageBuilding:
                case WildCardSpecial.ShutDownBuilding:
                case WildCardSpecial.RequireUpgradeNext:
                    return !outcome.hadEffect;
                case WildCardSpecial.UpgradeDiscount:
                case WildCardSpecial.BuildCostMultiplier:
                    return true;
                case WildCardSpecial.EnvironmentalReview:
                    return outcome.summary != null && outcome.summary.StartsWith("Passed");
            }
            ResourceYield total = card.instantChange + card.temporaryYearlyChange;
            float score = Mathf.Sign(total.money) + Mathf.Sign(total.eco) + Mathf.Sign(total.population) + Mathf.Sign(total.happiness);
            return score >= 0f;
        }

        void SetButtons(string primary, UnityEngine.Events.UnityAction onPrimary, string secondary, UnityEngine.Events.UnityAction onSecondary)
        {
            if (primaryLabel != null) primaryLabel.text = primary;
            if (primaryButton != null)
            {
                primaryButton.onClick.RemoveAllListeners();
                primaryButton.onClick.AddListener(onPrimary);
            }

            bool hasSecondary = !string.IsNullOrEmpty(secondary);
            if (secondaryButton == null) return;
            secondaryButton.gameObject.SetActive(hasSecondary);
            secondaryButton.onClick.RemoveAllListeners();
            if (hasSecondary)
            {
                if (secondaryLabel != null) secondaryLabel.text = secondary;
                secondaryButton.onClick.AddListener(onSecondary);
            }
        }

        // ---------- Active effects list ----------

        void RefreshEffects()
        {
            effectsRefreshIn = 0.5f;
            if (effectsPanel == null || effectRowTemplate == null) return;

            List<WildCardEffect> effects = manager != null ? manager.ActiveEffects() : new List<WildCardEffect>();
            effectsPanel.SetActive(effects.Count > 0 && (resources == null || !resources.IsGameOver));

            while (effectRows.Count < effects.Count)
            {
                Text row = Instantiate(effectRowTemplate, effectRowTemplate.transform.parent);
                row.name = "Effect " + (effectRows.Count + 1);
                effectRows.Add(row);
            }

            for (int i = 0; i < effectRows.Count; i++)
            {
                bool used = i < effects.Count;
                effectRows[i].gameObject.SetActive(used);
                if (!used) continue;
                WildCard card = effects[i].card;
                string cardName = card != null ? card.displayName : "Wild Card";
                string hex = ColorUtility.ToHtmlStringRGB(card != null ? CategoryColor(card.category) : ArcadePalette.Lime);
                effectRows[i].text = $"<color=#{hex}><b>{cardName}</b></color>\n{effects[i].text}";
            }
        }

        // ---------- Picking ----------

        BuildingYield BuildingUnderMouse(Mouse mouse)
        {
            if (worldCamera == null) worldCamera = Camera.main;
            if (worldCamera == null) return null;
            Vector2 screen = mouse.position.ReadValue();

            Ray ray = worldCamera.ScreenPointToRay(screen);
            if (Physics.Raycast(ray, out RaycastHit hit, 5000f, buildingLayers, QueryTriggerInteraction.Ignore))
            {
                BuildingYield building = hit.collider.GetComponentInParent<BuildingYield>();
                if (building != null) return building;
            }

            float distanceToPlane = -worldCamera.transform.position.z;
            Vector3 world = worldCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, distanceToPlane));
            Collider2D hit2D = Physics2D.OverlapPoint(world, buildingLayers);
            return hit2D != null ? hit2D.GetComponentInParent<BuildingYield>() : null;
        }

        // ---------- Debug (right-click the component in the Inspector) ----------

        [ContextMenu("Draw Wild Card Now")]
        void DebugDraw()
        {
            if (Application.isPlaying) DrawAndShow();
        }
    }
}
