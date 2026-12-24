using System.Linq;
using ConceptHaus.Fighting.View.Vfx;
using UnityEditor;
using UnityEngine;
using static ConceptHaus.Fighting.Editor.Vfx.DriveImpactEffects;
using static ConceptHaus.Fighting.Editor.Vfx.VfxKit;

namespace ConceptHaus.Fighting.Editor.Vfx
{
    /// <summary>
    /// Puts the letters and brush marks (ArtSource/Blender/vfx/lettering.py) and their materials into the style asset of
    /// the on-screen text, and the asset into the effect library. Colours and settings already in the asset are kept.
    /// </summary>
    static class FightTextBuilder
    {
        public const string StylePath = Root + "/FightTextStyle.asset";
        const float KeptBright = 64f;

        static Material Letters => SaveMaterial("M_PaintLetters", Shader.Find("ConceptHaus/VFX/PaintLetters"), m =>
        {
            m.SetTexture("_MaskTex", VfxTextureGen.Load(Mask));
            m.renderQueue = -1;
        });

        static Material Plate
        {
            get
            {
                var m = Paint("M_PaintPlate", 0.55f, 0.3f, 0f, 0.1f, 0.04f, 0.01f);
                m.SetFloat("_Unlit", KeptBright);
                return m;
            }
        }

        public static FightTextStyle Build()
        {
            var style = AssetDatabase.LoadAssetAtPath<FightTextStyle>(StylePath);
            if (style == null)
            {
                style = ScriptableObject.CreateInstance<FightTextStyle>();
                AssetDatabase.CreateAsset(style, StylePath);
            }
            style.letters = AssetDatabase.LoadAllAssetsAtPath($"{TextMeshFolder}/VFX_TX_Letters.fbx").OfType<Mesh>().OrderBy(m => int.Parse(m.name.Substring(2))).ToArray();
            style.plateLong = PlateMesh("Long");
            style.plateShort = PlateMesh("Short");
            style.letterMaterial = Letters;
            style.plateMaterial = Plate;
            EditorUtility.SetDirty(style);
            return style;
        }

        static Mesh PlateMesh(string name) => AssetDatabase.LoadAssetAtPath<Mesh>($"{TextMeshFolder}/VFX_TX_Plate{name}.fbx");
    }
}
