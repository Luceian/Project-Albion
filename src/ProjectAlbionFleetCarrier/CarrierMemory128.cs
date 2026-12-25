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
            long released = 0;
            int count = 0;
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
                    long bytes = StorageBytes(texture);
                    // Preserve existing pixels, compression and mipmaps on the GPU.
                    texture.Apply(false, true);
                    if (!texture.isReadable) { released += bytes; count++; }
                }
            }
            Runtime.Log.LogInfo("Carrier optimization: released CPU copies of " + count
                + " static textures (estimated " + (released / 1048576.0).ToString("F1")
                + " MiB); texture resolution and GPU data retained.");
        }

        static long StorageBytes(Texture2D texture)
        {
            long bytes = 0;
            int width = texture.width, height = texture.height;
            for (int level = 0; level < texture.mipmapCount; level++)
            {
                if (texture.format == TextureFormat.DXT1) bytes += (long)((width + 3) / 4) * ((height + 3) / 4) * 8;
                else if (texture.format == TextureFormat.DXT5) bytes += (long)((width + 3) / 4) * ((height + 3) / 4) * 16;
                else if (texture.format == TextureFormat.RGB24) bytes += (long)width * height * 3;
                else bytes += (long)width * height * 4;
                width = Math.Max(1, width / 2); height = Math.Max(1, height / 2);
            }
            return bytes;
        }
    }
}
