using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Menu SAE : monte l'animation par morceaux des unités découpées par Tools/ArtGen/unit_rig.py.
/// Pour chaque planche Assets/Sprites/Units/Rig/&lt;Unité&gt;Rig.png : découpe les morceaux, les pose sur
/// leurs articulations dans le prefab de l'unité, câble <see cref="UnitRig"/> et masque l'image fixe
/// (gardée invisible : elle ne sert plus qu'aux aperçus). Relançable.
/// </summary>
public static class UnitRigTool
{
    private const string RigFolder = "Assets/Sprites/Units/Rig/";
    private const string PrefabFolder = "Assets/Prefabs/Unit/";
    private const string RigObjectName = "Rig";
    private const string TorsoName = "Torso";
    /// <summary>Ordre des morceaux dans leur groupe : au-dessus du minimum imposé aux unités.</summary>
    private const int FirstPartOrder = 20;

    [Serializable]
    private class RigLayout
    {
        public string unit;
        public float sourceWidth, sourceHeight;
        /// <summary>Réduction appliquée à l'image avant découpe (grandes images) : 1 = taille d'origine.</summary>
        public float sourceScale = 1f;
        public RigAnim anim;
        public RigPartData[] parts;
    }

    /// <summary>Réglages d'animation propres à l'unité (NaN / vide = valeur par défaut de UnitRig).</summary>
    [Serializable]
    private class RigAnim
    {
        public string attackStyle;
        public float throwWindup = float.NaN, throwSwing = float.NaN, thrustReach = float.NaN;
        public float[] arcCenter;
        public float arcRadius = float.NaN, arcStart = float.NaN, arcEnd = float.NaN, bladeAngle = float.NaN;
    }

    [Serializable]
    private class RigPartData
    {
        public string name, role;
        public int order;
        public float x, y, w, h, pivotX, pivotY, jointX, jointY;
    }

    [MenuItem("SAE/Animer les unités découpées")]
    public static void ApplyAll()
    {
        foreach (string json in Directory.GetFiles(RigFolder, "*Rig.json"))
            Apply(Path.GetFileNameWithoutExtension(json).Replace("Rig", ""));
        AssetDatabase.SaveAssets();
    }

