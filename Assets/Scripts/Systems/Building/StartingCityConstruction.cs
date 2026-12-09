using Evergreen.Systems;
using UnityEngine;

public class StartingCityConstruction : MonoBehaviour
{
    [SerializeField] private GridPlacement gridScript;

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
        Place(apartments, 4, 13);
        Place(apartments, 3, 13);
        Place(apartments, 2, 13);

        Place(basketCourt, 3, 11, 1);
        Place(basketCourt, 4, 11, 1);
        Place(basketCourt, 3, 10, 1);
        Place(basketCourt, 4, 10, 1);

        Place(house, 1, 9);
        Place(house, 1, 10);
        Place(house, 1, 11);

        Place(park, 3, 8, 1);
        Place(park, 4, 8, 1);

        Place(cityHall, -5, 10, 1);
        Place(school, -3, 9, 3);
        Place(policeStation, -5, 9, 2);
        Place(supermarket, -2, 13, 3);
        Place(hotel, 1, 13, 3);
        Place(hospital, -4, 13, 2);

        for (int i = -4; i < 5; i++) Place(road, i, 12, 1);

        for (int i = 8; i < 12; i++)
        {
            Place(road, -4, i);
            Place(road, 2, i);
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