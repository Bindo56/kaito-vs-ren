using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor.Vfx
{
    /// <summary>The painted textures of the effects. The Blender scripts in ArtSource/Blender/vfx make them.</summary>
    public static class VfxTextures
    {
        public const string Folder = "Assets/_Project/Art/VFX/Textures";

        public static Texture2D Load(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Folder}/{name}.png");
    }
}
