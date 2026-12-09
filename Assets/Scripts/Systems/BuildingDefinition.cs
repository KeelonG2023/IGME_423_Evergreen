using System.Collections.Generic;
using UnityEngine;

namespace Evergreen.Systems
{
    /// <summary>
    /// Data for one buildable structure: what the build menu shows and what a placed
    /// building yields. Create via Assets > Create > Evergreen > Building Definition.
    /// </summary>
    [CreateAssetMenu(menuName = "Evergreen/Building Definition", fileName = "NewBuilding")]
    public class BuildingDefinition : ScriptableObject
    {
        [Header("Display")]
        public string displayName = "New Building";

        [Tooltip("Which build menu tab this appears under.")]
        public BuildingCategory category;

        public Sprite icon;

        [Tooltip("Color used for the placeholder tile / card accents.")]
        public Color tileColor = Color.white;

        [Tooltip("One or two sentences shown when the build card is expanded.")]
        [TextArea(2, 4)] public string description;

        [Header("Economy")]
        [Tooltip("One-time money cost to place it.")]
        [Min(0f)] public float cost = 500f;

        [Tooltip("Per in-game year. Negative = upkeep / damage. Happiness here is ignored: happiness only comes from pop-ups.")]
        public ResourceYield yearlyYield;

        [Tooltip("How much people like it, Vomit (1) to Love (5). Decides how often it spawns happiness pop-ups and how much they give.")]
        public HappinessRating happinessRating = HappinessRating.HappyLittle;

        [Tooltip("Untick for things like roads: they never spawn happiness pop-ups, whatever their rating.")]
        public bool producesHappiness = true;

        [Tooltip("Years before the building expires and stops yielding. 0 = never.")]
        [Min(0)] public int lifespanYears = 30;

        [Header("Placement")]
        [Tooltip("Grid cells it covers (x by z) before rotating. Evergreen > Playtest Setup fills this from the model's size.")]
        public Vector2Int footprint = Vector2Int.one;

        [Tooltip("Prefab the placement system spawns. Should have a BuildingYield and a Collider2D.")]
        public GameObject prefab;

        [Header("Upgrades")]
        [Tooltip("Add-ons a placed building of this type can buy, in display order. Upgrade assets can be shared between building types.")]
        public List<BuildingUpgrade> upgrades = new List<BuildingUpgrade>();
    }
}
