using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using Object = UnityEngine.Object;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Interaction.Toolkit.UI;

// Rebuilds the GunRange scene lab by lab. Each step replaces only its own root object.
public static class GunRangeBuilder
{
    const string ScenePath = "Assets/Scenes/GunRange.unity";
    const string RigPath = "Assets/VRTemplateAssets/Prefabs/Setup/Complete XR Origin Set Up Variant.prefab";
    const string Lab6ScenePath = "Assets/Scenes/Lab6_MetaRig.unity";
    const string MetaRigPath = "Packages/com.meta.xr.sdk.core/Prefabs/OVRCameraRig.prefab";
    const string MetaControllerPath = "Packages/com.meta.xr.sdk.core/Prefabs/OVRControllerPrefab.prefab";
    const string ReticlePath = "Assets/Samples/XR Interaction Toolkit/3.5.1/Starter Assets/Prefabs/Teleport/Directional Teleport Reticle.prefab";

    static Material M(string name, Color color, float metallic, float smoothness, Color? emission = null, Texture tex = null)
    {
        var path = $"Assets/Materials/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smoothness);
        if (tex != null)
            m.SetTexture("_BaseMap", tex);
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Transparent(Material m)
    {
        m.SetFloat("_Surface", 1);
        m.SetFloat("_Blend", 0);
        m.SetFloat("_BlendModePreserveSpecular", 0);
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Texture2D WoodGrain()
    {
        const string path = "Assets/Materials/T_WoodGrain.png";
        if (!File.Exists(path))
        {
            var t = new Texture2D(256, 256);
            for (var y = 0; y < 256; y++)
            for (var x = 0; x < 256; x++)
            {
                var v = 0.72f + 0.28f * Mathf.PerlinNoise(x * 0.015f, y * 0.22f);
                t.SetPixel(x, y, new Color(v, v, v));
            }
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material Wood => M("M_Wood", new Color(0.52f, 0.33f, 0.18f), 0f, 0.35f, null, WoodGrain());
    static Material WoodDark => M("M_WoodDark", new Color(0.26f, 0.15f, 0.08f), 0f, 0.45f, null, WoodGrain());
    static Material GunMetal => M("M_Metal_Gun", new Color(0.09f, 0.09f, 0.1f), 1f, 0.7f);
    static Material Steel => M("M_Metal_Steel", new Color(0.62f, 0.63f, 0.65f), 1f, 0.55f);
    static Material Brass => M("M_Metal_Brass", new Color(0.83f, 0.65f, 0.3f), 1f, 0.75f);
    static Material PlasticMatte => M("M_Plastic_Matte", new Color(0.24f, 0.29f, 0.17f), 0f, 0.12f);
    static Material PlasticGlossy => M("M_Plastic_Glossy", new Color(0.65f, 0.07f, 0.06f), 0f, 0.92f);
    static Material Neon => M("M_Emissive_Neon", Color.black, 0f, 0.5f, new Color(1f, 0.78f, 0.52f));

    static Transform Root(string name)
    {
        var old = GameObject.Find(name);
        if (old != null)
            Object.DestroyImmediate(old);
        return new GameObject(name).transform;
    }

    static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material m, Vector3 euler = default)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.SetLocalPositionAndRotation(pos, Quaternion.Euler(euler));
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    static GameObject Cyl(string name, Transform parent, Vector3 pos, float diameter, float length, Material m, Vector3 euler = default)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.SetLocalPositionAndRotation(pos, Quaternion.Euler(euler));
        go.transform.localScale = new Vector3(diameter, length / 2f, diameter);
        go.GetComponent<Renderer>().sharedMaterial = m;
        // Non-uniformly scaled capsules collide badly: a box fitted to the mesh is enough here.
        Object.DestroyImmediate(go.GetComponent<CapsuleCollider>());
        go.AddComponent<BoxCollider>();
        return go;
    }

    // URP Lit from Assets/Textures/<name>: BaseColor, Normal, AO, and a generated Metallic(R)/Smoothness(A) map.
    static Material Pbr(string name, float metallic = 0f, Color? tint = null, float smoothness = 0.5f)
    {
        var dir = $"Assets/Textures/{name}/{name}";
        var msPath = dir + "_MetallicSmoothness.png";
        if (!File.Exists(msPath))
        {
            var rough = new Texture2D(2, 2);
            rough.LoadImage(File.ReadAllBytes(dir + "_Roughness.jpg"));
            var px = rough.GetPixels();
            for (var i = 0; i < px.Length; i++)
                px[i] = new Color(metallic, 0f, 0f, 1f - px[i].r);
            rough.SetPixels(px);
            File.WriteAllBytes(msPath, rough.EncodeToPNG());
            Object.DestroyImmediate(rough);
            AssetDatabase.ImportAsset(msPath);
        }

        Texture2D Tex(string suffix, bool linear, bool normal = false)
        {
            var path = dir + suffix;
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != type || ti.sRGBTexture == linear || ti.maxTextureSize != 1024)
            {
                ti.textureType = type;
                ti.sRGBTexture = !linear;
                ti.maxTextureSize = 1024;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        var m = M("M_" + name + (tint.HasValue ? "_" + ColorUtility.ToHtmlStringRGB(tint.Value) : ""), tint ?? Color.white, 0f, smoothness, null, Tex("_BaseColor.jpg", false));
        m.SetTexture("_BumpMap", Tex("_Normal.jpg", true, true));
        m.EnableKeyword("_NORMALMAP");
        m.SetTexture("_MetallicGlossMap", Tex("_MetallicSmoothness.png", true));
        m.EnableKeyword("_METALLICSPECGLOSSMAP");
        m.SetTexture("_OcclusionMap", Tex("_AO.jpg", true));
        m.EnableKeyword("_OCCLUSIONMAP");
        m.SetFloat("_OcclusionStrength", 1f);
        EditorUtility.SetDirty(m);
        return m;
    }

    // Bakes the cube's scale into its own mesh: UVs in world metres so textures never stretch, proper lightmap UVs.
    static GameObject Surface(GameObject go, Material m, float metersPerTile = 2f)
    {
        var t = go.transform;
        var size = t.localScale;
        var src = go.GetComponent<MeshFilter>().sharedMesh;
        var mesh = Object.Instantiate(src);
        var verts = src.vertices;
        var normals = src.normals;
        var uv = new Vector2[verts.Length];
        for (var i = 0; i < verts.Length; i++)
        {
            verts[i] = Vector3.Scale(verts[i], size);
            var w = verts[i] + t.position;
            var n = normals[i];
            uv[i] = (Mathf.Abs(n.x) > 0.5f ? new Vector2(w.z, w.y) : Mathf.Abs(n.y) > 0.5f ? new Vector2(w.x, w.z) : new Vector2(w.x, w.y)) / metersPerTile;
        }
        mesh.vertices = verts;
        mesh.uv = uv;
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        Unwrapping.GenerateSecondaryUVSet(mesh);
        SaveMesh(mesh, $"{go.name}_{t.position.x:0.##}_{t.position.y:0.##}_{t.position.z:0.##}");
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        t.localScale = Vector3.one;
        var box = go.GetComponent<BoxCollider>();
        box.size = size;
        box.center = Vector3.zero;
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    static void SaveMesh(Mesh mesh, string name)
    {
        var path = $"Assets/Models/Generated/{name}.asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null)
            AssetDatabase.DeleteAsset(path);
        mesh.name = name;
        AssetDatabase.CreateAsset(mesh, path);
    }

    // Instantiates a .glb under a holder whose origin is the model's bottom centre, scaled so `axis` (0 x, 1 y, 2 z, 3 largest) equals `size`.
    static GameObject Model(string file, string name, Transform parent, float size, int axis = 3, float yaw = 0f, Func<Renderer, bool> keep = null, bool collider = true)
    {
        var holder = new GameObject(name);
        holder.transform.SetParent(parent, false);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Models/{file}.glb"));
        PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        inst.transform.SetParent(holder.transform, true);

        var index = 0;
        foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
        {
            if (keep != null && !keep(r))
            {
                Object.DestroyImmediate(r.GetComponent<MeshFilter>());
                Object.DestroyImmediate(r);
            }
            else if (r is SkinnedMeshRenderer smr)
            {
                // A posed model has no use for skinning, and only MeshRenderers can be static.
                var baked = new GameObject(smr.name);
                baked.transform.SetParent(inst.transform, true);
                baked.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                var parentScale = inst.transform.lossyScale;
                baked.transform.localScale = new Vector3(1f / parentScale.x, 1f / parentScale.y, 1f / parentScale.z);
                var mesh = new Mesh();
                smr.BakeMesh(mesh);
                baked.AddComponent<MeshFilter>().sharedMesh = mesh;
                baked.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                Object.DestroyImmediate(smr);
            }
        }
        foreach (var a in inst.GetComponentsInChildren<Animator>(true))
            Object.DestroyImmediate(a);

        // Stray line-topology scan leftovers (ukrainian_dmr_rifleman) have no surface to show.
        foreach (var f in inst.GetComponentsInChildren<MeshFilter>(true))
            if (f.sharedMesh.GetTopology(0) != MeshTopology.Triangles)
                Object.DestroyImmediate(f.gameObject);

        UseCompressedMaterials(inst);
        var filters = inst.GetComponentsInChildren<MeshFilter>(true);
        var ratio = 1f;
        if (TriangleBudget.TryGetValue(Path.GetFileName(file), out var budget))
        {
            // Small meshes fall apart when decimated (boxes turn to spikes), so only the big ones pay for the budget.
            var big = filters.Where(f => TriangleCount(f.sharedMesh) > SimplifyAbove).Sum(f => TriangleCount(f.sharedMesh));
            var small = filters.Sum(f => TriangleCount(f.sharedMesh)) - big;
            ratio = big == 0 ? 1f : Mathf.Max(budget / (float)(big + small), (budget - small) / (float)big);
        }
        foreach (var f in filters)
        {
            var mesh = ratio < 1f && TriangleCount(f.sharedMesh) > SimplifyAbove ? Simplified(f.sharedMesh, ratio) : f.sharedMesh;
            if (!AssetDatabase.Contains(mesh))
                SaveMesh(mesh, $"{name}_{index++}"); // before assigning: a renderer given an unsaved mesh can keep zero bounds
            f.sharedMesh = mesh;
        }
        foreach (var t in inst.GetComponentsInChildren<Transform>(true).Reverse())
            if (t != inst.transform && t.GetComponentInChildren<Renderer>(true) == null)
                Object.DestroyImmediate(t.gameObject);

        inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * inst.transform.rotation;
        var b = ModelBounds(holder);
        var current = axis == 3 ? Mathf.Max(b.size.x, b.size.y, b.size.z) : b.size[axis];
        inst.transform.localScale *= size / current;
        b = ModelBounds(holder);
        inst.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);

        if (collider)
        {
            b = ModelBounds(holder);
            var box = holder.AddComponent<BoxCollider>();
            box.center = b.center;
            box.size = b.size;
        }
        return holder;
    }

    // glTFast keeps embedded textures uncompressed (10 MB per 1K image), so materials are cloned onto PNG copies that Unity compresses to ASTC.
    static Material Compressed(Material source)
    {
        var glb = AssetDatabase.GetAssetPath(source);
        if (!glb.EndsWith(".glb"))
            return source;
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source, out string _, out long id);
        var folder = Regex.Replace(Path.GetFileNameWithoutExtension(glb), "[^A-Za-z0-9]+", "_");
        var path = $"Assets/Materials/Models/{folder}_{Regex.Replace(source.name, "[^A-Za-z0-9]+", "_")}_{id}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
            return material;

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        material = new Material(source);
        foreach (var property in source.GetTexturePropertyNames())
            if (source.GetTexture(property) is Texture2D texture && AssetDatabase.GetAssetPath(texture) == glb)
                material.SetTexture(property, CompressedTexture(texture, folder, property.ToLowerInvariant().Contains("normal")));
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    static Texture2D CompressedTexture(Texture2D source, string folder, bool normal)
    {
        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(source, out string _, out long id);
        var path = $"Assets/Textures/Models/{folder}/{Regex.Replace(source.name, "[^A-Za-z0-9]+", "_")}_{id}.png";
        if (!File.Exists(path))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var srgb = GraphicsFormatUtility.IsSRGBFormat(source.graphicsFormat);
            var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, srgb ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear);
            Graphics.Blit(source, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, !srgb);
            copy.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
            RenderTexture.active = null;
            RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(path, copy.EncodeToPNG());
            Object.DestroyImmediate(copy);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = srgb;
            importer.maxTextureSize = 1024;
            importer.wrapModeU = source.wrapModeU;
            importer.wrapModeV = source.wrapModeV;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void UseCompressedMaterials(GameObject root)
    {
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            r.sharedMaterials = r.sharedMaterials.Select(Compressed).ToArray();
    }

    // Quest budget per .glb, in triangles. Models not listed are light enough as they are.
    static readonly System.Collections.Generic.Dictionary<string, int> TriangleBudget = new()
    {
        ["ak-47"] = 10000,
        ["alice_military_backpack_-_argentinean_army"] = 10000,
        ["altyn_helmet"] = 6000,
        ["ammo_stockpiled_on_shelf"] = 10000,
        ["barrels"] = 4000,
        ["colt_m4"] = 10000,
        ["enamel_mugs_pack"] = 2000,
        ["gas_mask_and_helmet"] = 12000,
        ["ghost_mask"] = 3000,
        ["locker_gameready"] = 6000,
        ["magpul_ak_pmag_7.62x39"] = 1500,
        ["military_armor_3d_model"] = 6000,
        ["pistol_9mm"] = 6000,
        ["rk-62_m2"] = 8000,
        ["s.w.a.t._operator-_remastered"] = 15000,
        ["tactical_ammo_storage_case"] = 5000,
        ["ukrainian_dmr_rifleman"] = 12000,
        ["vintage_binocular"] = 3000,
    };

    const int SimplifyAbove = 1500;

    static int TriangleCount(Mesh mesh)
    {
        var count = 0;
        for (var s = 0; s < mesh.subMeshCount; s++)
            count += (int)mesh.GetIndexCount(s) / 3;
        return count;
    }

    // Each generated LOD level has about half the triangles of the previous one; takes the lightest that still meets the ratio.
    static Mesh Simplified(Mesh source, float ratio)
    {
        for (var s = 0; s < source.subMeshCount; s++)
            if (source.GetTopology(s) != MeshTopology.Triangles)
                return source; // LOD generation only takes triangles

        var lods = Object.Instantiate(source);
        MeshLodUtility.GenerateMeshLods(lods, 16);
        var indices = new int[source.subMeshCount][];
        var remap = new System.Collections.Generic.Dictionary<int, int>();
        var used = new System.Collections.Generic.List<int>();
        for (var s = 0; s < indices.Length; s++)
        {
            var ranges = lods.GetLods(s);
            var wanted = ranges[0].indexCount * ratio;
            var level = 0;
            while (level + 1 < ranges.Length && ranges[level + 1].indexCount >= wanted)
                level++;
            indices[s] = lods.GetIndices(s, level, true);
            for (var i = 0; i < indices[s].Length; i++)
            {
                if (!remap.TryGetValue(indices[s][i], out var v))
                {
                    v = used.Count;
                    remap[indices[s][i]] = v;
                    used.Add(indices[s][i]);
                }
                indices[s][i] = v;
            }
        }
        Object.DestroyImmediate(lods);

        T[] Pick<T>(T[] all) => all.Length == 0 ? all : used.Select(i => all[i]).ToArray();
        var mesh = new Mesh { indexFormat = used.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.vertices = Pick(source.vertices);
        mesh.normals = Pick(source.normals);
        mesh.tangents = Pick(source.tangents);
        mesh.colors32 = Pick(source.colors32);
        mesh.uv = Pick(source.uv);
        mesh.uv2 = Pick(source.uv2);
        mesh.subMeshCount = indices.Length;
        for (var s = 0; s < indices.Length; s++)
            mesh.SetTriangles(indices[s], s);
        return mesh;
    }

    static Bounds ModelBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        var b = rs[0].bounds;
        foreach (var r in rs)
            b.Encapsulate(r.bounds);
        return b;
    }

    // Rests the object on surfaceY, centred on x/z.
    static GameObject Drop(GameObject go, float x, float surfaceY, float z, Quaternion? rotation = null)
    {
        go.transform.rotation = rotation ?? go.transform.rotation;
        go.transform.position = Vector3.zero;
        var b = ModelBounds(go);
        go.transform.position = new Vector3(x - b.center.x, surfaceY - b.min.y, z - b.center.z);
        return go;
    }

    static Material Tinted(Material source, string name, Color color, Color emission)
    {
        var path = $"Assets/Materials/{name}.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(path) != null)
            AssetDatabase.DeleteAsset(path);
        var m = new Material(source);
        m.SetColor("baseColorFactor", color);
        m.SetColor("emissiveFactor", emission);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static Texture2D MolleGrid()
    {
        const string path = "Assets/Textures/PatchBoard/PatchBoard_Molle.png";
        if (!File.Exists(path))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            var cloth = new Color(0.1f, 0.11f, 0.09f);
            var webbing = new Color(0.19f, 0.2f, 0.15f);
            var stitch = new Color(0.05f, 0.05f, 0.04f);
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var weave = 0.92f + 0.08f * (((x / 2 + y / 2) % 2 == 0) ? 1f : 0f);
                var band = y % 128 < 64;
                var bartack = band && x % 128 < 8;
                tex.SetPixel(x, y, (bartack ? stitch : band ? webbing : cloth) * weave);
            }
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // Rendered once to a PNG, so the build needs no Cyrillic font asset.
    static Texture2D SignTexture(string text)
    {
        const string path = "Assets/Textures/PatchBoard/PatchBoard_Sign.png";
        if (!File.Exists(path))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            const int layer = 30;
            var font = Font.CreateDynamicFontFromOSFont("Arial", 96);
            font.RequestCharactersInTexture(text, 96, FontStyle.Bold);
            var label = new GameObject("__sign");
            label.layer = layer;
            var mesh = label.AddComponent<TextMesh>();
            mesh.font = font;
            mesh.text = text;
            mesh.fontSize = 96;
            mesh.fontStyle = FontStyle.Bold;
            mesh.characterSize = 0.06f;
            mesh.anchor = TextAnchor.MiddleCenter;
            mesh.alignment = TextAlignment.Center;
            mesh.color = new Color(0.9f, 0.88f, 0.75f);
            label.GetComponent<MeshRenderer>().sharedMaterial = font.material;

            var cam = new GameObject("__signCam").AddComponent<Camera>();
            cam.transform.position = new Vector3(0f, 0f, -5f);
            cam.orthographic = true;
            cam.orthographicSize = 0.5f;
            cam.cullingMask = 1 << layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.08f, 0.07f);
            var rt = new RenderTexture(1024, 128, 24);
            cam.targetTexture = rt;
            cam.aspect = 8f;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1024, 128, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1024, 128), 0, 0);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(cam.gameObject);
            Object.DestroyImmediate(label);
            AssetDatabase.ImportAsset(path);
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void BuildPatchBoard(Transform props)
    {
        const float wallFace = -6f, centerX = -0.3f, centerY = 1.5f;
        var board = new GameObject("PatchBoard").transform;
        board.SetParent(props, false);

        var cloth = M("M_PatchBoard_Molle", Color.white, 0f, 0.15f, null, MolleGrid());
        Surface(Box("PatchBoard_Panel", board, new Vector3(centerX, centerY, wallFace + 0.02f), new Vector3(1.2f, 0.8f, 0.04f), cloth), cloth, 0.2f);
        foreach (var (name, y) in new[] { ("Top", 0.415f), ("Bottom", -0.415f) })
            Box("PatchBoard_Frame_" + name, board, new Vector3(centerX, centerY + y, wallFace + 0.025f), new Vector3(1.26f, 0.03f, 0.05f), Steel);
        foreach (var (name, x) in new[] { ("Left", -0.615f), ("Right", 0.615f) })
            Box("PatchBoard_Frame_" + name, board, new Vector3(centerX + x, centerY, wallFace + 0.025f), new Vector3(0.03f, 0.8f, 0.05f), Steel);

        var sign = M("M_PatchBoard_Sign", Color.white, 0f, 0.3f, null, SignTexture("НАШИВКИ ПІДРОЗДІЛІВ"));
        Box("PatchBoard_Sign", board, new Vector3(centerX, centerY + 0.53f, wallFace + 0.012f), new Vector3(0.9f, 0.1125f, 0.024f), sign);

        // The pack is 32 separate flat meshes; each becomes its own object, laid out in 8 x 4 cells.
        var pack = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/new models/ukrainian_military__morale_patches_pack.glb"));
        PrefabUtility.UnpackPrefabInstance(pack, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        pack.transform.position = Vector3.zero;
        UseCompressedMaterials(pack);
        const float patchSize = 0.09f, cellX = 0.14f, cellY = 0.17f;
        const int columns = 8;
        var faceRoom = Quaternion.AngleAxis(180f, new Vector3(0f, 1f, 1f).normalized); // pack lies flat, +Z is the top of each patch
        var i = 0;
        foreach (var r in pack.GetComponentsInChildren<Renderer>().OrderBy(r => r.transform.parent.name))
        {
            var b = r.bounds;
            var patch = new GameObject("Patch_" + Regex.Replace(r.transform.parent.name, "[^A-Za-z0-9]+", "_").Trim('_')).transform;
            patch.position = b.center;
            r.transform.SetParent(patch, true);
            patch.SetParent(board, true);
            patch.localScale = Vector3.one * (patchSize / Mathf.Max(b.size.x, b.size.z));
            var column = i % columns;
            var row = i / columns;
            patch.SetPositionAndRotation(new Vector3(centerX + (column - (columns - 1) / 2f) * cellX, centerY + (1.5f - row) * cellY, wallFace + 0.043f), faceRoom);
            i++;
        }
        Object.DestroyImmediate(pack);
    }

    static void Save()
    {
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
    }

    [MenuItem("GunRange/Quest - Configure Android and OpenXR")]
    static void ConfigureQuest()
    {
        var android = NamedBuildTarget.Android;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
        PlayerSettings.Android.textureCompressionFormats = new[] { TextureCompressionFormat.ASTC };
        EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
        EditorUserBuildSettings.selectedBuildTargetGroup = BuildTargetGroup.Android;

        var xr = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
        xr.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced; // Multiview on Quest
        foreach (var feature in xr.GetFeatures())
        {
            var type = feature.GetType().Name;
            if (type == "MetaQuestFeature" || type == "OculusTouchControllerProfile" || type == "MetaQuestTouchProControllerProfile" || type == "MetaQuestTouchPlusControllerProfile")
                feature.enabled = true;
            else if (type == "AndroidXRSupportFeature" || type == "OculusQuestFeature") // the latter is the deprecated predecessor of MetaQuestFeature
                feature.enabled = false;
            EditorUtility.SetDirty(feature);
        }
        EditorUtility.SetDirty(xr);
        AssetDatabase.SaveAssets();
    }

    [MenuItem("GunRange/Quest - Build Test APK")]
    static void BuildApk() => BuildApk(ScenePath, "Builds/GunRange.apk");

    // Its own package id and name, so both APKs can stay installed on the headset side by side.
    [MenuItem("GunRange/Quest - Build Lab 6 APK")]
    static void BuildLab6Apk()
    {
        var android = NamedBuildTarget.Android;
        var id = PlayerSettings.GetApplicationIdentifier(android);
        var product = PlayerSettings.productName;
        try
        {
            PlayerSettings.SetApplicationIdentifier(android, id + ".lab6");
            PlayerSettings.productName = "Lab6 MetaRig";
            BuildApk(Lab6ScenePath, "Builds/Lab6_MetaRig.apk");
        }
        finally
        {
            PlayerSettings.SetApplicationIdentifier(android, id);
            PlayerSettings.productName = product;
        }
    }

    static void BuildApk(string scene, string path)
    {
        Directory.CreateDirectory("Builds");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { scene },
            locationPathName = path,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.None,
        });
        Debug.Log($"[GunRange APK] {path}: {report.summary.result}, {report.summary.totalSize / (1024 * 1024)} MB, errors {report.summary.totalErrors}, warnings {report.summary.totalWarnings}, {report.summary.totalTime}");
    }

    // Copy of GunRange for lab 6: same room, models and baked light, OVRCameraRig instead of the XRI rig and no interactions.
    [MenuItem("GunRange/Lab 6 - Meta Rig Scene")]
    public static void Lab6MetaRig()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        AssetDatabase.DeleteAsset(Lab6ScenePath);
        if (!AssetDatabase.CopyAsset(ScenePath, Lab6ScenePath))
            throw new IOException($"Cannot copy {ScenePath}");
        EditorSceneManager.OpenScene(Lab6ScenePath);

        var origin = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>().transform;
        var oldCamera = Camera.main;
        var rig = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(MetaRigPath));
        rig.name = "OVRCameraRig";
        rig.transform.SetPositionAndRotation(origin.position, origin.rotation);

