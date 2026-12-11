// The few client classes HumanoidRig, BodyPhysics and LegFloorRig lean on, so the game's own files compile here without the rest of the client.
using UnityEngine;
namespace Sigilbound.Client {
  public static class HeroModels { public static void ClearClips(Animation a) { } }
  public sealed class HeroModel { public string Current; public Sigilbound.Core.AnimStyle Style; public bool Posed = true; }
  public static class SpringBones { public static System.Func<bool> LowQuality = () => false; }
  public static class BodyShaper { public static Transform Find(Transform r, string n) { foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t; return null; } }
}
