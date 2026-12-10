using System.Collections.Generic;
using Evergreen.Systems;
using NUnit.Framework;
using UnityEngine;

public class CutPerformanceIfInRadius : MonoBehaviour
{
    public List<string> affectedObjects;
    public int radius;
    public float cutBy;

    BuildingYield building;

    AlertInfo alert;

    List<BuildingYield> affected = new List<BuildingYield>();
    private void Start()
    {
        building = GetComponent<BuildingYield>();
        if (building == null || affectedObjects.Count == 0)
        {
            Debug.LogWarning("This object contains CutPerformanceIfInRadius, but it does not have a BuildingYield and/or any affected objects. Disabling CutPerformanceIfInRadius.");
            this.gameObject.SetActive(false);
            return;
        }

        alert = new AlertInfo("Building too close!", $"This building is too close to at least one {building.Definition.displayName}. It will produce {cutBy * 100}% less money and happiness until they are moved at least {radius} tiles away from eachother.");

        PlaceableGrid.GridUpdate += CheckForBuildingInRadius;
        //call function once at when object starts 
        if (PlaceableGrid.Instance != null) CheckForBuildingInRadius(PlaceableGrid.Instance);
    }

    private void OnDestroy()
    {
        PlaceableGrid.GridUpdate -= CheckForBuildingInRadius;
        foreach (BuildingYield a in affected)
        {
            a.YieldMultipliers.money -= cutBy;
            a.YieldMultipliers.happiness -= cutBy;
            a.statusAlerts.Remove(alert);
        }
    }

    void CheckForBuildingInRadius(PlaceableGrid grid)
    {
        List<GridCell> cellsChecked = new List<GridCell>();
        List<BuildingYield> currentlyAffected = new List<BuildingYield>();

        foreach (GridCell cell in building.footprint)
        {
            for (int i = Mathf.Max(0, cell.Position.x - radius); i < Mathf.Min(grid.Width, cell.Position.x + radius); i++)
            {
                for (int j = Mathf.Max(0, cell.Position.y - radius); j < Mathf.Min(grid.Height, cell.Position.y + radius); j++)
                {
                    GridCell currentCell = grid.GetCell(i, j);
                    //if cell has been checked already, this cell is itself, or this cell is null
                    if (cellsChecked.Contains(currentCell) || currentCell == cell || currentCell == null) continue;
                    
                    BuildingYield currentBuilding = currentCell.gameobject?.GetComponent<BuildingYield>();
                    if (currentBuilding == null) continue;

                    BuildingDefinition currentDef = currentBuilding.Definition;
                    
                    //if this object isnt affected or is already being affected
                    if (!affectedObjects.Contains(currentDef.displayName) || currentlyAffected.Contains(currentBuilding)) continue;

                    float distance = (new Vector2(i - cell.Position.x, j - cell.Position.y)).magnitude;
                    print(distance);
                    if (distance < radius)
                    {
                        currentBuilding.YieldMultipliers.money -= cutBy;
                        currentBuilding.YieldMultipliers.happiness -= cutBy;
                        if (!currentBuilding.statusAlerts.Contains(alert)) currentBuilding.statusAlerts.Add(alert);
                        currentlyAffected.Add(currentBuilding);
                    }
                    
                    cellsChecked.Add(currentCell);
                }
           }
        }

        foreach (BuildingYield a in affected) {
            if (currentlyAffected.Contains(a)) continue;

            a.YieldMultipliers.money -= cutBy;
            a.YieldMultipliers.happiness -= cutBy;
            a.statusAlerts.Remove(alert);
        }

        affected = currentlyAffected;
    }
}