        var manager = new SerializedObject(rig.GetComponent<OVRManager>());
        manager.FindProperty("_trackingOriginType").enumValueIndex = (int)OVRManager.TrackingOrigin.FloorLevel;
        manager.ApplyModifiedPropertiesWithoutUndo();

        var eye = rig.transform.Find("TrackingSpace/CenterEyeAnchor").GetComponent<Camera>();
        eye.nearClipPlane = oldCamera.nearClipPlane; // the small props sit close to the face
        eye.farClipPlane = oldCamera.farClipPlane;

        MetaController(rig, "Left", OVRInput.Controller.LTouch);
        MetaController(rig, "Right", OVRInput.Controller.RTouch);

        Object.DestroyImmediate(origin.gameObject);
        foreach (var name in new[] { "XR Interaction Manager", "Lab7_Socket", "Lab8_Teleport" })
            Object.DestroyImmediate(GameObject.Find(name));

        var targets = GameObject.Find("Lab7_RayTargets");
        Object.DestroyImmediate(targets.transform.Find("RayButton_Base").gameObject);
        Object.DestroyImmediate(targets.transform.Find("RayButton_RangeLight").gameObject);
        var handProps = GameObject.Find("Lab7_DirectGrab");
        foreach (var root in new[] { targets, handProps })
        {
            foreach (var c in root.GetComponentsInChildren<RayActivatable>())
                Object.DestroyImmediate(c);
            foreach (var c in root.GetComponentsInChildren<XRBaseInteractable>())
                Object.DestroyImmediate(c);
            foreach (var c in root.GetComponentsInChildren<Rigidbody>())
                Object.DestroyImmediate(c);
        }
        foreach (Transform prop in handProps.transform)
            Object.DestroyImmediate(prop.Find("Grip_Attach").gameObject);

