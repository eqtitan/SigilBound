// REFERENCE ONLY (Sigilbound): the owner's template, not compiled and never copied into unity/Assets. Ours: Core/Rig/GearMounts.cs,
// Client/SpringBones.MakeMounts, SpringRigs (CAPE_STANDARD 4b, 9); Unity Cloth only on the claude/cape-cloth-test experiment.
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Auto-generates armor, collar, and cape socket Transforms on a Unity Humanoid rig.
/// Attach to the character root with a Humanoid Animator and run via the Inspector context menu.
/// </summary>
public class ArmorMountGenerator : MonoBehaviour
{
    public enum BodyArchetype
    {
        StandardHumanoid,
        StoutDwarf,
        HeavyBruteOrc,
        TailedBeastfolk
    }

    [SerializeField] private Animator targetAnimator;
    [SerializeField] private BodyArchetype archetype = BodyArchetype.StandardHumanoid;
    [SerializeField] private bool includeSpecializedCapeSockets = true;
    [SerializeField] private bool overwriteExisting = false;
    [SerializeField] private float gizmoSize = 0.045f;

    private struct MountSpec
    {
        public string SocketName;
        public HumanBodyBones PrimaryBone;
        public HumanBodyBones FallbackBone;
        public Vector3 LocalPosition;
        public Vector3 LocalEulerAngles;
        public bool IsSpecializedCapeSocket;
    }

    private MountSpec[] GetSpecsForArchetype()
    {
        Vector3 claspPos = new Vector3(0f, 0.08f, -0.09f);
        Vector3 claspRot = Vector3.zero;
        Vector3 backGearPos = new Vector3(0f, 0.02f, -0.14f);
        float shoulderX = 0.06f;

        switch (archetype)
        {
            case BodyArchetype.StoutDwarf:
                claspPos = new Vector3(0f, 0.06f, -0.07f);
                backGearPos = new Vector3(0f, 0.02f, -0.16f);
                shoulderX = 0.085f;
                break;
            case BodyArchetype.HeavyBruteOrc:
                claspPos = new Vector3(0f, 0.10f, -0.12f);
                claspRot = new Vector3(-15f, 0f, 0f);
                backGearPos = new Vector3(0f, 0.03f, -0.18f);
                shoulderX = 0.095f;
                break;
            case BodyArchetype.TailedBeastfolk:
                claspPos = new Vector3(0f, 0.07f, -0.09f);
                backGearPos = new Vector3(0f, 0.02f, -0.14f);
                break;
        }

        return new[]
        {
            // Core Collar & Armor Mounts
            new MountSpec { SocketName = "Mount_Cape_Clasp_Center", PrimaryBone = HumanBodyBones.UpperChest, FallbackBone = HumanBodyBones.Chest, LocalPosition = claspPos, LocalEulerAngles = claspRot },
            new MountSpec { SocketName = "Mount_Back_Gear",         PrimaryBone = HumanBodyBones.UpperChest, FallbackBone = HumanBodyBones.Chest, LocalPosition = backGearPos, LocalEulerAngles = Vector3.zero },
            new MountSpec { SocketName = "Mount_Pauldron_L",        PrimaryBone = HumanBodyBones.LeftShoulder, FallbackBone = HumanBodyBones.LeftUpperArm, LocalPosition = new Vector3(-shoulderX, 0.04f, 0f), LocalEulerAngles = Vector3.zero },
            new MountSpec { SocketName = "Mount_Pauldron_R",        PrimaryBone = HumanBodyBones.RightShoulder, FallbackBone = HumanBodyBones.RightUpperArm, LocalPosition = new Vector3(shoulderX, 0.04f, 0f), LocalEulerAngles = Vector3.zero },
            new MountSpec { SocketName = "Mount_Belt",              PrimaryBone = HumanBodyBones.Hips, FallbackBone = HumanBodyBones.LastBone, LocalPosition = Vector3.zero, LocalEulerAngles = Vector3.zero },
            new MountSpec { SocketName = "Mount_Tasset_L",          PrimaryBone = HumanBodyBones.LeftUpperLeg, FallbackBone = HumanBodyBones.LastBone, LocalPosition = new Vector3(-0.05f, 0f, 0f), LocalEulerAngles = new Vector3(0f, 0f, 10f) },
            new MountSpec { SocketName = "Mount_Tasset_R",          PrimaryBone = HumanBodyBones.RightUpperLeg, FallbackBone = HumanBodyBones.LastBone, LocalPosition = new Vector3(0.05f, 0f, 0f), LocalEulerAngles = new Vector3(0f, 0f, -10f) },
            new MountSpec { SocketName = "Mount_Forearm_L",         PrimaryBone = HumanBodyBones.LeftLowerArm, FallbackBone = HumanBodyBones.LastBone, LocalPosition = new Vector3(0f, 0.12f, -0.04f), LocalEulerAngles = Vector3.zero },
            new MountSpec { SocketName = "Mount_Forearm_R",         PrimaryBone = HumanBodyBones.RightLowerArm, FallbackBone = HumanBodyBones.LastBone, LocalPosition = new Vector3(0f, 0.12f, -0.04f), LocalEulerAngles = Vector3.zero },

            // Specialized Cape & Hood Sockets
            new MountSpec { SocketName = "Mount_Cape_Clasp_L",      PrimaryBone = HumanBodyBones.LeftShoulder, FallbackBone = HumanBodyBones.UpperChest, LocalPosition = new Vector3(-0.03f, 0.05f, -0.04f), LocalEulerAngles = Vector3.zero, IsSpecializedCapeSocket = true },
            new MountSpec { SocketName = "Mount_Cape_Clasp_R",      PrimaryBone = HumanBodyBones.RightShoulder, FallbackBone = HumanBodyBones.UpperChest, LocalPosition = new Vector3(0.03f, 0.05f, -0.04f), LocalEulerAngles = Vector3.zero, IsSpecializedCapeSocket = true },
            new MountSpec { SocketName = "Mount_Cape_Gorget_Front", PrimaryBone = HumanBodyBones.UpperChest, FallbackBone = HumanBodyBones.Chest, LocalPosition = new Vector3(0f, 0.07f, 0.09f), LocalEulerAngles = Vector3.zero, IsSpecializedCapeSocket = true },
            new MountSpec { SocketName = "Mount_Cape_Spine_Tether", PrimaryBone = HumanBodyBones.Chest, FallbackBone = HumanBodyBones.UpperChest, LocalPosition = new Vector3(0f, 0.02f, -0.11f), LocalEulerAngles = Vector3.zero, IsSpecializedCapeSocket = true },
            new MountSpec { SocketName = "Mount_Cape_Belt_Loop",    PrimaryBone = HumanBodyBones.Hips, FallbackBone = HumanBodyBones.LastBone, LocalPosition = new Vector3(0f, 0.02f, -0.11f), LocalEulerAngles = Vector3.zero, IsSpecializedCapeSocket = true },
            new MountSpec { SocketName = "Mount_Hood_Base",         PrimaryBone = HumanBodyBones.UpperChest, FallbackBone = HumanBodyBones.Chest, LocalPosition = new Vector3(0f, 0.09f, -0.08f), LocalEulerAngles = Vector3.zero, IsSpecializedCapeSocket = true },
            new MountSpec { SocketName = "Mount_Hood_Head",         PrimaryBone = HumanBodyBones.Head, FallbackBone = HumanBodyBones.Neck, LocalPosition = new Vector3(0f, 0.08f, 0f), LocalEulerAngles = Vector3.zero, IsSpecializedCapeSocket = true },
        };
    }

