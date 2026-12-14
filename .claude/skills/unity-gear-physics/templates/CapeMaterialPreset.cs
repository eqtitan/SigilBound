// REFERENCE ONLY (Sigilbound): the owner's template, not compiled and never copied into unity/Assets. Ours: Core/Rig/GearMounts.cs,
// Client/SpringBones.MakeMounts, SpringRigs (CAPE_STANDARD 4b, 9); Unity Cloth only on the claude/cape-cloth-test experiment.
using UnityEngine;

/// <summary>
/// Reusable ScriptableObject defining Unity Cloth solver properties
/// and CapePhysicsController wind/sprint response for a cape material.
/// </summary>
[CreateAssetMenu(fileName = "CapePreset_New", menuName = "Gear Physics/Cape Material Preset")]
public class CapeMaterialPreset : ScriptableObject
{
    [Header("Unity Cloth Solver")]
    [Range(0f, 1f)] public float stretchingStiffness = 0.8f;
    [Range(0f, 1f)] public float bendingStiffness = 0.35f;
    [Range(0f, 1f)] public float damping = 0.2f;
    [Range(0f, 1f)] public float friction = 0.5f;
    [Range(0f, 1f)] public float worldVelocityScale = 0.3f;
    [Range(0f, 1f)] public float worldAccelerationScale = 0.3f;
    public bool useGravity = true;

    [Header("Sprint & Wind Response")]
    [Range(0f, 3f)] public float sprintDragScale = 0.85f;
    public float maxHorizontalPull = 8.0f;
    [Range(0f, 3f)] public float gustStrength = 0.65f;
    public Vector3 baseFlutter = new Vector3(1.2f, 0.6f, 1.2f);
    public float sprintFlutterMultiplier = 0.35f;
    [Range(0f, 0.5f)] public float sprintLiftScale = 0.12f;

    public void ApplyToCloth(Cloth cloth)
    {
        if (cloth == null) return;

        cloth.stretchingStiffness = stretchingStiffness;
        cloth.bendingStiffness = bendingStiffness;
        cloth.damping = damping;
        cloth.friction = friction;
        cloth.worldVelocityScale = worldVelocityScale;
        cloth.worldAccelerationScale = worldAccelerationScale;
        cloth.useGravity = useGravity;
    }
}
