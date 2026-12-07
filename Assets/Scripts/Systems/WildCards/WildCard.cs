using UnityEngine;

namespace Evergreen.Systems
{
    /// <summary>What kind of unexpected event a card represents. Flavour only; useful for UI colours/icons.</summary>
    public enum WildCardCategory
    {
        Natural,
        Political,
        Commercial,
        Neutral
    }

    /// <summary>
    /// Effects that need more than a plain resource change. Everything else is done with
    /// <see cref="WildCard.instantChange"/> and <see cref="WildCard.temporaryYearlyChange"/>.
    /// </summary>
    public enum WildCardSpecial
    {
        /// <summary>Only the resource changes on the card.</summary>
        None,

        /// <summary>Target building loses its most recent upgrade. With no upgrades it is destroyed (Heavy Storm, Building Accident).</summary>
        DamageBuilding,

        /// <summary>Target building produces nothing for specialYears (Flooding).</summary>
        ShutDownBuilding,

        /// <summary>The next upgrade costs specialAmount less money (Green Subsidy).</summary>
        UpgradeDiscount,

        /// <summary>The next building costs its price times specialAmount, e.g. 0.5 = half price (Construction Boom).</summary>
        BuildCostMultiplier,

        /// <summary>No new buildings until an upgrade is bought, or specialYears pass. Skipped if no upgrade is available (Public Pressure).</summary>
        RequireUpgradeNext,

        /// <summary>If at least reviewThreshold buildings have a positive eco yield, apply instantChange; otherwise apply reviewFailChange (Environmental Review).</summary>
        EnvironmentalReview
    }

    /// <summary>
    /// One Wild Card: an unexpected natural, political or commercial event drawn after an audit.
    /// Create via Assets > Create > Evergreen > Wild Card. Drawn and resolved by <see cref="WildCardManager"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Evergreen/Wild Card", fileName = "NewWildCard")]
    public class WildCard : ScriptableObject
    {
        [Header("Display")]
        public string displayName = "New Wild Card";
        public WildCardCategory category = WildCardCategory.Neutral;
        public Sprite icon;

        [Tooltip("Flavour text, e.g. \"A severe storm damages the city.\"")]
        [TextArea(2, 4)] public string description;

        [Tooltip("Rules text shown to the player, e.g. \"Choose one building. It loses an upgrade.\"")]
        [TextArea(2, 4)] public string effectText;

        [Header("Resource changes")]
        [Tooltip("Applied once, immediately. Money below zero can cause game over (like the board game's \"if you cannot pay, you lose\").")]
        public ResourceYield instantChange;

        [Tooltip("Added to the city's yearly net for temporaryYears, e.g. eco -10 for 1 year. Happiness here is ignored (no passive happiness).")]
        public ResourceYield temporaryYearlyChange;

        [Min(0f)] public float temporaryYears = 1f;

        [Header("Special effect")]
        public WildCardSpecial special = WildCardSpecial.None;

        [Tooltip("UpgradeDiscount: money off. BuildCostMultiplier: price multiplier (0.5 = half price).")]
        public float specialAmount;

        [Tooltip("ShutDownBuilding / RequireUpgradeNext: how long it lasts, in in-game years.")]
        [Min(0f)] public float specialYears = 1f;

        [Header("Environmental Review only")]
        [Tooltip("How many buildings need a positive eco yield to pass. Passing applies instantChange.")]
        [Min(0)] public int reviewThreshold = 2;

        [Tooltip("Applied instead of instantChange when the review is failed.")]
        public ResourceYield reviewFailChange;

        /// <summary>True if the card needs a building picked before it can resolve.</summary>
        public bool NeedsBuildingTarget =>
            special == WildCardSpecial.DamageBuilding || special == WildCardSpecial.ShutDownBuilding;
    }
}