    private Animator ResolveAnimator()
    {
        if (targetAnimator != null) return targetAnimator;
        targetAnimator = GetComponentInChildren<Animator>();
        return targetAnimator;
    }

    private static Transform ResolveBone(Animator anim, HumanBodyBones primary, HumanBodyBones fallback)
    {
        Transform bone = anim.GetBoneTransform(primary);
        if (bone != null) return bone;
        if (fallback != HumanBodyBones.LastBone) return anim.GetBoneTransform(fallback);
        return null;
    }

    [ContextMenu("Generate Armor Mounts")]
    public void GenerateMounts()
    {
        Animator anim = ResolveAnimator();
        if (anim == null || !anim.isHuman)
        {
            Debug.LogError("ArmorMountGenerator: Assign a valid Humanoid Animator.");
            return;
        }

        int created = 0;
        foreach (var spec in GetSpecsForArchetype())
        {
            if (spec.IsSpecializedCapeSocket && !includeSpecializedCapeSockets)
                continue;

            Transform bone = ResolveBone(anim, spec.PrimaryBone, spec.FallbackBone);
            if (bone == null)
            {
                Debug.LogWarning($"ArmorMountGenerator: Skipped {spec.SocketName} (missing {spec.PrimaryBone}).");
                continue;
            }

            Transform existing = bone.Find(spec.SocketName);
            if (existing != null)
            {
                if (!overwriteExisting) continue;
#if UNITY_EDITOR
                Undo.DestroyObjectImmediate(existing.gameObject);
#else
                DestroyImmediate(existing.gameObject);
#endif
            }

            GameObject socket = new GameObject(spec.SocketName);
#if UNITY_EDITOR
            Undo.RegisterCreatedObjectUndo(socket, $"Create {spec.SocketName}");
#endif
            socket.transform.SetParent(bone, false);
            socket.transform.localPosition = spec.LocalPosition;
            socket.transform.localEulerAngles = spec.LocalEulerAngles;
            socket.transform.localScale = Vector3.one;
            created++;
        }

        Debug.Log($"ArmorMountGenerator ({archetype}): Created {created} sockets on '{anim.name}'.");
    }

    [ContextMenu("Clear Generated Mounts")]
    public void ClearMounts()
    {
        Animator anim = ResolveAnimator();
        if (anim == null || !anim.isHuman) return;

        int removed = 0;
        foreach (var spec in GetSpecsForArchetype())
        {
            Transform bone = ResolveBone(anim, spec.PrimaryBone, spec.FallbackBone);
            if (bone == null) continue;

            Transform existing = bone.Find(spec.SocketName);
            if (existing == null) continue;

#if UNITY_EDITOR
            Undo.DestroyObjectImmediate(existing.gameObject);
#else
            DestroyImmediate(existing.gameObject);
#endif
            removed++;
        }

        Debug.Log($"ArmorMountGenerator: Removed {removed} sockets.");
    }

    private void OnDrawGizmosSelected()
    {
        Animator anim = ResolveAnimator();
        if (anim == null || !anim.isHuman) return;

        foreach (var spec in GetSpecsForArchetype())
        {
            Transform bone = ResolveBone(anim, spec.PrimaryBone, spec.FallbackBone);
            if (bone == null) continue;

            Transform socket = bone.Find(spec.SocketName);
            if (socket != null)
            {
                Gizmos.color = spec.IsSpecializedCapeSocket
                    ? new Color(0.2f, 0.85f, 1f, 0.9f)
                    : new Color(1f, 0.75f, 0.1f, 0.9f);
                Gizmos.DrawWireSphere(socket.position, gizmoSize);
                Gizmos.DrawRay(socket.position, socket.forward * (gizmoSize * 2f));
            }
        }
    }
}
