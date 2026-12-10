using Evergreen.Systems;
using UnityEngine;

public class StartingCityConstruction : MonoBehaviour
{
    [SerializeField] private GridPlacementNEW gridScript;

    [Header("Closed buildings")]
    [Tooltip("Starting-city buildings begin closed: no yields and no happiness until the player buys this upgrade on them.")]
    [SerializeField] private bool startClosed = true;
    [Tooltip("The upgrade that reopens a starting-city building (Data/Upgrades/ReopenBuilding).")]
    [SerializeField] private BuildingUpgrade reopenUpgrade;
    [SerializeField] public BuildingDefinition apartments;
    [SerializeField] public BuildingDefinition basketCourt;
    [SerializeField] public BuildingDefinition cafe;
    [SerializeField] public BuildingDefinition cityHall;
    [SerializeField] public BuildingDefinition coalPlant;
    [SerializeField] public BuildingDefinition communityGarden;
    [SerializeField] public BuildingDefinition ecoTower;
    [SerializeField] public BuildingDefinition farmersMarket;
    [SerializeField] public BuildingDefinition gasStation;
    [SerializeField] public BuildingDefinition greenApartments;
    [SerializeField] public BuildingDefinition greenOffice;
    [SerializeField] public BuildingDefinition hospital;
    [SerializeField] public BuildingDefinition hotel;
    [SerializeField] public BuildingDefinition house;
    [SerializeField] public BuildingDefinition midRiseApartments;
    [SerializeField] public BuildingDefinition officeTower;
    [SerializeField] public BuildingDefinition park;
    [SerializeField] public BuildingDefinition pocketPark;
    [SerializeField] public BuildingDefinition policeStation;
    [SerializeField] public BuildingDefinition recyclingCenter;
    [SerializeField] public BuildingDefinition road;
    [SerializeField] public BuildingDefinition school;
    [SerializeField] public BuildingDefinition solarFarm;
    [SerializeField] public BuildingDefinition stadium;
    [SerializeField] public BuildingDefinition supermarket;
    [SerializeField] public BuildingDefinition townhouses;
    [SerializeField] public BuildingDefinition trees;
    [SerializeField] public BuildingDefinition urbanFarm;
    [SerializeField] public BuildingDefinition windTurbine;

    void Start()
    {
        if (gridScript == null) gridScript = FindFirstObjectByType<GridPlacementNEW>();

        Place(apartments, 8, 9);
        Place(apartments, 6, 9);
        Place(apartments, 4, 9);

        Place(basketCourt, 8, 6, 1);
        Place(basketCourt, 9, 6, 1);
        Place(basketCourt, 8, 7, 1);
        Place(basketCourt, 9, 7, 1);

        Place(house, 6, 6);
        Place(house, 6, 4);
        Place(house, 6, 2);

        Place(park, 8, 3, 1);

        Place(cityHall, 0, 5, 1);
        Place(school, 2, 4, 3);
        Place(policeStation, 0, 4, 2);
        Place(supermarket, 2, 9, 3);
        Place(hotel, 4, 7, 1);
        Place(hospital, 0, 7, 1);

        for (int i = 1; i < 10; i++) Place(road, i, 8);

        for (int i = 2; i < 8; i++)
        {
            Place(road, 1, i);
            Place(road, 7, i);
        }
    }

    ///Quick methods for building placement to make city construction easier
    public void Place(BuildingDefinition building, int x, int y)
    {
        Close(gridScript.PlaceBuilding(building, new Vector2Int(x, y)), building);
    }

    public void Place(BuildingDefinition building, int x, int y, int rotates)
    {
        Close(gridScript.PlaceBuilding(building, new Vector2Int(x, y), rotates), building);
    }

    /// <summary>Closes a freshly placed building. Roads are left alone (they produce nothing anyway).</summary>
    void Close(GameObject placed, BuildingDefinition building)
    {
        if (!startClosed || placed == null || building == road) return;
        BuildingYield yield = placed.GetComponent<BuildingYield>();
        if (yield != null) yield.MakeDormant(reopenUpgrade);
    }
}