        targets.name = "GunRange_Targets";
        handProps.name = "GunRange_SmallProps";
        GameObject.Find("Lab9_Lighting").name = "GunRange_Lighting";

        var scenes = EditorBuildSettings.scenes.Where(s => s.path != Lab6ScenePath).ToList();
        scenes.Insert(scenes.FindIndex(s => s.path == ScenePath) + 1, new EditorBuildSettingsScene(Lab6ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
    }

    static void MetaController(GameObject rig, string side, OVRInput.Controller controller)
    {
        var anchor = rig.transform.Find($"TrackingSpace/{side}HandAnchor/{side}ControllerAnchor");
        var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(MetaControllerPath), anchor);
        model.name = $"{side}Controller";
        var helper = model.GetComponent<OVRControllerHelper>();
        helper.m_controller = controller;
        PrefabUtility.RecordPrefabInstancePropertyModifications(helper);
    }

    [MenuItem("GunRange/Lab 6 - Room and Props")]
    public static void Lab6()
    {
        if (EditorSceneManager.GetActiveScene().path != ScenePath)
        {
            if (File.Exists(ScenePath))
                EditorSceneManager.OpenScene(ScenePath);
            else
                EditorSceneManager.SaveScene(EditorSceneManager.NewScene(NewSceneSetup.EmptyScene), ScenePath);
        }

        BuildRoom();
        BuildProps();

        if (Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>() == null)
        {
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RigPath));
            rig.name = "XR Origin (VR Rig)";
            rig.transform.SetPositionAndRotation(new Vector3(0f, 0f, -2f), Quaternion.identity);
        }

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.45f, 0.45f, 0.48f);

        var scenes = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
        scenes.ForEach(s => s.enabled = false);
        scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
        Save();
    }

    static void BuildRoom()
    {
        var room = Root("GunRange_Room");
        var floor = Pbr("Floor_Concrete");
        var rubber = Pbr("Floor_Rubber");
        var wall = Pbr("Wall_PaintedConcrete", 0f, new Color(0.82f, 0.9f, 1f));
        var backstop = Pbr("Wall_PaintedConcrete", 0f, new Color(0.65f, 0.72f, 0.8f));
        var ceiling = Pbr("Ceiling", 0f, null, 0.15f);

        Surface(Box("Floor_Armory", room, new Vector3(0f, -0.1f, -2f), new Vector3(12f, 0.2f, 8f), floor), floor);
        Surface(Box("Floor_Range", room, new Vector3(0f, -0.1f, 6f), new Vector3(12f, 0.2f, 8f), rubber), rubber);
        Surface(Box("Wall_South", room, new Vector3(0f, 1.75f, -6.1f), new Vector3(12.4f, 3.5f, 0.2f), wall), wall, 3f);
        Surface(Box("Wall_North_Backstop", room, new Vector3(0f, 1.75f, 10.1f), new Vector3(12.4f, 3.5f, 0.2f), backstop), backstop, 3f);
        Surface(Box("Wall_West", room, new Vector3(-6.1f, 1.75f, 2f), new Vector3(0.2f, 3.5f, 16f), wall), wall, 3f);
        Surface(Box("Wall_East", room, new Vector3(6.1f, 1.75f, 2f), new Vector3(0.2f, 3.5f, 16f), wall), wall, 3f);

        // Ceiling leaves a 2x2 m skylight so the directional light reaches the room.
        Surface(Box("Ceiling_South", room, new Vector3(0f, 3.6f, -4.5f), new Vector3(12f, 0.2f, 3f), ceiling), ceiling);
        Surface(Box("Ceiling_North", room, new Vector3(0f, 3.6f, 4.5f), new Vector3(12f, 0.2f, 11f), ceiling), ceiling);
        Surface(Box("Ceiling_West", room, new Vector3(-3.5f, 3.6f, -2f), new Vector3(5f, 0.2f, 2f), ceiling), ceiling);
        Surface(Box("Ceiling_East", room, new Vector3(3.5f, 3.6f, -2f), new Vector3(5f, 0.2f, 2f), ceiling), ceiling);
        BuildSkylight(room);
    }

    // Frame, security grille and glass for the 2x2 m ceiling opening. The sun's realtime shadow picks up the bars.
    static void BuildSkylight(Transform room)
    {
        const float centerZ = -2f, y = 3.6f, frame = 0.08f;
        var skylight = new GameObject("Skylight").transform;
        skylight.SetParent(room, false);
        foreach (var (name, x, z, sx, sz) in new[]
        {
            ("Skylight_Frame_West", -1f + frame / 2f, centerZ, frame, 2f),
            ("Skylight_Frame_East", 1f - frame / 2f, centerZ, frame, 2f),
            ("Skylight_Frame_South", 0f, centerZ - 1f + frame / 2f, 2f, frame),
            ("Skylight_Frame_North", 0f, centerZ + 1f - frame / 2f, 2f, frame),
        })
            Box(name, skylight, new Vector3(x, y, z), new Vector3(sx, 0.2f, sz), GunMetal);
        foreach (var x in new[] { -0.5f, 0f, 0.5f })
            Box($"Skylight_Bar_X{x:0.#}", skylight, new Vector3(x, y - 0.06f, centerZ), new Vector3(0.025f, 0.025f, 2f - frame * 2f), GunMetal);
        foreach (var offset in new[] { -0.5f, 0f, 0.5f })
            Box($"Skylight_Bar_Z{offset:0.#}", skylight, new Vector3(0f, y - 0.06f, centerZ + offset), new Vector3(2f - frame * 2f, 0.025f, 0.025f), GunMetal);

        var glass = Box("Skylight_Glass", skylight, new Vector3(0f, y + 0.04f, centerZ), new Vector3(2f - frame * 2f, 0.01f, 2f - frame * 2f),
            Transparent(M("M_Skylight_Glass", new Color(0.72f, 0.82f, 0.9f, 0.16f), 0f, 0.9f, Color.black)));
        glass.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        Object.DestroyImmediate(glass.GetComponent<Collider>());
    }

    static void BuildProps()
    {
        var props = Root("GunRange_Props");
        var plywood = Pbr("Plywood");
        var paintedMetal = Pbr("PaintedMetal", 0.2f, null, 0.35f);

        // The stand ships with two untextured 87k-triangle rifles; only its frame stays, the M4 lives in its socket.
        Drop(Model("weapon_stand", "WeaponRack", props, 1.1f, 1, 90f, r => !r.name.StartsWith("AKM")), -5.78f, 0f, -2.1f);
        Drop(Model("s.w.a.t._operator-_remastered", "Mannequin_Operator", props, 1.8f, 1, 90f), -5.45f, 0f, -0.5f);
        Drop(Model("locker_gameready", "Locker", props, 2f, 1, 90f), -5.68f, 0f, 0.85f);

        Drop(Model("wooden_table_02", "WorkBench_Wood", props, 0.75f, 1, -90f), 5.74f, 0f, -2.6f);
        Drop(Model("wooden_table_02", "WorkBench_Wood_North", props, 0.75f, 1, -90f), 5.74f, 0f, -0.9f);

        const string newModels = "new models/";
        const float tableTop = 0.752f;
        var upright = Quaternion.Euler(0f, 0f, -90f); // these guns lie along X with the muzzle towards -X
        var eastRack = new GameObject("WeaponRack_East").transform;
        eastRack.SetParent(props, false);
        Drop(Model("weapon_stand", "WeaponRack_East_Frame", eastRack, 1.1f, 1, 90f, r => !r.name.StartsWith("AKM")), 5.78f, 0f, 0.75f);
        Drop(Model(newModels + "rk-62_m2", "Rack_RK62", eastRack, 0.91f, 0), 5.78f, 0.1f, 0.45f, upright);
        Drop(Model(newModels + "ak-47", "Rack_AK47", eastRack, 0.88f, 0, 90f), 5.78f, 0.1f, 0.75f, upright);
        Drop(Model(newModels + "low-poly_spas-12", "Rack_SPAS12", eastRack, 0.95f, 0), 5.78f, 0.1f, 1.05f, upright);

        Drop(Model(newModels + "ammo_stockpiled_on_shelf", "AmmoShelf", props, 2f, 1, 180f), 2.75f, 0f, -5.6f);
        Drop(Model(newModels + "ukrainian_dmr_rifleman", "Mannequin_Rifleman", props, 1.8f, 1), 0.85f, 0f, -5.5f);
        Drop(Model(newModels + "ghost_mask", "Gear_GhostMask", props, 0.25f, 3, 180f), 5.68f, tableTop, -0.72f);
        Drop(Model(newModels + "ammo_boxes_pack_low-poly_game-ready", "AmmoPack_Blazer", props, 0.16f, 3, 90f, r => r.name.StartsWith("Blazer_")), 5.62f, tableTop, -1.35f);
        Drop(Model(newModels + "ammo_boxes_pack_low-poly_game-ready", "AmmoPack_Federal", props, 0.16f, 3, 80f, r => r.name.StartsWith("FederalRed")), 5.82f, tableTop, -1.22f);
        BuildPatchBoard(props);

        var crates = new GameObject("AmmoCrates").transform;
        crates.SetParent(props, false);
        Func<Renderer, bool> noShadowDisc = r => !r.name.StartsWith("Circle");
        Drop(Model("military_crate", "MilitaryCrate_SE_Bottom", crates, 0.8f, 0, 0f, noShadowDisc), 5.45f, 0f, -5.6f);
        Drop(Model("military_crate", "MilitaryCrate_SE_Top", crates, 0.7f, 0, 12f, noShadowDisc), 5.4f, 0.38f, -5.6f);
        Drop(Model("ammo_box", "AmmoBox_SE", crates, 0.4f, 3, 90f), 4.6f, 0f, -5.65f);
        Drop(Model("military_crate", "MilitaryCrate_SW", crates, 0.8f, 0, 90f, noShadowDisc), -5.57f, 0f, -4.55f);
        Drop(Model("ammo_box", "AmmoBox_SW", crates, 0.4f, 3), -5.4f, 0f, -3.65f);
        Drop(Model("barrels", "Barrel_SW_A", crates, 0.86f, 1, 0f, r => r.name == "Object_8"), -5.55f, 0f, -5.55f);
        Drop(Model("xyz.jerrycan_texturing", "JerryCan", crates, 0.48f, 1, 90f), -4.75f, 0f, -5.75f);
        Drop(Model("tactical_ammo_storage_case", "AmmoStorageCase", crates, 0.5f, 0, 90f), 5.7f, 0f, -4.35f);

        var shelf = new GameObject("StorageShelf").transform;
        shelf.SetParent(props, false);
        foreach (var x in new[] { -4.2f, -1.8f })
        foreach (var z in new[] { -5.9f, -5.45f })
            Surface(Box("Shelf_Post", shelf, new Vector3(x, 1f, z), new Vector3(0.05f, 2f, 0.05f), paintedMetal), paintedMetal);
        float Board(int i) => 0.22f + i * 0.58f;
        for (var i = 0; i < 4; i++)
            Surface(Box($"Shelf_Board_{i + 1}", shelf, new Vector3(-3f, Board(i) - 0.02f, -5.675f), new Vector3(2.45f, 0.04f, 0.5f), paintedMetal), paintedMetal, 1f);
        Drop(Model("alice_military_backpack_-_argentinean_army", "Gear_Backpack", shelf, 0.48f), -3.55f, Board(1), -5.68f);
        Drop(Model("first_aid_kit", "Gear_FirstAidKit", shelf, 0.3f, 3, 180f), -2.5f, Board(1), -5.68f);
        Drop(Model("gas_mask_and_helmet", "Gear_GasMask", shelf, 0.42f, 3, 180f), -3.5f, Board(2), -5.68f);
        Drop(Model("vintage_binocular", "Gear_Binocular", shelf, 0.2f, 3, 180f), -2.75f, Board(2), -5.68f);
        Drop(Model("weathered_gun_scope", "Gear_Scope", shelf, 0.32f, 3, 90f), -2.2f, Board(2), -5.68f);
        Drop(Model("military_armor_3d_model", "Gear_Armor", shelf, 0.6f, 1, 180f), -3f, Board(3), -5.68f);
        Drop(Model("dirty_boots_low_poly", "Gear_Boots", shelf, 0.32f, 1, 180f), -3.5f, Board(0), -5.68f);
        Drop(Model("enamel_mugs_pack", "Gear_Mugs", shelf, 0.42f, 3, 180f), -2.5f, Board(0), -5.68f);

        // Gap at x 4.5..6 keeps the range reachable on foot.
        var counter = new GameObject("ShootingCounter").transform;
        counter.SetParent(props, false);
        Surface(Box("Counter_Base", counter, new Vector3(-0.75f, 0.47f, 2f), new Vector3(10.5f, 0.94f, 0.4f), paintedMetal), paintedMetal);
        Surface(Box("Counter_Top", counter, new Vector3(-0.75f, 0.97f, 2f), new Vector3(10.6f, 0.06f, 0.6f), plywood), plywood, 1.5f);
        foreach (var x in new[] { -2f, 2f })
            Surface(Box($"Lane_Divider_{(x < 0 ? "L" : "R")}", counter, new Vector3(x, 1.5f, 2.2f), new Vector3(0.05f, 1f, 0.8f), plywood), plywood, 1.5f);

        var targets = new GameObject("TargetStands").transform;
        targets.SetParent(props, false);
        Drop(Model("shooting_target", "SteelTarget_West", targets, 1.5f, 1, 180f), -5f, 0f, 9.2f);
        Drop(Model("shooting_target", "SteelTarget_East", targets, 1.5f, 1, 180f), 5f, 0f, 9.2f);

        var cover = new GameObject("Sandbags").transform;
        cover.SetParent(props, false);
        foreach (var (x, z, yaw) in new[] { (-1.5f, 7.4f, 0f), (1.5f, 7.4f, 20f), (-4.6f, 7.4f, 10f), (4.6f, 7.4f, 0f), (-5.3f, 4f, 90f), (-5.3f, 5f, 80f), (5.3f, 4f, 90f) })
            Drop(Model("military_sandbag_barrier_free_low_poly", $"Sandbag_{x:0.#}_{z:0.#}", cover, 0.6f, 1, yaw), x, 0f, z);

        var neon = new GameObject("NeonStrips").transform;
        neon.SetParent(props, false);
        Box("Neon_West", neon, new Vector3(-5.994f, 2.9f, 2f), new Vector3(0.012f, 0.015f, 15f), Neon);
        Box("Neon_East", neon, new Vector3(5.994f, 2.9f, 2f), new Vector3(0.012f, 0.015f, 15f), Neon);
        Box("Neon_Counter", neon, new Vector3(-0.75f, 0.9f, 1.795f), new Vector3(10.4f, 0.012f, 0.01f), Neon);
    }

    [MenuItem("GunRange/Lab 7 - Interactions")]
    public static void Lab7()
    {
        AddInteractionLayer(1, "RifleSocket");
        if (Object.FindAnyObjectByType<XRInteractionManager>() == null)
            new GameObject("XR Interaction Manager").AddComponent<XRInteractionManager>();

        foreach (var nf in Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>().GetComponentsInChildren<NearFarInteractor>(true))
        {
            nf.allowHoveredActivate = true;
            PrefabUtility.RecordPrefabInstancePropertyModifications(nf);
        }

        var direct = Root("Lab7_DirectGrab");
        var rifleLayers = InteractionLayerMask.GetMask("Default", "RifleSocket");
        var defaultLayer = InteractionLayerMask.GetMask("Default");
        var onSide = Quaternion.Euler(0f, 0f, 90f);
        const float metalTop = 0.752f;
        const float woodTop = 0.752f;

        // Muzzles point along the holder's +Z, so the hand-held forward direction is right.
        var rifle = Model("colt_m4", "Grab_Rifle", direct, 0.9f, 2, -90f, r => r.name != "Object_75" && r.name != "Object_141");
        Grabbable(rifle, 3.2f, rifleLayers, GripOf(rifle, "Object_64"));

        var pistol = Model("pistol_9mm", "Grab_Pistol", direct, 0.2f, 2, -90f);
        Grabbable(pistol, 0.9f, defaultLayer, GripOf(pistol, "Cube.003"));
        Drop(pistol, 5.74f, woodTop, -3.0f, onSide);

        var mag = Model("magpul_ak_pmag_7.62x39", "Grab_Magazine", direct, 0.2f, 3, 0f, r => r.name.Contains("black"));
        Grabbable(mag, 0.3f, defaultLayer, ModelBounds(mag).center);
        Drop(mag, 5.65f, metalTop, -1f, onSide);

        var ammo = Model("ammo_box", "Grab_AmmoBox", direct, 0.25f, 3, 90f);
        Grabbable(ammo, 1.2f, defaultLayer, ModelBounds(ammo).center);
        Drop(ammo, 5.8f, woodTop, -2.15f);

        var helmet = Model("altyn_helmet", "Grab_Helmet", direct, 0.25f, 3, 90f);
        Grabbable(helmet, 1.4f, defaultLayer, ModelBounds(helmet).center);
        Drop(helmet, 5.72f, woodTop, -2.55f);

        var radio = Model("iskra-unitra_rm_312_radio", "Grab_Radio", direct, 0.2f, 3, -90f);
        Grabbable(radio, 0.7f, defaultLayer, ModelBounds(radio).center);
        Drop(radio, 5.88f, metalTop, -0.4f);

        var grenade = Model("mk2_grenade", "Grab_Grenade", direct, 0.12f);
        Grabbable(grenade, 0.4f, defaultLayer, ModelBounds(grenade).center);
        Drop(grenade, 5.57f, woodTop, -2.2f);

        var knife = Model("combat_knife", "Grab_Knife", direct, 0.3f, 3, -90f);
        Grabbable(knife, 0.3f, defaultLayer, ModelBounds(knife).center);
        Drop(knife, 5.57f, woodTop, -3.0f);

        BuildRayTargets();
        BuildSocket();
        ConfigureUrpForQuest();
        Save();
    }

    static void AddInteractionLayer(int index, string name)
    {
        var so = new SerializedObject(AssetDatabase.LoadMainAssetAtPath("Assets/XRI/Settings/Resources/InteractionLayerSettings.asset"));
        so.FindProperty("m_LayerNames").GetArrayElementAtIndex(index).stringValue = name;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static Vector3 GripOf(GameObject holder, string rendererPrefix)
    {
        return holder.GetComponentsInChildren<Renderer>().First(r => r.name.StartsWith(rendererPrefix)).bounds.center;
    }

    static void Grabbable(GameObject go, float mass, int layers, Vector3 grip)
    {
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = mass;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        var grab = go.AddComponent<XRGrabInteractable>();
        grab.interactionLayers = layers;
        var attach = new GameObject("Grip_Attach").transform;
        attach.SetParent(go.transform, false);
        attach.localPosition = grip;
        grab.attachTransform = attach;
    }

    static void BuildRayTargets()
    {
        var root = Root("Lab7_RayTargets");
        Material idle = null, hit = null;
        foreach (var (name, x) in new[] { ("RayTarget_Left", -3f), ("RayTarget_Center", 0f), ("RayTarget_Right", 3f) })
        {
            var target = Drop(Model("shooting_range_target_remastered", name, root, 1.8f, 1, 180f), x, 0f, 8.5f);
            if (idle == null)
            {
                idle = target.GetComponentInChildren<Renderer>().sharedMaterial;
                hit = Tinted(idle, "M_RayTarget_Hit", new Color(0.35f, 1f, 0.4f), new Color(0.05f, 0.5f, 0.12f));
            }
            Activatable(target, idle, hit);
        }

        var spot = new GameObject("SpotLight_RangeToggle").AddComponent<Light>();
        spot.transform.SetParent(root, false);
        var spotPos = new Vector3(1.5f, 2.75f, 5.5f);
        spot.transform.SetPositionAndRotation(spotPos, Quaternion.LookRotation(new Vector3(0f, 1.2f, 8.5f) - spotPos));
        spot.type = LightType.Spot;
        spot.lightmapBakeType = LightmapBakeType.Realtime;
        spot.color = new Color(1f, 0.85f, 0.6f);
        spot.intensity = 4f;
        spot.range = 7f;
        spot.spotAngle = 55f;
        spot.shadows = LightShadows.None;

        var off = M("M_Button_Off", new Color(0.3f, 0.05f, 0.05f), 0f, 0.8f);
        var on = M("M_Button_On", new Color(0.9f, 0.7f, 0.1f), 0f, 0.8f, new Color(1f, 0.8f, 0.2f));
        Cyl("RayButton_Base", root, new Vector3(-1f, 1.02f, 1.85f), 0.22f, 0.04f, Steel);
        var button = Cyl("RayButton_RangeLight", root, new Vector3(-1f, 1.06f, 1.85f), 0.16f, 0.05f, on);
        var active = Activatable(button, off, on);
        active.lights = new[] { spot };
        active.isActive = true;
    }

    static RayActivatable Activatable(GameObject go, Material idle, Material hit)
    {
        var a = go.AddComponent<RayActivatable>();
        a.targetRenderer = go.GetComponentInChildren<Renderer>();
        a.idleMaterial = idle;
        a.activeMaterial = hit;
        a.lights = new Light[0];
        return a;
    }

    static void BuildSocket()
    {
        var root = Root("Lab7_Socket");
        var ghost = Transparent(M("M_Socket_Hologram", new Color(1f, 0.75f, 0.45f, 0.3f), 0f, 0.5f, new Color(0.45f, 0.3f, 0.12f)));
        var deny = Transparent(M("M_Socket_Deny", new Color(1f, 0.15f, 0.1f, 0.35f), 0f, 0.5f, new Color(0.6f, 0.05f, 0.03f)));

        // The rifle stands muzzle-up in the rack's free middle slot, butt on the rack's base.
        var rifle = GameObject.Find("Grab_Rifle");
        var box = rifle.GetComponent<BoxCollider>();
        var grip = rifle.GetComponent<XRGrabInteractable>().attachTransform.localPosition;
        var rack = GameObject.Find("WeaponRack").GetComponent<BoxCollider>();
        var slot = rack.bounds.center;
        const float buttRest = 0.1f;

        var go = new GameObject("Socket_WeaponRack");
        go.transform.SetParent(root, false);
        var clear = -5.97f + box.center.y + box.size.y / 2f - grip.y; // top of the rifle stops short of the wall
        go.transform.SetPositionAndRotation(new Vector3(clear, buttRest + grip.z - (box.center.z - box.size.z / 2f), slot.z), Quaternion.LookRotation(Vector3.up, Vector3.left));
        var trigger = go.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 0.25f;

        // Low-poly silhouette in the rifle's own space, offset so its grip sits on the socket.
        var hint = new GameObject("Socket_Hint_RifleGhost");
        hint.transform.SetParent(go.transform, false);
        hint.transform.localPosition = -grip;
        var top = box.center.y + box.size.y / 2f;
        Box("Ghost_Body", hint.transform, new Vector3(0f, top - 0.05f, box.center.z), new Vector3(0.04f, 0.08f, box.size.z), ghost);
        Box("Ghost_Mag", hint.transform, new Vector3(0f, top - 0.16f, grip.z + 0.14f), new Vector3(0.03f, 0.18f, 0.06f), ghost);
        Box("Ghost_Grip", hint.transform, new Vector3(0f, grip.y, grip.z), new Vector3(0.03f, 0.1f, 0.04f), ghost);
        foreach (var c in hint.GetComponentsInChildren<Collider>())
            Object.DestroyImmediate(c);
        hint.SetActive(false); // the rifle starts in the socket; the hint appears once it is taken

        var frame = Box("Socket_Glow_Frame", root, new Vector3(-5.994f, 0.55f, slot.z), new Vector3(0.012f, 0.9f, 0.012f), Neon);
        Object.DestroyImmediate(frame.GetComponent<Collider>());

        rifle.transform.SetPositionAndRotation(go.transform.position - go.transform.rotation * grip, go.transform.rotation);

        var socket = go.AddComponent<XRSocketInteractor>();
        socket.startingSelectedInteractable = rifle.GetComponent<XRGrabInteractable>();
        socket.interactionLayers = InteractionLayerMask.GetMask("RifleSocket");
        socket.showInteractableHoverMeshes = true;
        socket.interactableHoverMeshMaterial = ghost;
        socket.interactableCantHoverMeshMaterial = deny;
        UnityEventTools.AddBoolPersistentListener(socket.selectEntered, hint.SetActive, false);
        UnityEventTools.AddBoolPersistentListener(socket.selectExited, hint.SetActive, true);
    }

    static void ConfigureUrpForQuest()
    {
        var asset = (UniversalRenderPipelineAsset)QualitySettings.GetRenderPipelineAssetAt(QualitySettings.GetQualityLevel());
        var so = new SerializedObject(asset);
        // One per-pixel realtime spot (the toggled range light); everything else is baked.
        so.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.PerPixel;
        so.FindProperty("m_AdditionalLightsPerObjectLimit").intValue = 1;
        so.FindProperty("m_ShadowDistance").floatValue = 15f;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    [MenuItem("GunRange/Lab 8 - Locomotion")]
    public static void Lab8()
    {
        var root = Root("Lab8_Teleport");
        var padMat = Transparent(M("M_Teleport_Area", new Color(1f, 0.85f, 0.6f, 0.05f), 0f, 0f, Color.black));
        var anchorMat = Transparent(M("M_Teleport_Anchor", new Color(1f, 0.85f, 0.6f, 0.08f), 0f, 0f, Color.black));
        var lineMat = Transparent(M("M_Teleport_Line", new Color(1f, 0.82f, 0.55f, 0.6f), 0f, 0f, new Color(0.35f, 0.26f, 0.15f)));
        var reticle = AssetDatabase.LoadAssetAtPath<GameObject>(ReticlePath);
        var layer = InteractionLayerMask.GetMask("Teleport");

        foreach (var (name, pos, size) in new[]
        {
            ("TP_Area_Center", new Vector3(0f, 0.01f, -2f), new Vector3(2.5f, 0.02f, 2.5f)),
            ("TP_Area_WeaponRack", new Vector3(-4.6f, 0.01f, -2.2f), new Vector3(1.4f, 0.02f, 2f)),
            ("TP_Area_WorkTable", new Vector3(4.4f, 0.01f, -1.7f), new Vector3(1.4f, 0.02f, 3f)),
            ("TP_Area_Crates", new Vector3(3.8f, 0.01f, -4.2f), new Vector3(1.6f, 0.02f, 1.2f)),
            ("TP_Area_PatchBoard", new Vector3(-0.4f, 0.01f, -4.6f), new Vector3(1.4f, 0.02f, 1.2f)),
            ("TP_Area_ShootingLine", new Vector3(0f, 0.01f, 1f), new Vector3(8f, 0.02f, 1.2f)),
        })
        {
            var pad = Box(name, root, pos, size, padMat);
            pad.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            MarkerOutline(name, root, pos, size.x, size.z, lineMat);
            var area = pad.AddComponent<TeleportationArea>();
            area.interactionLayers = layer;
            area.customReticle = reticle;
        }

        foreach (var (name, pos, yaw) in new[]
        {
            ("TP_Anchor_RangeMid", new Vector3(0f, 0.01f, 5f), 0f),
            ("TP_Anchor_TargetCheck", new Vector3(3f, 0.01f, 6.5f), 0f),
        })
        {
            var pad = Cyl(name, root, pos, 1f, 0.02f, anchorMat, new Vector3(0f, yaw, 0f));
            pad.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            MarkerOutline(name, root, pos, 1f, 1f, lineMat);
            var arrow = Box("Anchor_Direction", pad.transform, new Vector3(0f, 1.2f, 0.3f), new Vector3(0.05f, 0.2f, 0.4f), lineMat);
            arrow.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Object.DestroyImmediate(arrow.GetComponent<Collider>());
            var anchor = pad.AddComponent<TeleportationAnchor>();
            anchor.interactionLayers = layer;
            anchor.customReticle = reticle;
            anchor.teleportAnchorTransform = pad.transform;
            anchor.matchOrientation = MatchOrientation.TargetUpAndForward;
        }

        var turn = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>().GetComponentInChildren<SnapTurnProvider>(true);
        var setting = turn.GetComponent<SnapTurnAngleSetting>();
        if (setting == null)
            setting = turn.gameObject.AddComponent<SnapTurnAngleSetting>();
        setting.turnAngle = SnapTurnAngleSetting.Angle.Deg45;
        setting.Apply();
        PrefabUtility.RecordPrefabInstancePropertyModifications(turn);
        Save();
    }

    [MenuItem("GunRange/Lab 9 - Lighting")]
    public static void Lab9()
    {
        var root = Root("Lab9_Lighting");

        var sun = new GameObject("DirectionalLight_Sun").AddComponent<Light>();
        sun.transform.SetParent(root, false);
        sun.transform.rotation = Quaternion.Euler(65f, 25f, 0f);
        sun.type = LightType.Directional;
        sun.lightmapBakeType = LightmapBakeType.Mixed;
        sun.color = new Color(1f, 0.95f, 0.84f);
        sun.intensity = 1.3f;
        sun.shadows = LightShadows.Hard;
        sun.shadowStrength = 0.9f;
        RenderSettings.sun = sun;

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.2f, 0.21f, 0.24f);

        var warm = new Color(1f, 0.94f, 0.86f);
        var lampSource = Compressed(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/lamp.glb").GetComponentInChildren<Renderer>().sharedMaterial);
        var lampMat = Tinted(lampSource, "M_Lamp_Glow", Color.white, new Color(1f, 0.9f, 0.72f));
        var sconceMat = M("M_Emissive_Lamp", new Color(1f, 0.95f, 0.85f), 0f, 0.5f, new Color(1f, 0.92f, 0.78f));

        GameObject Lamp(string name, float x, float z)
        {
            var lamp = Model("lamp", name, root, 0.7f, 1, 0f, null, false);
            Drop(lamp, x, 2.8f, z);
            foreach (var r in lamp.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = lampMat;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            foreach (var t in lamp.GetComponentsInChildren<Transform>(true))
                MarkStatic(t.gameObject);
            return lamp;
        }

        foreach (var (name, x, z, range, intensity) in new[]
        {
            ("PointLight_Ceiling_ArmoryWest", -3.5f, -3f, 8f, 3.8f),
            ("PointLight_Ceiling_ArmoryEast", 3.5f, -3f, 8f, 3.8f),
            ("PointLight_Ceiling_ShootingLine", 0f, 1f, 8f, 3.6f),
            ("PointLight_Ceiling_Range", 0f, 6.5f, 11f, 6.5f),
            ("PointLight_Ceiling_RangeWest", -3.8f, 7f, 7f, 4f),
            ("PointLight_Ceiling_RangeEast", 3.8f, 7f, 7f, 4f),
        })
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.position = new Vector3(x, 2.72f, z);
            l.type = LightType.Point;
            l.lightmapBakeType = LightmapBakeType.Baked;
            l.color = warm;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.Soft;
            Lamp("Lamp_" + name.Substring(name.LastIndexOf('_') + 1), x, z);
        }

        var sconce = new GameObject("PointLight_WallSconce_East").AddComponent<Light>();
        sconce.transform.SetParent(root, false);
        sconce.transform.position = new Vector3(5.75f, 2.2f, 0.5f);
        sconce.type = LightType.Point;
        sconce.lightmapBakeType = LightmapBakeType.Baked;
        sconce.color = warm;
        sconce.range = 4f;
        sconce.intensity = 1.2f;
        sconce.shadows = LightShadows.Soft;
        var fixture = Box("Lamp_Sconce", sconce.transform, Vector3.zero, new Vector3(0.08f, 0.25f, 0.2f), sconceMat);
        fixture.transform.position = new Vector3(5.96f, 2.2f, 0.5f);
        Object.DestroyImmediate(fixture.GetComponent<Collider>());
        MarkStatic(fixture);

        foreach (var (name, x, z, target, range, intensity, angle) in new[]
        {
            ("SpotLight_WeaponRack", -3.4f, -2f, new Vector3(-5.8f, 1f, -2f), 6f, 6f, 60f),
            ("SpotLight_WorkTable", 3.4f, -2f, new Vector3(5.6f, 0.75f, -1.8f), 5f, 6f, 70f),
            ("SpotLight_Targets", -1.5f, 5.5f, new Vector3(0f, 1.2f, 8.5f), 7f, 6f, 70f),
        })
        {
            var pos = new Vector3(x, 2.72f, z);
            var s = new GameObject(name).AddComponent<Light>();
            s.transform.SetParent(root, false);
            s.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(target - pos));
            s.type = LightType.Spot;
            s.lightmapBakeType = LightmapBakeType.Baked;
            s.color = new Color(1f, 0.96f, 0.9f);
            s.range = range;
            s.intensity = intensity;
            s.spotAngle = angle;
            s.innerSpotAngle = angle * 0.6f;
            s.shadows = LightShadows.Soft;
            Lamp("Lamp_" + name.Substring(name.LastIndexOf('_') + 1), x, z);
        }
        Lamp("Lamp_RangeToggle", 1.5f, 5.5f);

        // Mixed: the patches are too small for lightmaps and light probes would miss a beam this narrow.
        var boardPos = new Vector3(-0.3f, 2.72f, -4.9f);
        var boardSpot = new GameObject("SpotLight_PatchBoard").AddComponent<Light>();
        boardSpot.transform.SetParent(root, false);
        boardSpot.transform.SetPositionAndRotation(boardPos, Quaternion.LookRotation(new Vector3(-0.3f, 1.55f, -5.97f) - boardPos));
        boardSpot.type = LightType.Spot;
        boardSpot.lightmapBakeType = LightmapBakeType.Mixed;
        boardSpot.color = new Color(1f, 0.97f, 0.92f);
        boardSpot.range = 3.5f;
        boardSpot.intensity = 5f;
        boardSpot.spotAngle = 70f;
        boardSpot.innerSpotAngle = 45f;
        boardSpot.shadows = LightShadows.None;
        Lamp("Lamp_PatchBoard", -0.3f, -4.9f);

        var probes = new GameObject("LightProbeGroup_Room").AddComponent<LightProbeGroup>();
        probes.transform.SetParent(root, false);
        probes.probePositions = (
            from y in new[] { 0.6f, 2.4f }
            from z in new[] { -4.5f, -1f, 1f, 3f, 6.5f }
            from x in new[] { -5f, 0f, 5f }
            select new Vector3(x, y, z)).ToArray();

        var probe = new GameObject("ReflectionProbe_Room").AddComponent<ReflectionProbe>();
        probe.transform.SetParent(root, false);
        probe.transform.position = new Vector3(0f, 1.7f, 2f);
        probe.mode = ReflectionProbeMode.Baked;
        probe.size = new Vector3(12f, 3.5f, 16f);
        probe.resolution = 128;

        foreach (var n in new[] { "GunRange_Room", "GunRange_Props" })
            foreach (var t in GameObject.Find(n).GetComponentsInChildren<Transform>(true))
                MarkStatic(t.gameObject);
        // Glass must let the sun through in the bake as well.
        GameObjectUtility.SetStaticEditorFlags(GameObject.Find("Skylight_Glass"), StaticEditorFlags.BatchingStatic);
        // ponytail: imported models have no lightmap UVs, so they contribute GI but receive it from light probes.
        foreach (var r in GameObject.Find("GunRange_Props").GetComponentsInChildren<MeshRenderer>(true).Concat(root.GetComponentsInChildren<MeshRenderer>(true)))
            if (r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null && !mf.sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord1))
                r.receiveGI = ReceiveGI.LightProbes;

        const string settingsPath = "Assets/Settings/GunRange_Lighting.lighting";
        var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(settingsPath);
        if (settings == null)
        {
            settings = new LightingSettings { name = "GunRange_Lighting" };
            AssetDatabase.CreateAsset(settings, settingsPath);
        }
        settings.realtimeGI = false;
        settings.bakedGI = true;
        // Subtractive would darken every sun-facing surface inside this closed, lamp-lit room.
        settings.mixedBakeMode = MixedLightingMode.IndirectOnly;
        settings.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
        settings.lightmapResolution = 16f;
        settings.lightmapPadding = 2;
        settings.lightmapMaxSize = 1024;
        settings.lightmapCompression = LightmapCompression.NormalQuality;
        settings.directionalityMode = LightmapsMode.NonDirectional;
        settings.ao = true;
        settings.aoMaxDistance = 1f;
        settings.maxBounces = 2;
        settings.directSampleCount = 32;
        settings.indirectSampleCount = 256;
        settings.environmentSampleCount = 128;
        Lightmapping.lightingSettings = settings;
        // The scene keeps the old directional mode otherwise, which blows out lightmaps baked without direction maps.
        LightmapSettings.lightmapsMode = LightmapsMode.NonDirectional;
        EditorUtility.SetDirty(settings);
        Save();
    }

    // Generate Lighting captures this probe before the lightmaps apply and blows it out, so it is baked separately.
    [MenuItem("GunRange/Lab 9 - Bake Reflection Probe (after Generate Lighting)")]
    public static void BakeRoomProbe()
    {
        const string path = "Assets/Scenes/GunRange/ReflectionProbe_Room.exr";
        var probe = GameObject.Find("ReflectionProbe_Room").GetComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Baked;
        Lightmapping.BakeReflectionProbe(probe, path);
        AssetDatabase.ImportAsset(path);
        probe.mode = ReflectionProbeMode.Custom;
        probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
        Save();
    }

    // In-place additions for the Moodle video requirements of labs 7-9. Run after the Lab 7/8/9 steps, then Generate Lighting.
    [MenuItem("GunRange/Labs 7-9 - Video Requirements")]
    public static void VideoRequirements()
    {
        var rig = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();

        // Lab 7: ray hover highlight and an explicit socket attach point.
        AddInteractionLayer(1, "RifleSocket");
        var targetHover = Tinted(GameObject.Find("RayTarget_Center").GetComponent<RayActivatable>().idleMaterial, "M_RayTarget_Hover", new Color(1f, 0.85f, 0.3f), new Color(0.5f, 0.35f, 0.04f));
        var buttonHover = M("M_Button_Hover", new Color(1f, 0.95f, 0.75f), 0f, 0.8f, new Color(0.9f, 0.8f, 0.45f));
        foreach (var a in Object.FindObjectsByType<RayActivatable>())
        {
            a.hoverMaterial = a.name == "RayButton_RangeLight" ? buttonHover : targetHover;
            EditorUtility.SetDirty(a);
        }
        var socket = GameObject.Find("Socket_WeaponRack").GetComponent<XRSocketInteractor>();
        if (socket.attachTransform == null)
        {
            var attach = new GameObject("Socket_Attach").transform;
            attach.SetParent(socket.transform, false);
            socket.attachTransform = attach;
            EditorUtility.SetDirty(socket);
        }

        // The rack's box encloses the rifle; on this layer it still stops the body but no longer blocks the far ray.
        GameObject.Find("WeaponRack").layer = LayerMask.NameToLayer("Ignore Raycast");

        // Lab 8: comfortable speed, a body wide enough for furniture to stop it and a step too low to climb crates.
        var move = rig.GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets.DynamicMoveProvider>(true);
        move.moveSpeed = 1.8f;
        PrefabUtility.RecordPrefabInstancePropertyModifications(move);
        var body = rig.GetComponent<CharacterController>();
        body.radius = 0.25f;
        body.stepOffset = 0.2f;
        PrefabUtility.RecordPrefabInstancePropertyModifications(body);
        if (rig.GetComponent<BodyIgnoresGrabbables>() == null)
            rig.gameObject.AddComponent<BodyIgnoresGrabbables>();

        // Lab 9: the lamp no longer reaches the south-east corner, so a carried prop visibly darkens there.
        GameObject.Find("PointLight_Ceiling_ArmoryEast").GetComponent<Light>().range = 3.5f;

        var lighting = GameObject.Find("Lab9_Lighting").transform;
        var old = lighting.Find("LightProbeGroup_Room");
        if (old != null)
            Object.DestroyImmediate(old.gameObject);
        Probes(lighting, "LightProbes_Armory", new[]
        {
            V(-5f, .9f, -5f), V(-4.9f, .9f, -2.1f), V(-4.8f, .9f, -.5f), V(-4.8f, .9f, 1.2f), V(-2.5f, .9f, -4.6f), V(-2.5f, .9f, -1.5f),
            V(0f, .9f, -4.4f), V(0f, .9f, -2f), V(0f, .9f, 1f), V(2.5f, .9f, -1.5f), V(2.6f, .9f, -4.4f), V(2.5f, .9f, 1f),
            V(5.1f, .9f, -2.5f), V(5.1f, .9f, -.6f), V(5.2f, .9f, 1.2f),
            V(3.2f, .9f, -3.6f), V(4f, .9f, -4.6f), V(4.9f, 1f, -5.2f), // the edge of the dark corner
            V(0f, .25f, -2f), V(4.4f, .25f, -4.4f),
            V(-4.5f, 2.4f, -4.5f), V(-4.5f, 2.4f, -2f), V(-4.5f, 2.4f, .5f), V(0f, 2.4f, -4.5f), V(0f, 2.4f, -2f),
            V(0f, 2.4f, .8f), V(2f, 2.4f, -3f), V(4.5f, 2.4f, -4.6f), V(4.5f, 2.4f, -1.5f), V(4.5f, 2.4f, .8f),
        });
        Probes(lighting, "LightProbes_Range", new[]
        {
            V(-5f, .9f, 2.8f), V(-2.8f, .9f, 2.8f), V(0f, .9f, 2.8f), V(2.8f, .9f, 2.8f), V(5f, .9f, 2.8f),
            V(-3.4f, .9f, 5f), V(0f, .9f, 5.5f), V(3.4f, .9f, 5f), V(-5f, .9f, 6.2f), V(5f, .9f, 6f),
            V(-4.2f, .9f, 8.6f), V(-1.5f, .9f, 8.7f), V(1.5f, .9f, 8.7f), V(4.2f, .9f, 8.6f),
            V(-4.5f, 2.4f, 3f), V(0f, 2.4f, 3f), V(4.5f, 2.4f, 3f), V(-4.5f, 2.4f, 6f), V(0f, 2.4f, 5f),
            V(4.5f, 2.4f, 6f), V(-4.5f, 2.4f, 9f), V(0f, 2.4f, 9f), V(4.5f, 2.4f, 9f),
        });
        Save();
    }

    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    static void Probes(Transform parent, string name, Vector3[] positions)
    {
        var existing = parent.Find(name);
        var group = existing != null ? existing.GetComponent<LightProbeGroup>() : new GameObject(name).AddComponent<LightProbeGroup>();
        group.transform.SetParent(parent, false);
        group.probePositions = positions;
    }

    // Thin floor line around a teleport marker. No colliders, so the teleport ray only ever hits the pad.
    static void MarkerOutline(string name, Transform root, Vector3 center, float sizeX, float sizeZ, Material m)
    {
        const float width = 0.025f, y = 0.0215f;
        var outline = new GameObject(name + "_Outline").transform;
        outline.SetParent(root, false);
        foreach (var (side, x, z, sx, sz) in new[]
        {
            ("West", -sizeX / 2f, 0f, width, sizeZ),
            ("East", sizeX / 2f, 0f, width, sizeZ),
            ("South", 0f, -sizeZ / 2f, sizeX, width),
            ("North", 0f, sizeZ / 2f, sizeX, width),
        })
        {
            var line = Box(side, outline, new Vector3(center.x + x, y, center.z + z), new Vector3(sx, 0.002f, sz), m);
            line.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            Object.DestroyImmediate(line.GetComponent<Collider>());
        }
    }

    static void MarkStatic(GameObject go)
    {
        GameObjectUtility.SetStaticEditorFlags(go,
            StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic |
            StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic |
            StaticEditorFlags.ReflectionProbeStatic);
    }

    const string ClickPath = "Assets/VRTemplateAssets/Audio/Button_22_click.wav";
    static readonly Color PanelColor = new Color(0.1f, 0.1f, 0.15f, 0.95f);

    [MenuItem("GunRange/Lab 10 - Audio")]
    public static void Lab10()
    {
        var root = Root("Lab10_Audio");
        // Quest import settings: mono Vorbis, load type by clip length.
        var ambientClip = ImportAudio("Assets/Audio/Ambient_RoomTone.wav", AudioClipLoadType.Streaming, 0.7f);
        var radioClip = ImportAudio("Assets/Audio/Radio_Chatter.wav", AudioClipLoadType.CompressedInMemory, 0.8f);
        var fanClip = ImportAudio("Assets/Audio/Fan_ExhaustLoop.wav", AudioClipLoadType.CompressedInMemory, 0.8f);
        ImportAudio(ClickPath, AudioClipLoadType.DecompressOnLoad, 0.9f);

        // 2D: the room tone has no position, so it must not pan or fade as the player moves.
        var ambient = new GameObject("Audio_Ambient_RoomTone").AddComponent<AudioSource>();
        ambient.transform.SetParent(root, false);
        Loop(ambient, ambientClip, 0.35f);
        ambient.spatialBlend = 0f;

        // The radio can be carried, so its sound moves with it; the fan sits at the far end of the range.
        PointSource(GameObject.Find("Grab_Radio"), radioClip, 0.8f, 1.5f, 12f);
        var fan = Cyl("Vent_ExhaustFan", root, new Vector3(-4.5f, 2.8f, 9.95f), 0.6f, 0.1f, Steel, new Vector3(90f, 0f, 0f));
        PointSource(fan, fanClip, 0.9f, 2f, 15f);

        var reverb = new GameObject("AudioReverbZone_Room").AddComponent<AudioReverbZone>();
        reverb.transform.SetParent(root, false);
        reverb.transform.localPosition = new Vector3(0f, 1.7f, 2f);
        reverb.minDistance = 8f;
        reverb.maxDistance = 11f;
        reverb.reverbPreset = AudioReverbPreset.Room;
        Save();
    }

    static AudioClip ImportAudio(string path, AudioClipLoadType loadType, float quality)
    {
        var importer = (AudioImporter)AssetImporter.GetAtPath(path);
        importer.forceToMono = true;
        var settings = importer.defaultSampleSettings;
        settings.loadType = loadType;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = quality;
        importer.defaultSampleSettings = settings;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }

    static void Loop(AudioSource source, AudioClip clip, float volume)
    {
        source.clip = clip;
        source.loop = true;
        source.playOnAwake = true;
        source.volume = volume;
    }

    static void PointSource(GameObject go, AudioClip clip, float volume, float minDistance, float maxDistance)
    {
        if (!go.TryGetComponent(out AudioSource source))
            source = go.AddComponent<AudioSource>();
        Loop(source, clip, volume);
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.minDistance = minDistance;
        source.maxDistance = maxDistance;
        source.dopplerLevel = 1f;
        source.spread = 0f;
        source.reverbZoneMix = 1f;
    }

    [MenuItem("GunRange/Lab 11 - VR UI")]
    public static void Lab11()
    {
        var root = Root("Lab11_UI");
        var events = new GameObject("EventSystem", typeof(EventSystem), typeof(XRUIInputModule));
        events.transform.SetParent(root, false);
        var module = events.GetComponent<XRUIInputModule>();
        // Only controller rays press buttons: the simulator uses the mouse to look around.
        module.enableMouseInput = false;
        module.enableTouchInput = false;

        // 800x600 at scale 0.001 = 80x60 cm, at eye level 2 m in front of the start point.
        var main = WorldCanvas("Canvas_MainMenu", root, new Vector3(0f, 1.5f, 0f), 0f, new Vector2(800f, 600f));
        var mainPanel = main.gameObject.AddComponent<InfoPanel>();
        var menu = root.gameObject.AddComponent<VRMenu>();
        var locomotion = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>().transform.Find("Locomotion").gameObject;
        SetRefs(menu, ("mainMenu", main.gameObject), ("locomotion", locomotion));

        Label(main, "Title", "Віртуальний тур", 60f, FontStyles.Bold, new Vector2(0f, 225f), new Vector2(760f, 80f));
        Label(main, "Subtitle", "Збройова кімната та тир", 40f, FontStyles.Normal, new Vector2(0f, 155f), new Vector2(760f, 55f));
        var start = UIButton(main, "Button_Start", "Почати", new Vector2(0f, 40f), new Vector2(420f, 90f), mainPanel);
        UnityEventTools.AddVoidPersistentListener(start.onClick, menu.StartTour);
        var info = UIButton(main, "Button_Info", "Інфо", new Vector2(0f, -70f), new Vector2(420f, 90f), mainPanel);
        UnityEventTools.AddVoidPersistentListener(info.onClick, mainPanel.Open);
        var exit = UIButton(main, "Button_Exit", "Вихід", new Vector2(0f, -180f), new Vector2(420f, 90f), mainPanel);
        UnityEventTools.AddVoidPersistentListener(exit.onClick, menu.Quit);
        // Drawn last so it covers the buttons while open. Opaque, or the buttons underneath show through.
        var about = UIRect("Panel_About", main, Vector2.zero, main.sizeDelta);
        about.gameObject.AddComponent<Image>().color = new Color(PanelColor.r, PanelColor.g, PanelColor.b, 1f);
        InfoContent(about, "Про проєкт",
            "VR-тренажер «Збройова кімната та тир».\nЗбройова: зброя, спорядження, стійка-сокет для автомата. Тир: мішені, що реагують на промінь.\nЛівий стік — рух, правий стік — телепорт і поворот, хват — взяти предмет, курок — дія.",
            mainPanel, 52f, 30f);
        about.gameObject.SetActive(false);
        SetRefs(mainPanel, ("panel", about.gameObject), ("clickSound", ClickSource(main.gameObject, 0f)));

        var station = InfoStationPrefab();
        InfoStation(station, root, "InfoStation_Armory", new Vector3(-5.96f, 1.2f, -4.2f), -90f, "Збройова кімната",
            "Тут зберігаються зброя, набої та спорядження.\nПредмети на столі можна брати, переносити й кидати.\nАвтомат повертайте на стійку: він фіксується в сокеті.\nДвері в тир — праворуч від вогневого рубежу.");
        InfoStation(station, root, "InfoStation_Range", new Vector3(5.96f, 1.2f, 3.6f), 90f, "Тир",
            "Три мішені реагують на промінь: наведіть і натисніть курок.\nКнопка на стійці вмикає прожектор над мішенями.\nПеремішуйтеся телепортом на позначені кола.\nНазад у збройову — через ці двері.");
        Save();
    }

    // Wall button that opens a panel above it. One prefab, a different text per room.
    static GameObject InfoStationPrefab()
    {
        const string path = "Assets/UI/InfoStation.prefab";
        Directory.CreateDirectory("Assets/UI");
        var root = new GameObject("InfoStation");
        var panel = root.AddComponent<InfoPanel>();
        var canvas = WorldCanvas("Canvas_Panel", root.transform, Vector3.zero, 0f, new Vector2(640f, 460f));
        canvas.localPosition = new Vector3(0f, 0.55f, 0f);
        InfoContent(canvas, "Title", "Text", panel, 44f, 28f);
        var button = WorldCanvas("Canvas_Button", root.transform, Vector3.zero, 0f, new Vector2(260f, 110f));
        var open = UIButton(button, "Button_Info", "Інфо", Vector2.zero, new Vector2(240f, 90f), panel);
        UnityEventTools.AddVoidPersistentListener(open.onClick, panel.Open);
        canvas.gameObject.SetActive(false);
        SetRefs(panel, ("panel", canvas.gameObject), ("clickSound", ClickSource(root, 1f)));
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static void InfoStation(GameObject prefab, Transform parent, string name, Vector3 pos, float yaw, string title, string text)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = name;
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        var panel = go.transform.Find("Canvas_Panel");
        panel.Find("Title").GetComponent<TextMeshProUGUI>().text = title;
        panel.Find("Text").GetComponent<TextMeshProUGUI>().text = text;
    }

    static AudioSource ClickSource(GameObject go, float spatialBlend)
    {
        var source = go.AddComponent<AudioSource>();
        source.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClickPath);
        source.playOnAwake = false;
        source.spatialBlend = spatialBlend;
        source.minDistance = 1f;
        source.maxDistance = 10f;
        return source;
    }

    // Private [SerializeField] fields are set through the serialized object, as the Inspector does.
    static void SetRefs(Object target, params (string field, Object value)[] refs)
    {
        var so = new SerializedObject(target);
        foreach (var (field, value) in refs)
            so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static RectTransform WorldCanvas(string name, Transform parent, Vector3 pos, float yaw, Vector2 size)
    {
        var go = new GameObject(name, typeof(Canvas), typeof(TrackedDeviceGraphicRaycaster));
        go.transform.SetParent(parent, false);
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;
        var rt = (RectTransform)go.transform;
        rt.sizeDelta = size;
        rt.localScale = Vector3.one * 0.001f;
        rt.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        go.AddComponent<Image>().color = PanelColor;
        return rt;
    }

    static RectTransform UIRect(string name, Transform parent, Vector2 pos, Vector2 size)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    static TextMeshProUGUI Label(Transform parent, string name, string text, float size, FontStyles style, Vector2 pos, Vector2 box)
    {
        var label = UIRect(name, parent, pos, box).gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.fontSize = size;
        label.fontStyle = style;
        label.alignment = TextAlignmentOptions.Center;
        label.color = Color.white;
        label.raycastTarget = false;
        return label;
    }

    // Color Tint feedback plus a click sound on every button.
    static Button UIButton(Transform parent, string name, string text, Vector2 pos, Vector2 size, InfoPanel panel)
    {
        var rt = UIRect(name, parent, pos, size);
        var image = rt.gameObject.AddComponent<Image>();
        var button = rt.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = new Color(0.22f, 0.26f, 0.34f);
        colors.highlightedColor = new Color(0.95f, 0.65f, 0.2f);
        colors.pressedColor = new Color(0.55f, 0.35f, 0.08f);
        colors.selectedColor = colors.normalColor;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        Label(rt, "Label", text, 40f, FontStyles.Bold, Vector2.zero, size);
        UnityEventTools.AddVoidPersistentListener(button.onClick, panel.PlayClick);
        return button;
    }

    static void InfoContent(RectTransform panel, string title, string text, InfoPanel actions, float titleSize, float textSize)
    {
        var h = panel.sizeDelta.y;
        var w = panel.sizeDelta.x;
        Label(panel, "Title", title, titleSize, FontStyles.Bold, new Vector2(0f, h / 2f - 60f), new Vector2(w - 40f, 80f));
        Label(panel, "Text", text, textSize, FontStyles.Normal, new Vector2(0f, 5f), new Vector2(w - 60f, h - 230f));
        var close = UIButton(panel, "Button_Close", "Закрити", new Vector2(0f, -h / 2f + 60f), new Vector2(260f, 80f), actions);
        UnityEventTools.AddVoidPersistentListener(close.onClick, actions.Close);
    }

    // Final project: two rooms joined by a door, interaction sounds, prefabs for repeated objects, release build settings.
    // Run after Lab 11, then Generate Lighting and "Lab 9 - Bake Reflection Probe".
    [MenuItem("GunRange/Final - VR Tour")]
    public static void FinalProject()
    {
        BuildPartition();
        AddRangeEntranceTeleport();

        var grab = ImportAudio("Assets/Audio/Grab_Thump.wav", AudioClipLoadType.DecompressOnLoad, 0.9f);
        var ping = ImportAudio("Assets/Audio/Target_Ping.wav", AudioClipLoadType.DecompressOnLoad, 0.9f);
        foreach (var interactable in Object.FindObjectsByType<XRGrabInteractable>())
            Sounds(interactable.gameObject, grab, null);
        foreach (var target in Object.FindObjectsByType<RayActivatable>())
            Sounds(target.gameObject, ping, ping);

        PrefabRayTargets();

        var android = NamedBuildTarget.Android;
        ReleaseSettings();
        Save();
    }

    // Values from the course build instruction: unique package, release build, only the tour scene.
    [MenuItem("GunRange/Final - Release Settings")]
    static void ReleaseSettings()
    {
        var android = NamedBuildTarget.Android;
        PlayerSettings.SetApplicationIdentifier(android, "com.chnu.vrtour.babyn");
        PlayerSettings.productName = "VR Tour Babyn";
        PlayerSettings.bundleVersion = "1.0.0";
        PlayerSettings.Android.bundleVersionCode = 1;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        EditorUserBuildSettings.development = false;
        AssetDatabase.SaveAssets();
    }

    // The Character Controller stops locomotion at walls, but the camera itself can still lean or slide into them.
    [MenuItem("GunRange/Final - Head Collision")]
    public static void AddHeadCollision()
    {
        var body = Object.FindAnyObjectByType<CharacterController>();
        var head = Camera.main.transform;
        var guard = body.GetComponent<HeadCollision>();
        if (guard == null) guard = body.gameObject.AddComponent<HeadCollision>();
        SetRefs(guard, ("head", head), ("body", body));
        Save();
    }

    [MenuItem("GunRange/Final - Build APK")]
    public static void BuildFinalApk() => BuildApk(ScenePath, $"Builds/VRTour_Babyn_v{PlayerSettings.Android.bundleVersionCode}.apk");

    // Wall between the armory and the range: an open firing window above the counter and a door on the east side.
    static void BuildPartition()
    {
        var room = GameObject.Find("GunRange_Room").transform;
        var old = room.Find("Partition");
        if (old != null)
            Object.DestroyImmediate(old.gameObject);
        var partition = new GameObject("Partition").transform;
        partition.SetParent(room, false);
        // Plain concrete: a cube stretches a textured material into streaks on a 10 m wall.
        var wall = M("M_Partition_Concrete", new Color(0.5f, 0.51f, 0.48f), 0f, 0.15f);
        const float z = 2.7f, t = 0.1f;
        foreach (var (name, center, size) in new[]
        {
            ("Partition_Lower", new Vector3(-0.8f, 0.5f, z), new Vector3(10.4f, 1f, t)),
            ("Partition_Upper", new Vector3(-0.8f, 2.95f, z), new Vector3(10.4f, 1.1f, t)),
            ("Partition_WindowWest", new Vector3(-5.75f, 1.7f, z), new Vector3(0.5f, 1.4f, t)),
            ("Partition_WindowEast", new Vector3(4.15f, 1.7f, z), new Vector3(0.5f, 1.4f, t)),
            ("Partition_DoorLintel", new Vector3(5.2f, 2.85f, z), new Vector3(1.6f, 1.3f, t)),
        })
            MarkStatic(Box(name, partition, center, size, wall));
    }

    static void AddRangeEntranceTeleport()
    {
        var root = GameObject.Find("Lab8_Teleport").transform;
        const string name = "TP_Area_RangeEntrance";
        foreach (var leftover in new[] { name, name + "_Outline" })
            if (root.Find(leftover) != null)
                Object.DestroyImmediate(root.Find(leftover).gameObject);
        var template = root.Find("TP_Area_Center");
        var pos = new Vector3(5.2f, 0.01f, 3.2f);
        var size = new Vector3(1.2f, 0.02f, 0.7f);
        var pad = Box(name, root, pos, size, template.GetComponent<Renderer>().sharedMaterial);
        pad.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        MarkerOutline(name, root, pos, size.x, size.z, root.Find("TP_Area_Center_Outline").GetComponentInChildren<Renderer>().sharedMaterial);
        var area = pad.AddComponent<TeleportationArea>();
        var reference = template.GetComponent<TeleportationArea>();
        area.interactionLayers = reference.interactionLayers;
        area.customReticle = reference.customReticle;
    }

    static void Sounds(GameObject go, AudioClip select, AudioClip activate)
    {
        if (!go.TryGetComponent(out AudioSource source))
        {
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = 1f;
            source.maxDistance = 12f;
        }
        if (!go.TryGetComponent(out InteractionSound sound))
            sound = go.AddComponent<InteractionSound>();
        var so = new SerializedObject(sound);
        so.FindProperty("selectClip").objectReferenceValue = select;
        so.FindProperty("activateClip").objectReferenceValue = activate;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // The three range targets become instances of one prefab.
    static void PrefabRayTargets()
    {
        const string path = "Assets/Prefabs/RayTarget.prefab";
        Directory.CreateDirectory("Assets/Prefabs");
        var first = GameObject.Find("RayTarget_Left");
        var prefab = PrefabUtility.SaveAsPrefabAssetAndConnect(first, path, InteractionMode.AutomatedAction);
        foreach (var name in new[] { "RayTarget_Center", "RayTarget_Right" })
        {
            var old = GameObject.Find(name);
            var copy = (GameObject)PrefabUtility.InstantiatePrefab(prefab, old.transform.parent);
            copy.name = name;
            copy.transform.SetPositionAndRotation(old.transform.position, old.transform.rotation);
            copy.transform.localScale = old.transform.localScale;
            copy.transform.SetSiblingIndex(old.transform.GetSiblingIndex());
            Object.DestroyImmediate(old);
        }
    }
}
