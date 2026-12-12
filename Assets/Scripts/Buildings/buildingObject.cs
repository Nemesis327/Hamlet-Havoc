using System.Collections.Generic;
using System;
using UnityEngine;

/// <summary>
/// Base de tous les bâtiments : identité, coût, emprise sur la grille, PV et score.
/// Les comportements (défense, piège, passif) sont dans les classes filles.
/// </summary>
public abstract class BuildingObject : Combattant
{
    /// <summary>Déclenché quand le GameObject est détruit (mort, revente, nettoyage) : sert à libérer la grille.</summary>
    public event Action<BuildingObject> Destroyed;

    /// <summary>Déclenché quand un bâtiment est détruit au combat (pas lors d'une revente) : sert au score.</summary>
    public static event Action<BuildingObject> BuildingKilled;

    [Header("Identity")]
    [SerializeField] private int price;
    [SerializeField] private Vector2Int size;
    [Tooltip("Cases libres imposées autour du bâtiment (0 = les bâtiments peuvent se coller).")]
    [SerializeField, Min(0)] private int exclusionRadius;
    [Tooltip("Nombre maximum de ce bâtiment par joueur (0 = illimité).")]
    [SerializeField, Min(0)] private int maxCount;

    [Header("Stats")]
    [SerializeField] private int buildingHpMax;
    [Tooltip("Ancien score pondéré, plus utilisé pour désigner le vainqueur.")]
    [SerializeField, Min(0)] private int scoreValue = 1;
    [Tooltip("Bâtiment central : sa destruction donne un badge à l'attaquant.")]
    [SerializeField] private bool isCentral;

    public override int MaxHealth => buildingHpMax;
    public override bool IsBuilding => true;
    /// <summary>Vrai pour les bâtiments qui attaquent (ciblés en priorité par certaines unités).</summary>
    public virtual bool IsDefensive => false;
    /// <summary>Catégorie affichée dans l'interface.</summary>
    public virtual string CategoryLabel => "Passif";
    /// <summary>Vrai si on peut en poser plusieurs en maintenant le clic (ex. remparts).</summary>
    public virtual bool SupportsDragPlacement => false;
    /// <summary>Vrai si la destruction de ce bâtiment compte pour gagner la manche (faux : remparts, bombes).</summary>
    public virtual bool CountsForScore => true;

    // GETTERS
    public int GetPrice() { return price; }
    public Vector2Int GetSize() { return size; }
    public int GetExclusionRadius() { return exclusionRadius; }
    public int GetScoreValue() { return scoreValue; }
    public int GetMaxCount() { return maxCount; }
    public bool IsCentral() { return isCentral; }

    // SETTERS
    public void SetHpMax(int hpMax) { buildingHpMax = (hpMax > 0) ? hpMax : buildingHpMax; }
    public void SetHp(int hp) { SetCurrentHealth(hp); }
    public void SetPrice(int value) { price = (value >= 0) ? value : price; }
    public void SetSize(Vector2Int value)
    {
        if (value.x >= 0 && value.y >= 0)
            size = value;
    }
    public void SetExclusionRadius(int value) { if (value >= 0) exclusionRadius = value; }
    public void SetScoreValue(int value) { if (value >= 0) scoreValue = value; }
    public void SetMaxCount(int value) { if (value >= 0) maxCount = value; }
    public void SetCentral(bool value) { isCentral = value; }

    /// <summary>
    /// Nombre de bâtiments du même type que <paramref name="prefab"/> dans l'équipe donnée
    /// (les bâtiments posés portent le nom de leur prefab).
    /// </summary>
    public static int CountInTeam(BuildingObject prefab, int team)
    {
        if (prefab == null) return 0;
        int count = 0;
        for (int i = 0; i < All.Count; i++)
        {
            if (All[i] is BuildingObject building && building.TeamId == team && building.IsAlive
                && building != prefab && building.name == prefab.name)
                count++;
        }
        return count;
    }

    // ------------------------------------------------------------------
    // Ruine et restauration : un bâtiment détruit au combat reste sur le terrain
    // (inactif et non ciblable) jusqu'à la fin de la manche, puis redevient neuf.
    // ------------------------------------------------------------------

    // Une ruine reste opaque. Un bâtiment animé (BuildingVisual) affiche sa propre ruine et n'est pas teinté.
    private static readonly Color RuinTint = new Color(0.33f, 0.29f, 0.29f, 1f);

