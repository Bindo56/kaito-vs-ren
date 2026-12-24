using System.Collections.Generic;
using System.IO;
using ConceptHaus.Fighting.View;
using ConceptHaus.Fighting.View.Outfit;
using UnityEditor;
using UnityEngine;

namespace ConceptHaus.Fighting.Editor
{
    /// <summary>
    /// Turns the modular fighter export (Art/Characters/Modular, written by ArtSource/Blender/modular/export_unity.py)
    /// into game assets: URP Lit materials from the manifest, remapped onto every FBX; one <see cref="OutfitPiece"/>
    /// per clothing file; and a fighter prefab per character, the bare body wearing that character's pieces.
    /// Menu: Concept Haus > Modular > Build Kaito / Build Ren / Build Both.
    /// </summary>
    public static class ModularCharacterBuilder
    {
        const string Root = FighterModelPostprocessor.ModularRoot;
        const string MaterialsDir = Root + "Materials";
        const string PiecesDir = Root + "Pieces";
        const string PrefabsDir = "Assets/_Project/Prefabs/Characters";

        public static readonly string[] KaitoPieces =
            { "Shorts", "Face_Kaito", "Hair_Kaito", "Trousers_Kaito", "Jacket_Kaito", "Belt_Kaito", "Gloves_Kaito", "Headband_Kaito", "Wraps_Kaito" };

        public static readonly string[] RenPieces =
            { "Shorts", "Face_Ren", "Hair_Ren", "Trousers_Ren", "Coat_Ren", "Sash_Ren", "Gauntlets_Ren", "Wraps_Ren", "ArmBand_Ren", "HairCord_Ren" };

        /// <summary>Skin tone per fighter, multiplied over the skin texture. Missing means the texture as painted.</summary>
        static readonly Dictionary<string, Color> SkinTones = new Dictionary<string, Color>
        {
            { "Ren", new Color(0.98f, 0.90f, 0.82f) }, // a little warmer and more tanned than Kaito
        };

        [System.Serializable] sealed class Manifest { public List<PieceInfo> pieces; public List<MaterialInfo> materials; }
        [System.Serializable] sealed class PieceInfo { public string name; public string slot; public int hideBits; public string[] hidesSlots; public string phys; public string[] materials; }
        [System.Serializable]
        sealed class MaterialInfo
        {
            public string name, color, normal, mask;
            public bool alphaClip, transparent;
            public float[] tint;
            public float smoothness, alpha;
        }

        [MenuItem("Concept Haus/Modular/Build Kaito")]
        public static void BuildKaitoMenu() => BuildKaito();

        public static GameObject BuildKaito() => Build("Kaito", KaitoPieces);

        [MenuItem("Concept Haus/Modular/Build Ren")]
        public static void BuildRenMenu() => BuildRen();

        public static GameObject BuildRen() => Build("Ren", RenPieces);

        [MenuItem("Concept Haus/Modular/Build Both")]
        public static void BuildBoth() { BuildKaito(); BuildRen(); }

        /// <summary>Sets up materials and pieces, then saves Prefabs/Characters/&lt;name&gt;_Modular.prefab.</summary>
        public static GameObject Build(string character, IEnumerable<string> pieceNames)
        {
            var manifest = LoadManifest();
            var materials = SetupMaterials(manifest);
            foreach (var p in manifest.pieces) RemapMaterials($"{Root}{p.name}.fbx", p, materials);
            FighterModelPostprocessor.RemapAvatar(FighterModelPostprocessor.ModularBody);
            var pieces = SetupPieces(manifest);

            var bodyModel = AssetDatabase.LoadAssetAtPath<GameObject>(FighterModelPostprocessor.ModularBody);
            if (bodyModel == null) throw new System.Exception("Modular Body.fbx is not imported");
            var go = Object.Instantiate(bodyModel);
            go.name = $"{character}_Modular";
            try
            {
                var outfit = go.AddComponent<ModularOutfit>();
                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (smr.name == "Body") outfit.body = smr;
                foreach (var name in pieceNames)
                    if (pieces.TryGetValue(name, out var piece)) outfit.Wear(piece);
                    else Debug.LogWarning($"Modular: no piece named {name}");

                ApplySkin(character, outfit.body);

                bool ropes = false;
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    ropes |= t.name.StartsWith(SpringBoneChain.Prefix);
                if (ropes) go.AddComponent<SpringBoneChain>();
                outfit.RestoreSourceMesh();

                Directory.CreateDirectory(PrefabsDir);
                var path = $"{PrefabsDir}/{go.name}.prefab";
                var prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
                Debug.Log($"Modular: saved {path} wearing {outfit.worn.Count} pieces");
                return prefab;
            }
            finally { Object.DestroyImmediate(go); }
        }

