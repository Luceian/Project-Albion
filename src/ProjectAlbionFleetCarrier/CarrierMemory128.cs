using System;
using System.Collections.Generic;
using UnityEngine;

namespace AlbionFleetCarrier
{
    internal static class CarrierMemory
    {
        static readonly string[] Slots = { "_MainTex", "_SpecTex" };
        // These are the exported, static paint/specular maps only. Keep native
        // flags, wake textures and the procedural exhaust texture untouched.
        internal static void ReleaseTextureCopies(GameObject root)
        {
            var seen = new HashSet<Texture2D>();
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            foreach (var material in renderer.sharedMaterials)
            {
                if (material == null) continue;
                foreach (string slot in Slots)
                {
                    if (!material.HasProperty(slot)) continue;
                    var texture = material.GetTexture(slot) as Texture2D;
                    if (texture == null || !seen.Add(texture) || !texture.isReadable) continue;
                    string path = texture.name.Replace('\\', '/');
                    if (!path.StartsWith("ships/afc_fleet_carrier/materials/textures/", StringComparison.OrdinalIgnoreCase)
                        && path.IndexOf("/ships/afc_fleet_carrier/materials/textures/", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    // Preserve existing pixels, compression and mipmaps on the GPU.
                    texture.Apply(false, true);
                }
            }
        }
    }
}
