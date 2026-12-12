using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Arène (colisée) : défense qui ne tire pas mais invoque un gardien (un Paladin) devant sa porte.
/// Pendant l'attaque, dès qu'une unité ennemie est à moins de <see cref="wakeRadius"/> cases, elle invoque
/// un Paladin, puis un autre toutes les <see cref="summonInterval"/> secondes tant qu'un ennemi est proche,
/// sans dépasser <see cref="maxAlive"/> Paladins en vie à la fois.
/// Le Paladin invoqué est de l'équipe du défenseur et n'attaque que les troupes. Il reste en jeu si l'Arène
/// tombe en ruine ; comme toutes les troupes, il est retiré à la fin de l'attaque.
/// Valeurs d'équilibrage dans <c>BalanceTool</c>.
/// </summary>
public class ArenaBuilding : BuildingObject
{
    [Header("Arène")]
    [Tooltip("Combattant invoqué (le prefab du Paladin).")]
    [SerializeField] private Combattant summonPrefab;
    [Tooltip("Secondes entre deux invocations.")]
    [SerializeField, Min(0.1f)] private float summonInterval = 30f;
    [Tooltip("Distance (en cases, jusqu'au bord de l'unité) à laquelle une unité ennemie réveille l'Arène.")]
    [SerializeField, Min(0.1f)] private float wakeRadius = 6f;
    [Tooltip("Nombre maximum de combattants invoqués en vie en même temps.")]
    [SerializeField, Min(1)] private int maxAlive = 2;

    private readonly List<Combattant> summoned = new List<Combattant>();

    /// <summary>Déclenché à chaque invocation : sert à l'animation (ouverture de la herse).</summary>
    public event System.Action<ArenaBuilding, Combattant> Summoned;
    private float cooldown;

    public override bool IsDefensive => true;
    public override string CategoryLabel => "Défense";

    public Combattant GetSummonPrefab() => summonPrefab;
    public float GetSummonInterval() => summonInterval;
    public float GetWakeRadius() => wakeRadius;
    public int GetMaxAlive() => maxAlive;
    public void SetSummonPrefab(Combattant prefab) => summonPrefab = prefab;
    public void SetSummonInterval(float value) { if (value > 0f) summonInterval = value; }
    public void SetWakeRadius(float value) { if (value > 0f) wakeRadius = value; }
    public void SetMaxAlive(int value) { if (value > 0) maxAlive = value; }

    /// <summary>Secondes avant la prochaine invocation possible (0 : prête).</summary>
    public float Cooldown => cooldown;

    /// <summary>Nombre de combattants invoqués encore en vie.</summary>
    public int AliveSummons
    {
        get
        {
            Prune();
            return summoned.Count;
        }
    }

    /// <summary>Point d'apparition : juste devant la porte, sous le bâtiment.</summary>
    public Vector3 SummonPoint
    {
        get
        {
            Bounds bounds = VisualBounds;
            return new Vector3(bounds.center.x, bounds.min.y - 0.4f, 0f);
        }
    }

    private void Update()
    {
        if (!CombatState.IsActive)
        {
            // Hors attaque : prête pour la prochaine, les troupes de l'attaque précédente sont retirées.
            cooldown = 0f;
            summoned.Clear();
            return;
        }
        if (IsAlive) Behaviour();
    }

    public override void Behaviour()
    {
        cooldown = Mathf.Max(0f, cooldown - Time.deltaTime);
        if (cooldown > 0f || summonPrefab == null || AliveSummons >= maxAlive) return;
        if (FindClosestEnemy(TeamId, AimPoint, wakeRadius, c => !c.IsBuilding) == null) return;

        Summon();
        cooldown = summonInterval;
    }

    /// <summary>Invoque un combattant devant la porte, dans l'équipe de l'Arène (null sans prefab).</summary>
    public Combattant Summon()
    {
        if (summonPrefab == null) return null;
        Combattant summon = Instantiate(summonPrefab, SummonPoint, Quaternion.identity);
        summon.name = summonPrefab.name;
        if (!summon.gameObject.activeSelf) summon.gameObject.SetActive(true); // modèle rangé désactivé (tests)
        summon.SetTeamId(TeamId);
        if (summon is ISummonable summonable) summonable.OnSummoned(this);
        summoned.Add(summon);
        Summoned?.Invoke(this, summon);
        return summon;
    }

    private void Prune()
    {
        // Un objet détruit vaut null ; un mort (cadavre) ou un retiré (désactivé) ne compte plus.
        summoned.RemoveAll(c => c == null || !c.IsAlive || !c.gameObject.activeInHierarchy);
    }

    public override void Restore()
    {
        cooldown = 0f;
        summoned.Clear();
        base.Restore();
    }

    protected override void FillBuildingStats(List<InfoLine> stats)
    {
        stats.Add(InfoLine.Stat(InfoIcon.Range, wakeRadius));
    }

    public override void FillPassives(List<InfoLine> passives)
    {
        string summonName = summonPrefab != null && !string.IsNullOrEmpty(summonPrefab.GetName()) ? summonPrefab.GetName() : "Paladin";
        passives.Add(InfoLine.Passive(InfoIcon.Resurrect, "Invoque un " + summonName + " toutes les", InfoLine.Seconds(summonInterval)));
        passives.Add(InfoLine.Passive(InfoIcon.Limit, "Gardiens en vie au maximum", "x" + maxAlive));
        passives.Add(InfoLine.Passive(InfoIcon.Target, "Se réveille quand une troupe approche"));
        base.FillPassives(passives);
    }

    public override string GetStatsDescription()
    {
        string text = base.GetStatsDescription();
        text += "\nInvocation : 1 toutes les " + summonInterval.ToString("0.#") + " s";
        text += "\nGardiens en vie : " + maxAlive + " au maximum";
        text += "\nRéveil : " + wakeRadius.ToString("0.#");
        return text;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.85f, 0.3f, 0.6f);
        Gizmos.DrawWireSphere(AimPoint, wakeRadius);
    }
}