        /// <summary>Gives the body a per-fighter copy of the skin material: that fighter's tattoos and skin tone.</summary>
        static void ApplySkin(string character, SkinnedMeshRenderer body)
        {
            if (body == null) return;
            if (!SkinTones.TryGetValue(character, out var tone)) tone = Color.white;
            var tattooed = Texture($"T_Skin_{character}_Color.png", true, false, false);
            var ownNormal = Texture($"T_Skin_{character}_Normal.png", false, true, false); // only where the face differs from the shared skin
            var ownMask = Texture($"T_Skin_{character}_Mask.png", false, false, false);
            var mats = body.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || mats[i].name != "M_Skin") continue;
                var path = $"{MaterialsDir}/M_Skin_{character}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(mats[i]);
                    AssetDatabase.CreateAsset(mat, path);
                }
                else mat.CopyPropertiesFromMaterial(mats[i]);
                mat.SetColor("_BaseColor", mats[i].GetColor("_BaseColor") * tone);
                if (tattooed != null) mat.SetTexture("_BaseMap", tattooed);
                if (ownNormal != null) mat.SetTexture("_BumpMap", ownNormal);
                if (ownMask != null)
                {
                    mat.SetTexture("_MetallicGlossMap", ownMask);
                    mat.SetTexture("_OcclusionMap", ownMask);
                }
                EditorUtility.SetDirty(mat);
                mats[i] = mat;
            }
            body.sharedMaterials = mats;
            AssetDatabase.SaveAssets();
        }

        static Manifest LoadManifest()
        {
            var json = File.ReadAllText(Root + "manifest.json");
            var m = JsonUtility.FromJson<Manifest>(json);
            if (m?.pieces == null) throw new System.Exception("Modular manifest.json has no pieces");
            return m;
        }

        // ------------------------------------------------------------------ materials

        static Dictionary<string, Material> SetupMaterials(Manifest manifest)
        {
            Directory.CreateDirectory(MaterialsDir);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var result = new Dictionary<string, Material>();
            foreach (var info in manifest.materials)
            {
                var file = info.name.StartsWith("M_") ? info.name : "M_" + info.name;
                var path = $"{MaterialsDir}/{file}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(lit);
                    AssetDatabase.CreateAsset(mat, path);
                }
                mat.shader = lit;
                Configure(mat, info);
                EditorUtility.SetDirty(mat);
                result[info.name] = mat;
            }
            AssetDatabase.SaveAssets();
            return result;
        }

        static Texture2D Texture(string file, bool srgb, bool normal, bool alpha)
        {
            if (string.IsNullOrEmpty(file)) return null;
            var path = $"{Root}Textures/{file}";
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (ti.textureType != type || ti.sRGBTexture != srgb || ti.maxTextureSize != 1024 || ti.alphaIsTransparency != alpha
                    || ti.mipMapsPreserveCoverage != alpha)
                {
                    ti.mipMapsPreserveCoverage = alpha; // cards keep their strands in the small mips instead of thinning out
                    ti.alphaTestReferenceValue = Cutoff;
                    ti.textureType = type;
                    ti.sRGBTexture = srgb;
                    ti.maxTextureSize = 1024; // 1080-class textures only, never 4K
                    ti.alphaIsTransparency = alpha;
                    ti.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        const float Cutoff = 0.3f;

        static void Configure(Material mat, MaterialInfo info)
        {
            var tint = info.tint != null && info.tint.Length >= 3 ? new Color(info.tint[0], info.tint[1], info.tint[2]) : Color.white;
            var baseMap = Texture(info.color, true, false, info.alphaClip);
            var normal = Texture(info.normal, false, true, false);
            var mask = Texture(info.mask, false, false, false); // R metallic, G occlusion, A smoothness (URP Lit packing)

            mat.SetTexture("_BaseMap", baseMap);
            mat.SetColor("_BaseColor", new Color(tint.r, tint.g, tint.b, info.transparent ? info.alpha : 1f));
            mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", 1f);
            SetKeyword(mat, "_NORMALMAP", normal != null);
            mat.SetTexture("_MetallicGlossMap", mask);
            mat.SetTexture("_OcclusionMap", mask);
            SetKeyword(mat, "_METALLICSPECGLOSSMAP", mask != null);
            SetKeyword(mat, "_OCCLUSIONMAP", mask != null);
            mat.SetFloat("_OcclusionStrength", 1f);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", mask != null ? 1f : Mathf.Clamp01(info.smoothness)); // with a mask, smoothness = mask A x this

            bool clip = info.alphaClip && !info.transparent;
            mat.SetFloat("_AlphaClip", clip ? 1f : 0f);
            mat.SetFloat("_Cutoff", Cutoff);
            SetKeyword(mat, "_ALPHATEST_ON", clip);
            mat.SetFloat("_Cull", clip ? 0f : 2f); // hair and brow cards are seen from both sides
            // cards: no sky reflections or highlights, or thin strands catch the grey-blue sky and look silver
            mat.SetFloat("_EnvironmentReflections", clip ? 0f : 1f);
            SetKeyword(mat, "_ENVIRONMENTREFLECTIONS_OFF", clip);
            mat.SetFloat("_SpecularHighlights", clip ? 0f : 1f); // grazing highlights turn edge-on cards white
            SetKeyword(mat, "_SPECULARHIGHLIGHTS_OFF", clip);
            if (clip && mask == null) mat.SetFloat("_Smoothness", Mathf.Min(Mathf.Clamp01(info.smoothness), 0.3f));

            mat.SetFloat("_Surface", info.transparent ? 1f : 0f);
            SetKeyword(mat, "_SURFACE_TYPE_TRANSPARENT", info.transparent);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", info.transparent ? (float)UnityEngine.Rendering.BlendMode.SrcAlpha : 1f);
            mat.SetFloat("_DstBlend", info.transparent ? (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha : 0f);
            mat.SetFloat("_ZWrite", info.transparent ? 0f : 1f);
            mat.renderQueue = info.transparent ? (int)UnityEngine.Rendering.RenderQueue.Transparent
                : clip ? (int)UnityEngine.Rendering.RenderQueue.AlphaTest : -1;
            mat.SetOverrideTag("RenderType", info.transparent ? "Transparent" : clip ? "TransparentCutout" : "Opaque");
        }

        static void SetKeyword(Material m, string k, bool on)
        {
            if (on) m.EnableKeyword(k); else m.DisableKeyword(k);
        }

        static void RemapMaterials(string fbx, PieceInfo piece, Dictionary<string, Material> materials)
        {
            if (!(AssetImporter.GetAtPath(fbx) is ModelImporter importer)) { Debug.LogWarning($"Modular: {fbx} not imported"); return; }
            var current = importer.GetExternalObjectMap();
            bool changed = false;
            foreach (var name in piece.materials)
            {
                if (!materials.TryGetValue(name, out var mat)) continue;
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), name);
                if (current.TryGetValue(id, out var have) && have == mat) continue;
                importer.AddRemap(id, mat);
                changed = true;
            }
            if (changed) importer.SaveAndReimport();
        }

        // ------------------------------------------------------------------ pieces

        static Dictionary<string, OutfitPiece> SetupPieces(Manifest manifest)
        {
            Directory.CreateDirectory(PiecesDir);
            var result = new Dictionary<string, OutfitPiece>();
            foreach (var info in manifest.pieces)
            {
                if (info.name == "Body") continue;
                var path = $"{PiecesDir}/{info.name}.asset";
                var piece = AssetDatabase.LoadAssetAtPath<OutfitPiece>(path);
                if (piece == null)
                {
                    piece = ScriptableObject.CreateInstance<OutfitPiece>();
                    AssetDatabase.CreateAsset(piece, path);
                }
                piece.model = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}{info.name}.fbx");
                piece.slot = info.slot;
                piece.hideBits = info.hideBits;
                piece.hidesSlots = info.hidesSlots ?? new string[0];
                EditorUtility.SetDirty(piece);
                result[info.name] = piece;
            }
            AssetDatabase.SaveAssets();
            return result;
        }
    }
}
