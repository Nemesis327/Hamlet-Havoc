using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>
/// Menu SAE : découpe la planche du Paladin, crée ses clips et son contrôleur, puis câble le prefab.
/// Relançable : les clips, le contrôleur et les sprites existants sont mis à jour sur place.
/// </summary>
public static class PaladinAnimationTool
{
    private const string SheetPath = "Assets/Sprites/Units/PaladinAnimations.png";
    private const string Folder = "Assets/Animations/Paladin";
    private const string ControllerPath = Folder + "/Paladin.controller";
    private const string PrefabPath = "Assets/Prefabs/Unit/Paladin Variant.prefab";

    private const int Columns = 8;
    private const int CellWidth = 298;
    private const int CellHeight = 277;
    /// <summary>Même taille à l'écran que l'image fixe (Paladin.png : 4,03 unités de haut avant l'échelle du prefab).</summary>
    private const float PixelsPerUnit = 234f / 4.03f;
    /// <summary>Centre du corps au repos, comme le pivot de l'image fixe.</summary>
    private static readonly Vector2 Pivot = new Vector2(0.5f, 120f / CellHeight);

    /// <summary>Une ligne de la planche par animation, de haut en bas ; durée de chaque image en secondes.</summary>
    private static readonly (string state, bool loop, float[] durations)[] Animations =
    {
        (UnitAnimator.Idle, true, new[] { .125f, .125f, .125f, .125f, .125f, .125f, .125f, .125f }),
        (UnitAnimator.Walk, true, new[] { .09f, .09f, .09f, .09f, .09f, .09f, .09f, .09f }),
        // Armé très court : les dégâts sont infligés au début de l'attaque.
        (UnitAnimator.Attack, false, new[] { .04f, .04f, .05f, .08f, .12f, .09f, .09f, .09f }),
        (UnitAnimator.Death, false, new[] { .1f, .1f, .11f, .12f, .14f, .1f, .1f, .1f }),
        (UnitAnimator.Revive, false, new[] { .13f, .13f, .13f, .12f, .12f, .11f, .11f, .1f }),
    };

    [MenuItem("SAE/Animer le Paladin")]
    public static void Apply()
    {
        SliceSheet();
        AnimatorController controller = BuildController();
        WirePrefab(controller);
        AssetDatabase.SaveAssets();
        Debug.Log("Animations du Paladin créées et câblées.");
    }

    private static void SliceSheet()
    {
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(SheetPath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = PixelsPerUnit;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.filterMode = FilterMode.Bilinear;
        importer.maxTextureSize = 4096;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.textureCompression = TextureImporterCompression.Uncompressed;

        SpriteDataProviderFactories factories = new SpriteDataProviderFactories();
        factories.Init();
        ISpriteEditorDataProvider provider = factories.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();
        Dictionary<string, GUID> known = provider.GetSpriteRects().ToDictionary(r => r.name, r => r.spriteID);

        List<SpriteRect> rects = new List<SpriteRect>();
        for (int row = 0; row < Animations.Length; row++)
        {
            for (int column = 0; column < Columns; column++)
            {
                string name = SpriteName(Animations[row].state, column);
                rects.Add(new SpriteRect
                {
                    name = name,
                    spriteID = known.TryGetValue(name, out GUID id) ? id : GUID.Generate(),
                    // Unity compte les lignes depuis le bas de l'image.
                    rect = new Rect(column * CellWidth, (Animations.Length - 1 - row) * CellHeight, CellWidth, CellHeight),
                    alignment = SpriteAlignment.Custom,
                    pivot = Pivot,
                });
            }
        }

        provider.SetSpriteRects(rects.ToArray());
        provider.GetDataProvider<ISpriteNameFileIdDataProvider>()
            .SetNameFileIdPairs(rects.Select(r => new SpriteNameFileIdPair(r.name, r.spriteID)).ToList());
        provider.Apply();
        importer.SaveAndReimport();
    }

    private static string SpriteName(string state, int index) => "Paladin_" + state + "_" + index;

    private static AnimatorController BuildController()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Animations")) AssetDatabase.CreateFolder("Assets", "Animations");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Animations", "Paladin");

        Dictionary<string, Sprite> sprites = AssetDatabase.LoadAllAssetsAtPath(SheetPath).OfType<Sprite>()
            .ToDictionary(s => s.name);

        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;

        foreach ((string state, bool loop, float[] durations) in Animations)
        {
            AnimationClip clip = BuildClip(state, loop, durations, sprites);
            AnimatorState animatorState = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == state);
            if (animatorState == null) animatorState = machine.AddState(state);
            animatorState.motion = clip;
            if (state == UnitAnimator.Idle) machine.defaultState = animatorState;
        }

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static AnimationClip BuildClip(string state, bool loop, float[] durations, Dictionary<string, Sprite> sprites)
    {
        string path = Folder + "/Paladin_" + state + ".anim";
        AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null)
        {
            clip = new AnimationClip();
            AssetDatabase.CreateAsset(clip, path);
        }
        clip.frameRate = 100f;

        List<ObjectReferenceKeyframe> keys = new List<ObjectReferenceKeyframe>();
        float time = 0f;
        for (int i = 0; i < durations.Length; i++)
        {
            keys.Add(new ObjectReferenceKeyframe { time = time, value = sprites[SpriteName(state, i)] });
            time += durations[i];
        }
        // Dernière clé répétée pour que la dernière image dure elle aussi.
        keys.Add(new ObjectReferenceKeyframe { time = time - 1f / clip.frameRate, value = keys[keys.Count - 1].value });

        EditorCurveBinding binding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");
        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys.ToArray());

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    private static void WirePrefab(AnimatorController controller)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            SpriteRenderer body = root.GetComponentInChildren<SpriteRenderer>(true);

            Animator animator = body.GetComponent<Animator>();
            if (animator == null) animator = body.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;

            UnitAnimator unitAnimator = root.GetComponent<UnitAnimator>();
            if (unitAnimator == null) unitAnimator = root.AddComponent<UnitAnimator>();
            SerializedObject serialized = new SerializedObject(unitAnimator);
            serialized.FindProperty("animator").objectReferenceValue = animator;
            serialized.FindProperty("body").objectReferenceValue = body;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }
}
