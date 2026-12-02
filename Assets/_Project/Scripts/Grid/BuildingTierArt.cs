using UnityEngine;

// Each Resources entry references a single tier so opening the island does not
// load the meshes and textures for every future upgrade.
public sealed class BuildingTierArt : ScriptableObject
{
    [SerializeField] private GameObject model;
    public MeshFilter ModelMesh => model != null ? model.GetComponentInChildren<MeshFilter>(true) : null;
}
