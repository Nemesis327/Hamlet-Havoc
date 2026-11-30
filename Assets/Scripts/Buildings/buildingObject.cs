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
    [SerializeField] private string buildingName;
    [SerializeField, TextArea(2, 4)] private string description;
    [SerializeField] private Sprite buildingSprite;
    [SerializeField] private int price;
    [SerializeField] private Vector2Int size;
    [Tooltip("Cases libres imposées autour du bâtiment (0 = les bâtiments peuvent se coller).")]
    [SerializeField, Min(0)] private int exclusionRadius;
    [Tooltip("Nombre maximum de ce bâtiment par joueur (0 = illimité).")]
    [SerializeField, Min(0)] private int maxCount;

    [Header("Stats")]
    [SerializeField] private int buildingHpMax;
    [Tooltip("Points gagnés par l'attaquant quand ce bâtiment est détruit.")]
    [SerializeField, Min(0)] private int scoreValue = 1;
    [Tooltip("Bâtiment central : sa destruction fait gagner la manche immédiatement.")]
    [SerializeField] private bool isCentral;

    public override int MaxHealth => buildingHpMax;
    public override bool IsBuilding => true;
    /// <summary>Vrai pour les bâtiments qui attaquent (ciblés en priorité par certaines unités).</summary>
    public virtual bool IsDefensive => false;
    /// <summary>Catégorie affichée dans l'interface.</summary>
    public virtual string CategoryLabel => "Passif";
    /// <summary>Vrai si on peut en poser plusieurs en maintenant le clic (ex. remparts).</summary>
    public virtual bool SupportsDragPlacement => false;

    // GETTERS
    public string GetName() { return buildingName; }
    public string GetDescription() { return description; }
    public Sprite GetSprite() { return buildingSprite; }
    public int GetHpMax() { return buildingHpMax; }
    public int GetHp() { return CurrentHealth; }
    public int GetPrice() { return price; }
    public Vector2Int GetSize() { return size; }
    public int GetExclusionRadius() { return exclusionRadius; }
    public int GetScoreValue() { return scoreValue; }
    public int GetMaxCount() { return maxCount; }
    public bool IsCentral() { return isCentral; }

    // SETTERS
    public void SetName(string name) { buildingName = name; }
    public void SetDescription(string text) { description = text; }
    public void SetSprite(Sprite sprite) { buildingSprite = sprite; }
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

    [ContextMenu("JustDie LOL")]
    private void DebugKill() => TakeDamage(CurrentHealth + Armor);

    protected override void Die()
    {
        BuildingKilled?.Invoke(this);
        base.Die();
    }

    protected virtual void OnDestroy()
    {
        Destroyed?.Invoke(this);
    }

    public override string GetStatsDescription()
    {
        string text = base.GetStatsDescription();
        text += "\nTaille : " + size.x + "x" + size.y;
        if (scoreValue > 0) text += "\nScore : " + scoreValue;
        if (maxCount > 0) text += "\nLimite : " + maxCount;
        if (isCentral) text += "\nBâtiment principal : sa destruction fait perdre la manche";
        return text;
    }

    public abstract void Behaviour();
}
