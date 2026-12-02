using UnityEngine;

// Fit the saved tier's model into its authored site, keeping the island anchors in place.
internal sealed class BuildingAppearance
{
    private readonly Transform root;
    private readonly MeshFilter filter;
    private readonly MeshRenderer renderer;
    private readonly Mesh originalMesh;
    private readonly Material[] originalMaterials;
    private readonly Vector3 originalPosition;
    private readonly Vector3 originalScale;
    private readonly Quaternion originalRotation;
    private readonly Quaternion islandHeading;
    private readonly Bounds siteBounds;
    private readonly MeshCollider originalCollider;
    private BoxCollider tierCollider;

    public BuildingAppearance(Transform visualRoot)
    {
        root = visualRoot;
        filter = root.GetComponentInChildren<MeshFilter>();
        renderer = filter.GetComponent<MeshRenderer>();
        originalMesh = filter.sharedMesh;
        originalMaterials = renderer.sharedMaterials;
        originalPosition = filter.transform.localPosition;
        originalScale = filter.transform.localScale;
        originalRotation = filter.transform.localRotation;
        // These Z-up meshes have a horizontal local X axis. It preserves the
        // island heading even where the scene overrides the imported pitch.
        Vector3 right = Vector3.ProjectOnPlane(filter.transform.right, Vector3.up).normalized;
        islandHeading = Quaternion.LookRotation(Vector3.Cross(right, Vector3.up), Vector3.up);
        siteBounds = renderer.bounds;
        originalCollider = filter.GetComponent<MeshCollider>();
    }

    public void Show(string buildingKey, bool owned, int level)
    {
        Mesh mesh = originalMesh;
        Material[] materials = originalMaterials;
        Quaternion rotation = originalRotation;
        bool expansion = buildingKey == "POOL" || buildingKey == "BUNGALOWS";
        if (owned && (expansion || level > 1))
        {
            var art = Resources.Load<BuildingTierArt>($"BuildingTiers/{buildingKey}_{level}");
            MeshFilter source = art != null ? art.ModelMesh : null;
            if (source == null)
            {
                Debug.LogError($"Missing island model for {buildingKey} level {level}.", root);
                return;
            }
            mesh = source.sharedMesh;
            materials = source.GetComponent<MeshRenderer>().sharedMaterials;
            Quaternion heading = islandHeading;
            if (buildingKey == "RECEPTION") heading *= Quaternion.Euler(0f, 180f, 0f);
            // Orient the bungalow decks along the outward diagonal of the southeast shore.
            if (buildingKey == "BUNGALOWS") heading = Quaternion.Euler(0f, 135f, 0f);
            rotation = Quaternion.Inverse(filter.transform.parent.rotation) * heading * source.transform.rotation;
        }

        filter.transform.localRotation = rotation;
        filter.transform.localScale = originalScale;
        filter.transform.localPosition = originalPosition;
        filter.sharedMesh = mesh;
        renderer.sharedMaterials = materials;
        bool replaced = mesh != originalMesh;
        if (owned)
        {
            Bounds bounds = renderer.bounds;
            float span = LevelOneSpan(buildingKey) * (1f + 0.15f * (level - 1));
            float scale = span / Mathf.Max(bounds.size.x, bounds.size.z);
            filter.transform.localScale = originalScale * scale;
            bounds = renderer.bounds;
            filter.transform.position += new Vector3(siteBounds.center.x - bounds.center.x,
                siteBounds.min.y - bounds.min.y, siteBounds.center.z - bounds.center.z);
        }
        if (replaced)
        {
            if (tierCollider == null) tierCollider = filter.gameObject.AddComponent<BoxCollider>();
            tierCollider.center = mesh.bounds.center;
            tierCollider.size = mesh.bounds.size;
        }
        if (originalCollider != null) originalCollider.enabled = !replaced;
        if (tierCollider != null) tierCollider.enabled = replaced;
    }

    // Horizontal island units include the model's deck and landscaping.
    private static float LevelOneSpan(string key) => key switch
    {
        "RECEPTION" => 6f,
        "RESTAURANT" => 5.3f,
        "BEACH_BAR" => 4.8f,
        "POOL" => 5.6f,
        "BUNGALOWS" => 5.3f,
        _ => 5f
    };
}