    public static void Apply(string unit)
    {
        string sheetPath = RigFolder + unit + "Rig.png";
        RigLayout layout = JsonUtility.FromJson<RigLayout>(File.ReadAllText(RigFolder + unit + "Rig.json"));
        string prefabPath = PrefabFolder + unit + " Variant.prefab";

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            SpriteRenderer visual = FindVisual(root);
            // Une image réduite avant découpe garde la même taille à l'écran.
            float scale = layout.sourceScale > 0f ? layout.sourceScale : 1f;
            float pixelsPerUnit = (visual.sprite != null ? visual.sprite.pixelsPerUnit : 100f) * scale;
            Slice(sheetPath, layout, pixelsPerUnit, visual.sprite != null ? visual.sprite.texture.filterMode : FilterMode.Bilinear);
            Dictionary<string, Sprite> sprites = AssetDatabase.LoadAllAssetsAtPath(sheetPath).OfType<Sprite>().ToDictionary(s => s.name);

            BuildRig(root, visual, layout, sprites, pixelsPerUnit, PivotOffset(visual.sprite));
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Debug.Log($"[SAE] {unit} : animation par morceaux câblée.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    /// <summary>L'image fixe de l'unité : premier SpriteRenderer hors de l'ancien montage.</summary>
    private static SpriteRenderer FindVisual(GameObject root)
    {
        return root.GetComponentsInChildren<SpriteRenderer>(true)
            .First(r => r.transform.parent == null || r.transform.GetComponentInParent<SortingGroup>(true) == null);
    }

    /// <summary>
    /// Écart entre le centre de l'image (référence des articulations découpées) et le pivot réel du sprite fixe,
    /// dans le repère du sprite : certains sprites sont recadrés, leur pivot n'est pas au centre de l'image.
    /// </summary>
    private static Vector2 PivotOffset(Sprite sprite)
    {
        if (sprite == null) return Vector2.zero;
        Vector2 center = new Vector2(sprite.texture.width, sprite.texture.height) / 2f;
        Vector2 pivot = sprite.rect.position + sprite.pivot;
        return (center - pivot) / sprite.pixelsPerUnit;
    }

    private static void BuildRig(GameObject root, SpriteRenderer visual, RigLayout layout, Dictionary<string, Sprite> sprites,
        float ppu, Vector2 offset)
    {
        // Ancien montage (relance) et ancienne animation image par image.
        Transform old = root.transform.Find(RigObjectName);
        if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
        Animator animator = visual.GetComponent<Animator>();
        if (animator != null) UnityEngine.Object.DestroyImmediate(animator);

        // L'image fixe reste (aperçus, sélection) mais devient invisible.
        Color hidden = visual.color;
        hidden.a = 0f;
        visual.color = hidden;

        var rig = new GameObject(RigObjectName).transform;
        rig.SetParent(root.transform, false);
        rig.localPosition = visual.transform.localPosition;
        rig.localScale = visual.transform.localScale;
        SortingGroup group = rig.gameObject.AddComponent<SortingGroup>();
        group.sortingOrder = UnitObject.UnitSortingOrder;

        RigPartData bodyData = layout.parts.First(p => p.role == nameof(RigRole.Body));
        Vector2 torsoJoint = new Vector2(bodyData.jointX, bodyData.jointY) / ppu;
        var torso = new GameObject(TorsoName).transform;
        torso.SetParent(rig, false);
        torso.localPosition = torsoJoint + offset;

        var parts = new List<RigPart> { new RigPart { role = RigRole.Torso, transform = torso } };
        foreach (RigPartData data in layout.parts)
        {
            RigRole role = (RigRole)Enum.Parse(typeof(RigRole), data.role);
            bool leg = role == RigRole.FrontLeg || role == RigRole.BackLeg;
            Transform parent = leg ? rig : torso;
            Vector2 joint = new Vector2(data.jointX, data.jointY) / ppu;

            var go = new GameObject(data.name.Substring(data.name.IndexOf('_') + 1));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = leg ? joint + offset : joint - torsoJoint;
            SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprites[data.name];
            renderer.sortingOrder = FirstPartOrder + data.order;
            parts.Add(new RigPart { role = role, transform = go.transform, renderer = renderer });
        }

        float height = layout.sourceHeight / ppu;
        UnitRig unitRig = root.GetComponent<UnitRig>();
        if (unitRig == null) unitRig = root.AddComponent<UnitRig>();
        // Bascule autour du talon arrière, au ras du sol.
        unitRig.Configure(rig, parts.ToArray(), height, new Vector2(-0.1f * height, -0.48f * height) + offset);
        ApplyAnim(unitRig, layout.anim);

        UnitAnimator unitAnimator = root.GetComponent<UnitAnimator>();
        if (unitAnimator == null) unitAnimator = root.AddComponent<UnitAnimator>();
        var serialized = new SerializedObject(unitAnimator);
        serialized.FindProperty("animator").objectReferenceValue = null;
        serialized.FindProperty("body").objectReferenceValue = visual;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ApplyAnim(UnitRig unitRig, RigAnim anim)
    {
        if (anim == null) return;
        var serialized = new SerializedObject(unitRig);
        if (!string.IsNullOrEmpty(anim.attackStyle))
            serialized.FindProperty("attackStyle").enumValueIndex = (int)Enum.Parse(typeof(AttackStyle), anim.attackStyle);
        void Set(string field, float value)
        {
            if (!float.IsNaN(value)) serialized.FindProperty(field).floatValue = value;
        }
        Set("throwWindup", anim.throwWindup);
        Set("throwSwing", anim.throwSwing);
        Set("thrustReach", anim.thrustReach);
        Set("arcRadius", anim.arcRadius);
        Set("arcStart", anim.arcStart);
        Set("arcEnd", anim.arcEnd);
        Set("bladeAngle", anim.bladeAngle);
        if (anim.arcCenter != null && anim.arcCenter.Length == 2)
            serialized.FindProperty("arcCenter").vector2Value = new Vector2(anim.arcCenter[0], anim.arcCenter[1]);
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Slice(string sheetPath, RigLayout layout, float ppu, FilterMode filter)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(sheetPath);
        if (importer == null) throw new FileNotFoundException("Planche introuvable : lancer python Tools/ArtGen/unit_rig.py", sheetPath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = ppu;
        importer.filterMode = filter;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.maxTextureSize = 4096;
        importer.SaveAndReimport();

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();
        var editCapability = provider.GetDataProvider<ISpriteFrameEditCapability>();
        if (editCapability == null)
            throw new Exception("L'importeur ne permet pas de découper la planche : opération annulée.");
        EditCapability capability = editCapability.GetEditCapability();
        if (!capability.HasCapability(EEditCapability.CreateAndDeleteSprite) || !capability.HasCapability(EEditCapability.EditPivot))
            throw new Exception("L'importeur ne permet pas de découper la planche : opération annulée.");

        Dictionary<string, SpriteRect> existing = provider.GetSpriteRects().ToDictionary(r => r.name);
        var rects = new List<SpriteRect>();
        foreach (RigPartData part in layout.parts)
        {
            SpriteRect rect = existing.TryGetValue(part.name, out SpriteRect old) ? old : new SpriteRect { name = part.name, spriteID = GUID.Generate() };
            rect.rect = new Rect(part.x, part.y, part.w, part.h);
            rect.alignment = SpriteAlignment.Custom;
            rect.pivot = new Vector2(part.pivotX, part.pivotY);
            rects.Add(rect);
        }
        provider.SetSpriteRects(rects.ToArray());
        provider.GetDataProvider<ISpriteNameFileIdDataProvider>()?
            .SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)).ToList());
        provider.Apply();
        importer.SaveAndReimport();
    }
}
