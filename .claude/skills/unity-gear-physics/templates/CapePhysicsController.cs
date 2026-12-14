// REFERENCE ONLY (Sigilbound): the owner's template, not compiled and never copied into unity/Assets. Ours: Core/Rig/GearMounts.cs,
// Client/SpringBones.MakeMounts, SpringRigs (CAPE_STANDARD 4b, 9); Unity Cloth only on the claude/cape-cloth-test experiment.
using UnityEngine;

/// <summary>
/// Drives Unity's built-in Cloth component with optional CapeMaterialPreset
/// ScriptableObjects, capped sprint drag, layered wind gusts, and teleport protection.
/// </summary>
public class CapePhysicsController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Cloth targetCloth;
    [SerializeField] private Transform characterRoot;
    [SerializeField] private CharacterController characterController;
    [SerializeField] private Rigidbody characterRigidbody;

    [Header("Material Preset")]
    [Tooltip("Assign a Silk, Heavy Wool, or Heavy Leather preset. Overrides fallback values below.")]
    [SerializeField] private CapeMaterialPreset materialPreset;

    [Header("Fallback Motion Settings (Used if Preset is None)")]
    [Range(0f, 3f)] [SerializeField] private float sprintDragScale = 0.85f;
    [SerializeField] private float maxHorizontalPull = 8.0f;
    [SerializeField] private float velocitySmoothing = 8.0f;
    [SerializeField] private Vector3 baseWind = new Vector3(1.5f, 0f, 0.8f);
    [Range(0f, 3f)] [SerializeField] private float gustStrength = 0.65f;
    [SerializeField] private float gustFrequency = 1.8f;
    [SerializeField] private Vector3 baseFlutter = new Vector3(1.2f, 0.6f, 1.2f);
    [SerializeField] private float sprintFlutterMultiplier = 0.35f;
    [Range(0f, 0.5f)] [SerializeField] private float sprintLiftScale = 0.12f;

    [Header("Teleport Protection")]
    [SerializeField] private float teleportResetDistance = 4.0f;

    private Vector3 _lastPosition;
    private Vector3 _smoothedHorizontalVelocity;
    private float _time;

    private void Awake()
    {
        if (targetCloth == null)
            targetCloth = GetComponent<Cloth>();

        if (characterRoot == null)
            characterRoot = transform.root;

        if (characterRoot != null)
        {
            if (characterController == null)
                characterController = characterRoot.GetComponent<CharacterController>();
            if (characterRigidbody == null)
                characterRigidbody = characterRoot.GetComponent<Rigidbody>();

            _lastPosition = characterRoot.position;
        }

        ApplyMaterialPreset();
    }

    private void OnValidate()
    {
        if (targetCloth != null && materialPreset != null)
            ApplyMaterialPreset();
    }

    public void SetMaterialPreset(CapeMaterialPreset newPreset, bool resetMotion = false)
    {
        materialPreset = newPreset;
        ApplyMaterialPreset();

        if (resetMotion)
            ResetClothMotion();
    }

    public void ApplyMaterialPreset()
    {
        if (materialPreset == null) return;

        materialPreset.ApplyToCloth(targetCloth);

        sprintDragScale = materialPreset.sprintDragScale;
        maxHorizontalPull = materialPreset.maxHorizontalPull;
        gustStrength = materialPreset.gustStrength;
        baseFlutter = materialPreset.baseFlutter;
        sprintFlutterMultiplier = materialPreset.sprintFlutterMultiplier;
        sprintLiftScale = materialPreset.sprintLiftScale;
    }

    private void LateUpdate()
    {
        if (targetCloth == null || characterRoot == null)
            return;

        float dt = Time.deltaTime;
        if (dt <= Mathf.Epsilon)
            return;

        // 1. Teleport guard
        Vector3 currentPos = characterRoot.position;
        if (Vector3.Distance(currentPos, _lastPosition) > teleportResetDistance)
        {
            ResetClothMotion();
            _lastPosition = currentPos;
            return;
        }

        // 2. Smooth horizontal velocity
        Vector3 rawVelocity = GetCharacterVelocity(currentPos, dt);
        Vector3 horizontalVelocity = new Vector3(rawVelocity.x, 0f, rawVelocity.z);
        _smoothedHorizontalVelocity = Vector3.Lerp(
            _smoothedHorizontalVelocity,
            horizontalVelocity,
            Mathf.Clamp01(dt * velocitySmoothing)
        );
        _lastPosition = currentPos;

        // 3. Layered wind gusts
        _time += dt;
        float gustWave = Mathf.Sin(_time * gustFrequency) * 0.6f
                       + Mathf.Sin(_time * gustFrequency * 0.43f) * 0.4f;
        Vector3 windForce = baseWind * (1f + gustWave * gustStrength);

        // 4. Capped inverse sprint drag + billow lift
        Vector3 dragForce = -_smoothedHorizontalVelocity * sprintDragScale;
        if (dragForce.magnitude > maxHorizontalPull)
            dragForce = dragForce.normalized * maxHorizontalPull;

        float speed = _smoothedHorizontalVelocity.magnitude;
        Vector3 liftForce = Vector3.up * Mathf.Min(speed * sprintLiftScale, 1.5f);

        // 5. Apply to Unity Cloth
        targetCloth.externalAcceleration = windForce + dragForce + liftForce;
        targetCloth.randomAcceleration = baseFlutter * (1f + speed * sprintFlutterMultiplier);
    }

    public void ResetClothMotion()
    {
        if (targetCloth == null) return;
        targetCloth.ClearTransformMotion();
        _smoothedHorizontalVelocity = Vector3.zero;
        targetCloth.externalAcceleration = baseWind;
    }

    private Vector3 GetCharacterVelocity(Vector3 currentPos, float dt)
    {
        if (characterController != null)
            return characterController.velocity;

        if (characterRigidbody != null)
            return characterRigidbody.linearVelocity;

        return (currentPos - _lastPosition) / dt;
    }
}
