using System.Collections.Generic;
using Evergreen.Systems;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Draws the placement grid as flat lines on the ground. Press G (configurable) to show/hide.
/// Lines are only drawn on cells that have ground under them, so they stop at the map edge.
/// Added automatically to every GridPlacement at runtime; you can also add it by hand to tweak settings.
/// </summary>
public class GridOverlay : MonoBehaviour
{
    [Header("References (found automatically if left empty)")]
    [SerializeField] Grid grid;

    [Header("Toggle")]
    [SerializeField] Key toggleKey = Key.G;
    [SerializeField] bool visibleOnStart = false;
    [Tooltip("Also show the lines while a building ghost is being placed, even if toggled off.")]
    [SerializeField] bool showWhilePlacing = false;

    [Header("Area")]
    [Tooltip("How many cells out from the grid origin (in each direction) to check for ground.")]
    [SerializeField] int radiusInCells = 40;
    [Tooltip("Colliders on these layers count as ground. Buildings are always ignored.")]
    [SerializeField] LayerMask groundLayers = ~0;

    [Header("Look")]
    [SerializeField] Color lineColor = new Color(1f, 1f, 1f, 0.35f);
    [Tooltip("Line thickness in screen pixels. Kept constant as the camera zooms so lines never get too thin to see.")]
    [SerializeField] float lineWidthPixels = 2f;
    [Tooltip("Never thinner than this in world units.")]
    [SerializeField] float minWorldWidth = 0.2f;
    [Tooltip("Minimum lift above the ground (world units) to avoid z-fighting.")]
    [SerializeField] float heightOffset = 0.3f;
    [Tooltip("Extra lift per unit of camera distance. Depth precision drops with distance, so far-out zooms need more lift.")]
    [SerializeField] float heightOffsetPerDistance = 0.003f;
    [Tooltip("Optional. If empty, a transparent unlit material is made at runtime.")]
    [SerializeField] Material lineMaterial;

    bool toggledOn;
    GameObject lineObject;
    MeshRenderer lineRenderer;
    Material runtimeMaterial;
    bool built;
    Camera cam;
    float currentWidth = -1f;
    float groundHeight;
    readonly List<(Vector3 a, Vector3 b)> edges = new List<(Vector3, Vector3)>();

    public bool IsVisible => lineRenderer != null && lineRenderer.enabled;

    public void SetVisible(bool on) => toggledOn = on;
    public void Toggle() => toggledOn = !toggledOn;

    /// <summary>Re-scan the ground and rebuild the lines (call if the map changes).</summary>
    public void Rebuild()
    {
        built = false;
        if (toggledOn || (showWhilePlacing && GridPlacement.IsPlacing)) Build();
    }

    // ---------- Auto-attach ----------