    private SpriteRenderer[] bodyRenderers = new SpriteRenderer[0];
    private Color[] bodyColors = new Color[0];

    /// <summary>Vrai quand le bâtiment a été détruit pendant l'attaque en cours.</summary>
    public bool IsRuined { get; private set; }

    /// <summary>Déclenché quand le bâtiment retrouve son état d'origine.</summary>
    public event Action<BuildingObject> Restored;

    protected override void Awake()
    {
        base.Awake();
        CacheRenderers();
    }

    /// <summary>Mémorise les sprites du bâtiment (avant l'ajout de la barre de vie).</summary>
    private void CacheRenderers()
    {
        bodyRenderers = GetComponentsInChildren<SpriteRenderer>(true);
        bodyColors = new Color[bodyRenderers.Length];
        for (int i = 0; i < bodyRenderers.Length; i++) bodyColors[i] = bodyRenderers[i].color;
    }

    protected override void Die()
    {
        IsRuined = true;
        SetTint(true);
        OnRuined();
        BuildingKilled?.Invoke(this);
    }

    /// <summary>Appelé quand le bâtiment tombe en ruine.</summary>
    protected virtual void OnRuined() { }

    /// <summary>Remet le bâtiment dans son état d'origine : debout, PV au maximum.</summary>
    public virtual void Restore()
    {
        if (IsRuined)
        {
            IsRuined = false;
            SetTint(false);
        }
        RestoreFullHealth();
        Restored?.Invoke(this);
    }

    /// <summary>Restaure tous les bâtiments de la scène (fin de manche).</summary>
    public static void RestoreAll()
    {
        for (int i = All.Count - 1; i >= 0; i--)
            if (All[i] is BuildingObject building) building.Restore();
    }

    /// <summary>Restaure tous les bâtiments sous <paramref name="root"/>, même cachés (village inactif).</summary>
    public static void RestoreAllUnder(Transform root)
    {
        if (root == null) return;
        foreach (BuildingObject building in root.GetComponentsInChildren<BuildingObject>(true))
            building.Restore();
    }

    private void SetTint(bool ruined)
    {
        BuildingVisual visual = GetComponent<BuildingVisual>();
        if (visual != null && visual.HandlesRuin) return;
        for (int i = 0; i < bodyRenderers.Length; i++)
            if (bodyRenderers[i] != null) bodyRenderers[i].color = ruined ? bodyColors[i] * RuinTint : bodyColors[i];
    }

    protected virtual void OnDestroy()
    {
        Destroyed?.Invoke(this);
    }

    /// <summary>Faux pour un bâtiment dont les PV ne servent pas (piège non ciblable).</summary>
    protected virtual bool ShowsHealth => true;

    /// <summary>PV et armure, puis les caractéristiques propres au bâtiment, puis taille et limite.</summary>
    public override void FillStats(List<InfoLine> stats)
    {
        if (ShowsHealth) base.FillStats(stats);
        FillBuildingStats(stats);
        stats.Add(InfoLine.Stat(InfoIcon.Size, size.x + "x" + size.y));
        if (maxCount > 0) stats.Add(InfoLine.Stat(InfoIcon.Limit, "x" + maxCount));
    }

    /// <summary>Caractéristiques propres au bâtiment (production, dégâts...), affichées après les PV.</summary>
    protected virtual void FillBuildingStats(List<InfoLine> stats)
    {
    }

    public override void FillPassives(List<InfoLine> passives)
    {
        base.FillPassives(passives);
        if (isCentral) passives.Add(InfoLine.Passive(InfoIcon.Crown, "Détruite : 1 badge pour l'attaquant"));
        if (!CountsForScore) passives.Add(InfoLine.Passive(InfoIcon.NoScore, "Ne compte pas pour la victoire"));
    }

    public override string GetStatsDescription()
    {
        string text = base.GetStatsDescription();
        text += "\nTaille : " + size.x + "x" + size.y;
        if (scoreValue > 0) text += "\nScore : " + scoreValue;
        if (maxCount > 0) text += "\nLimite : " + maxCount;
        if (isCentral) text += "\nBâtiment principal : le détruire donne un badge";
        return text;
    }

    public abstract void Behaviour();
}