    static bool bootstrapped;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        AttachToPlacers();
        if (bootstrapped) return;
        bootstrapped = true;
        SceneManager.sceneLoaded += (_, _) => AttachToPlacers();
    }

    static void AttachToPlacers()
    {
        foreach (GridPlacement placer in FindObjectsByType<GridPlacement>(FindObjectsSortMode.None))
            if (placer.GetComponent<GridOverlay>() == null)
                placer.gameObject.AddComponent<GridOverlay>();
    }

    // ---------- Unity lifecycle ----------

    void Awake()
    {
        if (grid == null)
        {
            GridPlacement placer = GetComponent<GridPlacement>();
            if (placer != null) grid = placer.grid;
        }
        if (grid == null) grid = GetComponent<Grid>();
        if (grid == null) grid = FindFirstObjectByType<Grid>();
        toggledOn = visibleOnStart;
        cam = Camera.main;
    }

    void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard[toggleKey].wasPressedThisFrame)
            toggledOn = !toggledOn;

        bool want = toggledOn || (showWhilePlacing && GridPlacement.IsPlacing);
        if (want && !built) Build();
        if (lineRenderer != null) lineRenderer.enabled = want;
    }

    void LateUpdate()
    {
        if (!IsVisible || edges.Count == 0) return;
        lineObject.transform.position = Vector3.up * Mathf.Max(heightOffset, CameraDistance() * heightOffsetPerDistance);
        // Re-thicken when zoom changes by more than ~5%, so lines stay the same size on screen.
        float w = DesiredWorldWidth();
        if (currentWidth < 0f || Mathf.Abs(w - currentWidth) > currentWidth * 0.05f)
            RebuildMesh(w);
    }

    float CameraDistance()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return 0f;
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        var plane = new Plane(Vector3.up, new Vector3(0f, groundHeight, 0f));
        return plane.Raycast(ray, out float d) ? d : Mathf.Abs(cam.transform.position.y - groundHeight);
    }

    float DesiredWorldWidth()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return Mathf.Max(minWorldWidth, 0.5f);

        float worldPerPixel;
        if (cam.orthographic)
        {
            worldPerPixel = cam.orthographicSize * 2f / Screen.height;
        }
        else
        {
            float dist = CameraDistance();
            worldPerPixel = 2f * dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Screen.height;
        }
        return Mathf.Max(minWorldWidth, lineWidthPixels * worldPerPixel);
    }

    void OnDisable()
    {
        if (lineRenderer != null) lineRenderer.enabled = false;
    }

    void OnDestroy()
    {
        if (lineObject != null) Destroy(lineObject);
        if (runtimeMaterial != null) Destroy(runtimeMaterial);
    }

    // ---------- Mesh building ----------

    void Build()
    {
        built = true;
        if (grid == null)
        {
            Debug.LogWarning("GridOverlay: no Grid found, can't draw gridlines.", this);
            return;
        }

        int size = radiusInCells * 2 + 1;
        var hasGround = new bool[size, size];
        var heights = new float[size, size];

        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            Vector3 center = grid.GetCellCenterWorld(new Vector3Int(x - radiusInCells, y - radiusInCells, 0));
            if (TryGroundHeight(center, out float h))
            {
                hasGround[x, y] = true;
                heights[x, y] = h;
            }
        }

        // Half the distance from one cell centre to the next, so neighbouring edges line up (includes the cell gap).
        float halfX = (grid.cellSize.x + grid.cellGap.x) * 0.5f * grid.transform.lossyScale.x;
        float halfZ = (grid.cellSize.y + grid.cellGap.y) * 0.5f * grid.transform.lossyScale.z;

        edges.Clear();
        float sum = 0f; int count = 0;

        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            if (!hasGround[x, y]) continue;

            Vector3 c = grid.GetCellCenterWorld(new Vector3Int(x - radiusInCells, y - radiusInCells, 0));
            float h = heights[x, y];
            Vector3 bl = new Vector3(c.x - halfX, h, c.z - halfZ);
            Vector3 br = new Vector3(c.x + halfX, h, c.z - halfZ);
            Vector3 tl = new Vector3(c.x - halfX, h, c.z + halfZ);
            Vector3 tr = new Vector3(c.x + halfX, h, c.z + halfZ);

            // Each cell owns its left and bottom edge; right/top only on the outer border.
            // Keeps edges from being drawn twice (which would double up the transparency).
            edges.Add((bl, tl));
            edges.Add((bl, br));
            if (x + 1 >= size || !hasGround[x + 1, y]) edges.Add((br, tr));
            if (y + 1 >= size || !hasGround[x, y + 1]) edges.Add((tl, tr));
            sum += h; count++;
        }
        groundHeight = count > 0 ? sum / count : grid.transform.position.y;

        EnsureRenderer();
        RebuildMesh(DesiredWorldWidth());
    }

    void RebuildMesh(float width)
    {
        currentWidth = width;
        var verts = new List<Vector3>(edges.Count * 4);
        var tris = new List<int>(edges.Count * 6);
        foreach (var (a, b) in edges) AddLine(verts, tris, a, b, width);

        Mesh mesh = lineObject.GetComponent<MeshFilter>().sharedMesh;
        mesh.Clear();
        mesh.indexFormat = verts.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
    }

    static void AddLine(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, float width)
    {
        Vector3 dir = (b - a).normalized;
        Vector3 side = Vector3.Cross(Vector3.up, dir) * (width * 0.5f);
        // Extend past the ends so corners close up.
        Vector3 ext = dir * (width * 0.5f);

        int i = verts.Count;
        verts.Add(a - ext - side);
        verts.Add(a - ext + side);
        verts.Add(b + ext + side);
        verts.Add(b + ext - side);
        tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
        tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
    }

    /// <summary>Lowest hit straight below the point (the ground itself, not props on it), ignoring buildings.</summary>
    bool TryGroundHeight(Vector3 point, out float height)
    {
        height = 0f;
        bool found = false;
        var ray = new Ray(new Vector3(point.x, point.y + 500f, point.z), Vector3.down);
        foreach (RaycastHit hit in Physics.RaycastAll(ray, 1000f, groundLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.GetComponentInParent<BuildingYield>() != null) continue;
            if (!found || hit.point.y < height) height = hit.point.y;
            found = true;
        }
        return found;
    }

    void EnsureRenderer()
    {
        if (lineObject != null) return;

        lineObject = new GameObject("GridLines");
        var filter = lineObject.AddComponent<MeshFilter>();
        filter.sharedMesh = new Mesh { name = "GridLinesMesh" };

        lineRenderer = lineObject.AddComponent<MeshRenderer>();
        lineRenderer.shadowCastingMode = ShadowCastingMode.Off;
        lineRenderer.receiveShadows = false;

        if (lineMaterial != null)
        {
            lineRenderer.sharedMaterial = lineMaterial;
        }
        else
        {
            // Sprites/Default: unlit, alpha-blended, no culling, works in URP.
            Shader shader = Shader.Find("Sprites/Default");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            runtimeMaterial = new Material(shader) { name = "GridLines (runtime)", color = lineColor };
            lineRenderer.sharedMaterial = runtimeMaterial;
        }
    }
}
